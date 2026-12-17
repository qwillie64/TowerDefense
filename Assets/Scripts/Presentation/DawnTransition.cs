using System.Collections;
using CyberWizard.Core;
using CyberWizard.Gameplay.GameFlow;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 勝利時天亮：關卡進入 Ended（勝利）後，在 duration 真實秒數內把平行光的顏色、強度、角度
    /// 與環境光由目前（夜晚）漸變到黎明設定。使用不受時間倍率影響的時間，結束慢動作期間也照常進行。
    /// 結算面板在勝利後等待一段真實時間才出現（LevelResultPanel.showDelaySeconds），兩者時間可分別調整。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class DawnTransition : MonoBehaviour
    {
        [SerializeField] private GateDefenseFlow flow;

        [Header("黎明（暫定值）")]
        [SerializeField, Min(0.1f), Tooltip("由夜晚轉為黎明的真實秒數。")]
        private float duration = 2f;

        [SerializeField] private Color dawnLightColor = new Color(1f, 0.78f, 0.58f);
        [SerializeField, Min(0f)] private float dawnIntensity = 1.6f;
        [SerializeField, Tooltip("黎明時平行光的角度（低角度、從東方照入）。")]
        private Vector3 dawnEulerAngles = new Vector3(18f, -70f, 0f);
        [SerializeField] private Color dawnAmbientColor = new Color(0.58f, 0.52f, 0.5f);

        private Light _light;
        private Coroutine _routine;

        /// <summary>天亮漸變進度 0～1（尚未開始為 0）。</summary>
        public float Progress { get; private set; }

        private void Awake()
        {
            _light = GetComponent<Light>();
            if (flow == null)
            {
                Debug.LogError($"{name} 的 DawnTransition 沒有設定 GateDefenseFlow，勝利時不會天亮。", this);
            }
        }

        private void OnEnable()
        {
            if (flow != null)
            {
                flow.PhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (flow != null)
            {
                flow.PhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Ended && _routine == null)
            {
                _routine = StartCoroutine(Transition());
            }
        }

        private IEnumerator Transition()
        {
            var startColor = _light.color;
            var startIntensity = _light.intensity;
            var startRotation = transform.rotation;
            var endRotation = Quaternion.Euler(dawnEulerAngles);
            var startAmbient = RenderSettings.ambientLight;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                Apply(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)),
                    startColor, startIntensity, startRotation, endRotation, startAmbient);
                yield return null;
            }

            Apply(1f, startColor, startIntensity, startRotation, endRotation, startAmbient);
        }

        private void Apply(float t, Color startColor, float startIntensity, Quaternion startRotation, Quaternion endRotation, Color startAmbient)
        {
            Progress = t;
            _light.color = Color.Lerp(startColor, dawnLightColor, t);
            _light.intensity = Mathf.Lerp(startIntensity, dawnIntensity, t);
            transform.rotation = Quaternion.Slerp(startRotation, endRotation, t);
            RenderSettings.ambientLight = Color.Lerp(startAmbient, dawnAmbientColor, t);
        }
    }
}
