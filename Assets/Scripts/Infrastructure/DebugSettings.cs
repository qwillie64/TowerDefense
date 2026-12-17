using UnityEngine;

namespace CyberWizard.Infrastructure
{
    /// <summary>
    /// 開發用 Debug 模式的開關，記錄在 PlayerPrefs（重新開啟遊戲後保留）。
    /// 在主選單切換；開啟時關卡中顯示任務階段跳躍按鈕（<c>StoryDebugPanel</c>）。
    /// </summary>
    public static class DebugSettings
    {
        private const string EnabledKey = "debug_mode_enabled";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(EnabledKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
