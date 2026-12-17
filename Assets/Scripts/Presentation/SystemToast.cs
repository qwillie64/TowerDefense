using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 系統提示：畫面上方偏中（任務提示條下方）短暫顯示一行文字，指定秒數後淡出消失。
    /// 用於「其餘防禦塔已開放解鎖」這類不需要玩家完成的通知。時間使用遊戲時間（暫停時停住）。
    /// 介面在 Awake 以程式建立（Screen Space Overlay），排序低於場景中的暫停與結算面板。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SystemToast : MonoBehaviour
    {
        [Header("版面（以 1920×1080 為參考，暫定值）")]
        [SerializeField, Min(0f), Tooltip("提示中心與畫面頂端的距離。")] private float topOffset = 210f;
        [SerializeField, Min(10)] private int fontSize = 30;
        [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] private Color textColor = new Color(0.75f, 0.92f, 1f, 1f);
        [SerializeField, Min(0f), Tooltip("最後淡出的秒數。")] private float fadeSeconds = 0.5f;
        [SerializeField, Tooltip("Canvas 排序；需低於暫停與結算面板（場景中為 0）。")] private int sortingOrder = -10;

        private Canvas _canvas;
        private CanvasGroup _group;
        private Text _text;
        private float _remaining;

        public bool IsShowing => _canvas != null && _canvas.gameObject.activeSelf;

        public string Message => IsShowing ? _text.text : string.Empty;

        private void Awake()
        {
            Build();
            _canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsShowing)
            {
                return;
            }

            _remaining -= Time.deltaTime;
            _group.alpha = fadeSeconds > 0f ? Mathf.Clamp01(_remaining / fadeSeconds) : 1f;
            if (_remaining <= 0f)
            {
                Hide();
            }
        }

        public void Show(string message, float seconds)
        {
            _text.text = message ?? string.Empty;
            _remaining = Mathf.Max(0.1f, seconds);
            _group.alpha = 1f;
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
            _canvas = RuntimeOverlayUi.CreateCanvas(transform, "System Toast Canvas", sortingOrder);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var panel = RuntimeOverlayUi.CreatePanel(_canvas.transform, "Toast", backgroundColor).rectTransform;
            panel.anchorMin = new Vector2(0.25f, 1f);
            panel.anchorMax = new Vector2(0.75f, 1f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = new Vector2(0f, -topOffset);
            panel.sizeDelta = new Vector2(0f, fontSize * 2.2f);

            _text = RuntimeOverlayUi.CreateText(panel, "Message", fontSize, textColor, TextAnchor.MiddleCenter);
            RuntimeOverlayUi.Stretch(_text.rectTransform, 16f, 0f, 16f, 0f);
        }
    }
}
