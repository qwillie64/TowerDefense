using System;
using CyberWizard.Core;
using CyberWizard.Gameplay.Combat;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Infrastructure;
using CyberWizard.Presentation;
using UnityEngine;

namespace CyberWizard.Gameplay.Player
{
    /// <summary>
    /// 玩家攻擊：按下攻擊鍵時朝準心方向丟出扳手（<see cref="WrenchProjectile"/>），不需鎖定敵人；
    /// 扳手沿直線飛行，打中第一個敵人，飛行距離為攻擊範圍。
    /// </summary>
    public sealed class PrototypePlayerAttack : MonoBehaviour
    {
        [SerializeField] private PrototypePlayerController player;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField, Min(0f)] private float damage = 10f;
        [SerializeField, Min(0.05f)] private float attackInterval = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("攻擊範圍（水平距離）。2026-11-26 由 3 放大 1.5 倍為 4.5，再提升 1 倍為 9。")]
        private float attackRange = 9f;

        [Header("扳手")]
        [SerializeField, Tooltip("丟出的扳手外觀（Art/Wrench/Wrench.prefab，尖端朝 +Z）。")]
        private GameObject wrenchPrefab;

        [SerializeField, Min(1f), Tooltip("扳手飛行速度（單位／秒，暫定值）。")]
        private float wrenchSpeed = 24f;

        [SerializeField, Tooltip("扳手翻轉速度（度／秒）。")]
        private float wrenchSpinSpeed = 900f;

        [SerializeField, Tooltip("扳手出手位置：相對玩家腳底的高度。")]
        private float throwHeight = 1.3f;

        private float _cooldownRemaining;
        private GroundRangeIndicator _rangeIndicator;

        /// <summary>最近一次丟出的扳手（測試用）。</summary>
        public WrenchProjectile LastThrown { get; private set; }

        /// <summary>攻擊範圍內是否有存活的敵人（射程圈顯示紅色）。</summary>
        public bool HasEnemyInRange { get; private set; }
        public float AttackRange => attackRange;

        private void Start()
        {
            CreateRangeIndicator();
        }

        private void Update()
        {
            _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - Time.deltaTime);

            HasEnemyInRange = player != null && player.IsAlive && AnyEnemyInRange(player.transform.position);
            if (_rangeIndicator != null)
            {
                _rangeIndicator.SetAlert(HasEnemyInRange);
            }

            if (player == null || !player.InputEnabled || !player.AttackEnabled || !player.IsAlive ||
                !GameInput.AttackPressed || _cooldownRemaining > 0f)
            {
                return;
            }

            Throw();
        }

        /// <summary>
        /// 丟出扳手（不檢查冷卻與輸入）。direction 為 null 時朝準心方向；測試可指定方向。
        /// </summary>
        public WrenchProjectile Throw(Vector3? direction = null)
        {
            if (player == null)
            {
                return null;
            }

            var feet = player.GetComponent<CharacterController>() is { } controller ? controller.bounds.min.y : player.transform.position.y;
            var origin = new Vector3(player.transform.position.x, feet + throwHeight, player.transform.position.z);
            var throwDirection = direction.HasValue && direction.Value.sqrMagnitude > 0.0001f
                ? direction.Value.normalized
                : AimDirection(origin);
            LastThrown = WrenchProjectile.Throw(wrenchPrefab, player.transform, origin + throwDirection * 0.6f, throwDirection,
                damage, attackRange, wrenchSpeed, wrenchSpinSpeed);
            _cooldownRemaining = attackInterval;
            return LastThrown;
        }

        /// <summary>
        /// 丟出方向：從出手點指向準心對到的點（略過玩家自己與觸發器）；準心沒有對到東西時朝攝影機前方。
        /// 沒有攝影機時朝玩家前方。
        /// </summary>
        private Vector3 AimDirection(Vector3 origin)
        {
            if (gameplayCamera == null)
            {
                return player.transform.forward;
            }

            var pointerPosition = Cursor.lockState == CursorLockMode.Locked
                ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
                : GameInput.PointerPosition;
            var ray = gameplayCamera.ScreenPointToRay(pointerPosition);
            var aimPoint = ray.origin + ray.direction * 100f;
            var hits = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(player.transform))
                {
                    continue;
                }

                aimPoint = hit.point;
                break;
            }

            var direction = aimPoint - origin;
            return direction.sqrMagnitude > 0.01f ? direction.normalized : ray.direction;
        }

        private bool AnyEnemyInRange(Vector3 position)
        {
            var enemies = EnemyAgent.Active;
            for (var index = 0; index < enemies.Count; index++)
            {
                var enemy = enemies[index];
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                var offset = enemy.transform.position - position;
                offset.y = 0f;
                if (offset.sqrMagnitude <= attackRange * attackRange)
                {
                    return true;
                }
            }

            return false;
        }

        private void CreateRangeIndicator()
        {
            if (player == null || _rangeIndicator != null)
            {
                return;
            }

            _rangeIndicator = GroundRangeIndicator.Create(
                player.transform,
                "Player Attack Range Circle",
                attackRange);
        }
    }
}
