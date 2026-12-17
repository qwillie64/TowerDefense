using System.Collections.Generic;
using UnityEngine;

namespace CyberWizard.Gameplay.Level
{
    /// <summary>
    /// 純靜態工具：把道路中線（本地 XZ 折線）展開成朝上的平面網格。
    /// 每一段產生一個矩形；中間的轉折點再補一個半徑為半寬的圓盤，讓轉角沒有缺口。
    /// 兩端是平頭（不加圓盤），避免道路接到外牆時圓頭穿出牆外；
    /// 接到另一條路（T 字或 Y 字）時，把端點放在那條路的中線上，平頭的角會落在那條路的範圍內
    /// （前提是那條路不比這條路窄）。
    /// UV 一律取本地 XZ 除以貼圖尺寸（平面投影），所以重疊的部分貼圖完全一致，看不出接縫。
    /// 圓滑處理：<see cref="FilletPolyline"/> 先把中線轉折點換成圓弧；<see cref="AppendJunctionFillets"/>
    /// 在 T／Y 字路口的內角補凹圓角。
    /// </summary>
    public static class RoadMeshBuilder
    {
        private const float MinSegmentLength = 0.0001f;

        // 小於此角度（約 0.6°）的轉折視為直線，不做圓滑。
        private const float MinTurnRadians = 0.01f;

        // 道路端點離另一條路中線的距離小於此值時，視為接在那條路上。
        private const float JunctionTolerance = 0.5f;

        // 路口圓角沿被接道路邊緣補縫隙時的最大取樣數（約每 1 單位一點）。
        private const int MaxEdgeSamples = 32;

        // 路口圓角對齊彎曲邊緣的迭代次數。
        private const int ChordIterations = 4;

        // Unity 內建 Quad／Plane 的切線慣例：U 沿 +X、V 沿 +Z 時 w = -1。
        private static readonly Vector4 SurfaceTangent = new Vector4(1f, 0f, 0f, -1f);

        /// <summary>
        /// 把一條道路附加到網格緩衝區。少於兩個點、寬度或貼圖尺寸不大於 0 時不附加任何資料並回傳 false。
        /// </summary>
        /// <param name="points">道路中線（本地 XZ）。</param>
        /// <param name="width">路寬。</param>
        /// <param name="height">路面高度（本地 Y）。</param>
        /// <param name="textureTileSize">貼圖重複一次對應的距離。</param>
        /// <param name="joinSegments">圓盤的邊數，至少 3。</param>
        public static bool AppendPolyline(
            IReadOnlyList<Vector2> points,
            float width,
            float height,
            float textureTileSize,
            int joinSegments,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            return AppendPolyline(points, width, height, textureTileSize, joinSegments, false,
                vertices, normals, tangents, uvs, triangles);
        }

        /// <summary>
        /// 同上；squareJoins 為 true 時，中間轉折點改為直角（斜接）轉角：每段在轉折點延伸到兩條外緣的交點，
        /// 不補圓盤，所以轉角內外都是尖角。轉角大於 90° 時延伸量限制為兩倍半寬，外角會被截平。
        /// </summary>
        public static bool AppendPolyline(
            IReadOnlyList<Vector2> points,
            float width,
            float height,
            float textureTileSize,
            int joinSegments,
            bool squareJoins,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            if (points == null || points.Count < 2 || width <= 0f || textureTileSize <= 0f)
            {
                return false;
            }

            var halfWidth = width * 0.5f;
            var segments = Mathf.Max(3, joinSegments);

            for (var index = 0; index < points.Count - 1; index++)
            {
                var start = points[index];
                var end = points[index + 1];
                if (squareJoins)
                {
                    var direction = (end - start).normalized;
                    start -= direction * MiterExtension(points, index, halfWidth);
                    end += direction * MiterExtension(points, index + 1, halfWidth);
                }

                AppendSegment(start, end, halfWidth, height, textureTileSize,
                    vertices, normals, tangents, uvs, triangles);
            }

            if (!squareJoins)
            {
                for (var index = 1; index < points.Count - 1; index++)
                {
                    AppendDisc(points[index], halfWidth, segments, height, textureTileSize,
                        vertices, normals, tangents, uvs, triangles);
                }
            }

            return true;
        }

