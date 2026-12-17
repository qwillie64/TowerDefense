using System.Collections.Generic;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 地圖外圍的遠景：一大片低於地圖的暗色地面，以及環繞地圖的城市剪影（方塊建築），遮住地圖外的虛空。
    /// 建築以固定亂數種子在「地圖範圍外、外半徑內」隨機擺放，避開 exclusionAreas（例如閘門後方的城堡）。
    /// 所有參數都在 Inspector 調整；網格由資料即時產生（DontSave，不寫入場景檔），沒有碰撞、不投射陰影。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CityBackdrop : MonoBehaviour
    {
        [Header("範圍（本物件的本地 XZ）")]
        [SerializeField, Tooltip("地圖範圍的一半大小（以本物件為中心）；建築不會放在這個範圍內。")]
        private Vector2 mapHalfExtents = new Vector2(140f, 140f);

        [SerializeField, Min(1f), Tooltip("建築分布的外半徑。")]
        private float outerRadius = 340f;

        [SerializeField, Tooltip("不放建築的區域（本地 XZ：x、y 為最小角，width、height 為大小），例如閘門後方的城堡。")]
        private Rect[] exclusionAreas = { new Rect(-90f, 120f, 190f, 160f) };

        [Header("建築（暫定值）")]
        [SerializeField, Min(0)] private int buildingCount = 170;
        [SerializeField] private int seed = 7;
        [SerializeField, Tooltip("建築底面邊長範圍。")] private Vector2 footprintRange = new Vector2(12f, 32f);
        [SerializeField, Tooltip("建築高度範圍（從 baseHeight 算起）。")] private Vector2 heightRange = new Vector2(20f, 75f);
        [SerializeField, Tooltip("建築底部的本地高度（低於地圖）。")] private float baseHeight = -24f;

        [Header("地面")]
        [SerializeField, Min(1f), Tooltip("暗色地面的邊長。")] private float groundSize = 1100f;
        [SerializeField, Tooltip("地面的本地高度。")] private float groundHeight = -23f;

        [Header("材質")]
        [SerializeField] private Material buildingMaterial;
        [SerializeField] private Material groundMaterial;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<int> _buildingTriangles = new List<int>();
        private readonly List<int> _groundTriangles = new List<int>();
        private Mesh _mesh;

        /// <summary>實際放置的建築數量（可能因避開區域而少於 buildingCount）。</summary>
        public int PlacedBuildingCount { get; private set; }

        private void OnEnable()
        {
            _mesh = new Mesh { name = $"{name}_Mesh", hideFlags = HideFlags.DontSave };
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.sharedMaterials = new[] { buildingMaterial, groundMaterial };
            Rebuild();
        }

        private void OnDisable()
        {
            if (_mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_mesh);
            }
            else
            {
                DestroyImmediate(_mesh);
            }

            _mesh = null;
        }

        private void OnValidate()
        {
            if (_mesh != null)
            {
                GetComponent<MeshRenderer>().sharedMaterials = new[] { buildingMaterial, groundMaterial };
                Rebuild();
            }
        }

        /// <summary>依目前參數重新產生地面與建築。</summary>
        public void Rebuild()
        {
            if (_mesh == null)
            {
                return;
            }

            _vertices.Clear();
            _normals.Clear();
            _buildingTriangles.Clear();
            _groundTriangles.Clear();

            var half = groundSize * 0.5f;
            AddQuad(_groundTriangles,
                new Vector3(-half, groundHeight, -half), new Vector3(-half, groundHeight, half),
                new Vector3(half, groundHeight, half), new Vector3(half, groundHeight, -half), Vector3.up);

            var random = new System.Random(seed);
            PlacedBuildingCount = 0;
            var attempts = buildingCount * 20;
            while (PlacedBuildingCount < buildingCount && attempts-- > 0)
            {
                var size = Range(random, footprintRange);
                var depth = Range(random, footprintRange);
                var angle = (float)(random.NextDouble() * Mathf.PI * 2f);
                var distance = Mathf.Lerp(Mathf.Min(mapHalfExtents.x, mapHalfExtents.y), outerRadius, (float)random.NextDouble());
                var center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                var reach = Mathf.Max(size, depth) * 0.75f;
                if (Mathf.Abs(center.x) < mapHalfExtents.x + reach && Mathf.Abs(center.y) < mapHalfExtents.y + reach)
                {
                    continue;
                }

                if (IsExcluded(center, reach))
                {
                    continue;
                }

                var height = Range(random, heightRange);
                // 面向地圖中心，看起來像沿街排列。
                var yaw = Mathf.Atan2(center.x, center.y) * Mathf.Rad2Deg;
                AddBox(new Vector3(center.x, baseHeight, center.y), new Vector3(size, height, depth), yaw);
                PlacedBuildingCount++;
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_normals);
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(_buildingTriangles, 0);
            _mesh.SetTriangles(_groundTriangles, 1);
            _mesh.RecalculateBounds();
        }

        private bool IsExcluded(Vector2 point, float reach)
        {
            foreach (var area in exclusionAreas)
            {
                if (point.x > area.xMin - reach && point.x < area.xMax + reach &&
                    point.y > area.yMin - reach && point.y < area.yMax + reach)
                {
                    return true;
                }
            }

            return false;
        }

        private static float Range(System.Random random, Vector2 range) =>
            Mathf.Lerp(range.x, range.y, (float)random.NextDouble());

        private void AddBox(Vector3 bottomCenter, Vector3 size, float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var hx = size.x * 0.5f;
            var hz = size.z * 0.5f;
            Vector3 Corner(float x, float y, float z) => bottomCenter + rotation * new Vector3(x, y, z);
            var b0 = Corner(-hx, 0f, -hz);
            var b1 = Corner(-hx, 0f, hz);
            var b2 = Corner(hx, 0f, hz);
            var b3 = Corner(hx, 0f, -hz);
            var t0 = Corner(-hx, size.y, -hz);
            var t1 = Corner(-hx, size.y, hz);
            var t2 = Corner(hx, size.y, hz);
            var t3 = Corner(hx, size.y, -hz);
            AddQuad(_buildingTriangles, t0, t1, t2, t3, Vector3.up);
            AddQuad(_buildingTriangles, b0, t0, t3, b3, rotation * Vector3.back);
            AddQuad(_buildingTriangles, b3, t3, t2, b2, rotation * Vector3.right);
            AddQuad(_buildingTriangles, b2, t2, t1, b1, rotation * Vector3.forward);
            AddQuad(_buildingTriangles, b1, t1, t0, b0, rotation * Vector3.left);
        }

        /// <summary>加入順時針（從法線方向看）排列的四邊形。</summary>
        private void AddQuad(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            var start = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _vertices.Add(d);
            for (var index = 0; index < 4; index++)
            {
                _normals.Add(normal);
            }

            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }
    }
}
