using System;
using CyberWizard.Gameplay.Player;
using UnityEngine;

namespace CyberWizard.Gameplay.Resources
{
    /// <summary>
    /// 地圖上的鉚釘堆：玩家走到 pickupRadius（水平距離）內時，自動撿取到身上攜帶的上限為止。
    /// 庫存用完後不再提供。外觀由同物件的 RivetPileVisual 負責。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RivetPile : MonoBehaviour
    {
        [SerializeField] private PrototypePlayerController player;
        [SerializeField] private PlayerRivetCarrier carrier;

        [SerializeField, Min(0), Tooltip("鉚釘堆的總庫存。暫定值。")]
        private int stock = 150;

        [SerializeField, Min(0.5f), Tooltip("玩家與鉚釘堆中心的水平距離小於此值時撿取。暫定值。")]
        private float pickupRadius = 3f;

        /// <summary>撿取時觸發（實際撿到的數量、剩餘庫存）。</summary>
        public event Action<int, int> PickedUp;

        public int Stock => stock;
        public int InitialStock { get; private set; }
        public float PickupRadius => pickupRadius;

        private void Awake()
        {
            InitialStock = stock;
            if (player == null || carrier == null)
            {
                Debug.LogError($"{name} 缺少玩家或 PlayerRivetCarrier 的參考，無法撿取鉚釘。", this);
                enabled = false;
            }
        }

        private void Update()
        {
            TryPickUp();
        }

        /// <summary>玩家在範圍內時撿取；回傳撿到的數量。</summary>
        public int TryPickUp()
        {
            if (stock <= 0 || player == null || carrier == null || !player.IsAlive || carrier.FreeSpace <= 0)
            {
                return 0;
            }

            var offset = player.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > pickupRadius * pickupRadius)
            {
                return 0;
            }

            var taken = carrier.Add(stock);
            stock -= taken;
            if (taken > 0)
            {
                PickedUp?.Invoke(taken, stock);
            }

            return taken;
        }
    }
}