        /// <summary>直角轉角時，相鄰兩段在第 index 個點各需延伸的長度（半寬 × tan(轉角 / 2)）；端點為 0。</summary>
        private static float MiterExtension(IReadOnlyList<Vector2> points, int index, float halfWidth)
        {
            if (index <= 0 || index >= points.Count - 1)
            {
                return 0f;
            }

            var incoming = points[index] - points[index - 1];
            var outgoing = points[index + 1] - points[index];
            if (incoming.sqrMagnitude < MinSegmentLength * MinSegmentLength ||
                outgoing.sqrMagnitude < MinSegmentLength * MinSegmentLength)
            {
                return 0f;
            }

            var turn = Mathf.Acos(Mathf.Clamp(Vector2.Dot(incoming.normalized, outgoing.normalized), -1f, 1f));
            return Mathf.Min(halfWidth * Mathf.Tan(turn * 0.5f), halfWidth * 2f);
        }

        private static void AppendSegment(
            Vector2 start,
            Vector2 end,
            float halfWidth,
            float height,
            float tileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            var direction = end - start;
            var length = direction.magnitude;
            if (length < MinSegmentLength)
            {
                return;
            }

            direction /= length;
            // 俯視（X 右、Z 上）時逆時針轉 90°，指向道路左側。
            var left = new Vector2(-direction.y, direction.x) * halfWidth;
            var first = vertices.Count;
            AddVertex(start + left, height, tileSize, vertices, normals, tangents, uvs);
            AddVertex(end + left, height, tileSize, vertices, normals, tangents, uvs);
            AddVertex(end - left, height, tileSize, vertices, normals, tangents, uvs);
            AddVertex(start - left, height, tileSize, vertices, normals, tangents, uvs);

            // 從上方看為順時針，正面朝上。
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        private static void AppendDisc(
            Vector2 center,
            float radius,
            int segments,
            float height,
            float tileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            var centerIndex = vertices.Count;
            AddVertex(center, height, tileSize, vertices, normals, tangents, uvs);

            // 外接多邊形：邊的中點正好落在半寬上，與矩形邊緣齊平。
            var ringRadius = radius / Mathf.Cos(Mathf.PI / segments);
            for (var index = 0; index < segments; index++)
            {
                var angle = index * Mathf.PI * 2f / segments;
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ringRadius;
                AddVertex(center + offset, height, tileSize, vertices, normals, tangents, uvs);
            }

            for (var index = 0; index < segments; index++)
            {
                var current = centerIndex + 1 + index;
                var next = centerIndex + 1 + (index + 1) % segments;
                // 角度遞增為俯視逆時針，反過來排列才是順時針（正面朝上）。
                triangles.Add(centerIndex);
                triangles.Add(next);
                triangles.Add(current);
            }
        }

        /// <summary>
        /// 轉角圓滑：把折線中間的每個轉折點換成與前後兩段相切的圓弧（中線半徑 radius），兩端點不變。
        /// 切點離轉折點的距離不超過前後兩段長度的一半，避免相鄰圓弧重疊（此時實際半徑會變小）。
        /// 圓弧每 maxStepDegrees 度取一點。radius 不大於 0 或點少於 3 個時原樣複製。
        /// </summary>
        public static void FilletPolyline(
            IReadOnlyList<Vector2> points,
            float radius,
            float maxStepDegrees,
            List<Vector2> output)
        {
            output.Clear();
            if (points == null)
            {
                return;
            }

            if (points.Count < 3 || radius <= 0f)
            {
                for (var index = 0; index < points.Count; index++)
                {
                    output.Add(points[index]);
                }

                return;
            }

            var stepRadians = Mathf.Max(0.5f, maxStepDegrees) * Mathf.Deg2Rad;
            output.Add(points[0]);
            for (var index = 1; index < points.Count - 1; index++)
            {
                var previous = points[index - 1];
                var corner = points[index];
                var next = points[index + 1];
                var incoming = corner - previous;
                var outgoing = next - corner;
                var lengthIn = incoming.magnitude;
                var lengthOut = outgoing.magnitude;
                if (lengthIn < MinSegmentLength || lengthOut < MinSegmentLength)
                {
                    output.Add(corner);
                    continue;
                }

                incoming /= lengthIn;
                outgoing /= lengthOut;
                var turn = Mathf.Acos(Mathf.Clamp(Vector2.Dot(incoming, outgoing), -1f, 1f));
                if (turn < MinTurnRadians || turn > Mathf.PI - MinTurnRadians)
                {
                    output.Add(corner);
                    continue;
                }

                var halfTurnTangent = Mathf.Tan(turn * 0.5f);
                var tangentDistance = Mathf.Min(radius * halfTurnTangent, lengthIn * 0.5f, lengthOut * 0.5f);
                var arcRadius = tangentDistance / halfTurnTangent;

                // 左轉（俯視逆時針）時圓心在行進方向左側。
                var turnSign = Cross(incoming, outgoing) > 0f ? 1f : -1f;
                var start = corner - incoming * tangentDistance;
                var center = start + new Vector2(-incoming.y, incoming.x) * (turnSign * arcRadius);
                var startAngle = Mathf.Atan2(start.y - center.y, start.x - center.x);
                var steps = Mathf.Max(1, Mathf.CeilToInt(turn / stepRadians - 1e-4f));
                for (var step = 0; step <= steps; step++)
                {
                    var angle = startAngle + turnSign * turn * step / steps;
                    output.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * arcRadius);
                }
            }

            output.Add(points[points.Count - 1]);
        }

