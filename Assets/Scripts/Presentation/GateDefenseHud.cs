using CyberWizard.Core;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Resources;
using CyberWizard.Gameplay.Towers;
using CyberWizard.Gameplay.Waves;
using UnityEngine;
using UnityEngine.Serialization;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 防守關卡的簡易 HUD（IMGUI，原型用）：準星、能量、玩家與防守目標血量、波次倒數、
    /// 操作說明，以及關卡無法開始時的錯誤訊息（勝敗結果由 LevelResultPanel 顯示）。
    /// 只讀取其他系統的狀態，不修改任何遊戲資料。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GateDefenseHud : MonoBehaviour
    {
        [SerializeField] private GateDefenseFlow flow;
        [SerializeField] private WaveDirector waveDirector;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField] private PrototypePlayerController player;
        [SerializeField, FormerlySerializedAs("gate"), Tooltip("顯示血量的防守目標。")] private BaseCore defenseTarget;
        [SerializeField, Tooltip("防守目標在 HUD 上的名稱。")] private string targetLabel = "防守目標";
        [SerializeField, Tooltip("可選：顯示目前可升級的塔。")] private TowerUpgradeInteractor upgradeInteractor;
        [SerializeField, Tooltip("可選：結算面板出現時隱藏整個 HUD（準星、狀態欄與提示）。")] private LevelResultPanel resultPanel;
        [SerializeField, Tooltip("可選：顯示身上攜帶的鉚釘。")] private PlayerRivetCarrier rivetCarrier;
        [SerializeField, Tooltip("可選：指向蒸汽閥時顯示操作提示。")] private SteamVentInteractor ventInteractor;
        [SerializeField, Tooltip("可選：開場動畫播放時隱藏 HUD。")] private LevelIntroSequence intro;
        [SerializeField, Tooltip("可選：任務提示顯示時，狀態欄往下移到提示條下方，避免互相遮擋。")] private MissionBanner missionBanner;
        [SerializeField, Tooltip("可選：顯示建塔模式的狀態與不可建造的原因。")] private TowerBuilder towerBuilder;

        [SerializeField, Range(0.01f, 0.05f), Tooltip("字體大小占畫面高度的比例。")]
        private float fontRatio = 0.022f;

        private GUIStyle _panelStyle;
        private GUIStyle _bannerStyle;
        private int _styledHeight;

        /// <summary>HUD 目前是否繪製（結算面板顯示時隱藏）。</summary>
        public bool IsVisible => (resultPanel == null || !resultPanel.IsShowing) && (intro == null || !intro.IsPlaying);

        private void OnGUI()
        {
            if (!IsVisible)
            {
                return;
            }

            EnsureStyles();
            DrawCrosshair();
            DrawStatusPanel();
            DrawBanner();
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null && _styledHeight == Screen.height)
            {
                return;
            }

            _styledHeight = Screen.height;
            var fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * fontRatio));
            // IMGUI 預設字型沒有中文字（WebGL 上會消失），改用遊戲字型。
            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                font = GameFont.Default,
                alignment = TextAnchor.UpperLeft,
                fontSize = fontSize,
                richText = true,
                wordWrap = false,
                padding = new RectOffset(10, 10, 8, 8)
            };
            _panelStyle.normal.textColor = Color.white;
            _bannerStyle = new GUIStyle(GUI.skin.label)
            {
                font = GameFont.Default,
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize * 3,
                fontStyle = FontStyle.Bold,
                richText = true
            };
        }

        private void DrawCrosshair()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            const float length = 9f;
            const float gap = 3f;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            var texture = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(center.x - gap - length, center.y - 1f, length, 2f), texture);
            GUI.DrawTexture(new Rect(center.x + gap, center.y - 1f, length, 2f), texture);
            GUI.DrawTexture(new Rect(center.x - 1f, center.y - gap - length, 2f, length), texture);
            GUI.DrawTexture(new Rect(center.x - 1f, center.y + gap, 2f, length), texture);
            GUI.color = Color.white;
        }

        private void DrawStatusPanel()
        {
            var energy = wallet != null ? wallet.Balance : 0;
            var playerLine = player == null
                ? "玩家：—"
                : player.IsAlive
                    ? $"玩家血量：{Mathf.CeilToInt(player.CurrentHealth)}/{Mathf.CeilToInt(player.MaxHealth)}"
                    : "玩家血量：0（重生中）";
            var gateLine = defenseTarget != null
                ? $"{targetLabel}血量：{Mathf.CeilToInt(defenseTarget.CurrentHealth)}/{Mathf.CeilToInt(defenseTarget.MaxHealth)}"
                : $"{targetLabel}：—";
            var waveLine = "波次：—";
            if (waveDirector != null && waveDirector.TotalWaveCount > 0)
            {
                waveLine = $"波次：{waveDirector.StartedWaveCount}/{waveDirector.TotalWaveCount}　場上敵人：{waveDirector.AliveCount}";
                if (waveDirector.StartedWaveCount < waveDirector.TotalWaveCount && flow != null &&
                    (flow.CurrentPhase == GamePhase.Wave || flow.CurrentPhase == GamePhase.Paused))
                {
                    waveLine += waveDirector.IsClockHeld
                        ? "　下一波：完成目前目標後開始"
                        : $"　下一波：{waveDirector.TimeUntilNextWave:0} 秒";
                }
            }

            var nearbyTower = upgradeInteractor != null ? upgradeInteractor.CurrentTower : null;
            var towerLine = nearbyTower == null
                ? string.Empty
                : nearbyTower.IsRepaired
                    ? $"\n<color=#7fd7ff>可升級：{nearbyTower.TowerNumber}號塔（1 砲塔／2 塔身／3 塔底）</color>"
                    : nearbyTower.RepairLocked
                        ? $"\n<color=#c8ccd0>{nearbyTower.TowerNumber}號塔封印中：尚未開放修復</color>"
                        : $"\n<color=#ff9b6b>{nearbyTower.TowerNumber}號塔封印中：按住 R 修復（{Mathf.FloorToInt(nearbyTower.RepairProgress * 100f)}%）</color>";
            var rivetLine = rivetCarrier != null ? $"\n身上鉚釘：{rivetCarrier.Carried}/{rivetCarrier.Capacity}" : string.Empty;
            var vent = ventInteractor != null ? ventInteractor.CurrentVent : null;
            var ventLine = vent == null
                ? string.Empty
                : vent.CanBeOpenedByPlayer
                    ? "\n<color=#bfe9ff>按 R 開啟蒸汽閥</color>"
                    : vent.IsActive
                        ? "\n<color=#bfe9ff>蒸汽運作中</color>"
                        : vent.PlayerCanOpen && vent.OpenLocked ? "\n<color=#c8ccd0>蒸汽閥尚未開放</color>" : string.Empty;
            var buildLine = BuildLine();
            var buildHelp = towerBuilder != null && !towerBuilder.BuildLocked
                ? $"｜B 建塔模式（{towerBuilder.BuildCost} 能量）"
                : string.Empty;
            var text =
                $"<color=#ffd75e>能量：{energy}</color>\n{playerLine}\n{gateLine}\n{waveLine}{rivetLine}{towerLine}{ventLine}{buildLine}\n" +
                "<size=" + Mathf.RoundToInt(_panelStyle.fontSize * 0.8f) + "><color=#c8ccd0>" +
                "WASD 移動｜空白鍵 跳躍｜滑鼠左鍵 攻擊（準星對準敵人）｜滾輪 切換物品" + buildHelp + "\n" +
                "指向塔：按住 R 修復、T 使用選取的物品（鉚釘裝填／寶石鑲嵌）、1 砲塔／2 塔身／3 塔底 升級｜指向蒸汽管線或開關：R 開啟</color></size>";
            var content = new GUIContent(text);
            var size = _panelStyle.CalcSize(content);
            var top = 12f + (missionBanner != null ? missionBanner.ScreenHeight : 0f);
            GUI.Box(new Rect(12f, top, size.x, size.y), content, _panelStyle);
        }

        private string BuildLine()
        {
            if (towerBuilder == null || !towerBuilder.IsBuildMode)
            {
                return string.Empty;
            }

            var status = towerBuilder.LastResult switch
            {
                BuildPlacementResult.Valid => "<color=#8dff8d>可以建造：左鍵建造</color>",
                BuildPlacementResult.OnRoad => "<color=#ff8a7a>不可建在道路上</color>",
                BuildPlacementResult.TooFar => $"<color=#ff8a7a>超出建造距離（{towerBuilder.MaxBuildDistance:0}）</color>",
                BuildPlacementResult.Blocked => "<color=#ff8a7a>位置被建築或其他物件擋住</color>",
                BuildPlacementResult.Uneven => "<color=#ff8a7a>地面高低差太大</color>",
                BuildPlacementResult.NotEnoughEnergy => $"<color=#ff8a7a>能量不足（需要 {towerBuilder.BuildCost}）</color>",
                _ => "<color=#ff8a7a>請指向街區地面</color>"
            };
            return $"\n<color=#7fd7ff>建塔模式</color>：{status}　<color=#c8ccd0>右鍵或 B 取消</color>";
        }

        private void DrawBanner()
        {
            if (flow == null)
            {
                return;
            }

            // 勝利與失敗改由 LevelResultPanel 顯示；這裡只保留關卡無法開始的錯誤訊息。
            if (flow.CurrentPhase != GamePhase.Failed)
            {
                return;
            }

            var message = $"<color=#ff6b6b>關卡無法開始：{flow.FailureReason}</color>";
            GUI.Label(new Rect(0f, Screen.height * 0.3f, Screen.width, Screen.height * 0.2f), message, _bannerStyle);
        }
    }
}
