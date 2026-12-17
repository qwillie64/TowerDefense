using System.Collections;
using CyberWizard.Core;
using CyberWizard.Gameplay.GameFlow;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 天空的動態迷霧（CyberWizard/SkyFog）：一顆跟著主攝影機的大球，從內側畫出迷霧。
    /// 迷霧在 Background 佇列、不寫入深度，所以場景物件都畫在它前面；只在主攝影機顯示（小地圖不顯示）。
    /// 關卡勝利（GamePhase.Ended）時，以真實時間在 fadeDuration 秒內淡出，淡出後關閉。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkyFogDome : MonoBehaviour
    {
        private static readonly int SpeedId = Shader.PropertyToID("_Speed");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        [SerializeField, Tooltip("迷霧材質（CyberWizard/SkyFog）。")] private Material fogMaterial;
        [SerializeField, Tooltip("勝利時淡出；未設定時迷霧一直顯示。")] private GateDefenseFlow flow;
        [SerializeField, Tooltip("顯示迷霧的攝影機；未設定時使用 Camera.main。")] private Camera targetCamera;

        [SerializeField, Min(0f), Tooltip("迷霧流動速度（寫入材質的 _Speed，暫定值）。")]
        private float flowSpeed = 0.05f;

        [SerializeField, Min(0.1f), Tooltip("勝利時淡出的真實秒數。")]
        private float fadeDuration = 3f;

        [SerializeField, Min(1f), Tooltip("天空球半徑；需小於攝影機的遠裁切面（600）。")]
        private float radius = 400f;

        private MeshRenderer _renderer;
        private Material _instance;
        private Coroutine _fade;

        /// <summary>目前的不透明度（1 = 完整顯示）。</summary>
        public float Alpha { get; private set; } = 1f;

        /// <summary>淡出完成、已關閉。</summary>
        public bool IsFadedOut { get; private set; }

        public float FlowSpeed
        {
            get => flowSpeed;
            set
            {
                flowSpeed = Mathf.Max(0f, value);
                ApplyProperties();
            }
        }

        private void Awake()
        {
            if (fogMaterial == null)
            {
                Debug.LogError($"{name} 的 SkyFogDome 沒有設定迷霧材質。", this);
                enabled = false;
                return;
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            var filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _instance = new Material(fogMaterial) { name = fogMaterial.name + " (Instance)" };
            _renderer.sharedMaterial = _instance;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // 依網格實際大小換算縮放（內建球體網格的半徑不一定是 0.5）。
            var meshRadius = Mathf.Max(0.0001f, filter.sharedMesh.bounds.extents.x);
            transform.localScale = Vector3.one * (radius / meshRadius);
            ApplyProperties();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
            if (flow != null)
            {
                flow.PhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
            if (flow != null)
            {
                flow.PhaseChanged -= HandlePhaseChanged;
            }
        }

        private void OnDestroy()
        {
            if (_instance != null)
            {
                Destroy(_instance);
            }
        }

        // 跟著目標攝影機移動，讓天空球的中心永遠在攝影機上（迷霧不會因移動而變形或露出邊緣）。
        private void LateUpdate()
        {
            if (targetCamera != null)
            {
                transform.position = targetCamera.transform.position;
            }
        }

        private void OnValidate()
        {
            ApplyProperties();
        }

        /// <summary>開始淡出（勝利時自動呼叫）。</summary>
        public void FadeOut()
        {
            if (_fade == null && !IsFadedOut && isActiveAndEnabled)
            {
                _fade = StartCoroutine(Fade());
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Ended)
            {
                FadeOut();
            }
        }

        // 每台攝影機算繪前：只有目標攝影機看得到迷霧，並把天空球移到該攝影機的位置。
        private void HandleBeginCamera(ScriptableRenderContext context, Camera renderingCamera)
        {
            if (_renderer == null)
            {
                return;
            }

            var visible = targetCamera != null ? renderingCamera == targetCamera : renderingCamera.CompareTag("MainCamera");
            _renderer.enabled = visible;
            if (visible)
            {
                transform.position = renderingCamera.transform.position;
            }
        }

        private IEnumerator Fade()
        {
            var start = Alpha;
            var elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                Alpha = Mathf.Lerp(start, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration)));
                ApplyProperties();
                yield return null;
            }

            Alpha = 0f;
            ApplyProperties();
            IsFadedOut = true;
            _fade = null;
            gameObject.SetActive(false);
        }

        private void ApplyProperties()
        {
            if (_instance == null)
            {
                return;
            }

            _instance.SetFloat(SpeedId, flowSpeed);
            _instance.SetFloat(AlphaId, Alpha);
        }
    }
}
