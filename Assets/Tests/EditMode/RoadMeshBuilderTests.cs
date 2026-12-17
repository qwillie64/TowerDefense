using System.Collections.Generic;
using CyberWizard.Gameplay.Level;
using NUnit.Framework;
using UnityEngine;

namespace CyberWizard.Tests
{
    public sealed class RoadMeshBuilderTests
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector4> _tangents = new List<Vector4>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        [SetUp]
        public void SetUp()
        {
            _vertices.Clear();
            _normals.Clear();
            _tangents.Clear();
            _uvs.Clear();
            _triangles.Clear();
        }

        [Test]
        public void StraightRoad_IsOneUpwardQuadWithSquareEnds()
        {
            var built = Append(new[] { new Vector2(0f, 0f), new Vector2(0f, 20f) }, 10f, 0.1f, 4f, 16);

            Assert.That(built, Is.True);
            Assert.That(_vertices.Count, Is.EqualTo(4), "兩端是平頭，不加圓盤。");
            Assert.That(_triangles.Count, Is.EqualTo(6));
            Assert.That(_vertices, Has.All.Matches<Vector3>(v => Mathf.Approximately(v.y, 0.1f)));
            Assert.That(_vertices, Has.All.Matches<Vector3>(v => Mathf.Approximately(Mathf.Abs(v.x), 5f)));
            AssertAllTrianglesFaceUp();
        }

        [Test]
        public void CornerVertex_GetsRoundJoinThatCoversOuterCorner()
        {
            const int segments = 24;
            var points = new[] { new Vector2(0f, 0f), new Vector2(0f, 20f), new Vector2(20f, 20f) };
            Append(points, 10f, 0f, 4f, segments);

            Assert.That(_vertices.Count, Is.EqualTo(4 + 4 + 1 + segments));
            Assert.That(_triangles.Count, Is.EqualTo(6 + 6 + segments * 3));
            AssertAllTrianglesFaceUp();

            // 轉角外側、距離中線轉折點 4.9（小於半寬）的點在兩個矩形之外，必須由圓盤覆蓋。
            var outer = new Vector2(-1f, 1f).normalized * 4.9f + new Vector2(0f, 20f);
            Assert.That(IsCovered(outer), Is.True, "轉角外側出現缺口。");
            Assert.That(IsCovered(new Vector2(-6f, 26f)), Is.False, "超出半寬的位置不應被覆蓋。");
        }

        [Test]
        public void SquareJoins_MakeSharpRightAngleCornerWithoutDisc()
        {
            // 往北 20 再往東 20，寬 10：直角轉角的外角在 (-5, 25)，內角在 (5, 15)。
            var points = new[] { new Vector2(0f, 0f), new Vector2(0f, 20f), new Vector2(20f, 20f) };
            Assert.That(RoadMeshBuilder.AppendPolyline(points, 10f, 0f, 4f, 24, true,
                _vertices, _normals, _tangents, _uvs, _triangles), Is.True);

            Assert.That(_vertices.Count, Is.EqualTo(8), "直角轉角只有兩個矩形，沒有圓盤。");
            AssertAllTrianglesFaceUp();
            Assert.That(IsCovered(new Vector2(-4.9f, 24.9f)), Is.True, "外角應是尖角（被覆蓋到角落）。");
            Assert.That(IsCovered(new Vector2(-5.1f, 25.1f)), Is.False);
            Assert.That(IsCovered(new Vector2(5.1f, 14.9f)), Is.False, "內角外側不應被覆蓋。");
            Assert.That(IsCovered(new Vector2(0f, -0.1f)), Is.False, "端點仍是平頭，不延伸。");
            Assert.That(IsCovered(new Vector2(20.1f, 20f)), Is.False);
        }

        [Test]
        public void Uv_IsPlanarProjectionSoOverlappingPiecesMatch()
        {
            const float tile = 4f;
            Append(new[] { new Vector2(3f, -7f), new Vector2(15f, 9f), new Vector2(30f, 9f) }, 8f, 0f, tile, 12);

            for (var index = 0; index < _vertices.Count; index++)
            {
                var expected = new Vector2(_vertices[index].x, _vertices[index].z) / tile;
                Assert.That((_uvs[index] - expected).magnitude, Is.LessThan(1e-5f));
                Assert.That(_normals[index], Is.EqualTo(Vector3.up));
                Assert.That(_tangents[index], Is.EqualTo(new Vector4(1f, 0f, 0f, -1f)));
            }
        }

        [Test]
        public void InvalidInput_AppendsNothing()
        {
            Assert.That(Append(new[] { Vector2.zero }, 10f, 0f, 4f, 16), Is.False);
            Assert.That(Append(new[] { Vector2.zero, Vector2.one }, 0f, 0f, 4f, 16), Is.False);
            Assert.That(Append(new[] { Vector2.zero, Vector2.one }, 10f, 0f, 0f, 16), Is.False);
            Assert.That(Append(null, 10f, 0f, 4f, 16), Is.False);
            Assert.That(_vertices, Is.Empty);
            Assert.That(_triangles, Is.Empty);
        }

