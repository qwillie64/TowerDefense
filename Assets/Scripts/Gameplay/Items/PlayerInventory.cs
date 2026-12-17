using System;
using CyberWizard.Data;
using CyberWizard.Gameplay.Player;
using CyberWizard.Infrastructure;
using UnityEngine;

namespace CyberWizard.Gameplay.Items
{
    /// <summary>
    /// 玩家的物品欄（畫面下方 5 格）：撿起的物品放進同種物品未滿的格子，沒有時放進最左邊的空格；
    /// 數量歸零的格子變回空格（其他格子不移動）。以滑鼠滾輪切換選取的格子（左右循環），預設選取最左邊。
    /// 選取的物品決定 T 鍵的行為（由 TowerUpgradeInteractor 讀取）。畫面由 InventoryHotbarView 負責。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int DefaultSlotCount = 5;

        [Serializable]
        public struct Slot
        {
            public ItemDefinition Item;
            public int Count;

            public bool IsEmpty => Item == null || Count <= 0;
        }

        [SerializeField, Tooltip("可選：玩家無法操作時（對話、死亡）不接受滾輪切換。")]
        private PrototypePlayerController player;

        [SerializeField, Range(1, 9), Tooltip("物品欄格數。")]
        private int slotCount = DefaultSlotCount;

        private Slot[] _slots;

        /// <summary>任何格子的內容改變時觸發。</summary>
        public event Action Changed;

        /// <summary>選取的格子改變時觸發（參數為新的索引）。</summary>
        public event Action<int> SelectionChanged;

        public int SlotCount => Slots.Length;
        public int SelectedIndex { get; private set; }

        /// <summary>選取格子中的物品；空格時為 null。</summary>
        public ItemDefinition SelectedItem => GetSlot(SelectedIndex).IsEmpty ? null : GetSlot(SelectedIndex).Item;

        private Slot[] Slots => _slots ??= new Slot[Mathf.Max(1, slotCount)];

        private void Update()
        {
            if (player != null && (!player.InputEnabled || !player.IsAlive))
            {
                return;
            }

            var step = GameInput.HotbarScrollStep;
            if (step != 0)
            {
                Select(SelectedIndex + step);
            }
        }

        public Slot GetSlot(int index)
        {
            return index >= 0 && index < Slots.Length ? Slots[index] : default;
        }

        /// <summary>選取格子；超出範圍時左右循環。</summary>
        public void Select(int index)
        {
            var count = Slots.Length;
            var wrapped = ((index % count) + count) % count;
            if (wrapped == SelectedIndex)
            {
                return;
            }

            SelectedIndex = wrapped;
            SelectionChanged?.Invoke(wrapped);
        }

        /// <summary>身上某種物品的總數。</summary>
        public int CountOf(ItemDefinition item)
        {
            if (item == null)
            {
                return 0;
            }

            var total = 0;
            foreach (var slot in Slots)
            {
                if (slot.Item == item)
                {
                    total += slot.Count;
                }
            }

            return total;
        }

        /// <summary>放入物品；回傳實際放入的數量（物品欄已滿時可能少於 amount）。</summary>
        public int Add(ItemDefinition item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            var remaining = amount;
            // 先疊到同種物品未滿的格子，再依序放進空格。
            for (var index = 0; index < Slots.Length && remaining > 0; index++)
            {
                if (Slots[index].Item == item && Slots[index].Count < item.MaxStack)
                {
                    var added = Mathf.Min(remaining, item.MaxStack - Slots[index].Count);
                    Slots[index].Count += added;
                    remaining -= added;
                }
            }

            for (var index = 0; index < Slots.Length && remaining > 0; index++)
            {
                if (Slots[index].IsEmpty)
                {
                    var added = Mathf.Min(remaining, item.MaxStack);
                    Slots[index] = new Slot { Item = item, Count = added };
                    remaining -= added;
                }
            }

            var total = amount - remaining;
            if (total > 0)
            {
                Changed?.Invoke();
            }

            return total;
        }

        /// <summary>取出物品；回傳實際取出的數量。先從最右邊的格子取，盡量保留左邊格子的位置。</summary>
        public int Remove(ItemDefinition item, int amount)
        {
            if (item == null || amount <= 0)
            {
                return 0;
            }

            var remaining = amount;
            for (var index = Slots.Length - 1; index >= 0 && remaining > 0; index--)
            {
                if (Slots[index].Item != item)
                {
                    continue;
                }

                var removed = Mathf.Min(remaining, Slots[index].Count);
                Slots[index].Count -= removed;
                remaining -= removed;
                if (Slots[index].Count <= 0)
                {
                    Slots[index] = default;
                }
            }

            var total = amount - remaining;
            if (total > 0)
            {
                Changed?.Invoke();
            }

            return total;
        }
    }
}
