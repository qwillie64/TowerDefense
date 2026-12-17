using System.Collections.Generic;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Player;
using CyberWizard.Infrastructure;
using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// Debug 模式（<see cref="DebugSettings.Enabled"/>，在主選單切換）才顯示：畫面右側一直列按鈕，每顆對應劇情中的一個任務，
    /// 按下後呼叫 <see cref="LevelStoryDirector.DebugJumpTo"/> 跳到該任務。只能往後跳，已經過或目前的任務按鈕會停用。
    /// 遊戲中滑鼠游標被鎖定，按住左 Alt 才會釋放游標並暫停滑鼠視角與攻擊，放開後恢復。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryDebugPanel : MonoBehaviour
    {
        [SerializeField] private LevelStoryDirector director;
        [SerializeField, Tooltip("按住左 Alt 時暫停滑鼠視角、釋放游標。")] private PrototypeCameraFollow cameraFollow;
        [SerializeField, Tooltip("按住左 Alt 時停用攻擊，避免點按鈕時同時攻擊。")] private PrototypePlayerController player;

        [Header("版面（以 1920×1080 為參考，暫定值）")]
        [SerializeField, Min(80f)] private float buttonWidth = 380f;
        [SerializeField, Min(24f)] private float buttonHeight = 52f;
        [SerializeField, Min(0f)] private float spacing = 8f;
        [SerializeField, Min(0f)] private float rightMargin = 16f;
        [SerializeField, Min(10)] private int fontSize = 22;
        [SerializeField] private Color buttonColor = new Color(0.12f, 0.16f, 0.22f, 0.85f);
        [SerializeField] private Color currentColor = new Color(0.75f, 0.55f, 0.12f, 0.9f);
        [SerializeField] private Color textColor = Color.white;

        private readonly List<Button> _buttons = new List<Button>();
        private readonly List<int> _stepIndices = new List<int>();
        private Canvas _canvas;
        private bool _cursorReleased;
        private bool _attackWasEnabled;

        /// <summary>按鈕列是否已建立並顯示。</summary>
        public bool IsShowing => _canvas != null && _canvas.gameObject.activeSelf;

        public int ButtonCount => _buttons.Count;

        public Button GetButton(int index) => _buttons[index];

        /// <summary>第 index 顆按鈕對應的劇情步驟索引。</summary>
        public int GetStepIndex(int index) => _stepIndices[index];

        private void Awake()
        {
            if (!DebugSettings.Enabled)
            {
                enabled = false;
                return;
            }

            if (director == null)
            {
                Debug.LogError($"{name} 的 Debug 面板缺少 LevelStoryDirector 參考。", this);
                enabled = false;
            }
        }

        private void Update()
        {
            // 劇情 JSON 讀取完成後才知道有哪些任務。
            if (_canvas == null && director.Story != null)
            {
                Build();
            }

            if (_canvas == null)
            {
                return;
            }

            RefreshButtons();
            HandleCursorKey(GameInput.DebugCursorHeld);
        }

        private void OnDisable()
        {
            HandleCursorKey(false);
        }

        /// <summary>按住左 Alt：釋放游標並停用攻擊；放開：恢復。暫停中（滑鼠視角已停用）時不處理。</summary>
        private void HandleCursorKey(bool held)
        {
            if (held && !_cursorReleased && cameraFollow != null && cameraFollow.GameplayActive)
            {
                _cursorReleased = true;
                cameraFollow.SetGameplayActive(false);
                if (player != null)
                {
                    _attackWasEnabled = player.AttackEnabled;
                    player.AttackEnabled = false;
                }
            }
            else if (!held && _cursorReleased)
            {
                _cursorReleased = false;
                if (cameraFollow != null)
                {
                    cameraFollow.SetGameplayActive(true);
                }

                if (player != null)
                {
                    player.AttackEnabled = _attackWasEnabled;
                }
            }
        }

        private void RefreshButtons()
        {
            for (var index = 0; index < _buttons.Count; index++)
            {
                var stepIndex = _stepIndices[index];
                _buttons[index].interactable = director.CanDebugJumpTo(stepIndex);
                ((Image)_buttons[index].targetGraphic).color = stepIndex == director.CurrentStepIndex ? currentColor : buttonColor;
            }
        }

        /// <summary>按鈕的點擊處理（測試可直接呼叫）。</summary>
        public bool Jump(int buttonIndex)
        {
            return director.DebugJumpTo(_stepIndices[buttonIndex]);
        }

        private void Build()
        {
            _canvas = RuntimeOverlayUi.CreateCanvas(transform, "Story Debug Canvas", 50);
            RuntimeOverlayUi.EnablePointer(_canvas);

            var title = RuntimeOverlayUi.CreateText(_canvas.transform, "Debug Title", fontSize, new Color(1f, 0.84f, 0.37f, 1f), TextAnchor.MiddleCenter);
            title.text = "Debug：跳到任務（按住左 Alt 點選）";
            var steps = director.QuestStepIndices;
            var totalHeight = (steps.Length + 1) * (buttonHeight + spacing);
            Place(title.rectTransform, 0, totalHeight);

            for (var index = 0; index < steps.Length; index++)
            {
                var quest = director.Story.FindQuest(director.Story.sequence[steps[index]].id);
                var number = quest != null && !string.IsNullOrEmpty(quest.number) ? quest.number : (index + 1).ToString();
                var label = $"任務 {number}：{(quest != null ? quest.title : director.Story.sequence[steps[index]].id)}";
                var button = RuntimeOverlayUi.CreateButton(_canvas.transform, $"Jump {index + 1}", label, fontSize, buttonColor, textColor);
                Place((RectTransform)button.transform, index + 1, totalHeight);
                var buttonIndex = index;
                button.onClick.AddListener(() => Jump(buttonIndex));
                _buttons.Add(button);
                _stepIndices.Add(director.GetDebugJumpIndex(steps[index]));
            }
        }

        /// <summary>依序由上往下排列在畫面右側、垂直置中。</summary>
        private void Place(RectTransform rect, int row, float totalHeight)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(buttonWidth, buttonHeight);
            rect.anchoredPosition = new Vector2(-rightMargin, totalHeight * 0.5f - row * (buttonHeight + spacing));
        }
    }
}
