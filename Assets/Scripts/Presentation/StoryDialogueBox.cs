using System;
using System.Collections.Generic;
using CyberWizard.Data;
using CyberWizard.Infrastructure;
using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 劇情文字框：顯示在畫面下方中央（左右不延伸到畫面邊界），上方小字為說話者、下方為台詞，一次一句。
    /// 兩種播放方式：
    /// - 手動（劇情對話）：每按一下空白鍵跳到下一句，最後一句之後關閉並觸發 <see cref="Finished"/>。
    ///   劇情文字不能長按跳過（長按跳過只用於開場動畫，見 <see cref="LevelIntroSequence"/>）。遊戲暫停（timeScale 0）時不接受按鍵。
    /// - 自動（戰鬥中的通訊）：每句顯示指定秒數（遊戲時間）後自動換句，不使用空白鍵（空白鍵仍是跳躍）。
    /// 介面在 Awake 以程式建立（Screen Space Overlay），排序低於場景中的暫停與結算面板。
    /// 本元件只負責顯示與換句；何時播放、播放期間是否停用玩家操作由呼叫端（劇情流程）決定。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryDialogueBox : MonoBehaviour
    {
        [Header("版面（以 1920×1080 為參考，暫定值）")]
        [SerializeField, Range(0.3f, 1f), Tooltip("文字框寬度占畫面寬度的比例（小於 1，不延伸到畫面邊界）。")]
        private float widthRatio = 0.6f;

        [SerializeField, Min(40f), Tooltip("文字框高度。")]
        private float height = 190f;

        [SerializeField, Min(0f), Tooltip("文字框底部與畫面底部的距離。")]
        private float bottomMargin = 48f;

        [SerializeField, Min(10)] private int fontSize = 34;
        [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.72f);
        [SerializeField] private Color textColor = Color.white;
        [SerializeField, Tooltip("說話者名稱的顏色。")] private Color speakerColor = new Color(1f, 0.84f, 0.37f, 1f);

        [SerializeField, Tooltip("右下角的操作提示（手動換句時顯示）。")]
        private string continueHint = "空白鍵 繼續";

        [SerializeField, Tooltip("Canvas 排序；需低於暫停與結算面板（場景中為 0），暫停時才會被蓋住。")]
        private int sortingOrder = -10;

        private readonly List<StoryLineDto> _lines = new List<StoryLineDto>();
        private Canvas _canvas;
        private Text _speaker;
        private Text _text;
        private Text _hint;
        private float _autoAdvanceSeconds;
        private float _lineElapsed;

        /// <summary>最後一句之後關閉時觸發（以 Close 中止或被新的對話取代時不觸發）。</summary>
        public event Action Finished;

        public bool IsShowing => _canvas != null && _canvas.gameObject.activeSelf;

        /// <summary>目前是否為自動換句（戰鬥中的通訊）。</summary>
        public bool IsAutoAdvancing => IsShowing && _autoAdvanceSeconds > 0f;

        /// <summary>目前顯示第幾句（0 起算）；沒有顯示時為 -1。</summary>
        public int LineIndex { get; private set; } = -1;

        public int LineCount => _lines.Count;

        public string CurrentLine => LineIndex >= 0 && LineIndex < _lines.Count ? _lines[LineIndex].text ?? string.Empty : string.Empty;

        public string CurrentSpeaker => LineIndex >= 0 && LineIndex < _lines.Count ? _lines[LineIndex].speaker ?? string.Empty : string.Empty;

        /// <summary>文字框在畫面上的範圍（螢幕像素，左下為原點）；沒有顯示時為空。</summary>
        public Rect ScreenRect
        {
            get
            {
                if (!IsShowing)
                {
                    return Rect.zero;
                }

                var rect = (RectTransform)_text.transform.parent;
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
        }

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

            if (_autoAdvanceSeconds > 0f)
            {
                _lineElapsed += Time.deltaTime;
                if (_lineElapsed >= _autoAdvanceSeconds)
                {
                    Advance();
                }
            }
            else if (Time.timeScale > 0f)
            {
                HandleAdvanceKey(GameInput.AdvanceDialoguePressed);
            }
        }

        /// <summary>處理手動換句的空白鍵：按下一次換一句（Update 每幀呼叫；測試可直接呼叫以模擬按鍵）。</summary>
        public void HandleAdvanceKey(bool pressed)
        {
            if (pressed && IsShowing && _autoAdvanceSeconds <= 0f)
            {
                Advance();
            }
        }

        /// <summary>
        /// 從第一句開始播放（取代正在播放的對話）。autoAdvanceSeconds 大於 0 時每句顯示該秒數後自動換句，
        /// 否則等待空白鍵。沒有任何句子時立即結束。
        /// </summary>
        public void Play(IReadOnlyList<StoryLineDto> lines, float autoAdvanceSeconds = 0f)
        {
            _lines.Clear();
            if (lines != null)
            {
                for (var index = 0; index < lines.Count; index++)
                {
                    if (lines[index] != null)
                    {
                        _lines.Add(lines[index]);
                    }
                }
            }

            _autoAdvanceSeconds = Mathf.Max(0f, autoAdvanceSeconds);
            LineIndex = -1;
            _canvas.gameObject.SetActive(true);
            Advance();
        }

        /// <summary>跳到下一句；已是最後一句時關閉並觸發 Finished。</summary>
        public void Advance()
        {
            if (!IsShowing)
            {
                return;
            }

            LineIndex++;
            _lineElapsed = 0f;
            if (LineIndex >= _lines.Count)
            {
                Close();
                Finished?.Invoke();
                return;
            }

            var line = _lines[LineIndex];
            _speaker.text = line.speaker ?? string.Empty;
            _text.text = line.text ?? string.Empty;
            _hint.text = _autoAdvanceSeconds > 0f ? string.Empty : $"{continueHint}　{LineIndex + 1}/{_lines.Count}";
        }

        /// <summary>立即關閉，不觸發 Finished（例如關卡結束）。</summary>
        public void Close()
        {
            LineIndex = -1;
            _autoAdvanceSeconds = 0f;
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
        }

        private void Build()
        {
            _canvas = RuntimeOverlayUi.CreateCanvas(transform, "Story Dialogue Canvas", sortingOrder);

            var box = RuntimeOverlayUi.CreatePanel(_canvas.transform, "Dialogue Box", backgroundColor).rectTransform;
            var margin = (1f - widthRatio) * 0.5f;
            box.anchorMin = new Vector2(margin, 0f);
            box.anchorMax = new Vector2(1f - margin, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0f, bottomMargin);
            box.sizeDelta = new Vector2(0f, height);

            _speaker = RuntimeOverlayUi.CreateText(box, "Speaker", Mathf.RoundToInt(fontSize * 0.75f), speakerColor, TextAnchor.UpperLeft);
            _speaker.fontStyle = FontStyle.Bold;
            RuntimeOverlayUi.Stretch(_speaker.rectTransform, 36f, 0f, 36f, 16f);

            _text = RuntimeOverlayUi.CreateText(box, "Line", fontSize, textColor, TextAnchor.UpperLeft);
            RuntimeOverlayUi.Stretch(_text.rectTransform, 36f, 40f, 36f, 16f + fontSize * 0.75f + 12f);

            _hint = RuntimeOverlayUi.CreateText(
                box, "Continue Hint", Mathf.RoundToInt(fontSize * 0.6f), new Color(0.78f, 0.8f, 0.82f, 1f), TextAnchor.LowerRight);
            RuntimeOverlayUi.Stretch(_hint.rectTransform, 36f, 14f, 24f, 14f);
        }
    }
}
