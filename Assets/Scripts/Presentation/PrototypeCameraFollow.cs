using CyberWizard.Core;
using CyberWizard.Infrastructure;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 第三人稱跟隨攝影機：滑鼠控制水平角（yaw）與俯仰角（pitch），攝影機在玩家肩後 distance 處。
    /// 俯仰角範圍由 minPitch（負值＝往上看，-89 約等於正上方）到 maxPitch（往下看）。
    /// 攝影機與玩家之間被地面或牆擋住時，攝影機拉近到擋住的位置前方，避免鑽進地面（往上看時特別明顯）。
    /// </summary>
    public sealed class PrototypeCameraFollow : MonoBehaviour
    {
        private const float AnchorHeight = 1.55f;
        private const float CollisionPadding = 0.25f;

        [SerializeField] private Transform target;
        [SerializeField, Min(0.1f)] private float followSpeed = 10f;
        [SerializeField, Min(1f)] private float distance = 5.5f;
        [SerializeField, Min(0.1f)] private float mouseSensitivity = 2.5f;
        [SerializeField] private Vector3 shoulderOffset = new Vector3(0.65f, 0.25f, 0f);

        [SerializeField, Range(-89.5f, 0f), Tooltip("往上看的最大角度（負值）；-89.5 約等於正上方。")]
        private float minPitch = -89.5f;

        [SerializeField, Range(0f, 89.5f), Tooltip("往下看的最大角度。")]
        private float maxPitch = 65f;

        [SerializeField, Tooltip("攝影機碰撞檢查的圖層。")]
        private LayerMask collisionLayers = Physics.DefaultRaycastLayers;

        private readonly RaycastHit[] _collisionHits = new RaycastHit[16];
        private bool _initialized;

        private float _yaw;
        private float _pitch = 24f;
        private bool _gameplayActive;

        public bool GameplayActive => _gameplayActive;

        public float MinPitch => minPitch;
        public float MaxPitch => maxPitch;
        public float Pitch => _pitch;

        private void Start()
        {
            EnsureInitialized();
            if (target != null)
            {
                ApplyCameraTransform(true);
            }

            ApplyCursorState();
        }

        private void EnsureInitialized()
        {
            if (_initialized || target == null)
            {
                return;
            }

            _yaw = target.eulerAngles.y;
            _initialized = true;
        }

        /// <summary>目前角度下跟隨視角的攝影機位置與旋轉（含碰撞拉近），供開場動畫平移到此鏡位。</summary>
        public void GetFollowPose(out Vector3 position, out Quaternion rotation)
        {
            EnsureInitialized();
            rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            position = target != null ? ComputeCameraPosition(rotation) : transform.position;
        }

        /// <summary>立即把攝影機放到跟隨鏡位（不經過平滑）。</summary>
        public void SnapToFollowPose()
        {
            EnsureInitialized();
            ApplyCameraTransform(true);
        }

        private void Update()
        {
            if (!_gameplayActive || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            // 滑鼠位移本身與時間無關，乘上 timeScale 讓視角轉動跟著遊戲時間變慢（例如關卡結束的慢動作）。
            var sensitivity = mouseSensitivity * Time.timeScale;
            _yaw += Input.GetAxis("Mouse X") * sensitivity;
            _pitch -= Input.GetAxis("Mouse Y") * sensitivity;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
        }

        /// <summary>立即把視角轉向指定的世界座標（俯仰角仍受上下限制），不經過平滑跟隨。</summary>
        public void LookAt(Vector3 worldPoint)
        {
            if (target == null)
            {
                return;
            }

            var direction = worldPoint - (target.position + Vector3.up * AnchorHeight);
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            direction.Normalize();
            _yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _pitch = Mathf.Clamp(-Mathf.Asin(direction.y) * Mathf.Rad2Deg, minPitch, maxPitch);
            _initialized = true;
            ApplyCameraTransform(true);
        }

        public void SetGameplayActive(bool active)
        {
            _gameplayActive = active;
            ApplyCursorState();
        }

        private void LateUpdate()
        {
            ApplyCameraTransform(false);
        }

        private void ApplyCameraTransform(bool immediate)
        {
            if (target == null)
            {
                return;
            }

            var lookRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            var desiredPosition = ComputeCameraPosition(lookRotation);
            transform.position = immediate
                ? desiredPosition
                : Vector3.Lerp(
                    transform.position,
                    desiredPosition,
                    1f - Mathf.Exp(-followSpeed * Time.deltaTime));
            transform.rotation = lookRotation;
        }

        /// <summary>肩後的攝影機位置；與玩家之間被擋住時（地面、牆、建築）拉近到擋住處前方。</summary>
        private Vector3 ComputeCameraPosition(Quaternion lookRotation)
        {
            var anchor = target.position + Vector3.up * AnchorHeight;
            var desired = anchor + lookRotation * new Vector3(shoulderOffset.x, shoulderOffset.y, -distance);
            var offset = desired - anchor;
            var length = offset.magnitude;
            if (length < 0.0001f)
            {
                return desired;
            }

            var direction = offset / length;
            var count = Physics.RaycastNonAlloc(anchor, direction, _collisionHits, length + CollisionPadding,
                collisionLayers, QueryTriggerInteraction.Ignore);
            var allowed = length;
            for (var index = 0; index < count; index++)
            {
                var hit = _collisionHits[index];
                // 玩家自己與可受傷的角色（敵人、塔、鍋爐）不擋攝影機。
                if (hit.collider.transform.IsChildOf(target) || hit.collider.GetComponentInParent<IDamageable>() != null)
                {
                    continue;
                }

                allowed = Mathf.Min(allowed, Mathf.Max(0.2f, hit.distance - CollisionPadding));
            }

            return anchor + direction * allowed;
        }

        private void ApplyCursorState()
        {
            Cursor.lockState = _gameplayActive ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !_gameplayActive;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                ApplyCursorState();
            }
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
