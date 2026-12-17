using System.Collections.Generic;
using UnityEngine;

namespace CyberWizard.Gameplay.Level
{
    /// <summary>
    /// 把 XZ 平面上的簡單多邊形擠出成柱體網格資料：水平頂面（Y = 0）加上往下延伸的側壁。
    /// 頂面與每面側壁各自使用獨立頂點，讓邊緣保持硬邊光影。
    /// </summary>
    public static class PolygonPrism
    {
        private const float MinEdgeLengthSquared = 1e-8f;

        // 頂面：U 沿 +X、V 沿 +Z，與 RoadMeshBuilder 相同的切線慣例。
        private static readonly Vector4 TopTangent = new Vector4(1f, 0f, 0f, -1f);

        /// <summary>
        /// 產生柱體的頂點、法線與三角形索引。depth 小於等於 0 時只產生頂面。
        /// 多邊形無法三角化時回傳 false，且三個輸出清單都會被清空。
        /// </summary>
        public static bool TryBuild(
            IReadOnlyList<Vector2> outline,
            float depth,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<int> triangles)
        {
            return TryBuild(outline, depth, 0f, vertices, normals, null, null, triangles);
        }

        /// <summary>
        /// 同上，另外產生貼圖座標與切線（textureTileSize 大於 0 且 uvs、tangents 不為 null 時）：
        /// 頂面以本地 XZ 除以 textureTileSize 平面投影；側壁 U 沿周長累計、V 為高度，貼圖在轉角處連續。
        /// </summary>
        public static bool TryBuild(
            IReadOnlyList<Vector2> outline,
            float depth,
            float textureTileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<Vector4> tangents,
            List<int> triangles)
        {
            vertices.Clear();
            normals.Clear();
            triangles.Clear();
            uvs?.Clear();
            tangents?.Clear();
            var withUv = uvs != null && tangents != null && textureTileSize > 0f;

            // 三角化的索引直接對應 outline 的頂點順序，也就是接下來加入的頂面頂點。
            if (!PolygonTriangulator.TryTriangulate(outline, triangles))
            {
                return false;
            }

            for (var index = 0; index < outline.Count; index++)
            {
                vertices.Add(new Vector3(outline[index].x, 0f, outline[index].y));
                normals.Add(Vector3.up);
                if (withUv)
                {
                    uvs.Add(outline[index] / textureTileSize);
                    tangents.Add(TopTangent);
                }
            }

            if (depth <= 0f)
            {
                return true;
            }

            var perimeter = 0f;

            var isCounterClockwise = PolygonTriangulator.SignedArea(outline) > 0f;
            for (var index = 0; index < outline.Count; index++)
            {
                var start = outline[index];
                var end = outline[(index + 1) % outline.Count];
                var edge = end - start;
                if (edge.sqrMagnitude < MinEdgeLengthSquared)
                {
                    continue;
                }

                // 逆時針多邊形的外側在邊的右手邊。
                var outward = isCounterClockwise ? new Vector2(edge.y, -edge.x) : new Vector2(-edge.y, edge.x);
                var normal = new Vector3(outward.x, 0f, outward.y).normalized;

                var first = vertices.Count;
                vertices.Add(new Vector3(start.x, 0f, start.y));
                vertices.Add(new Vector3(end.x, 0f, end.y));
                vertices.Add(new Vector3(end.x, -depth, end.y));
                vertices.Add(new Vector3(start.x, -depth, start.y));
                for (var corner = 0; corner < 4; corner++)
                {
                    normals.Add(normal);
                }

                if (withUv)
                {
                    // U 沿邊（周長累計），V 沿高度；副切線 = Cross(法線, 切線) × w 需指向 +Y。
                    var edgeLength = edge.magnitude;
                    var along = new Vector3(edge.x, 0f, edge.y) / edgeLength;
                    var w = Vector3.Dot(Vector3.Cross(normal, along), Vector3.up) >= 0f ? 1f : -1f;
                    var u0 = perimeter / textureTileSize;
                    var u1 = (perimeter + edgeLength) / textureTileSize;
                    var bottom = -depth / textureTileSize;
                    uvs.Add(new Vector2(u0, 0f));
                    uvs.Add(new Vector2(u1, 0f));
                    uvs.Add(new Vector2(u1, bottom));
                    uvs.Add(new Vector2(u0, bottom));
                    var tangent = new Vector4(along.x, 0f, along.z, w);
                    for (var corner = 0; corner < 4; corner++)
                    {
                        tangents.Add(tangent);
                    }

                    perimeter += edgeLength;
                }

                AddTriangleFacing(vertices, triangles, first, first + 1, first + 2, normal);
                AddTriangleFacing(vertices, triangles, first, first + 2, first + 3, normal);
            }

            return true;
        }

        private static void AddTriangleFacing(
            List<Vector3> vertices,
            List<int> triangles,
            int a,
            int b,
            int c,
            Vector3 facing)
        {
            // Unity 以 Cross(b - a, c - a) 的方向為正面；方向相反時交換兩個頂點。
            var faceNormal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            triangles.Add(a);
            if (Vector3.Dot(faceNormal, facing) >= 0f)
            {
                triangles.Add(b);
                triangles.Add(c);
            }
            else
            {
                triangles.Add(c);
                triangles.Add(b);
            }
        }
    }
}