        /// <summary>
        /// 路口圓角：道路的端點落在另一條道路的中線上（T 字或 Y 字）時，在兩側的內角補一塊凹圓角，
        /// 圓弧同時與這條路的邊緣、被接的那條路的邊緣相切（半徑 radius）。
        /// 圓角受兩條路在該方向上的剩餘長度限制，不會延伸超過道路末端。回傳補上的圓角數量。
        /// centerlines 應使用已經轉角圓滑後的中線（與實際網格相同）。
        /// </summary>
        public static int AppendJunctionFillets(
            IReadOnlyList<IReadOnlyList<Vector2>> centerlines,
            IReadOnlyList<float> widths,
            float radius,
            float maxStepDegrees,
            float height,
            float textureTileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            if (centerlines == null || radius <= 0f)
            {
                return 0;
            }

            var radii = new float[centerlines.Count];
            for (var index = 0; index < radii.Length; index++)
            {
                radii[index] = radius;
            }

            return AppendJunctionFillets(centerlines, widths, radii, maxStepDegrees, height, textureTileSize,
                vertices, normals, tangents, uvs, triangles);
        }

        /// <summary>
        /// 同上，但每條路各自指定端點路口的圓角半徑（joinRadii[i] 用於第 i 條路的兩個端點；不大於 0 時不補）。
        /// </summary>
        public static int AppendJunctionFillets(
            IReadOnlyList<IReadOnlyList<Vector2>> centerlines,
            IReadOnlyList<float> widths,
            IReadOnlyList<float> joinRadii,
            float maxStepDegrees,
            float height,
            float textureTileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            if (centerlines == null || widths == null || joinRadii == null || textureTileSize <= 0f)
            {
                return 0;
            }

            var count = 0;
            for (var road = 0; road < centerlines.Count; road++)
            {
                var points = centerlines[road];
                var radius = joinRadii[road];
                if (points == null || points.Count < 2 || widths[road] <= 0f || radius <= 0f)
                {
                    continue;
                }

                for (var end = 0; end < 2; end++)
                {
                    var tip = end == 0 ? points[0] : points[points.Count - 1];
                    var inward = end == 0 ? points[1] - points[0] : points[points.Count - 2] - points[points.Count - 1];
                    if (inward.sqrMagnitude < MinSegmentLength * MinSegmentLength)
                    {
                        continue;
                    }

                    inward.Normalize();
                    var host = FindHostRoad(centerlines, widths, road, tip);
                    if (host < 0)
                    {
                        continue;
                    }

                    var joinLength = PolylineLength(points);
                    for (var side = -1; side <= 1; side += 2)
                    {
                        if (TryAppendJunctionFillet(
                                tip, inward, side, widths[road] * 0.5f, joinLength,
                                centerlines[host], widths[host] * 0.5f,
                                radius, maxStepDegrees, height, textureTileSize,
                                vertices, normals, tangents, uvs, triangles))
                        {
                            count++;
                        }
                    }
                }
            }

            return count;
        }

