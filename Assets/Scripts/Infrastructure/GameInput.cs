using UnityEngine;

namespace CyberWizard.Infrastructure
{
    /// <summary>
    /// 遊戲內所有鍵盤／滑鼠輸入的唯一入口。按鍵配置集中在這裡，控制器只讀取語意化的輸入，
    /// 不直接呼叫 UnityEngine.Input。目前底層仍是舊版 Input Manager（Project Settings 的
    /// Active Input Handling 未變更）；日後改用 Input System 時只需要修改本類別。
    /// </summary>
    public static class GameInput
    {
        private const string HorizontalAxis = "Horizontal";
        private const string VerticalAxis = "Vertical";
        private const string LookXAxis = "Mouse X";
        private const string LookYAxis = "Mouse Y";
        private const KeyCode JumpKey = KeyCode.Space;
        private const int AttackMouseButton = 0;
        private const KeyCode InteractKey = KeyCode.R;
        private const KeyCode LoadAmmoKey = KeyCode.T;
        private const KeyCode AdvanceDialogueKey = KeyCode.Space;
        private const KeyCode ToggleBuildKey = KeyCode.B;
        private const int CancelMouseButton = 1;
        private const KeyCode DebugCursorKey = KeyCode.LeftAlt;

        private static readonly KeyCode[] UpgradeKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
        private static readonly KeyCode[] UpgradeKeypadKeys = { KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3 };

        /// <summary>移動輸入（x = 左右、y = 前後），長度不超過 1。</summary>
        public static Vector2 Move => Vector2.ClampMagnitude(
            new Vector2(Input.GetAxisRaw(HorizontalAxis), Input.GetAxisRaw(VerticalAxis)),
            1f);

        /// <summary>本幀的滑鼠視角位移（未乘靈敏度）。</summary>
        public static Vector2 Look => new Vector2(Input.GetAxis(LookXAxis), Input.GetAxis(LookYAxis));

        /// <summary>Debug 模式：按住左 Alt 釋放滑鼠游標，以點擊 Debug 按鈕。</summary>
        public static bool DebugCursorHeld => Input.GetKey(DebugCursorKey);

        /// <summary>跳躍鍵（空白鍵）持續按住：落地時立即再跳，按住即可連續跳躍。</summary>
        public static bool JumpHeld => Input.GetKey(JumpKey);

        public static bool AttackPressed => Input.GetMouseButtonDown(AttackMouseButton);

        /// <summary>互動鍵（R）本幀按下：開啟蒸汽閥等一次性動作。</summary>
        public static bool InteractPressed => Input.GetKeyDown(InteractKey);

        /// <summary>互動鍵（R）持續按住：修復塔等需要按住的動作。</summary>
        public static bool InteractHeld => Input.GetKey(InteractKey);

        /// <summary>使用鍵（T）本幀按下：依物品欄選取的物品，把鉚釘裝填到塔中或把寶石鑲嵌到塔頂。</summary>
        public static bool LoadAmmoPressed => Input.GetKeyDown(LoadAmmoKey);

        /// <summary>
        /// 本幀滑鼠滾輪切換物品欄的方向：-1 = 往左（滾輪往上）、+1 = 往右（滾輪往下）、0 = 沒有滾動。
        /// </summary>
        public static int HotbarScrollStep
        {
            get
            {
                var delta = Input.mouseScrollDelta.y;
                return delta > 0.01f ? -1 : delta < -0.01f ? 1 : 0;
            }
        }

        /// <summary>建塔模式切換鍵（B）本幀按下。</summary>
        public static bool ToggleBuildPressed => Input.GetKeyDown(ToggleBuildKey);

        /// <summary>建塔模式中確認建造（滑鼠左鍵，與攻擊同一鍵；建塔模式期間不攻擊）。</summary>
        public static bool ConfirmBuildPressed => Input.GetMouseButtonDown(AttackMouseButton);

        /// <summary>取消建塔模式（滑鼠右鍵）。</summary>
        public static bool CancelBuildPressed => Input.GetMouseButtonDown(CancelMouseButton);

        /// <summary>劇情對話：本幀按下空白鍵，跳到下一句（與跳躍同一鍵，對話期間玩家操作停用）。</summary>
        public static bool AdvanceDialoguePressed => Input.GetKeyDown(AdvanceDialogueKey);

        /// <summary>開場動畫：本幀按下空白鍵（開始計算長按跳過）。</summary>
        public static bool SkipIntroPressed => Input.GetKeyDown(AdvanceDialogueKey);

        /// <summary>開場動畫：空白鍵持續按住（長按跳過開場動畫用）。</summary>
        public static bool SkipIntroHeld => Input.GetKey(AdvanceDialogueKey);

        /// <summary>滑鼠游標的螢幕座標。</summary>
        public static Vector3 PointerPosition => Input.mousePosition;

        /// <summary>升級欄位的數量（對應數字鍵 1 起算）。</summary>
        public static int UpgradeSlotCount => UpgradeKeys.Length;

        /// <summary>本幀是否按下第 slot 個升級鍵（0 起算：0 = 數字鍵 1）。</summary>
        public static bool UpgradeSlotPressed(int slot)
        {
            return slot >= 0 && slot < UpgradeKeys.Length &&
                   (Input.GetKeyDown(UpgradeKeys[slot]) || Input.GetKeyDown(UpgradeKeypadKeys[slot]));
        }
    }
}
