using CyberWizard.Core;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 掛在敵人身上：每水平移動 spacing 距離，就在腳下地面留下一個灰斑（見 <see cref="GreyStainField"/>）。
    /// 地面以向下 Raycast 判斷，略過觸發器與可受傷的物件（敵人、玩家、塔、鍋爐）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GreyStainTrail : MonoBehaviour
    {
        private const float Spacing = 2f;
        private const float RayHeight = 2f;
        private const float RayLength = 6f;

        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private Vector3 _lastStainPosition;
        private bool _hasLast;

        private void Update()
        {
            var position = transform.position;
            if (_hasLast)
            {
                var offset = position - _lastStainPosition;
                offset.y = 0f;
                if (offset.sqrMagnitude < Spacing * Spacing)
                {
                    return;
                }
            }

            if (TryFindGround(position, out var point, out var normal))
            {
                GreyStainField.Spawn(point, normal);
            }

            _lastStainPosition = position;
            _hasLast = true;
        }

        private bool TryFindGround(Vector3 position, out Vector3 point, out Vector3 normal)
        {
            point = position;
            normal = Vector3.up;
            var count = Physics.RaycastNonAlloc(position + Vector3.up * RayHeight, Vector3.down, _hits, RayLength, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var index = 0; index < count; index++)
            {
                var hit = _hits[index];
                if (hit.distance >= best || hit.collider.GetComponentInParent<IDamageable>() != null)
                {
                    continue;
                }

                best = hit.distance;
                point = hit.point;
                normal = hit.normal;
            }

            return best < float.MaxValue;
        }
    }
}
