using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 反向外殼（inverted hull）外框的共用建立工具，供塔的選取外框（TowerOutlineHighlighter）
    /// 與任務目標外框（MissionTargetGuide）使用。
    /// 外框是幾何物件的子物件，使用寫入平滑法線（UV3）的網格副本，材質依序為遮罩與外殼
    /// （CyberWizard/TowerOutlineMask、CyberWizard/TowerOutline）。
    /// </summary>
    internal static class OutlineMeshUtility
    {
        private const int SmoothNormalChannel = 3;

        /// <summary>
        /// 在 visual 底下建立一個停用中的外框子物件；visual 沒有可用網格時回傳 null。
        /// 新建立的網格副本加入 createdMeshes，由呼叫端在銷毀時釋放。
        /// </summary>
        public static GameObject CreateOutline(
            Transform visual,
            string objectName,
            Material maskMaterial,
            Material outlineMaterial,
            List<Mesh> createdMeshes)
        {
            if (visual == null || !visual.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
            {
                return null;
            }

            // 外框跟著物件旋轉、沿用相同縮放；沒有碰撞體，不影響 Raycast。
            var outline = new GameObject(objectName);
            outline.layer = visual.gameObject.layer;
            outline.transform.SetParent(visual, false);
            outline.AddComponent<MeshFilter>().sharedMesh = CreateSmoothNormalMesh(filter.sharedMesh, visual, createdMeshes);
            var renderer = outline.AddComponent<MeshRenderer>();
            // 網格只有一個子網格時，第二個材質會再畫一次同一個子網格：遮罩與外殼共用同一個物件。
            renderer.sharedMaterials = new[] { maskMaterial, outlineMaterial };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            outline.SetActive(false);
            return outline;
        }

        /// <summary>銷毀工具建立的網格副本並清空清單。</summary>
        public static void DestroyMeshes(List<Mesh> createdMeshes)
        {
            for (var index = 0; index < createdMeshes.Count; index++)
            {
                if (createdMeshes[index] != null)
                {
                    Object.Destroy(createdMeshes[index]);
                }
            }

            createdMeshes.Clear();
        }

        /// <summary>
        /// 複製網格，並在 UV3 寫入「同一位置所有頂點法線的平均」，讓硬邊（方塊角、圓柱邊緣）的外殼不會裂開。
        /// 平均在考慮物件縮放後的空間中計算，避免被壓扁的圓柱（基座）外框只往上下推。
        /// 網格不可讀取時直接沿用原網格，Shader 會改用網格法線。
        /// </summary>
        private static Mesh CreateSmoothNormalMesh(Mesh source, Transform visual, List<Mesh> createdMeshes)
        {
            if (!source.isReadable)
            {
                Debug.LogWarning($"網格 {source.name} 不可讀取，外框改用原始法線（硬邊處可能有缺口）。", visual);
                return source;
            }

            var vertices = source.vertices;
            var normals = source.normals;
            if (normals.Length != vertices.Length)
            {
                return source;
            }

            // 法線從物件空間換到世界空間用 (M^-1)^T；換回時用 M^T，兩者相乘抵銷，所以旋轉不影響結果。
            var toWorld = visual.localToWorldMatrix;
            var normalToWorld = toWorld.inverse.transpose;
            var sums = new Dictionary<Vector3, Vector3>(vertices.Length);
            for (var index = 0; index < vertices.Length; index++)
            {
                var worldNormal = normalToWorld.MultiplyVector(normals[index]).normalized;
                sums.TryGetValue(vertices[index], out var sum);
                sums[vertices[index]] = sum + worldNormal;
            }

            var toObjectNormal = toWorld.transpose;
            var smoothNormals = new Vector3[vertices.Length];
            for (var index = 0; index < vertices.Length; index++)
            {
                var average = sums[vertices[index]];
                smoothNormals[index] = average.sqrMagnitude > 1e-8f
                    ? toObjectNormal.MultiplyVector(average.normalized)
                    : normals[index];
            }

            var mesh = Object.Instantiate(source);
            mesh.name = source.name + " (Outline)";
            mesh.SetUVs(SmoothNormalChannel, smoothNormals);
            createdMeshes.Add(mesh);
            return mesh;
        }
    }
}
