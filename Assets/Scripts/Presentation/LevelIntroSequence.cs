using System.Collections;
using CyberWizard.Core;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Player;
using CyberWizard.Infrastructure;
using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 關卡開場動畫，依序：
    /// 1. 黑幕淡入，顯示全圖鏡位（overviewPose）。
    /// 2. 攝影機平滑移到左下角敵人出生點（spawnPose）。
    /// 3. 出生點的灰霧從無到有瞬間噴發（鏡頭緩慢推進），最後灰霧色淡入蓋滿畫面。
    /// 4. 切換到閘門鏡位（gatePose），灰霧色淡出，閘門由升起位置直接落下關閉（由慢到快）；
    ///    落地後從閘門底部散出約 2 秒的灰塵，鏡頭震動 0.4 秒。
    /// 5. 攝影機平滑移到玩家的跟隨視角，啟用玩家操作與滑鼠視角，呼叫 GateDefenseFlow.StartLevel 開始波次。
    /// 開場期間停用跟隨攝影機與玩家操作；GateDefenseFlow 的 startOnPlay 需關閉，由本元件決定開始時機。
    /// 鏡位以場景中的 Transform 設定（位置與旋轉），可在 Scene View 調整。
    /// 開場期間長按空白鍵 holdToSkipSeconds 秒（真實時間）跳過整段開場，直接進入第 5 段結束後的狀態；
    /// 畫面下方顯示提示與長按進度條。只計算開場期間才按下的長按。
    /// <see cref="SkipIntro"/> 為 true 時（自動化測試用）不播放，關卡一就緒就立即開始。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelIntroSequence : MonoBehaviour
    {
        /// <summary>跳過開場（自動化測試使用）。</summary>
        public static bool SkipIntro { get; set; }

        [SerializeField] private GateDefenseFlow flow;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private PrototypeCameraFollow cameraFollow;
        [SerializeField] private PrototypePlayerController player;
        [SerializeField, Tooltip("開場時關閉的閘門（開場前先升起）。")] private Transform gateDoor;
        [SerializeField, Tooltip("出生點的灰霧：開場前先停止並清空，到出生點時才瞬間噴發。")] private ParticleSystem spawnFog;

        [Header("鏡位")]
        [SerializeField] private Transform overviewPose;
        [SerializeField] private Transform spawnPose;
        [SerializeField] private Transform gatePose;

        [Header("時間（秒，暫定值）")]
        [SerializeField, Min(0.1f)] private float fadeInDuration = 1.5f;
        [SerializeField, Min(0.1f)] private float moveToSpawnDuration = 3f;
        [SerializeField, Min(0f)] private float holdAtSpawn = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("灰霧噴發後停留在出生點鏡位的時間（含最後的灰霧色淡入）。")] private float fogHoldDuration = 2f;
        [SerializeField, Min(0.1f), Tooltip("灰霧色淡入蓋滿畫面的時間（在停留的最後階段）。")] private float fogCoverDuration = 0.8f;
        [SerializeField, Min(0.1f)] private float gateRevealDuration = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("閘門由升起位置落到底的時間（由慢到快）。")] private float gateCloseDuration = 1.2f;
        [SerializeField, Min(0f), Tooltip("閘門落地後停留在閘門鏡位的時間（灰塵約 2 秒）。")] private float holdAfterGate = 2f;
        [SerializeField, Min(0.1f)] private float panToPlayerDuration = 2f;

        [Header("長按跳過")]
        [SerializeField, Min(0.1f), Tooltip("長按空白鍵跳過開場所需的秒數（真實時間）。")]
        private float holdToSkipSeconds = 1f;

        [SerializeField, Tooltip("畫面下方的跳過提示。")]
        private string skipHint = "長按空白鍵 跳過";

        [SerializeField, Tooltip("長按進度條的顏色。")]
        private Color skipProgressColor = new Color(1f, 0.84f, 0.37f, 0.9f);

        [Header("閘門落下")]
        [SerializeField, Min(0f), Tooltip("開場前閘門升起的高度。")] private float gateRaiseHeight = 7.5f;

        [Header("閘門落地（暫定值）")]
        [SerializeField, Tooltip("閘門落地時散出的灰塵材質（柔邊煙霧）。")] private Material gateDustMaterial;
        [SerializeField, Min(0.1f), Tooltip("灰塵持續的秒數。")] private float gateDustDuration = 2f;
        [SerializeField] private Color gateDustColor = new Color(0.55f, 0.5f, 0.42f, 0.65f);
        [SerializeField, Min(0f), Tooltip("鏡頭震動秒數。")] private float shakeDuration = 0.4f;
        [SerializeField, Min(0f), Tooltip("鏡頭震動幅度（世界單位），隨時間遞減。")] private float shakeAmplitude = 0.35f;

        [Header("灰霧（暫定值）")]
        [SerializeField, Min(0), Tooltip("灰霧噴發瞬間一次發射的粒子數。")]
        private int fogBurstCount = 200;

        [SerializeField, Min(0f), Tooltip("噴發後的噴發量倍率（1 為平常的噴發量）。")]
        private float fogPeakRate = 2.5f;

        [SerializeField, Min(0f), Tooltip("灰霧噴發後鏡頭往前推進的距離。")]
        private float fogDollyDistance = 8f;

        [SerializeField, Tooltip("蓋滿畫面時的灰霧顏色。")]
        private Color fogCoverColor = new Color(0.6f, 0.6f, 0.62f, 1f);

        private Image _fade;
        private Image _skipBar;
        private bool _skipKeyPressedWhilePlaying;
        private float _skipHoldElapsed;
        private float _fogNormalRate = 1f;
        private bool _fogPrewarm;
        private Vector3 _gateClosedPosition;
        private bool _ready;
        private bool _finished;

        /// <summary>開場動畫是否正在播放。</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>目前進行到第幾段（1～5；未開始或已結束為 0）。</summary>
        public int Stage { get; private set; }

        /// <summary>全畫面黑幕的不透明度。</summary>
        public float FadeAlpha => _fade != null ? _fade.color.a : 0f;

        /// <summary>閘門落地時產生的灰塵粒子（落地前為 null）。</summary>
        public ParticleSystem GateDust { get; private set; }

        /// <summary>鏡頭是否正在震動。</summary>
        public bool IsShaking { get; private set; }

        /// <summary>灰霧湧出的進度（0～1）；1 表示灰霧色已蓋滿畫面。</summary>
        public float FogProgress { get; private set; }

        /// <summary>長按跳過的進度（0～1）。</summary>
        public float SkipProgress => Mathf.Clamp01(_skipHoldElapsed / holdToSkipSeconds);

        /// <summary>開場是否以長按空白鍵跳過。</summary>
        public bool WasSkipped { get; private set; }

        public float HoldToSkipSeconds => holdToSkipSeconds;

        /// <summary>全畫面覆蓋層目前的顏色（開頭為黑幕，轉場時為灰霧色）。</summary>
        public Color OverlayColor => _fade != null ? _fade.color : Color.clear;

        private void Awake()
        {
            if (flow == null || viewCamera == null || cameraFollow == null || player == null ||
                overviewPose == null || spawnPose == null || gatePose == null)
            {
                Debug.LogError($"{name} 的開場動畫缺少參考，將直接開始關卡。", this);
                SkipThis();
                return;
            }

            flow.PhaseChanged += HandlePhaseChanged;
            if (SkipIntro)
            {
                return;
            }

            // 開場前：停用跟隨攝影機與玩家操作，畫面全黑。
            IsPlaying = true;
            cameraFollow.enabled = false;
            player.InputEnabled = false;
            BuildOverlay();
            SetFade(1f);
            ApplyPose(overviewPose);
        }

        private void Start()
        {
            if (!SkipIntro && IsPlaying)
            {
                // 在 Start 才升起閘門：LevelNavMesh（執行順序最前）已用關閉的閘門烘焙 NavMesh，敵人不會從閘門底下規劃路線。
                if (gateDoor != null)
                {
                    _gateClosedPosition = gateDoor.position;
                    gateDoor.position = _gateClosedPosition + Vector3.up * gateRaiseHeight;
                }

                // 出生點灰霧先停止並清空；關閉預熱，之後開始播放時才會從無到有。
                if (spawnFog != null)
                {
                    var main = spawnFog.main;
                    _fogPrewarm = main.prewarm;
                    main.prewarm = false;
                    _fogNormalRate = spawnFog.emission.rateOverTimeMultiplier;
                    spawnFog.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                StartCoroutine(Play());
            }
        }

        private void Update()
        {
            if (IsPlaying)
            {
                HandleSkipKey(GameInput.SkipIntroPressed, GameInput.SkipIntroHeld, Time.unscaledDeltaTime);
            }
        }

        /// <summary>
        /// 處理長按跳過（Update 每幀呼叫；測試可直接呼叫以模擬按鍵）。
        /// 開場期間按下後開始累計，按住達 holdToSkipSeconds 時跳過；中途放開則歸零。開場前就按住的不算。
        /// </summary>
        public void HandleSkipKey(bool pressed, bool held, float deltaTime)
        {
            if (!IsPlaying)
            {
                return;
            }

            if (pressed)
            {
                _skipKeyPressedWhilePlaying = true;
                _skipHoldElapsed = 0f;
            }

            if (_skipKeyPressedWhilePlaying && held)
            {
                _skipHoldElapsed += Mathf.Max(0f, deltaTime);
                if (_skipHoldElapsed >= holdToSkipSeconds)
                {
                    Skip();
                    return;
                }
            }
            else
            {
                _skipKeyPressedWhilePlaying = false;
                _skipHoldElapsed = 0f;
            }

            UpdateSkipBar();
        }

        /// <summary>跳過開場：停止所有開場動畫，閘門直接關閉，攝影機回到玩家視角並開始關卡。</summary>
        public void Skip()
        {
            if (!IsPlaying)
            {
                return;
            }

            StopAllCoroutines();
            IsShaking = false;
            FogProgress = 1f;
            if (gateDoor != null)
            {
                gateDoor.position = _gateClosedPosition;
            }

            WasSkipped = true;
            Finish();
        }

        private void UpdateSkipBar()
        {
            if (_skipBar != null)
            {
                _skipBar.rectTransform.anchorMax = new Vector2(SkipProgress, 0f);
                _skipBar.enabled = _skipHoldElapsed > 0f;
            }
        }

        private void OnDestroy()
        {
            if (flow != null)
            {
                flow.PhaseChanged -= HandlePhaseChanged;
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.Ready)
            {
                return;
            }

            _ready = true;
            // 跳過開場（或開場已結束）時，一就緒就開始；同一幀內完成，與原本 startOnPlay 的時機相同。
            if (SkipIntro || _finished)
            {
                flow.StartLevel();
            }
        }

        private void SkipThis()
        {
            enabled = false;
            if (flow != null)
            {
                flow.PhaseChanged += HandlePhaseChanged;
                _finished = true;
            }
        }

        private IEnumerator Play()
        {
            // 1. 淡入全圖。
            Stage = 1;
            yield return Animate(fadeInDuration, t => SetFade(1f - t));

            // 2. 移到出生點。
            Stage = 2;
            yield return MoveCamera(overviewPose, spawnPose, moveToSpawnDuration);
            yield return Wait(holdAtSpawn);

            // 3. 灰霧從無到有瞬間噴發，鏡頭緩慢推進；最後灰霧色淡入蓋滿畫面。
            Stage = 3;
            yield return EruptFog();

            // 4. 切到閘門，灰霧色淡出，閘門由慢到快直接落下。
            Stage = 4;
            ApplyPose(gatePose);
            yield return Animate(gateRevealDuration, t => SetFade(1f - t, fogCoverColor));
            yield return CloseGate();
            GateDust = SpawnGateDust();
            StartCoroutine(Shake());
            yield return Wait(holdAfterGate);

            // 5. 平滑移到玩家視角，開始正式遊戲。
            Stage = 5;
            var startPosition = viewCamera.transform.position;
            var startRotation = viewCamera.transform.rotation;
            cameraFollow.GetFollowPose(out var endPosition, out var endRotation);
            yield return Animate(panToPlayerDuration, t =>
            {
                var eased = Mathf.SmoothStep(0f, 1f, t);
                viewCamera.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, endPosition, eased),
                    Quaternion.Slerp(startRotation, endRotation, eased));
            });

            Finish();
        }

        private void Finish()
        {
            Stage = 0;
            IsPlaying = false;
            _finished = true;
            if (_fade != null)
            {
                _fade.transform.parent.gameObject.SetActive(false);
            }

            RestoreFog();
            cameraFollow.enabled = true;
            cameraFollow.SnapToFollowPose();
            player.InputEnabled = true;
            if (_ready && flow.CurrentPhase == GamePhase.Ready)
            {
                flow.StartLevel();
            }
        }

        private IEnumerator EruptFog()
        {
            var startPosition = viewCamera.transform.position;
            var dolly = viewCamera.transform.forward * fogDollyDistance;
            if (spawnFog != null)
            {
                // 瞬間噴發：一次發射大量粒子，之後維持高噴發量。
                var emission = spawnFog.emission;
                emission.rateOverTimeMultiplier = _fogNormalRate * fogPeakRate;
                spawnFog.Play(true);
                spawnFog.Emit(fogBurstCount);
            }

            var coverStart = Mathf.Max(0f, fogHoldDuration - fogCoverDuration);
            var elapsed = 0f;
            while (elapsed < fogHoldDuration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / fogHoldDuration);
                FogProgress = t;
                viewCamera.transform.position = startPosition + dolly * Mathf.SmoothStep(0f, 1f, t);
                var cover = elapsed <= coverStart ? 0f : Mathf.Clamp01((elapsed - coverStart) / fogCoverDuration);
                SetFade(cover * cover, fogCoverColor);
                yield return null;
            }

            FogProgress = 1f;
            SetFade(1f, fogCoverColor);
        }

        /// <summary>開場結束：灰霧噴發量與預熱設定恢復原狀（灰霧持續存在於遊戲中）。</summary>
        private void RestoreFog()
        {
            if (spawnFog == null)
            {
                return;
            }

            var emission = spawnFog.emission;
            emission.rateOverTimeMultiplier = _fogNormalRate;
            var main = spawnFog.main;
            main.prewarm = _fogPrewarm;
            if (!spawnFog.isPlaying)
            {
                spawnFog.Play(true);
            }
        }

        private IEnumerator CloseGate()
        {
            if (gateDoor == null)
            {
                yield break;
            }

            // 直接下降、由慢到快（等加速：位移與時間平方成正比），gateCloseDuration 秒落到底。
            var top = gateDoor.position;
            yield return Animate(gateCloseDuration, t => gateDoor.position = Vector3.Lerp(top, _gateClosedPosition, t * t));
            gateDoor.position = _gateClosedPosition;
        }

        /// <summary>鏡頭震動：在目前位置附近隨機偏移，幅度隨時間遞減，結束時回到原位。</summary>
        private IEnumerator Shake()
        {
            IsShaking = true;
            var origin = viewCamera.transform.position;
            var elapsed = 0f;
            while (elapsed < shakeDuration)
            {
                elapsed += Time.deltaTime;
                var strength = shakeAmplitude * (1f - Mathf.Clamp01(elapsed / shakeDuration));
                viewCamera.transform.position = origin + Random.insideUnitSphere * strength;
                yield return null;
            }

            viewCamera.transform.position = origin;
            IsShaking = false;
        }

        /// <summary>從閘門底部沿整個門寬散出的灰塵：一開始大量噴出，之後少量持續，約 gateDustDuration 秒後消散並自動移除。</summary>
        private ParticleSystem SpawnGateDust()
        {
            if (gateDoor == null)
            {
                return null;
            }

            var dustObject = new GameObject("Gate Dust");
            // 放在閘門底部、朝關內（玩家與鏡頭所在的一側）的門面前方，往關內噴出。
            var halfHeight = gateDoor.lossyScale.y * 0.5f;
            var inward = -gateDoor.forward;
            dustObject.transform.SetPositionAndRotation(
                _gateClosedPosition + Vector3.down * (halfHeight - 0.4f) + inward * (gateDoor.lossyScale.z * 0.5f + 0.6f),
                Quaternion.LookRotation(inward, Vector3.up));
            var dust = dustObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = gateDustDuration * 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(gateDustDuration * 0.6f, gateDustDuration);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = gateDustColor;
            main.gravityModifier = -0.03f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = dust.emission;
            emission.rateOverTime = 60f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 120) });

            // 沿整個門寬的扁平方塊，往關內噴出並帶隨機方向，讓灰塵沿地面往前、往兩側翻滾散開。
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(gateDoor.lossyScale.x, 0.6f, 0.3f);
            shape.randomDirectionAmount = 0.5f;

            var velocity = dust.limitVelocityOverLifetime;
            velocity.enabled = true;
            velocity.limit = 3f;
            velocity.dampen = 0.08f;

            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 2.5f));

            var color = dust.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = dustObject.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = gateDustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            dust.Play(true);
            return dust;
        }

        private IEnumerator MoveCamera(Transform from, Transform to, float duration)
        {
            yield return Animate(duration, t =>
            {
                var eased = Mathf.SmoothStep(0f, 1f, t);
                viewCamera.transform.SetPositionAndRotation(
                    Vector3.Lerp(from.position, to.position, eased),
                    Quaternion.Slerp(from.rotation, to.rotation, eased));
            });
        }

        private static IEnumerator Animate(float duration, System.Action<float> apply)
        {
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                apply(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            apply(1f);
        }

        private static IEnumerator Wait(float seconds)
        {
            var elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private void ApplyPose(Transform pose)
        {
            viewCamera.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        private void SetFade(float alpha) => SetFade(alpha, Color.black);

        private void SetFade(float alpha, Color color)
        {
            if (_fade != null)
            {
                _fade.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
            }
        }

        private void BuildOverlay()
        {
            var canvasObject = new GameObject("Intro Overlay", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            var fadeObject = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            fadeObject.transform.SetParent(canvasObject.transform, false);
            var fadeRect = fadeObject.GetComponent<RectTransform>();
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
            _fade = fadeObject.GetComponent<Image>();
            _fade.raycastTarget = false;

            // 跳過提示（右下角）與長按進度條（畫面底邊），畫在黑幕之上。
            var hint = RuntimeOverlayUi.CreateText(canvasObject.transform, "Skip Hint", 26, new Color(0.85f, 0.86f, 0.88f, 0.9f), TextAnchor.LowerRight);
            RuntimeOverlayUi.Stretch(hint.rectTransform, 0f, 24f, 40f, 0f);
            hint.text = skipHint;
            hint.raycastTarget = false;

            _skipBar = RuntimeOverlayUi.CreatePanel(canvasObject.transform, "Skip Progress", skipProgressColor);
            var barRect = _skipBar.rectTransform;
            barRect.anchorMin = Vector2.zero;
            barRect.anchorMax = Vector2.zero;
            barRect.pivot = Vector2.zero;
            barRect.offsetMin = Vector2.zero;
            barRect.offsetMax = new Vector2(0f, 8f);
            _skipBar.raycastTarget = false;
            _skipBar.enabled = false;
        }
    }
}