        [Test]
        public void Fillet_ReplacesCornerWithTangentArcAndKeepsEnds()
        {
            var points = new[] { new Vector2(0f, 0f), new Vector2(0f, 20f), new Vector2(20f, 20f) };
            var output = new List<Vector2>();
            RoadMeshBuilder.FilletPolyline(points, 5f, 10f, output);

            Assert.That(output[0], Is.EqualTo(points[0]));
            Assert.That(output[output.Count - 1], Is.EqualTo(points[2]));
            // 90° 轉角、半徑 5：切點在 (0, 15) 與 (5, 20)，圓心 (5, 15)，每 10° 一點共 9 段。
            Assert.That(output.Count, Is.EqualTo(2 + 10));
            Assert.That((output[1] - new Vector2(0f, 15f)).magnitude, Is.LessThan(1e-4f));
            Assert.That((output[output.Count - 2] - new Vector2(5f, 20f)).magnitude, Is.LessThan(1e-4f));
            for (var index = 1; index < output.Count - 1; index++)
            {
                Assert.That((output[index] - new Vector2(5f, 15f)).magnitude, Is.EqualTo(5f).Within(1e-4f), "圓弧上的點與圓心距離等於半徑。");
            }

            // 線段太短時切點不超過線段一半，半徑自動縮小。
            RoadMeshBuilder.FilletPolyline(new[] { Vector2.zero, new Vector2(0f, 4f), new Vector2(4f, 4f) }, 50f, 10f, output);
            Assert.That((output[1] - new Vector2(0f, 2f)).magnitude, Is.LessThan(1e-4f));

            // 半徑 0 或直線：原樣複製。
            RoadMeshBuilder.FilletPolyline(points, 0f, 10f, output);
            Assert.That(output, Is.EqualTo(points));
            RoadMeshBuilder.FilletPolyline(new[] { Vector2.zero, Vector2.up, Vector2.up * 2f }, 5f, 10f, output);
            Assert.That(output.Count, Is.EqualTo(3));
        }

        [Test]
        public void JunctionFillet_RoundsBothInnerCornersOfTJunction()
        {
            // 東西向主路（寬 10），南北向支路從主路中線 (0, 0) 往北（寬 10）。
            var host = new List<Vector2> { new Vector2(-30f, 0f), new Vector2(30f, 0f) };
            var branch = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 30f) };
            var centerlines = new List<IReadOnlyList<Vector2>> { host, branch };
            var widths = new List<float> { 10f, 10f };
            foreach (var line in centerlines)
            {
                Append(line, 10f, 0f, 4f, 16);
            }

            Assert.That(IsCovered(new Vector2(6f, 6f)), Is.False, "補圓角前內角是空的。");
            var count = RoadMeshBuilder.AppendJunctionFillets(centerlines, widths, 4f, 10f, 0f, 4f,
                _vertices, _normals, _tangents, _uvs, _triangles);

            // 內角在 (±5, 5)，圓心在 (±9, 9)、半徑 4。
            Assert.That(count, Is.EqualTo(2), "支路兩側各一個圓角；主路兩端不在其他路上。");
            AssertAllTrianglesFaceUp();
            Assert.That(IsCovered(new Vector2(6f, 6f)), Is.True, "東側內角應被圓角覆蓋。");
            Assert.That(IsCovered(new Vector2(-6f, 6f)), Is.True, "西側內角應被圓角覆蓋。");
            Assert.That(IsCovered(new Vector2(8f, 8f)), Is.False, "圓弧外側不應被覆蓋。");
            Assert.That(IsCovered(new Vector2(-8f, 8f)), Is.False);
            Assert.That(IsCovered(new Vector2(6f, -6f)), Is.False, "主路另一側沒有支路，不補圓角。");

            // 每條路各自的圓角半徑：圓角由「接上去的那條路」決定。支路為 0 時不補，主路的半徑不影響。
            Assert.That(RoadMeshBuilder.AppendJunctionFillets(centerlines, widths, new List<float> { 4f, 0f }, 10f, 0f, 4f,
                _vertices, _normals, _tangents, _uvs, _triangles), Is.EqualTo(0));
            var before = _vertices.Count;
            Assert.That(RoadMeshBuilder.AppendJunctionFillets(centerlines, widths, new List<float> { 0f, 6f }, 10f, 0f, 4f,
                _vertices, _normals, _tangents, _uvs, _triangles), Is.EqualTo(2));
            Assert.That(_vertices.Count, Is.GreaterThan(before));
        }

        private bool Append(IReadOnlyList<Vector2> points, float width, float height, float tile, int segments)
        {
            return RoadMeshBuilder.AppendPolyline(points, width, height, tile, segments,
                _vertices, _normals, _tangents, _uvs, _triangles);
        }

        private void AssertAllTrianglesFaceUp()
        {
            for (var index = 0; index < _triangles.Count; index += 3)
            {
                var a = _vertices[_triangles[index]];
                var b = _vertices[_triangles[index + 1]];
                var c = _vertices[_triangles[index + 2]];
                Assert.That(Vector3.Cross(b - a, c - a).y, Is.GreaterThan(0f), $"第 {index / 3} 個三角形朝下。");
            }
        }

        private bool IsCovered(Vector2 point)
        {
            for (var index = 0; index < _triangles.Count; index += 3)
            {
                if (Contains(Flat(_vertices[_triangles[index]]), Flat(_vertices[_triangles[index + 1]]),
                        Flat(_vertices[_triangles[index + 2]]), point))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector2 Flat(Vector3 value) => new Vector2(value.x, value.z);

        private static bool Contains(Vector2 a, Vector2 b, Vector2 c, Vector2 p)
        {
            var d1 = Cross(b - a, p - a);
            var d2 = Cross(c - b, p - b);
            var d3 = Cross(a - c, p - c);
            var hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
            var hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNegative && hasPositive);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
