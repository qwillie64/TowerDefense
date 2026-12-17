using CyberWizard.Gameplay.Enemies;
using UnityEngine;

namespace CyberWizard.Gameplay.Player
{
    /// <summary>
    /// 「視角指向」判斷的共用工具：從攝影機沿畫面中央（準心）方向 Raycast，
    /// 略過觸發器、玩家自己與敵人，回傳最近的碰撞體。被牆或建築擋住時回傳的是牆或建築。
    /// 供塔的升級／修復／裝填與蒸汽閥的互動使用。
    /// </summary>
    public static class PlayerAim
    {
        /// <summary>找出準心指向的最近碰撞體；沒有則回傳 null。buffer 由呼叫端重複使用以避免配置。</summary>
        public static Collider FindAimedCollider(
            Camera viewCamera,
            Transform player,
            float maxDistance,
            LayerMask layers,
            RaycastHit[] buffer)
        {
            if (viewCamera == null || buffer == null || buffer.Length == 0)
            {
                return null;
            }

            var ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var hitCount = Physics.RaycastNonAlloc(ray, buffer, maxDistance, layers, QueryTriggerInteraction.Ignore);

            // RaycastNonAlloc 不保證順序，找出最近的有效擊中點。
            Collider closest = null;
            var closestDistance = float.MaxValue;
            for (var index = 0; index < hitCount; index++)
            {
                var hit = buffer[index];
                if (hit.distance >= closestDistance)
                {
                    continue;
                }

                // 玩家自己與移動中的敵人不阻擋視線，避免敵人經過時提示閃爍。
                var hitTransform = hit.collider.transform;
                if ((player != null && hitTransform.IsChildOf(player)) ||
                    hit.collider.GetComponentInParent<EnemyAgent>() != null)
                {
                    continue;
                }

                closest = hit.collider;
                closestDistance = hit.distance;
            }

            return closest;
        }

        /// <summary>兩點的水平距離是否在 radius 以內。</summary>
        public static bool IsWithinHorizontalRadius(Vector3 a, Vector3 b, float radius)
        {
            var offset = a - b;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }
    }
}