        private static int FindHostRoad(
            IReadOnlyList<IReadOnlyList<Vector2>> centerlines,
            IReadOnlyList<float> widths,
            int self,
            Vector2 tip)
        {
            var best = -1;
            var bestDistance = JunctionTolerance;
            for (var road = 0; road < centerlines.Count; road++)
            {
                if (road == self || centerlines[road] == null || centerlines[road].Count < 2 || widths[road] <= 0f)
                {
                    continue;
                }

                // 只認「接在另一條路中段」：落在對方端點上（例如兩條路首尾相接）不是 T／Y 字路口。
                var distance = DistanceToPolyline(centerlines[road], tip, out var arcPosition);
                var length = PolylineLength(centerlines[road]);
                if (arcPosition <= JunctionTolerance || arcPosition >= length - JunctionTolerance)
                {
                    continue;
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = road;
                }
            }

            return best;
        }

        private static bool TryAppendJunctionFillet(
            Vector2 tip,
            Vector2 inward,
            int side,
            float joinHalfWidth,
            float joinLength,
            IReadOnlyList<Vector2> host,
            float hostHalfWidth,
            float radius,
            float maxStepDegrees,
            float height,
            float tileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs,
            List<int> triangles)
        {
            // 這條路在 side 側的邊緣直線：edgeStart + inward * t。
            var sideNormal = new Vector2(-inward.y, inward.x) * side;
            var edgeStart = tip + sideNormal * joinHalfWidth;
            var searchLimit = (hostHalfWidth + joinHalfWidth) * 3f;
            if (!TryFindHostExit(edgeStart, inward, host, hostHalfWidth, -searchLimit, searchLimit,
                    out var exitDistance, out var hostTangent, out var hostArcPosition))
            {
                return false;
            }

            // 角點：邊緣離開被接道路的位置。v 沿被接道路的邊緣、背離這條路。
            var corner = edgeStart + inward * exitDistance;
            var alongHost = Vector2.Dot(hostTangent, sideNormal) >= 0f ? hostTangent : -hostTangent;
            if (Vector2.Dot(alongHost, sideNormal) < 0.05f)
            {
                return false;
            }

            var hostLength = PolylineLength(host);
            var hostAvailable = Vector2.Dot(alongHost, hostTangent) > 0f ? hostLength - hostArcPosition : hostArcPosition;
            var joinAvailable = joinLength - exitDistance;

            // 被接道路邊緣是彎的時，角點處的切線會偏離實際邊緣。改用「角點 → 實際邊緣上對應點」的弦方向重算，
            // 讓圓弧終點落在實際邊緣上（迭代幾次即收斂；邊緣是直線時第一次就不變）。
            float opening = 0f, halfOpeningTangent = 0f, tangentDistance = 0f;
            for (var iteration = 0; iteration < ChordIterations; iteration++)
            {
                opening = Mathf.Acos(Mathf.Clamp(Vector2.Dot(inward, alongHost), -1f, 1f));
                if (opening < MinTurnRadians || opening > Mathf.PI - MinTurnRadians)
                {
                    return false;
                }

                halfOpeningTangent = Mathf.Tan(opening * 0.5f);
                tangentDistance = Mathf.Min(radius / halfOpeningTangent, hostAvailable * 0.9f, joinAvailable * 0.5f);
                if (tangentDistance < 0.01f)
                {
                    return false;
                }

                var guess = corner + alongHost * tangentDistance;
                var edgePoint = HostEdgePoint(host, hostHalfWidth, guess);
                var chord = edgePoint - corner;
                if (chord.sqrMagnitude < 1e-6f || Vector2.Dot(chord, sideNormal) <= 0f)
                {
                    break;
                }

                chord.Normalize();
                if (Vector2.Dot(chord, alongHost) > 0.99999f)
                {
                    break;
                }

                alongHost = chord;
            }

            // 以最後確定的方向重算一次（迴圈可能在更新方向後結束）。
            opening = Mathf.Acos(Mathf.Clamp(Vector2.Dot(inward, alongHost), -1f, 1f));
            if (opening < MinTurnRadians || opening > Mathf.PI - MinTurnRadians)
            {
                return false;
            }

            halfOpeningTangent = Mathf.Tan(opening * 0.5f);
            tangentDistance = Mathf.Min(radius / halfOpeningTangent, hostAvailable * 0.9f, joinAvailable * 0.5f);
            if (tangentDistance < 0.01f)
            {
                return false;
            }

            var arcRadius = tangentDistance * halfOpeningTangent;
            var onJoin = corner + inward * tangentDistance;
            var onHost = corner + alongHost * tangentDistance;
            var bisector = (inward + alongHost).normalized;
            var center = corner + bisector * (arcRadius / Mathf.Sin(opening * 0.5f));
            var startAngle = Mathf.Atan2(onJoin.y - center.y, onJoin.x - center.x);
            var endAngle = Mathf.Atan2(onHost.y - center.y, onHost.x - center.x);
            var sweep = Mathf.DeltaAngle(startAngle * Mathf.Rad2Deg, endAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            var steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(sweep) / (Mathf.Max(0.5f, maxStepDegrees) * Mathf.Deg2Rad) - 1e-4f));

