using CyberWizard.Gameplay.Items;
using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 畫面下方中央的物品欄（Screen Space Overlay uGUI）：一列格子對應 PlayerInventory 的每一格，
    /// 有物品的格子顯示物品顏色的圖示與短標籤，可疊加的物品在格子左下角顯示數量；選取的格子以亮色外框標示，
    /// 選取格子上方顯示物品全名。只讀取物品欄狀態，不處理輸入。HUD 隱藏時（開場動畫、結算面板）一併隱藏。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryHotbarView : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField, Tooltip("可選：HUD 隱藏時一併隱藏物品欄。")] private GateDefenseHud hud;

        [Header("外觀（1920×1080 參考解析度的像素）")]
        [SerializeField, Min(32f)] private float slotSize = 88f;
        [SerializeField, Min(0f)] private float slotSpacing = 10f;
        [SerializeField, Min(0f), Tooltip("物品欄底部與畫面底部的距離。")] private float bottomMargin = 18f;
        [SerializeField, Min(1f)] private float selectedBorder = 4f;
        [SerializeField] private Color slotColor = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] private Color borderColor = new Color(1f, 1f, 1f, 0.25f);
        [SerializeField] private Color selectedBorderColor = new Color(1f, 0.84f, 0.37f, 1f);
        [SerializeField, Tooltip("Canvas 排序；需低於暫停與結算面板。")] private int sortingOrder = -20;

        private Canvas _canvas;
        private Image[] _borders;
        private Image[] _icons;
        private Text[] _labels;
        private Text[] _counts;
        private Text _selectedName;
        private bool _dirty = true;

        public Canvas Canvas => _canvas;

        /// <summary>第 index 格目前顯示的數量文字（空字串表示不顯示），供測試檢查。</summary>
        public string GetCountText(int index) => _counts != null && index >= 0 && index < _counts.Length ? _counts[index].text : string.Empty;

        /// <summary>第 index 格是否以選取外框顯示。</summary>
        public bool IsSlotHighlighted(int index) =>
            _borders != null && index >= 0 && index < _borders.Length && _borders[index].color == selectedBorderColor;

        private void Awake()
        {
            if (inventory == null)
            {
                Debug.LogError($"{name} 的物品欄畫面缺少 PlayerInventory，物品欄不會顯示。", this);
                enabled = false;
                return;
            }

            Build();
        }

        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.Changed += MarkDirty;
                inventory.SelectionChanged += HandleSelectionChanged;
            }

            _dirty = true;
        }

        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.Changed -= MarkDirty;
                inventory.SelectionChanged -= HandleSelectionChanged;
            }
        }

        private void LateUpdate()
        {
            var visible = hud == null || hud.IsVisible;
            if (_canvas.enabled != visible)
            {
                _canvas.enabled = visible;
            }

            if (_dirty)
            {
                Refresh();
            }
        }

        private void HandleSelectionChanged(int index) => MarkDirty();

        private void MarkDirty() => _dirty = true;

        /// <summary>立即依物品欄內容更新畫面。</summary>
        public void Refresh()
        {
            _dirty = false;
            for (var index = 0; index < _icons.Length; index++)
            {
                var slot = inventory.GetSlot(index);
                var hasItem = !slot.IsEmpty;
                _icons[index].enabled = hasItem;
                _labels[index].text = hasItem ? slot.Item.ShortLabel : string.Empty;
                if (hasItem)
                {
                    _icons[index].color = slot.Item.IconColor;
                }

                _counts[index].text = hasItem && slot.Item.IsStackable ? slot.Count.ToString() : string.Empty;
                _borders[index].color = index == inventory.SelectedIndex ? selectedBorderColor : borderColor;
            }

            var selected = inventory.SelectedItem;
            _selectedName.text = selected != null ? selected.DisplayName : string.Empty;
        }

        private void Build()
        {
            _canvas = RuntimeOverlayUi.CreateCanvas(transform, "Inventory Hotbar Canvas", sortingOrder);
            var count = inventory.SlotCount;
            _borders = new Image[count];
            _icons = new Image[count];
            _labels = new Text[count];
            _counts = new Text[count];

            var totalWidth = count * slotSize + (count - 1) * slotSpacing;
            var bar = new GameObject("Hotbar", typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(_canvas.transform, false);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, bottomMargin);
            bar.sizeDelta = new Vector2(totalWidth, slotSize);

            for (var index = 0; index < count; index++)
            {
                // 外框（選取時變亮色）→ 內底 → 圖示 → 短標籤 → 數量（左下角）。
                var border = RuntimeOverlayUi.CreatePanel(bar, $"Slot {index + 1}", borderColor);
                var rect = border.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(index * (slotSize + slotSpacing), 0f);
                rect.sizeDelta = new Vector2(slotSize, slotSize);
                _borders[index] = border;

                var background = RuntimeOverlayUi.CreatePanel(border.transform, "Background", slotColor);
                RuntimeOverlayUi.Stretch(background.rectTransform, selectedBorder, selectedBorder, selectedBorder, selectedBorder);

                var iconInset = slotSize * 0.2f;
                var icon = RuntimeOverlayUi.CreatePanel(background.transform, "Icon", Color.white);
                RuntimeOverlayUi.Stretch(icon.rectTransform, iconInset, iconInset, iconInset, iconInset);
                _icons[index] = icon;

                var label = RuntimeOverlayUi.CreateText(icon.transform, "Label", Mathf.RoundToInt(slotSize * 0.28f),
                    new Color(0.08f, 0.08f, 0.1f, 1f), TextAnchor.MiddleCenter);
                RuntimeOverlayUi.Stretch(label.rectTransform, 0f, 0f, 0f, 0f);
                _labels[index] = label;

                var countText = RuntimeOverlayUi.CreateText(background.transform, "Count", Mathf.RoundToInt(slotSize * 0.24f),
                    Color.white, TextAnchor.LowerLeft);
                RuntimeOverlayUi.Stretch(countText.rectTransform, 5f, 2f, 5f, 2f);
                var outline = countText.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
                _counts[index] = countText;
            }

            _selectedName = RuntimeOverlayUi.CreateText(bar, "Selected Name", Mathf.RoundToInt(slotSize * 0.26f),
                Color.white, TextAnchor.LowerCenter);
            var nameRect = _selectedName.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0.5f, 0f);
            nameRect.anchoredPosition = new Vector2(0f, 4f);
            nameRect.sizeDelta = new Vector2(0f, slotSize * 0.4f);
            _selectedName.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            Refresh();
        }
    }
}
