using UnityEngine;

namespace CyberWizard.Data
{
    /// <summary>
    /// 玩家可撿取、會顯示在畫面下方物品欄的物品（例如鉚釘、寶石）。
    /// itemId 供劇情 JSON（reward 步驟）引用；外觀目前以純色圖示加短標籤表示（尚無圖示美術）。
    /// </summary>
    [CreateAssetMenu(menuName = "CyberWizard/Item Definition", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("劇情 JSON 等資料引用的 id，例如 rivet、gem_fire。")]
        private string itemId = "item";

        [SerializeField, Tooltip("完整名稱，例如「火屬性寶石」。")]
        private string displayName = "物品";

        [SerializeField, Tooltip("物品欄格子中央顯示的短標籤（1～2 字）。")]
        private string shortLabel = "物";

        [SerializeField, Tooltip("物品欄圖示的顏色。")]
        private Color iconColor = Color.white;

        [SerializeField, Min(1), Tooltip("同一格最多疊加的數量；1 表示不疊加（不顯示數量）。")]
        private int maxStack = 1;

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public string ShortLabel => shortLabel;
        public Color IconColor => iconColor;
        public int MaxStack => Mathf.Max(1, maxStack);
        public bool IsStackable => MaxStack > 1;
    }
}
