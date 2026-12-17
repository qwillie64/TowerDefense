using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 遊戲文字使用的字型（含中文）。
    /// Unity 內建字型（LegacyRuntime／Arial）沒有中文字：桌面版會向作業系統借字型，
    /// WebGL 沒有系統字型可借，中文會整個消失，因此所有文字都要使用專案自帶的字型。
    /// 場景中的 UI Text 直接引用該字型資產；程式建立的文字（IMGUI、TextMesh）透過本類別取得。
    /// 字型由 Tools/Fonts/build_cjk_font.py 產生（Noto Sans TC Regular 子集，SIL Open Font License 1.1）。
    /// </summary>
    public static class GameFont
    {
        /// <summary>Resources 底下的字型路徑（不含副檔名）。</summary>
        public const string ResourcePath = "Fonts/NotoSansTC-Regular-Subset";

        private static Font _default;

        /// <summary>含中文的遊戲字型；找不到時退回內建字型並記錄錯誤（WebGL 上中文將無法顯示）。</summary>
        public static Font Default
        {
            get
            {
                if (_default != null)
                {
                    return _default;
                }

                _default = Resources.Load<Font>(ResourcePath);
                if (_default == null)
                {
                    Debug.LogError($"找不到遊戲字型 Resources/{ResourcePath}，改用內建字型；WebGL 上中文將無法顯示。");
                    _default = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                return _default;
            }
        }
    }
}
