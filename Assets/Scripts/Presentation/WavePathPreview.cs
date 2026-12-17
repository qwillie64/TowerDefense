using System.Collections.Generic;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.Waves;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 地面路標：沿梯隊的路線（出生點 → 各路徑點）貼地顯示一串發光箭頭，箭頭會沿前進方向循環流動、跟著坡度傾斜，
    /// 並在顯示範圍的頭尾逐漸放大出現、縮小消失。
    /// 顯示時機（2026-11-29 起）：
    /// - 預告：下一波尚未開始，且目前沒有梯隊正在生成時，顯示下一波各梯隊的路線（第一波在關卡開始前就顯示）。
    /// - 行進中：路線上還有存活的敵人時持續顯示。
    /// 永遠只顯示尚未行進到的路段：以該路線上最前面的敵人沿路線的行進距離為起點，敵人走過的路段不顯示。
    /// 透明度與剩餘路徑長度成反比：alpha = minAlpha × 路線總長 ÷ 剩餘長度，限制在 minAlpha～maxAlpha
    /// （整條路線都還沒走時為 minAlpha，越接近終點越不透明）。排程中止（失敗）後不再預告。
    /// 同一條路線只建立一個網格，多個梯隊走同一條路線時共用；只有顯示中的路線每幀更新網格。
    /// 發光效果：執行時把材質的 Base Color 的 RGB 乘上 <see cref="glowIntensity"/> 成為 HDR 顏色，
    /// 再由場景中的 Bloom 後製（Volume）擴散成光暈。透明度由本元件依剩餘路徑計算，不使用材質的透明度。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WavePathPreview : MonoBehaviour
    {
        private sealed class RouteStrip
        {
            public GameObject GameObject;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public readonly List<Vector3> LocalPoints = new List<Vector3>();
            public readonly List<float> Cumulative = new List<float>();
            public float TotalLength;
            public float Progress;
            public bool HasEnemies;
            public float AppliedAlpha = -1f;
        }

        [SerializeField] private WaveDirector waveDirector;
        [SerializeField] private EnemySpawner enemySpawner;
        [SerializeField, Tooltip("箭頭材質（URP Unlit 半透明）。色相取自其 Base Color；透明度由剩餘路徑長度決定。")]
        private Material arrowMaterial;

        [SerializeField, Min(0f), Tooltip("發光強度：Base Color 的 RGB 乘上此值。結果大於 Bloom 門檻（目前 1）的部分才會發光；1 表示不加亮。暫定值。")]
        private float glowIntensity = 4f;

        [Header("透明度（與剩餘路徑長度成反比）")]
        [SerializeField, Range(0f, 1f), Tooltip("剩餘路徑最長（整條路線）時的透明度（alpha）。")]
        private float minAlpha = 0.2f;

        [SerializeField, Range(0f, 1f), Tooltip("透明度上限：剩餘路徑越短越不透明，最多到此值。")]
        private float maxAlpha = 0.5f;

        [Header("箭頭外形（暫定值）")]
        [SerializeField, Min(0.5f)] private float spacing = 3.5f;
        [SerializeField, Min(0.1f)] private float width = 3.2f;
        [SerializeField, Min(0.1f)] private float length = 1.6f;
        [SerializeField, Min(0.05f)] private float thickness = 0.7f;
        [SerializeField, Min(0f), Tooltip("箭頭高於路徑點（路面）的距離。")] private float lift = 0.12f;

        [SerializeField, Tooltip("箭頭沿路線的上下坡傾斜；關閉時水平平放。")]
        private bool followSlope = true;

        [SerializeField, Min(0f), Tooltip("顯示範圍頭尾的淡入淡出距離：箭頭離起點或終點小於此距離時逐漸縮小。0 表示不縮放。暫定值。")]
        private float fadeDistance = 3.5f;

        [Header("流動動畫（暫定值）")]
        [SerializeField, Min(0f), Tooltip("箭頭沿路線前進的速度（單位／秒）；0 表示箭頭靜止。")]
        private float flowSpeed = 3f;

        [Header("敵人行進距離（暫定值）")]
        [SerializeField, Min(1f), Tooltip("每幀把敵人投影到路線上時，只在上次位置往前這段距離內尋找，避免跳到路線上其他靠近的路段。")]
        private float progressSearchAhead = 20f;

        private const float ProgressSearchBehind = 5f;

        private readonly Dictionary<string, RouteStrip> _strips = new Dictionary<string, RouteStrip>();
        private readonly HashSet<string> _previewKeys = new HashSet<string>();
        private Dictionary<EnemyAgent, float> _enemyProgress = new Dictionary<EnemyAgent, float>();
        private Dictionary<EnemyAgent, float> _enemyProgressNext = new Dictionary<EnemyAgent, float>();
        private readonly List<Vector3> _trimmed = new List<Vector3>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<int> _triangles = new List<int>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _propertyBlock;
        private string _shownWaveId;
        private bool _initialized;

        /// <summary>目前預告的波次 ID；沒有預告時為 null（行進中的路線仍可能顯示）。</summary>
        public string ShownWaveId => _shownWaveId;

        /// <summary>目前的流動偏移量（單位），以箭頭間距為週期循環。</summary>
        public float FlowOffset => flowSpeed > 0f ? Mathf.Repeat(Time.time * flowSpeed, spacing) : 0f;

        /// <summary>箭頭顏色的 RGB：材質 Base Color 的 RGB 乘上發光強度（透明度另由剩餘路徑決定，此處沿用材質值）。</summary>
        public Color GlowColor
        {
            get
            {
                var baseColor = arrowMaterial != null ? arrowMaterial.GetColor(BaseColorId) : Color.red;
                return new Color(
                    baseColor.r * glowIntensity,
                    baseColor.g * glowIntensity,
                    baseColor.b * glowIntensity,
                    baseColor.a);
            }
        }

        public float MinAlpha => minAlpha;
        public float MaxAlpha => maxAlpha;

        /// <summary>指定路線（出生點 + 路線 ID）的箭頭目前是否顯示。</summary>
        public bool IsRouteVisible(string spawnPointId, string pathId)
        {
            return _strips.TryGetValue(MakeKey(spawnPointId, pathId), out var strip) &&
                   strip != null && strip.GameObject.activeSelf;
        }

        /// <summary>
        /// 指定路線目前的顯示狀態：最前面敵人的行進距離、路線總長與箭頭透明度。路線尚未建立時回傳 false。
        /// </summary>
        public bool TryGetRouteState(string spawnPointId, string pathId, out float progress, out float totalLength, out float alpha)
        {
            progress = totalLength = alpha = 0f;
            if (!_strips.TryGetValue(MakeKey(spawnPointId, pathId), out var strip) || strip == null)
            {
                return false;
            }

            progress = strip.Progress;
            totalLength = strip.TotalLength;
            alpha = ComputeAlpha(strip);
            return true;
        }

        /// <summary>目前顯示中的路線數量。</summary>
        public int VisibleRouteCount
        {
            get
            {
                var count = 0;
                foreach (var strip in _strips.Values)
                {
                    if (strip != null && strip.GameObject.activeSelf)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// 剩餘路徑的透明度：minAlpha × 總長 ÷ 剩餘長度（與剩餘長度成反比），限制在 minAlpha～maxAlpha。
        /// </summary>
        public static float AlphaForRemaining(float remaining, float totalLength, float minAlpha, float maxAlpha)
        {
            if (totalLength <= 0f)
            {
                return maxAlpha;
            }

            var low = Mathf.Min(minAlpha, maxAlpha);
            var high = Mathf.Max(minAlpha, maxAlpha);
            if (remaining <= 0.0001f)
            {
                return high;
            }

            return Mathf.Clamp(low * totalLength / remaining, low, high);
        }

        private void Start()
        {
            if (waveDirector == null || enemySpawner == null)
            {
                Debug.LogError("WavePathPreview 缺少 WaveDirector 或 EnemySpawner，不會顯示路線箭頭。", this);
                enabled = false;
                return;
            }

            if (arrowMaterial == null)
            {
                Debug.LogWarning("WavePathPreview 沒有設定箭頭材質。", this);
            }

            _initialized = true;
            Refresh();
        }

        private void LateUpdate()
        {
            if (_initialized)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            UpdatePreviewKeys();
            UpdateEnemyProgress();

            var offset = FlowOffset;
            foreach (var pair in _strips)
            {
                var strip = pair.Value;
                if (strip == null)
                {
                    continue;
                }

                var visible = strip.HasEnemies || _previewKeys.Contains(pair.Key);
                if (strip.GameObject.activeSelf != visible)
                {
                    strip.GameObject.SetActive(visible);
                }

                if (visible)
                {
                    RebuildMesh(strip, offset);
                    ApplyAlpha(strip);
                }
            }
        }

        /// <summary>預告：下一波尚未開始、目前沒有梯隊正在生成時，下一波各梯隊的路線。</summary>
        private void UpdatePreviewKeys()
        {
            _previewKeys.Clear();
            var show = waveDirector.TryGetUpcomingWave(out var wave) && waveDirector.PendingSpawnCount == 0;
            _shownWaveId = show ? wave.waveId : null;
            if (!show || wave.enemies == null)
            {
                return;
            }

            for (var index = 0; index < wave.enemies.Length; index++)
            {
                var entry = wave.enemies[index];
                if (GetOrBuildStrip(entry.spawnPointId, entry.pathId) != null)
                {
                    _previewKeys.Add(MakeKey(entry.spawnPointId, entry.pathId));
                }
            }
        }

        /// <summary>
        /// 把每個存活的敵人投影到自己的路線上，取得沿路線的行進距離（只增不減）；每條路線取最前面的敵人。
        /// </summary>
        private void UpdateEnemyProgress()
        {
            foreach (var strip in _strips.Values)
            {
                if (strip != null)
                {
                    strip.HasEnemies = false;
                    strip.Progress = 0f;
                }
            }

            _enemyProgressNext.Clear();
            foreach (var enemy in waveDirector.AliveEnemies)
            {
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                var strip = GetOrBuildStrip(enemy.SpawnPointId, enemy.PathId);
                if (strip == null)
                {
                    continue;
                }

                _enemyProgress.TryGetValue(enemy, out var previous);
                var progress = ProjectOntoRoute(strip, enemy.transform.position, previous);
                _enemyProgressNext[enemy] = progress;
                strip.Progress = strip.HasEnemies ? Mathf.Max(strip.Progress, progress) : progress;
                strip.HasEnemies = true;
            }

            // 交換兩個字典：離場的敵人自然被移除，不需每幀配置新字典。
            (_enemyProgress, _enemyProgressNext) = (_enemyProgressNext, _enemyProgress);
        }

        /// <summary>
        /// 世界座標的點投影到路線上（只比較水平位置），回傳沿路線的水平距離。
        /// 只在 previous 前後一段範圍內尋找，且結果不小於 previous（敵人被推開或繞路時不會倒退）。
        /// </summary>
        private float ProjectOntoRoute(RouteStrip strip, Vector3 worldPosition, float previous)
        {
            var local = strip.GameObject.transform.InverseTransformPoint(worldPosition);
            var point = new Vector2(local.x, local.z);
            var minDistance = previous - ProgressSearchBehind;
            var maxDistance = previous + progressSearchAhead;
            var best = previous;
            var bestSqr = float.MaxValue;
            for (var index = 1; index < strip.LocalPoints.Count; index++)
            {
                var segmentStart = strip.Cumulative[index - 1];
                var segmentEnd = strip.Cumulative[index];
                if (segmentEnd < minDistance || segmentStart > maxDistance || segmentEnd - segmentStart < 0.0001f)
                {
                    continue;
                }

                var a = new Vector2(strip.LocalPoints[index - 1].x, strip.LocalPoints[index - 1].z);
                var b = new Vector2(strip.LocalPoints[index].x, strip.LocalPoints[index].z);
                var ab = b - a;
                var t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
                var distance = Mathf.Clamp(segmentStart + t * (segmentEnd - segmentStart), minDistance, maxDistance);
                var sqr = (a + ab * t - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = distance;
                }
            }

            return Mathf.Clamp(Mathf.Max(previous, best), 0f, strip.TotalLength);
        }

        private RouteStrip GetOrBuildStrip(string spawnPointId, string pathId)
        {
            var key = MakeKey(spawnPointId, pathId);
            if (_strips.TryGetValue(key, out var existing))
            {
                return existing;
            }

            RouteStrip strip = null;
            if (enemySpawner.TryGetRoutePoints(spawnPointId, pathId, _vertices))
            {
                strip = new RouteStrip
                {
                    GameObject = new GameObject($"Path Arrows ({key})"),
                    Mesh = new Mesh { name = $"PathArrows_{key}" }
                };
                strip.GameObject.transform.SetParent(transform, false);
                strip.Mesh.MarkDynamic();

                // 網格頂點使用本物件的本地座標；同時記錄每個路徑點的累計水平距離。
                for (var index = 0; index < _vertices.Count; index++)
                {
                    var local = strip.GameObject.transform.InverseTransformPoint(_vertices[index]);
                    if (index > 0)
                    {
                        var previous = strip.LocalPoints[index - 1];
                        strip.TotalLength += new Vector2(local.x - previous.x, local.z - previous.z).magnitude;
                    }

                    strip.LocalPoints.Add(local);
                    strip.Cumulative.Add(strip.TotalLength);
                }

                strip.GameObject.AddComponent<MeshFilter>().sharedMesh = strip.Mesh;
                strip.Renderer = strip.GameObject.AddComponent<MeshRenderer>();
                strip.Renderer.sharedMaterial = arrowMaterial;
                strip.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                strip.Renderer.receiveShadows = false;
                strip.GameObject.SetActive(false);
            }
            else
            {
                Debug.LogWarning($"WavePathPreview 找不到路線：出生點 {spawnPointId}、路線 {pathId}。", this);
            }

            _strips[key] = strip;
            return strip;
        }

        private float ComputeAlpha(RouteStrip strip)
        {
            return AlphaForRemaining(strip.TotalLength - strip.Progress, strip.TotalLength, minAlpha, maxAlpha);
        }

        private void ApplyAlpha(RouteStrip strip)
        {
            var alpha = ComputeAlpha(strip);
            if (Mathf.Abs(alpha - strip.AppliedAlpha) < 0.002f)
            {
                return;
            }

            strip.AppliedAlpha = alpha;
            var color = GlowColor;
            color.a = alpha;
            _propertyBlock ??= new MaterialPropertyBlock();
            _propertyBlock.SetColor(BaseColorId, color);
            strip.Renderer.SetPropertyBlock(_propertyBlock);
        }

        /// <summary>只用尚未行進到的路段（從 Progress 到終點）重建箭頭網格。</summary>
        private void RebuildMesh(RouteStrip strip, float offset)
        {
            BuildRemainingPolyline(strip, _trimmed);
            var settings = new ChevronStrip.Settings
            {
                Spacing = spacing,
                Width = width,
                Length = length,
                Thickness = thickness,
                Lift = lift,
                // 起點跟著敵人移動時，偏移量扣掉行進距離，箭頭仍固定在原本的路面位置上流動，不會跟著跳動。
                Offset = offset - strip.Progress,
                FadeDistance = fadeDistance,
                FollowSlope = followSlope
            };
            ChevronStrip.Build(_trimmed, settings, _vertices, _triangles);

            _normals.Clear();
            for (var index = 0; index < _vertices.Count; index++)
            {
                _normals.Add(Vector3.up);
            }

            // 箭頭數量每幀可能增減，先清空避免三角形索引超出頂點範圍。
            strip.Mesh.Clear();
            strip.Mesh.SetVertices(_vertices);
            strip.Mesh.SetNormals(_normals);
            strip.Mesh.SetTriangles(_triangles, 0);
            strip.Mesh.RecalculateBounds();
        }

        private static void BuildRemainingPolyline(RouteStrip strip, List<Vector3> output)
        {
            output.Clear();
            var points = strip.LocalPoints;
            if (strip.Progress <= 0f)
            {
                output.AddRange(points);
                return;
            }

            for (var index = 1; index < points.Count; index++)
            {
                var segmentEnd = strip.Cumulative[index];
                if (segmentEnd <= strip.Progress)
                {
                    continue;
                }

                if (output.Count == 0)
                {
                    var segmentStart = strip.Cumulative[index - 1];
                    var t = segmentEnd - segmentStart > 0.0001f ? (strip.Progress - segmentStart) / (segmentEnd - segmentStart) : 0f;
                    output.Add(Vector3.Lerp(points[index - 1], points[index], t));
                }

                output.Add(points[index]);
            }
        }

        private static string MakeKey(string spawnPointId, string pathId) => $"{spawnPointId}|{pathId}";

        private void OnDestroy()
        {
            foreach (var strip in _strips.Values)
            {
                if (strip != null && strip.Mesh != null)
                {
                    Destroy(strip.Mesh);
                }
            }
        }
    }
}
