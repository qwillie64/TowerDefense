using CyberWizard.Core;
using CyberWizard.Gameplay.Enemies;
using UnityEngine;

namespace CyberWizard.Gameplay.Combat
{
    /// <summary>
    /// 玩家丟出的扳手：沿直線飛行並翻轉，打中第一個敵人造成傷害後消失；
    /// 撞到牆、房屋等其他碰撞體，或飛行距離達到射程時也會消失。不追蹤目標。
    /// 玩家攻擊間隔 0.5 秒，同時最多只有少量扳手，所以直接建立與銷毀，不使用物件池。
    /// </summary>
    public sealed class WrenchProjectile : MonoBehaviour
    {
        private const float HitRadius = 0.35f;

        private Transform _owner;
        private Transform _visual;
        private Vector3 _direction;
        private float _damage;
        private float _speed;
        private float _spinDegreesPerSecond;
        private float _remainingDistance;

        /// <summary>命中的敵人（測試與除錯用）；沒有命中時為 null。</summary>
        public EnemyAgent HitEnemy { get; private set; }

        /// <summary>
        /// 從 origin 朝 direction 丟出扳手。prefab 為扳手外觀（尖端朝 +Z）；owner 底下的碰撞體不會被打中（丟出的玩家）。
        /// </summary>
        public static WrenchProjectile Throw(
            GameObject prefab,
            Transform owner,
            Vector3 origin,
            Vector3 direction,
            float damage,
            float range,
            float speed,
            float spinDegreesPerSecond)
        {
            var root = new GameObject("Wrench Projectile");
            root.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction.sqrMagnitude > 0.0001f ? direction.normalized : owner.forward));
            var projectile = root.AddComponent<WrenchProjectile>();
            projectile._owner = owner;
            projectile._direction = root.transform.forward;
            projectile._damage = Mathf.Max(0f, damage);
            projectile._speed = Mathf.Max(0.1f, speed);
            projectile._spinDegreesPerSecond = spinDegreesPerSecond;
            projectile._remainingDistance = Mathf.Max(0.1f, range);
            if (prefab != null)
            {
                var visual = Instantiate(prefab, root.transform, false);
                visual.name = "Wrench";
                foreach (var collider in visual.GetComponentsInChildren<Collider>())
                {
                    Destroy(collider);
                }

                projectile._visual = visual.transform;
            }
            else
            {
                Debug.LogWarning("WrenchProjectile 沒有扳手外觀，扳手會是看不見的。", owner);
            }

            return projectile;
        }

        private void Update()
        {
            var step = Mathf.Min(_speed * Time.deltaTime, _remainingDistance);
            if (TryHit(step, out var hit))
            {
                var enemy = hit.collider.GetComponentInParent<EnemyAgent>();
                if (enemy != null && enemy.IsAlive)
                {
                    HitEnemy = enemy;
                    ((IDamageable)enemy).TakeDamage(_damage);
                }

                Destroy(gameObject);
                return;
            }

            transform.position += _direction * step;
            _remainingDistance -= step;
            if (_visual != null)
            {
                // 以水平方向的左右軸翻轉（像丟出去的扳手一樣前後翻滾）。
                _visual.Rotate(Vector3.right, _spinDegreesPerSecond * Time.deltaTime, Space.Self);
            }

            if (_remainingDistance <= 0f)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>沿飛行方向以球形掃描，找出最近的、不屬於丟出者的碰撞體（略過觸發器）。</summary>
        private bool TryHit(float distance, out RaycastHit nearest)
        {
            nearest = default;
            var found = false;
            var hits = Physics.SphereCastAll(transform.position, HitRadius, _direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (_owner != null && hit.collider.transform.IsChildOf(_owner))
                {
                    continue;
                }

                // 起點就重疊的碰撞體（distance 0）只算敵人，避免一出手就撞到腳邊的地面。
                if (hit.distance <= 0f && hit.collider.GetComponentInParent<EnemyAgent>() == null)
                {
                    continue;
                }

                if (!found || hit.distance < nearest.distance)
                {
                    nearest = hit;
                    found = true;
                }
            }

            return found;
        }
    }
}
