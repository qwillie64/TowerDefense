using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 拉桿外觀（Art/Lever/Lever.prefab）：底座固定，把手繞樞紐在「關」與「開」兩個角度之間轉動。
    /// 底座與把手都是一般網格（MeshFilter），任務目標與蒸汽連線提示的外框可以直接描出。
    /// 兩個角度取自模型的 Lever_Off、Lever_On 動畫（匯入時烘焙）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LeverVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("把手的樞紐（把手網格的父物件）。")] private Transform handle;
        [SerializeField, Tooltip("關閉時樞紐的本地旋轉。")] private Quaternion offRotation = Quaternion.identity;
        [SerializeField, Tooltip("開啟時樞紐的本地旋轉。")] private Quaternion onRotation = Quaternion.identity;
        [SerializeField, Min(0.01f), Tooltip("扳動所需秒數（模型 Lever_SwitchOn 約 0.46 秒）。")] private float switchDuration = 0.46f;

        private float _progress;
        private float _target;

        /// <summary>目前是否處於（或正轉向）開啟狀態。</summary>
        public bool IsOn => _target > 0.5f;

        /// <summary>0 = 關、1 = 開。</summary>
        public float Progress => _progress;

        public Transform Handle => handle;

        /// <summary>設定開關狀態；instant 為 true 時立即到位，否則在 switchDuration 內轉過去。</summary>
        public void SetOn(bool on, bool instant = false)
        {
            _target = on ? 1f : 0f;
            if (instant)
            {
                _progress = _target;
                Apply();
            }
        }

        private void Awake()
        {
            Apply();
        }

        private void Update()
        {
            if (Mathf.Approximately(_progress, _target))
            {
                return;
            }

            _progress = Mathf.MoveTowards(_progress, _target, Time.deltaTime / switchDuration);
            Apply();
        }

        private void Apply()
        {
            if (handle != null)
            {
                handle.localRotation = Quaternion.Slerp(offRotation, onRotation, Mathf.SmoothStep(0f, 1f, _progress));
            }
        }
    }
}