            // 以角點為中心的扇形：角點、沿圓弧的點。區域由兩條邊緣與圓弧圍成。
            var cornerIndex = vertices.Count;
            AddVertex(corner, height, tileSize, vertices, normals, tangents, uvs);
            for (var step = 0; step <= steps; step++)
            {
                var angle = startAngle + sweep * step / steps;
                AddVertex(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * arcRadius,
                    height, tileSize, vertices, normals, tangents, uvs);
            }

            for (var step = 0; step < steps; step++)
            {
                AddUpwardTriangle(vertices, triangles, cornerIndex, cornerIndex + 1 + step, cornerIndex + 2 + step);
            }

            // 被接道路在角點與切點之間是彎的（例如接在轉角圓弧上）時，直線 corner→onHost 與實際邊緣之間會有縫隙。
            // 沿被接道路的實際邊緣取樣，以角點為中心補上這塊區域；邊緣是直線時這些三角形面積為 0，會被略過。
            DistanceToPolyline(host, onHost, out var onHostArcPosition);
            var edgeSamples = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(onHostArcPosition - hostArcPosition)), 1, MaxEdgeSamples);
            var previousIndex = -1;
            for (var sample = 0; sample <= edgeSamples; sample++)
            {
                var position = Mathf.Lerp(hostArcPosition, onHostArcPosition, (float)sample / edgeSamples);
                PointOnPolyline(host, position, out var centerPoint, out var direction);
                var edgeNormal = new Vector2(-direction.y, direction.x);
                if (Vector2.Dot(edgeNormal, onHost - centerPoint) < 0f)
                {
                    edgeNormal = -edgeNormal;
                }

                var index = vertices.Count;
                AddVertex(centerPoint + edgeNormal * hostHalfWidth, height, tileSize, vertices, normals, tangents, uvs);
                if (previousIndex >= 0)
                {
                    AddUpwardTriangle(vertices, triangles, cornerIndex, previousIndex, index);
                }

                previousIndex = index;
            }

            var lastArcIndex = cornerIndex + 1 + steps;
            AddUpwardTriangle(vertices, triangles, cornerIndex, previousIndex, lastArcIndex);
            return true;
        }

        /// <summary>被接道路靠近 point 那一側的邊緣上，與 point 最接近的中線位置所對應的邊緣點。</summary>
        private static Vector2 HostEdgePoint(IReadOnlyList<Vector2> host, float halfWidth, Vector2 point)
        {
            DistanceToPolyline(host, point, out var arcPosition);
            PointOnPolyline(host, arcPosition, out var centerPoint, out var direction);
            var normal = new Vector2(-direction.y, direction.x);
            if (Vector2.Dot(normal, point - centerPoint) < 0f)
            {
                normal = -normal;
            }

            return centerPoint + normal * halfWidth;
        }

        /// <summary>折線上沿中線距離 arcPosition 處的點與前進方向（超出範圍時取端點）。</summary>
        private static void PointOnPolyline(IReadOnlyList<Vector2> points, float arcPosition, out Vector2 point, out Vector2 direction)
        {
            var travelled = 0f;
            point = points[0];
            direction = Vector2.right;
            for (var index = 0; index < points.Count - 1; index++)
            {
                var segment = points[index + 1] - points[index];
                var length = segment.magnitude;
                if (length < MinSegmentLength)
                {
                    continue;
                }

                direction = segment / length;
                if (arcPosition <= travelled + length || index == points.Count - 2)
                {
                    point = points[index] + direction * Mathf.Clamp(arcPosition - travelled, 0f, length);
                    return;
                }

                travelled += length;
            }
        }

        /// <summary>
        /// 沿直線 origin + direction * t 找出最後一次離開被接道路（矩形段與中間轉折點圓盤的聯集）的位置。
        /// 只考慮 t 在 [minT, maxT] 範圍內。tangent 是離開處被接道路邊緣的方向，arcPosition 是該處沿中線的距離。
        /// </summary>
        private static bool TryFindHostExit(
            Vector2 origin,
            Vector2 direction,
            IReadOnlyList<Vector2> host,
            float halfWidth,
            float minT,
            float maxT,
            out float exitT,
            out Vector2 tangent,
            out float arcPosition)
        {
            exitT = float.NegativeInfinity;
            tangent = Vector2.zero;
            arcPosition = 0f;
            var travelled = 0f;
            for (var index = 0; index < host.Count - 1; index++)
            {
                var a = host[index];
                var segment = host[index + 1] - a;
                var length = segment.magnitude;
                if (length < MinSegmentLength)
                {
                    continue;
                }

                var along = segment / length;
                var normal = new Vector2(-along.y, along.x);
                var denominator = Vector2.Dot(direction, normal);
                if (Mathf.Abs(denominator) > 1e-6f)
                {
                    for (var sign = -1; sign <= 1; sign += 2)
                    {
                        var t = (sign * halfWidth - Vector2.Dot(origin - a, normal)) / denominator;
                        var projection = Vector2.Dot(origin + direction * t - a, along);
                        if (projection >= -1e-4f && projection <= length + 1e-4f)
                        {
                            Consider(t, along, travelled + projection, ref exitT, ref tangent, ref arcPosition);
                        }
                    }
                }

                if (index > 0)
                {
                    // 中間轉折點的圓盤（與 AppendPolyline 相同，半徑為半寬）。
                    var offset = origin - a;
                    var b = Vector2.Dot(offset, direction);
                    var discriminant = b * b - (offset.sqrMagnitude - halfWidth * halfWidth);
                    if (discriminant >= 0f)
                    {
                        var root = Mathf.Sqrt(discriminant);
                        for (var sign = -1; sign <= 1; sign += 2)
                        {
                            var t = -b + sign * root;
                            var radial = origin + direction * t - a;
                            var discTangent = new Vector2(-radial.y, radial.x).normalized;
                            // 與中線前進方向一致，供判斷圓角沿被接道路往哪一端延伸。
                            if (Vector2.Dot(discTangent, along) < 0f)
                            {
                                discTangent = -discTangent;
                            }

                            Consider(t, discTangent, travelled, ref exitT, ref tangent, ref arcPosition);
                        }
                    }
                }

                travelled += length;
            }

            return !float.IsNegativeInfinity(exitT);

            void Consider(float t, Vector2 edgeTangent, float position, ref float bestT, ref Vector2 bestTangent, ref float bestPosition)
            {
                if (t < minT || t > maxT || t <= bestT)
                {
                    return;
                }

                // 落在聯集內部（被其他段或圓盤蓋住）的交點不是真正的邊界。
                if (IsInsideRoad(host, halfWidth, origin + direction * t, 1e-3f))
                {
                    return;
                }

                bestT = t;
                bestTangent = edgeTangent;
                bestPosition = position;
            }
        }

        private static bool IsInsideRoad(IReadOnlyList<Vector2> points, float halfWidth, Vector2 point, float epsilon)
        {
            var limit = halfWidth - epsilon;
            for (var index = 0; index < points.Count - 1; index++)
            {
                var a = points[index];
                var segment = points[index + 1] - a;
                var length = segment.magnitude;
                if (length < MinSegmentLength)
                {
                    continue;
                }

                var along = segment / length;
                var offset = point - a;
                var projection = Vector2.Dot(offset, along);
                if (projection > epsilon && projection < length - epsilon &&
                    Mathf.Abs(Cross(along, offset)) < limit)
                {
                    return true;
                }

                if (index > 0 && offset.magnitude < limit)
                {
                    return true;
                }
            }

            return false;
        }

        private static float DistanceToPolyline(IReadOnlyList<Vector2> points, Vector2 point, out float arcPosition)
        {
            var best = float.MaxValue;
            arcPosition = 0f;
            var travelled = 0f;
            for (var index = 0; index < points.Count - 1; index++)
            {
                var a = points[index];
                var segment = points[index + 1] - a;
                var length = segment.magnitude;
                var projection = length < MinSegmentLength ? 0f : Mathf.Clamp(Vector2.Dot(point - a, segment / length), 0f, length);
                var closest = length < MinSegmentLength ? a : a + segment / length * projection;
                var distance = (point - closest).magnitude;
                if (distance < best)
                {
                    best = distance;
                    arcPosition = travelled + projection;
                }

                travelled += length;
            }

            return best;
        }

        private static float PolylineLength(IReadOnlyList<Vector2> points)
        {
            var total = 0f;
            for (var index = 0; index < points.Count - 1; index++)
            {
                total += (points[index + 1] - points[index]).magnitude;
            }

            return total;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static void AddUpwardTriangle(List<Vector3> vertices, List<int> triangles, int a, int b, int c)
        {
            // Unity 以 Cross(b - a, c - a) 的方向為正面；朝下時交換兩個頂點。
            var up = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).y;
            if (Mathf.Abs(up) < 1e-8f)
            {
                return;
            }

            triangles.Add(a);
            triangles.Add(up > 0f ? b : c);
            triangles.Add(up > 0f ? c : b);
        }

        private static void AddVertex(
            Vector2 position,
            float height,
            float tileSize,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uvs)
        {
            vertices.Add(new Vector3(position.x, height, position.y));
            normals.Add(Vector3.up);
            tangents.Add(SurfaceTangent);
            uvs.Add(position / tileSize);
        }
    }
}
