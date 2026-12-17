using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 玩家（維克）的外觀模型：在玩家膠囊底下掛上主角模型，膠囊只保留碰撞，不再繪製。
    /// 依 CharacterController 的水平速度播放走路或跑步動畫；靜止時（包含開場）停在站姿：
    /// 模型沒有待機動畫，以走路動畫的 idlePoseTime 那一格作為站姿。
    /// 玩家倒下等待重生時（膠囊的 Renderer 被停用），模型跟著隱藏。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerModelVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("主角模型（Art/Player/Player.fbx，匯入為 Legacy 動畫）。")]
        private GameObject modelPrefab;

        [SerializeField, Min(0.1f), Tooltip("模型高度（世界單位）；膠囊高度為 2。")]
        private float modelHeight = 1.9f;

        [SerializeField, Tooltip("走路動畫名稱。")] private string walkClip = "Walk";
        [SerializeField, Tooltip("跑步動畫名稱。")] private string runClip = "Run";

        [SerializeField, Min(0f), Tooltip("水平速度高於此值才播放移動動畫（單位／秒）。")]
        private float moveThreshold = 0.3f;

        [SerializeField, Min(0f), Tooltip("水平速度高於此值改播跑步動畫（單位／秒，暫定值）。")]
        private float runThreshold = 6f;

        [SerializeField, Min(0.01f), Tooltip("跑步動畫在此速度下以原速播放，速度越快播放越快（暫定值）。")]
        private float runReferenceSpeed = 11f;

        [SerializeField, Min(0.01f), Tooltip("走路動畫在此速度下以原速播放（暫定值）。")]
        private float walkReferenceSpeed = 4f;

        [SerializeField, Min(0f), Tooltip("切換動畫的淡入時間（秒）。")]
        private float crossFade = 0.15f;

        [SerializeField, Min(0f), Tooltip("站姿取走路動畫的哪個時間點（秒）；0 為第一格。")]
        private float idlePoseTime;

        private CharacterController _controller;
        private Renderer _hostRenderer;
        private CharacterModelVisual _visual;
        private string _currentClip;

        public CharacterModelVisual Visual => _visual;

        /// <summary>目前播放的動畫名稱；靜止時為 null。</summary>
        public string CurrentClip => _currentClip;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _hostRenderer = GetComponent<Renderer>();
            if (modelPrefab == null)
            {
                Debug.LogWarning("PlayerModelVisual 沒有設定主角模型，玩家維持膠囊外觀。", this);
                return;
            }

            _visual = CharacterModelVisual.Attach(gameObject, modelPrefab, modelHeight);
            if (_visual.Animation != null)
            {
                // 匯入的 Animation 預設會自動播放第一段動畫（開場會原地跑步），改由本元件控制。
                _visual.Animation.playAutomatically = false;
                _visual.Animation.Stop();
            }

            Stop();
        }

        private void Update()
        {
            if (_visual == null)
            {
                return;
            }

            // 玩家控制器在倒下時停用膠囊的 Renderer；模型跟著顯示或隱藏。
            _visual.SetVisible(_hostRenderer == null || _hostRenderer.enabled);

            var velocity = _controller.enabled ? _controller.velocity : Vector3.zero;
            velocity.y = 0f;
            var speed = velocity.magnitude;
            if (speed < moveThreshold)
            {
                Stop();
                return;
            }

            var run = speed >= runThreshold;
            Play(run ? runClip : walkClip, speed / (run ? runReferenceSpeed : walkReferenceSpeed));
        }

        private void Play(string clip, float speedScale)
        {
            var animation = _visual.Animation;
            if (animation == null || animation[clip] == null)
            {
                return;
            }

            var state = animation[clip];
            state.wrapMode = WrapMode.Loop;
            state.speed = Mathf.Clamp(speedScale, 0.5f, 2f);
            IsIdle = false;
            if (_currentClip != clip)
            {
                _currentClip = clip;
                animation.CrossFade(clip, crossFade);
            }
        }

        /// <summary>是否處於站姿（靜止）。</summary>
        public bool IsIdle { get; private set; }

        /// <summary>靜止：停在站姿（走路動畫的 idlePoseTime 那一格，速度 0）。</summary>
        private void Stop()
        {
            if (IsIdle)
            {
                return;
            }

            IsIdle = true;
            _currentClip = null;
            var animation = _visual.Animation;
            if (animation == null || animation[walkClip] == null)
            {
                return;
            }

            animation.Stop();
            var state = animation[walkClip];
            animation.Play(walkClip);
            state.time = Mathf.Min(idlePoseTime, state.length);
            state.speed = 0f;
            animation.Sample();
        }
    }
}
