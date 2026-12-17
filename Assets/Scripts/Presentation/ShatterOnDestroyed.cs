using CyberWizard.Gameplay.GameFlow;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 防守目標被摧毀時的破碎效果（目前用於第一關的 3 號鍋爐）：監聽 <see cref="BaseCore.Destroyed"/>，
    /// 呼叫同物件上 OpenFracture 的 <see cref="Fracture.CauseFracture"/> 把網格切成碎片，再對碎片施加一次爆炸速度。
    /// 碎片數量、內部切面材質等破碎參數在同物件的 Fracture 元件上調整；
    /// 平時物件上的 Rigidbody 需設為 Kinematic，讓物件固定不動。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Fracture))]
    public sealed class ShatterOnDestroyed : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("gate"), Tooltip("血量歸零時觸發破碎的防守目標。")]
        private BaseCore target;

        [Header("爆炸（暫定值）")]
        [SerializeField, Tooltip("爆炸中心相對於本物件中心的世界座標位移。爆炸點在中心正下方時，碎片往四周與上方噴散。")]
        private Vector3 explosionOffset = new Vector3(0f, -3f, 0f);

        [SerializeField, Min(0f), Tooltip("爆炸給碎片的速度變化量（與質量無關）。")]
        private float explosionStrength = 7f;

        [SerializeField, Min(0.1f), Tooltip("爆炸影響半徑；需涵蓋整個物件。")]
        private float explosionRadius = 25f;

        [SerializeField, Min(0f), Tooltip("把爆炸點往下移的量，數值越大碎片越往上噴。")]
        private float upwardsModifier = 1.5f;

        [Header("碎片清除（暫定值）")]
        [SerializeField, Min(0f), Tooltip("破碎後碎片保留的遊戲秒數，之後開始縮小消失。會跟著結束慢動作放慢。")]
        private float fragmentLifetime = 10f;

        [SerializeField, Min(0.01f), Tooltip("碎片縮小到消失所需的遊戲秒數。")]
        private float fragmentShrinkDuration = 1.5f;

        [SerializeField, Min(0f), Tooltip("碎片重心低於「本物件高度 − 此值」時視為掉出地圖，立即移除。需低於下層地面（約 −15）。")]
        private float fragmentKillDepth = 30f;

        private Fracture _fracture;
        private Vector3 _explosionCenter;

        public bool IsShattered { get; private set; }

        /// <summary>OpenFracture 建立的碎片父物件（破碎前為 null）。</summary>
        public Transform FragmentRoot { get; private set; }

        private void Awake()
        {
            _fracture = GetComponent<Fracture>();
            if (target == null)
            {
                Debug.LogError($"{name} 的 ShatterOnDestroyed 沒有設定防守目標，不會產生破碎效果。", this);
            }

            var body = GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                Debug.LogWarning($"{name} 的 Rigidbody 不是 Kinematic，物件在破碎前就會受物理影響。", this);
            }
        }

        private void OnEnable()
        {
            if (target != null)
            {
                target.Destroyed += HandleTargetDestroyed;
            }
        }

        private void OnDisable()
        {
            if (target != null)
            {
                target.Destroyed -= HandleTargetDestroyed;
            }
        }

        private void HandleTargetDestroyed()
        {
            if (IsShattered || _fracture == null)
            {
                return;
            }

            IsShattered = true;
            _explosionCenter = transform.position + explosionOffset;

            // OpenFracture 在破碎完成後（同步或非同步）呼叫 onCompleted。
            var callbacks = _fracture.callbackOptions ?? (_fracture.callbackOptions = new CallbackOptions());
            if (callbacks.onCompleted == null)
            {
                callbacks.onCompleted = new UnityEvent();
            }

            callbacks.onCompleted.AddListener(HandleFractureCompleted);
            _fracture.CauseFracture();
        }

        private void HandleFractureCompleted()
        {
            _fracture.callbackOptions.onCompleted.RemoveListener(HandleFractureCompleted);

            // 碎片父物件由 OpenFracture 建立在本物件的父物件底下，名稱為「物件名稱 + Fragments」。
            FragmentRoot = transform.parent != null
                ? transform.parent.Find($"{name}Fragments")
                : GameObject.Find($"{name}Fragments")?.transform;
            if (FragmentRoot == null)
            {
                Debug.LogWarning($"{name} 破碎後找不到碎片物件。", this);
            }
            else
            {
                foreach (var body in FragmentRoot.GetComponentsInChildren<Rigidbody>())
                {
                    // 關卡結束會放慢遊戲時間但不縮小物理步長，開啟插值讓碎片在慢動作中仍平滑移動。
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    body.AddExplosionForce(
                        explosionStrength,
                        _explosionCenter,
                        explosionRadius,
                        upwardsModifier,
                        ForceMode.VelocityChange);
                }

                // 碎片不是地面：射程圈投影會穿過碎片。
                FragmentRoot.gameObject.AddComponent<RangeIndicatorIgnored>();
                FragmentRoot.gameObject.AddComponent<ShatterFragmentCleanup>().Initialize(
                    fragmentLifetime,
                    fragmentShrinkDuration,
                    transform.position.y - fragmentKillDepth);
            }
        }
    }
}
