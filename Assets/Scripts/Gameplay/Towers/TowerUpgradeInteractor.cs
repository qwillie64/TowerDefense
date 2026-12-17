using System;
using System.Collections.Generic;
using CyberWizard.Data;
using CyberWizard.Gameplay.Items;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Resources;
using CyberWizard.Infrastructure;
using UnityEngine;

namespace CyberWizard.Gameplay.Towers
{
    public enum TowerUpgradeResult
    {
        Upgraded,
        NoTower,
        MaxLevel,
        NotEnoughEnergy,
        TowerDestroyed,
        NotRepaired
    }

    public enum GemSocketResult
    {
        Socketed,
        Locked,
        NoTower,
        NotRepaired,
        TowerDestroyed,
        AlreadyHasGem
    }

    /// <summary>
    /// 玩家靠近固定防禦塔、且視角（畫面中央準心）指向該塔時：
    /// - 封印中的塔：按住 R 持續 repair 秒數完成修復（放開或轉開視角則進度歸零）。
    /// - 按 T：依物品欄選取的物品決定行為——選取鉚釘時把身上鉚釘全部放入塔中、選取寶石時把寶石鑲在塔頂、
    ///   選取空格時不做事。沒有設定物品欄時一律裝填鉚釘。
    /// - 塔的清單可在執行時加入（<see cref="RegisterTower"/>，例如玩家新建的塔）。
    /// - 以數字鍵升級已修復的塔：1 = 砲塔、2 = 塔身、3 = 塔底。先扣能量，再呼叫塔的 ApplyUpgrade。
    /// 指向判斷見 <see cref="PlayerAim"/>：第一個擊中的碰撞體必須屬於清單中的塔（被牆或建築擋住則不算）。
    /// 目前選取的塔透過 CurrentTower 提供給畫面（TowerUpgradePrompt、TowerOutlineHighlighter）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TowerUpgradeInteractor : MonoBehaviour
    {
        [SerializeField] private PrototypePlayerController player;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private FixedTowerCombat[] towers = Array.Empty<FixedTowerCombat>();
        [SerializeField, Tooltip("玩家身上的鉚釘（按 T 裝填時使用）。")] private PlayerRivetCarrier rivetCarrier;
        [SerializeField, Tooltip("可選：玩家的物品欄；選取的物品決定 T 鍵是裝填鉚釘還是鑲嵌寶石。")] private PlayerInventory inventory;

        [SerializeField, Min(0.5f), Tooltip("玩家與塔中心的水平距離小於此值時可升級該塔。暫定值。")]
        private float interactionRadius = 12f;

        [SerializeField, Tooltip("視角 Raycast 的來源攝影機；未設定時使用 Camera.main。")]
        private Camera viewCamera;

        [SerializeField, Min(1f), Tooltip("視角 Raycast 的最大距離（從攝影機算起）。暫定值。")]
        private float aimRayDistance = 60f;

        [SerializeField, Tooltip("視角 Raycast 會檢查的圖層。")]
        private LayerMask aimLayers = Physics.DefaultRaycastLayers;

        private readonly RaycastHit[] _aimHits = new RaycastHit[16];
        private readonly List<FixedTowerCombat> _towers = new List<FixedTowerCombat>();

        /// <summary>每次嘗試升級（含失敗）時觸發，供畫面顯示回饋。</summary>
        public event Action<FixedTowerCombat, TowerPart, TowerUpgradeResult> UpgradeAttempted;

        /// <summary>按 T 裝填後觸發（塔、實際放入的數量；0 表示身上沒有鉚釘）。</summary>
        public event Action<FixedTowerCombat, int> AmmoLoadAttempted;

        /// <summary>按 T 嘗試鑲嵌寶石後觸發（含失敗），供畫面顯示回饋。</summary>
        public event Action<FixedTowerCombat, GemDefinition, GemSocketResult> GemSocketAttempted;

        private FixedTowerCombat _repairingTower;

        public FixedTowerCombat CurrentTower { get; private set; }
        public ResourceWallet Wallet => wallet;
        public PlayerRivetCarrier RivetCarrier => rivetCarrier;
        public PlayerInventory Inventory => inventory;
        public IReadOnlyList<FixedTowerCombat> Towers => _towers;

        /// <summary>尚未開放鑲嵌寶石（由關卡流程控制，例如第一隻巨獸被擊倒後才開放）。</summary>
        public bool GemSocketLocked { get; set; }

        /// <summary>物品欄目前選取的寶石；沒有物品欄或選取的不是寶石時為 null。</summary>
        public GemDefinition SelectedGem => inventory != null ? inventory.SelectedItem as GemDefinition : null;
        public float InteractionRadius => interactionRadius;

        private void Awake()
        {
            foreach (var tower in towers)
            {
                RegisterTower(tower);
            }
        }

        /// <summary>加入可互動的塔（例如玩家新建的塔）；重複加入或 null 時忽略。</summary>
        public void RegisterTower(FixedTowerCombat tower)
        {
            if (tower != null && !_towers.Contains(tower))
            {
                _towers.Add(tower);
            }
        }

        private void Update()
        {
            CurrentTower = FindTargetTower();
            ContinueRepair(Time.deltaTime, GameInput.InteractHeld);
            if (CurrentTower == null)
            {
                return;
            }

            if (GameInput.LoadAmmoPressed)
            {
                UseSelectedItem();
            }

            // 升級鍵的順序對應 TowerPart 的數值：1 = 砲塔、2 = 塔身、3 = 塔底。
            for (var slot = 0; slot < GameInput.UpgradeSlotCount; slot++)
            {
                if (GameInput.UpgradeSlotPressed(slot))
                {
                    TryUpgrade((TowerPart)slot);
                    break;
                }
            }
        }

        /// <summary>升級目前靠近的塔的指定部位。</summary>
        public TowerUpgradeResult TryUpgrade(TowerPart part)
        {
            var tower = CurrentTower;
            TowerUpgradeResult result;
            if (tower == null)
            {
                result = TowerUpgradeResult.NoTower;
            }
            else if (!tower.IsAlive)
            {
                result = TowerUpgradeResult.TowerDestroyed;
            }
            else if (!tower.IsRepaired)
            {
                result = TowerUpgradeResult.NotRepaired;
            }
            else if (!tower.TryGetUpgradeCost(part, out var cost))
            {
                result = TowerUpgradeResult.MaxLevel;
            }
            else if (wallet == null || !wallet.TrySpend(cost))
            {
                result = TowerUpgradeResult.NotEnoughEnergy;
            }
            else
            {
                tower.ApplyUpgrade(part);
                result = TowerUpgradeResult.Upgraded;
            }

            UpgradeAttempted?.Invoke(tower, part, result);
            return result;
        }

        /// <summary>
        /// 修復目前指向的塔：held 為 true 時累計 deltaTime；放開、轉開視角或換了一座塔時，原本那座塔的進度歸零。
        /// 完成修復時回傳 true。
        /// </summary>
        public bool ContinueRepair(float deltaTime, bool held)
        {
            var tower = held && CurrentTower != null && !CurrentTower.IsRepaired ? CurrentTower : null;
            if (_repairingTower != null && _repairingTower != tower)
            {
                _repairingTower.CancelRepair();
            }

            _repairingTower = tower;
            return tower != null && tower.AdvanceRepair(deltaTime);
        }

        /// <summary>
        /// T 鍵：依物品欄選取的物品裝填鉚釘或鑲嵌寶石；選取空格或其他物品時不做事。
        /// 沒有設定物品欄（或沒有設定鉚釘物品）時沿用舊行為：一律裝填鉚釘。
        /// </summary>
        public void UseSelectedItem()
        {
            if (inventory == null || rivetCarrier == null || rivetCarrier.RivetItem == null)
            {
                TryLoadAmmo();
                return;
            }

            var selected = inventory.SelectedItem;
            if (selected == rivetCarrier.RivetItem)
            {
                TryLoadAmmo();
            }
            else if (selected is GemDefinition gem)
            {
                TrySocketGem(gem);
            }
        }

        /// <summary>把寶石鑲在目前指向的塔頂，成功時從物品欄扣除一顆。</summary>
        public GemSocketResult TrySocketGem(GemDefinition gem)
        {
            var tower = CurrentTower;
            GemSocketResult result;
            if (tower == null)
            {
                result = GemSocketResult.NoTower;
            }
            else if (GemSocketLocked)
            {
                result = GemSocketResult.Locked;
            }
            else if (!tower.IsAlive)
            {
                result = GemSocketResult.TowerDestroyed;
            }
            else if (!tower.IsRepaired)
            {
                result = GemSocketResult.NotRepaired;
            }
            else if (tower.SocketedGem != null)
            {
                result = GemSocketResult.AlreadyHasGem;
            }
            else
            {
                tower.TrySocketGem(gem);
                inventory?.Remove(gem, 1);
                result = GemSocketResult.Socketed;
            }

            GemSocketAttempted?.Invoke(tower, gem, result);
            return result;
        }

        /// <summary>把身上所有鉚釘放入目前指向的塔；回傳實際放入的數量。</summary>
        public int TryLoadAmmo()
        {
            var tower = CurrentTower;
            if (tower == null || rivetCarrier == null)
            {
                return 0;
            }

            var loaded = tower.LoadAmmo(rivetCarrier.Carried);
            rivetCarrier.Remove(loaded);
            AmmoLoadAttempted?.Invoke(tower, loaded);
            return loaded;
        }

        /// <summary>立即重新判斷目前選取的塔（例如瞬間移動玩家或轉動攝影機之後）。</summary>
        public void RefreshCurrentTower()
        {
            CurrentTower = FindTargetTower();
        }

        /// <summary>同時滿足「玩家在升級範圍內」與「視角指向該塔」的塔；沒有則回傳 null。</summary>
        private FixedTowerCombat FindTargetTower()
        {
            if (player == null || !player.IsAlive || !player.InputEnabled)
            {
                return null;
            }

            var aimed = FindAimedTower();
            return aimed != null && IsWithinInteractionRadius(aimed) ? aimed : null;
        }

        private bool IsWithinInteractionRadius(FixedTowerCombat tower)
        {
            var offset = tower.transform.position - player.transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= interactionRadius * interactionRadius;
        }

        private FixedTowerCombat FindAimedTower()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
                if (viewCamera == null)
                {
                    return null;
                }
            }

            var closest = PlayerAim.FindAimedCollider(viewCamera, player.transform, aimRayDistance, aimLayers, _aimHits);
            if (closest == null)
            {
                return null;
            }

            var tower = closest.GetComponentInParent<FixedTowerCombat>();
            return tower != null && _towers.Contains(tower) ? tower : null;
        }
    }
}
