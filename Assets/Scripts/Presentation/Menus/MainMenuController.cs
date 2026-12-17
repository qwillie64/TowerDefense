using CyberWizard.Infrastructure;
using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation.Menus
{
    /// <summary>
    /// 遊戲初始畫面：「開始」切換到選關場景，「離開」結束程式（編輯器中則停止 Play Mode；WebGL 建置版本隱藏）。
    /// 只負責按鈕與場景切換，畫面配置在 MainMenu 場景中編輯。
    /// 左下角另有執行時建立的「Debug 模式」切換按鈕（<see cref="DebugSettings"/>），開啟後關卡中顯示任務跳躍按鈕。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button startButton;
        [SerializeField] private Button quitButton;

        [SerializeField, Tooltip("按下「開始」後載入的場景名稱（需加入 Build Settings）。")]
        private string levelSelectSceneName = "LevelSelect";

        [SerializeField, Tooltip("在左下角顯示 Debug 模式切換按鈕。")]
        private bool showDebugToggle = true;

        private Button _debugToggleButton;
        private Text _debugToggleLabel;

        public Button StartButton => startButton;
        public Button QuitButton => quitButton;

        /// <summary>Debug 模式切換按鈕；showDebugToggle 關閉時為 null。</summary>
        public Button DebugToggleButton => _debugToggleButton;

        /// <summary>目前平台是否能用「離開」結束程式；WebGL 建置版本不行。</summary>
        public static bool QuitSupported => Application.platform != RuntimePlatform.WebGLPlayer;

        private void Awake()
        {
            if (startButton == null || quitButton == null)
            {
                Debug.LogError("[MainMenuController] 缺少「開始」或「離開」按鈕的參考。", this);
            }

            // WebGL 無法結束程式（Application.Quit 沒有作用），隱藏「離開」按鈕。
            if (quitButton != null && !QuitSupported)
            {
                quitButton.gameObject.SetActive(false);
            }

            if (showDebugToggle)
            {
                BuildDebugToggle();
            }
        }

        private void BuildDebugToggle()
        {
            var canvas = RuntimeOverlayUi.CreateCanvas(transform, "Debug Toggle Canvas", 100);
            RuntimeOverlayUi.EnablePointer(canvas);
            _debugToggleButton = RuntimeOverlayUi.CreateButton(
                canvas.transform, "Debug Toggle", string.Empty, 22, new Color(0.1f, 0.1f, 0.12f, 0.75f), Color.white);
            var rect = (RectTransform)_debugToggleButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(240f, 48f);
            rect.anchoredPosition = new Vector2(16f, 16f);
            _debugToggleLabel = _debugToggleButton.GetComponentInChildren<Text>();
            _debugToggleButton.onClick.AddListener(HandleDebugToggle);
            RefreshDebugLabel();
        }

        private void HandleDebugToggle()
        {
            DebugSettings.Enabled = !DebugSettings.Enabled;
            RefreshDebugLabel();
        }

        private void RefreshDebugLabel()
        {
            _debugToggleLabel.text = DebugSettings.Enabled ? "Debug 模式：開" : "Debug 模式：關";
        }

        private void OnEnable()
        {
            if (startButton != null)
            {
                startButton.onClick.AddListener(HandleStart);
            }

            if (quitButton != null)
            {
                quitButton.onClick.AddListener(HandleQuit);
            }
        }

        private void OnDisable()
        {
            if (startButton != null)
            {
                startButton.onClick.RemoveListener(HandleStart);
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(HandleQuit);
            }
        }

        private void HandleStart()
        {
            SceneLoading.TryLoad(levelSelectSceneName, this);
        }

        private void HandleQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
