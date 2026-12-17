using System;
using CyberWizard.Data;
using CyberWizard.Gameplay.Items;
using UnityEngine;

namespace CyberWizard.Gameplay.Player
{
    /// <summary>
    /// 玩家身上攜帶的鉚釘：從鉚釘堆撿取（<see cref="Add"/>），按 T 時放入塔中（<see cref="Remove"/>）。
    /// 只管理數量與攜帶上限，不處理撿取與裝填的判定。
    /// 設定了物品欄與鉚釘物品時，鉚釘實際存放在物品欄（畫面下方顯示）；沒有設定時改用內部計數。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerRivetCarrier : MonoBehaviour
    {
        [SerializeField, Min(1), Tooltip("一次最多能攜帶的鉚釘數量。暫定值。")]
        private int capacity = 50;

        [SerializeField, Tooltip("可選：存放鉚釘的物品欄。")]
        private PlayerInventory inventory;

        [SerializeField, Tooltip("物品欄中代表鉚釘的物品。")]
        private ItemDefinition rivetItem;

        private int _localCount;

        public event Action<int> Changed;

        public int Carried => UsesInventory ? inventory.CountOf(rivetItem) : _localCount;
        public int Capacity => capacity;
        public int FreeSpace => Mathf.Max(0, capacity - Carried);

        /// <summary>代表鉚釘的物品；沒有設定時為 null。</summary>
        public ItemDefinition RivetItem => rivetItem;

        private bool UsesInventory => inventory != null && rivetItem != null;

        /// <summary>撿取鉚釘；回傳實際拿到的數量（受容量與物品欄空間限制）。</summary>
        public int Add(int amount)
        {
            var taken = Mathf.Clamp(amount, 0, FreeSpace);
            if (taken <= 0)
            {
                return 0;
            }

            if (UsesInventory)
            {
                taken = inventory.Add(rivetItem, taken);
            }
            else
            {
                _localCount += taken;
            }

            if (taken > 0)
            {
                Changed?.Invoke(Carried);
            }

            return taken;
        }

        /// <summary>取出鉚釘；回傳實際取出的數量。</summary>
        public int Remove(int amount)
        {
            var removed = Mathf.Clamp(amount, 0, Carried);
            if (removed <= 0)
            {
                return 0;
            }

            if (UsesInventory)
            {
                removed = inventory.Remove(rivetItem, removed);
            }
            else
            {
                _localCount -= removed;
            }

            if (removed > 0)
            {
                Changed?.Invoke(Carried);
            }

            return removed;
        }
    }
}
