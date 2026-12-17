using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 任務提示：畫面上方置中的一條半透明黑色長條（預設寬度為畫面的 46%，避開右上角小地圖），
    /// 中間上排顯示任務標題、下排小字顯示任務說明。
    /// 由關卡流程呼叫 <see cref="Show"/>／<see cref="Hide"/>（任務達成後關閉）。
    /// 介面在 Awake 以程式建立（Screen Space Overlay），排序低於場景中的暫停與結算面板。
    /// <see cref="ScreenHeight"/> 提供給 IMGUI 的 HUD，讓狀態欄移到提示條下方。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionBanner : MonoBehaviour
    {
        [Header("版面（以 1920×1080 為參考，暫定值）")]
        [SerializeField, Range(0.2f, 1f), Tooltip("提示條寬度占畫面寬度的比例（置中）；需避開右上角的小地圖。")]
        private float widthRatio = 0.46f;

        [SerializeField, Min(40f), Tooltip("提示條高度。")]
        private float height = 128f;

        [SerializeField, Min(10)] private int titleFontSize = 36;
        [SerializeField, Min(10)] private int descriptionFontSize = 22;
        [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField] private Color titleColor = new Color(1f, 0.84f, 0.37f, 1f);
        [SerializeField] private Color descriptionColor = new Color(0.86f, 0.88f, 0.9f, 1f);

        [SerializeField, Tooltip("Canvas 排序；需低於暫停與結算面板（場景中為 0）。")]
        private int sortingOrder = -10;

        private Canvas _canvas;
        private RectTransform _strip;
        private Text _title;
        private Text _description;

        public bool IsShowing => _canvas != null && _canvas.gameObject.activeSelf;

        public string Title => IsShowing ? _title.text : string.Empty;

        public string Description => IsShowing ? _description.text : string.Empty;

        /// <summary>提示條在畫面上占用的高度（螢幕像素）；沒有顯示時為 0。</summary>
        public float ScreenHeight => IsShowing ? _strip.rect.height * _canvas.scaleFactor : 0f;

        /// <summary>提示條在畫面上的範圍（螢幕像素，左下為原點）；沒有顯示時為空。</summary>
        public Rect ScreenRect
        {
            get
            {
                if (!IsShowing)
                {
                    return Rect.zero;
                }

                var corners = new Vector3[4];
                _strip.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
        }

        private void Awake()
        {
            Build();
            _canvas.gameObject.SetActive(false);
        }

        public void Show(string title, string description)
        {
            _title.text = title ?? string.Empty;
            _description.text = description ?? string.Empty;
            _canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
        }

        private void Build()
        {
            _canvas = RuntimeOverlayUi.CreateCanvas(transform, "Mission Banner Canvas", sortingOrder);

            _strip = RuntimeOverlayUi.CreatePanel(_canvas.transform, "Mission Strip", backgroundColor).rectTransform;
            var margin = (1f - widthRatio) * 0.5f;
            _strip.anchorMin = new Vector2(margin, 1f);
            _strip.anchorMax = new Vector2(1f - margin, 1f);
            _strip.pivot = new Vector2(0.5f, 1f);
            _strip.anchoredPosition = Vector2.zero;
            _strip.sizeDelta = new Vector2(0f, height);

            _title = RuntimeOverlayUi.CreateText(_strip, "Title", titleFontSize, titleColor, TextAnchor.MiddleCenter);
            _title.fontStyle = FontStyle.Bold;
            var titleRect = _title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 0.5f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.offsetMin = new Vector2(24f, 0f);
            titleRect.offsetMax = new Vector2(-24f, -6f);

            _description = RuntimeOverlayUi.CreateText(_strip, "Description", descriptionFontSize, descriptionColor, TextAnchor.MiddleCenter);
            var descriptionRect = _description.rectTransform;
            descriptionRect.anchorMin = new Vector2(0f, 0f);
            descriptionRect.anchorMax = new Vector2(1f, 0.5f);
            descriptionRect.offsetMin = new Vector2(24f, 8f);
            descriptionRect.offsetMax = new Vector2(-24f, 0f);
        }
    }
}
