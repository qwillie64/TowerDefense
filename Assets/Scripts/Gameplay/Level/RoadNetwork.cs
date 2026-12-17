using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberWizard.Gameplay.Level
{
    /// <summary>
    /// 關卡的道路路面：保存多條道路的中線與路寬，合併產生一個平面網格（見 RoadMeshBuilder）。
    /// 中線轉角以 cornerRadius 圓弧圓滑，T／Y 字路口內角補 junctionRadius 圓角；只影響外觀網格，不改變道路資料。
    /// 路面位於本物件的 Y = 0，UV 以本地 XZ 平面投影，因此各段與路口的貼圖連續、沒有接縫。
    /// 只負責外觀，沒有碰撞，也不代表敵人路徑（敵人路徑由 EnemyPath 的路徑點決定）。
    /// 網格標記為 DontSave，由資料即時產生，不寫入場景檔。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RoadNetwork : MonoBehaviour
    {
        [Serializable]
        public sealed class RoadPath
        {
            [Tooltip("辨識用名稱，不影響網格。")]
            public string name = "Road";

            [Min(0.1f), Tooltip("路寬。")]
            public float width = 10f;

            [Tooltip("道路中線頂點（本地 XZ 座標），依序相連；中間的轉折點會補圓角，兩端為平頭。要接到另一條路時，把端點放在那條路的中線上。")]
            public List<Vector2> points = new List<Vector2>();

            [Tooltip("這條路的端點接到其他路時，路口內角的圓角半徑；小於 0 表示使用路網的 junctionRadius，0 表示不補圓角。")]
            public float junctionRadius = -1f;

            [Tooltip("這條路中間轉折點的圓弧半徑；小於 0 表示使用路網的 cornerRadius，0 表示不圓滑。")]
            public float cornerRadius = -1f;

            [Tooltip("中間轉折點使用直角（斜接）轉角，不圓滑也不補圓盤；適合以直道拼成轉角的小路。開啟時忽略 cornerRadius。")]
            public bool squareCorners;
        }

        [SerializeField, Tooltip("所有道路。每條至少兩個點。")]
        private List<RoadPath> roads = new List<RoadPath>();

        [SerializeField, Min(0.1f), Tooltip("貼圖重複一次對應的距離（世界單位）。數值越大，石塊越大。")]
        private float textureTileSize = 4f;

        [SerializeField, Range(6, 64), Tooltip("路口與轉角圓盤的邊數。")]
        private int joinSegments = 24;

        [Header("圓滑（暫定值）")]
        [SerializeField, Min(0f), Tooltip("轉角圓弧的中線半徑；0 表示不圓滑。需大於半路寬，內側邊緣才會是圓弧。")]
        private float cornerRadius = 20f;

        [SerializeField, Min(0f), Tooltip("T／Y 字路口內角的圓角半徑；0 表示不補圓角。")]
        private float junctionRadius = 8f;

        [SerializeField, Range(2f, 30f), Tooltip("圓弧每隔幾度取一點；越小越圓滑、頂點越多。")]
        private float arcStepDegrees = 6f;

        private readonly List<List<Vector2>> smoothedCenterlines = new List<List<Vector2>>();
        private readonly List<float> widthBuffer = new List<float>();
        private readonly List<float> junctionRadiusBuffer = new List<float>();
        private readonly List<Vector3> vertexBuffer = new List<Vector3>();
        private readonly List<Vector3> normalBuffer = new List<Vector3>();
        private readonly List<Vector4> tangentBuffer = new List<Vector4>();
        private readonly List<Vector2> uvBuffer = new List<Vector2>();
        private readonly List<int> triangleBuffer = new List<int>();
        // 路面三角形的本地 XZ 外框（minX, minZ, maxX, maxZ），供 IsOnRoad 快速排除。
        private readonly List<Vector4> triangleBounds = new List<Vector4>();
        private Mesh roadMesh;
        private const int MarginSamples = 12;

        public IReadOnlyList<RoadPath> Roads => roads;

        /// <summary>
        /// 世界座標的點是否落在任一道路上（只看水平位置）。margin 大於 0 時，點周圍半徑 margin 的圓碰到路面也算。
        /// 以實際的路面網格判斷（含轉角圓弧與路口圓角）：檢查中心點與半徑 margin 圓周上的 12 個取樣點。
        /// 網格尚未產生時，改用「點到道路中線的距離不超過路寬一半 + margin」估算。
        /// </summary>
        public bool IsOnRoad(Vector3 worldPoint, float margin = 0f)
        {
            var local = transform.InverseTransformPoint(worldPoint);
            var point = new Vector2(local.x, local.z);
            if (triangleBounds.Count > 0)
            {
                if (IsInsideSurface(point))
                {
                    return true;
                }

                if (margin > 0f)
                {
                    for (var sample = 0; sample < MarginSamples; sample++)
                    {
                        var angle = sample * Mathf.PI * 2f / MarginSamples;
                        if (IsInsideSurface(point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * margin))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            foreach (var road in roads)
            {
                if (road == null || road.points == null)
                {
                    continue;
                }

                var limit = road.width * 0.5f + margin;
                var limitSquared = limit * limit;
                for (var index = 0; index < road.points.Count - 1; index++)
                {
                    if (DistanceSquaredToSegment(point, road.points[index], road.points[index + 1]) <= limitSquared)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static float DistanceSquaredToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            var segment = end - start;
            var lengthSquared = segment.sqrMagnitude;
            var t = lengthSquared > 1e-8f ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared) : 0f;
            return (start + segment * t - point).sqrMagnitude;
        }

        public float TextureTileSize => textureTileSize;

        private void OnEnable()
        {
            roadMesh = new Mesh
            {
                name = $"{name}_Mesh",
                hideFlags = HideFlags.DontSave
            };
            GetComponent<MeshFilter>().sharedMesh = roadMesh;
            Rebuild();
        }

        private void OnDisable()
        {
            if (roadMesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(roadMesh);
            }
            else
            {
                DestroyImmediate(roadMesh);
            }

            roadMesh = null;
        }

        private void OnValidate()
        {
            // 沒有碰撞需要同步，可以直接在 OnValidate 中重建；OnEnable 之前 roadMesh 為 null，略過。
            if (roadMesh != null)
            {
                Rebuild();
            }
        }

        /// <summary>依目前的道路資料重建網格。</summary>
        public void Rebuild()
        {
            if (roadMesh == null)
            {
                return;
            }

            vertexBuffer.Clear();
            normalBuffer.Clear();
            tangentBuffer.Clear();
            uvBuffer.Clear();
            triangleBuffer.Clear();

            // 先把每條路的中線轉角換成圓弧，路面與路口圓角都使用圓滑後的中線。
            while (smoothedCenterlines.Count < roads.Count)
            {
                smoothedCenterlines.Add(new List<Vector2>());
            }

            if (smoothedCenterlines.Count > roads.Count)
            {
                smoothedCenterlines.RemoveRange(roads.Count, smoothedCenterlines.Count - roads.Count);
            }

            widthBuffer.Clear();
            junctionRadiusBuffer.Clear();
            for (var index = 0; index < roads.Count; index++)
            {
                var road = roads[index];
                var smoothed = smoothedCenterlines[index];
                if (road == null)
                {
                    smoothed.Clear();
                    widthBuffer.Add(0f);
                    junctionRadiusBuffer.Add(0f);
                    continue;
                }

                var effectiveCornerRadius = road.squareCorners ? 0f : road.cornerRadius < 0f ? cornerRadius : road.cornerRadius;
                RoadMeshBuilder.FilletPolyline(road.points, effectiveCornerRadius, arcStepDegrees, smoothed);
                widthBuffer.Add(road.width);
                junctionRadiusBuffer.Add(road.junctionRadius < 0f ? junctionRadius : road.junctionRadius);
                if (!RoadMeshBuilder.AppendPolyline(
                        smoothed, road.width, 0f, textureTileSize, joinSegments, road.squareCorners,
                        vertexBuffer, normalBuffer, tangentBuffer, uvBuffer, triangleBuffer))
                {
                    Debug.LogWarning($"道路 {name}/{road.name} 少於兩個點或路寬無效，已略過。", this);
                    widthBuffer[index] = 0f;
                }
            }

            RoadMeshBuilder.AppendJunctionFillets(
                smoothedCenterlines, widthBuffer, junctionRadiusBuffer, arcStepDegrees, 0f, textureTileSize,
                vertexBuffer, normalBuffer, tangentBuffer, uvBuffer, triangleBuffer);

            roadMesh.Clear();
            roadMesh.indexFormat = vertexBuffer.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            roadMesh.SetVertices(vertexBuffer);
            roadMesh.SetNormals(normalBuffer);
            roadMesh.SetTangents(tangentBuffer);
            roadMesh.SetUVs(0, uvBuffer);
            roadMesh.SetTriangles(triangleBuffer, 0);
            roadMesh.RecalculateBounds();
            BuildTriangleBounds();
        }

        private void BuildTriangleBounds()
        {
            triangleBounds.Clear();
            for (var index = 0; index + 2 < triangleBuffer.Count; index += 3)
            {
                var a = vertexBuffer[triangleBuffer[index]];
                var b = vertexBuffer[triangleBuffer[index + 1]];
                var c = vertexBuffer[triangleBuffer[index + 2]];
                triangleBounds.Add(new Vector4(
                    Mathf.Min(a.x, Mathf.Min(b.x, c.x)),
                    Mathf.Min(a.z, Mathf.Min(b.z, c.z)),
                    Mathf.Max(a.x, Mathf.Max(b.x, c.x)),
                    Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
            }
        }

        /// <summary>本地 XZ 點是否落在路面網格的任一三角形內（含轉角圓弧與路口圓角）。</summary>
        private bool IsInsideSurface(Vector2 point)
        {
            for (var triangle = 0; triangle < triangleBounds.Count; triangle++)
            {
                var box = triangleBounds[triangle];
                if (point.x < box.x || point.y < box.y || point.x > box.z || point.y > box.w)
                {
                    continue;
                }

                var index = triangle * 3;
                var a = vertexBuffer[triangleBuffer[index]];
                var b = vertexBuffer[triangleBuffer[index + 1]];
                var c = vertexBuffer[triangleBuffer[index + 2]];
                if (PointInTriangle(point, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var d1 = Cross(p, a, b);
            var d2 = Cross(p, b, c);
            var d3 = Cross(p, c, a);
            var hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
            var hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNegative && hasPositive);
        }

        private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (a.x - p.x) * (b.y - p.y) - (b.x - p.x) * (a.y - p.y);
    }
}
