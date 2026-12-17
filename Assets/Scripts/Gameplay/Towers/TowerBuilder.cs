using System;
using CyberWizard.Gameplay.Enemies;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Gameplay.Resources;
using CyberWizard.Infrastructure;
using CyberWizard.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Gameplay.Towers
{
    public enum BuildPlacementResult
    {
        Valid,
        NoSurface,
        OnRoad,
        TooFar,
        Blocked,
        Uneven,
        NotEnoughEnergy
    }

    /// <summary>
    /// 玩家建塔：按 B 進入／離開建塔模式，準心指向的地面顯示半透明預覽（綠色可建、紅色不可建）與射程圈，
    /// 按滑鼠左鍵建造（扣除 buildCost 能量），右鍵或再按 B 取消；建造成功後離開建塔模式。
    /// 建塔模式期間停用玩家的左鍵攻擊。
    /// 可建造的位置（<see cref="EvaluatePlacement"/>）：
    /// - 塔的整個底座都落在「街區地面」（buildableSurfaces，例如上層地面與防區平台）上，不在道路上（含 roadClearance 間距）；
    /// - 與玩家的水平距離不超過 maxBuildDistance；
    /// - 底座範圍內地面高低差不超過 maxHeightDifference（避免跨在平台邊緣或斜坡上）；
    /// - 塔的體積不與其他碰撞體（建築、塔、鍋爐、蒸汽閥、玩家）重疊。
    /// 新塔由場景中停用的範本塔（towerTemplate）複製：範本應設定為一開始就已修復、並有初始鉚釘，
    /// 之後與固定塔相同，需要玩家裝填鉚釘，可升級、可鑲嵌寶石。新塔會加入 TowerUpgradeInteractor 的清單。
    /// 尚未開放時（<see cref="BuildLocked"/>，由關卡流程控制）無法進入建塔模式。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TowerBuilder : MonoBehaviour
    {
        [SerializeField] private PrototypePlayerController player;
        [SerializeField] private ResourceWallet wallet;
        [SerializeField, Tooltip("新塔加入它的清單，玩家才能裝填、升級與鑲嵌寶石。")] private TowerUpgradeInteractor towerInteractor;

        [SerializeField, Tooltip("視角 Raycast 的來源攝影機；未設定時使用 Camera.main。")]
        private Camera viewCamera;

        [Header("新塔")]
        [SerializeField, Tooltip("場景中停用的範本塔，建造時複製它。")]
        private FixedTowerCombat towerTemplate;

        [SerializeField, Tooltip("新塔的父物件；未設定時使用範本的父物件。")]
        private Transform builtTowersParent;

        [SerializeField, Tooltip("第一座新塔的塔號，之後依序加一。")]
        private int firstTowerNumber = 10;

        [Header("規則（暫定值）")]
        [SerializeField, Min(0), Tooltip("建造一座塔消耗的能量。")]
        private int buildCost = 300;

        [SerializeField, Min(1f), Tooltip("建造位置與玩家的最大水平距離。")]
        private float maxBuildDistance = 15f;

        [SerializeField, Tooltip("街區地面：塔的底座必須完全落在這些碰撞體上。")]
        private Collider[] buildableSurfaces = Array.Empty<Collider>();

        [SerializeField, Tooltip("道路：塔的底座不可壓到道路。")]
        private RoadNetwork roads;

        [SerializeField, Min(0f), Tooltip("底座與道路邊緣至少保留的距離。")]
        private float roadClearance = 0.5f;

        [SerializeField, Min(0.1f), Tooltip("底座範圍內地面的最大高低差。")]
        private float maxHeightDifference = 1.5f;

        [SerializeField, Min(1f), Tooltip("準心 Raycast 的最大距離（從攝影機算起）。")]
        private float aimRayDistance = 60f;

        [SerializeField, Min(0f), Tooltip("準心位置對齊的格線間距（世界 XZ）；0 表示不對齊。暫定值。")]
        private float snapSize = 1f;

        [Header("預覽")]
        [SerializeField, Tooltip("可建造時的預覽材質（半透明綠色）。")] private Material validPreviewMaterial;
        [SerializeField, Tooltip("不可建造時的預覽材質（半透明紅色）。")] private Material invalidPreviewMaterial;

        private const int FootprintSamples = 8;
        private readonly RaycastHit[] _hits = new RaycastHit[32];
        private readonly Collider[] _overlaps = new Collider[32];
        private Transform _preview;
        private MeshRenderer[] _previewRenderers = Array.Empty<MeshRenderer>();
        private GroundRangeIndicator _previewRange;
        private int _builtCount;

        /// <summary>建造成功時觸發。</summary>
        public event Action<FixedTowerCombat> TowerBuilt;

        /// <summary>尚未開放建塔（由關卡流程控制）。開放前無法進入建塔模式；鎖定時會離開建塔模式。</summary>
        public bool BuildLocked { get; set; }

        public bool IsBuildMode { get; private set; }
        public int BuildCost => buildCost;
        public float MaxBuildDistance => maxBuildDistance;

        /// <summary>最近一次判斷的結果（建塔模式中每幀更新）。</summary>
        public BuildPlacementResult LastResult { get; private set; } = BuildPlacementResult.NoSurface;

        /// <summary>最近一次判斷的建造位置（地面上的底座中心）。</summary>
        public Vector3 LastPosition { get; private set; }

        public int BuiltCount => _builtCount;

        private float FootprintRadius
        {
            get
            {
                var geometry = towerTemplate != null ? towerTemplate.GetComponent<FixedTower>() : null;
                return geometry != null ? geometry.BaseRadius : 4f;
            }
        }

        private float TowerHeight
        {
            get
            {
                var geometry = towerTemplate != null ? towerTemplate.GetComponent<FixedTower>() : null;
                return geometry != null ? geometry.TotalHeight : 8f;
            }
        }

        private void Awake()
        {
            if (player == null || wallet == null || towerInteractor == null || towerTemplate == null || roads == null)
            {
                Debug.LogError($"{name} 的建塔設定缺少玩家、能量、塔互動、範本塔或道路參考，無法建塔。", this);
                enabled = false;
                return;
            }

            if (towerTemplate.gameObject.activeSelf)
            {
                Debug.LogWarning($"{name} 的範本塔 {towerTemplate.name} 應保持停用，否則它會出現在場上並開始攻擊。", this);
            }
        }

        private void Update()
        {
            var canBuild = !BuildLocked && player.IsAlive && player.InputEnabled;
            if (IsBuildMode && (!canBuild || GameInput.CancelBuildPressed))
            {
                SetBuildMode(false);
                return;
            }

            if (GameInput.ToggleBuildPressed && (canBuild || IsBuildMode))
            {
                SetBuildMode(!IsBuildMode);
                return;
            }

            if (!IsBuildMode)
            {
                return;
            }

            LastResult = EvaluateAimedPlacement(out var position);
            LastPosition = position;
            UpdatePreview(position, LastResult == BuildPlacementResult.Valid);

            if (GameInput.ConfirmBuildPressed && LastResult == BuildPlacementResult.Valid)
            {
                Build(position);
            }
        }

        private void OnDisable()
        {
            if (IsBuildMode)
            {
                SetBuildMode(false);
            }
        }

        public void SetBuildMode(bool active)
        {
            if (active && BuildLocked)
            {
                return;
            }

            IsBuildMode = active;
            if (player != null)
            {
                player.AttackEnabled = !active;
            }

            if (active)
            {
                EnsurePreview();
            }

            if (_preview != null)
            {
                _preview.gameObject.SetActive(false);
            }
        }

        /// <summary>判斷準心指向的位置；position 為底座中心（沒有擊中地面時為擊中點或射線終點）。</summary>
        public BuildPlacementResult EvaluateAimedPlacement(out Vector3 position)
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }

            position = player.transform.position;
            if (viewCamera == null)
            {
                return BuildPlacementResult.NoSurface;
            }

            var ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!TryFindGround(ray.origin, ray.direction, aimRayDistance, out var hit))
            {
                position = ray.origin + ray.direction * aimRayDistance;
                return BuildPlacementResult.NoSurface;
            }

            var snapped = SnapToGrid(hit.point, snapSize);
            return EvaluatePlacement(snapped, out position);
        }

        /// <summary>把世界 XZ 座標對齊到 size 間距的格線（Y 不變）；size 為 0 時不變。</summary>
        public static Vector3 SnapToGrid(Vector3 point, float size)
        {
            if (size <= 0f)
            {
                return point;
            }

            return new Vector3(Mathf.Round(point.x / size) * size, point.y, Mathf.Round(point.z / size) * size);
        }

        /// <summary>
        /// 判斷以 point 為底座中心能不能建塔（不檢查建塔模式與鎖定）。groundPoint 為貼地後的底座中心。
        /// 依序檢查：街區地面、道路、距離、高低差、重疊、能量。
        /// </summary>
        public BuildPlacementResult EvaluatePlacement(Vector3 point, out Vector3 groundPoint)
        {
            groundPoint = point;
            if (!TrySampleGround(point, out var centerHit) || !IsBuildableSurface(centerHit.collider))
            {
                return BuildPlacementResult.NoSurface;
            }

            groundPoint = centerHit.point;
            var radius = FootprintRadius;
            if (roads.IsOnRoad(groundPoint, radius + roadClearance))
            {
                return BuildPlacementResult.OnRoad;
            }

            if (!PlayerAim.IsWithinHorizontalRadius(groundPoint, player.transform.position, maxBuildDistance))
            {
                return BuildPlacementResult.TooFar;
            }

            var minY = groundPoint.y;
            var maxY = groundPoint.y;
            for (var index = 0; index < FootprintSamples; index++)
            {
                var angle = index * Mathf.PI * 2f / FootprintSamples;
                var sample = groundPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!TrySampleGround(sample, out var sampleHit) || !IsBuildableSurface(sampleHit.collider))
                {
                    return BuildPlacementResult.NoSurface;
                }

                minY = Mathf.Min(minY, sampleHit.point.y);
                maxY = Mathf.Max(maxY, sampleHit.point.y);
            }

            if (maxY - minY > maxHeightDifference)
            {
                return BuildPlacementResult.Uneven;
            }

            if (IsBlocked(groundPoint, radius))
            {
                return BuildPlacementResult.Blocked;
            }

            return wallet.CanAfford(buildCost) ? BuildPlacementResult.Valid : BuildPlacementResult.NotEnoughEnergy;
        }

        /// <summary>在 position 建塔：再次檢查位置並扣除能量；成功時回傳新塔，否則回傳 null。</summary>
        public FixedTowerCombat Build(Vector3 position)
        {
            if (BuildLocked || EvaluatePlacement(position, out var groundPoint) != BuildPlacementResult.Valid ||
                !wallet.TrySpend(buildCost))
            {
                return null;
            }

            // 砲管朝向玩家前方（新塔的砲塔會自行轉向敵人）。
            var forward = groundPoint - player.transform.position;
            forward.y = 0f;
            var rotation = forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward) : Quaternion.identity;
            var parent = builtTowersParent != null ? builtTowersParent : towerTemplate.transform.parent;

            // 範本是停用的，複製出來也是停用的：先設定好位置與名稱再啟用，Awake 才會在正確位置建立血條與射程圈。
            var towerObject = Instantiate(towerTemplate.gameObject, groundPoint, rotation, parent);
            var number = firstTowerNumber + _builtCount;
            towerObject.name = $"Tower_Built_{number:00}";
            towerObject.GetComponent<FixedTower>().SetTowerNumber(number);
            towerObject.SetActive(true);
            _builtCount++;

            var tower = towerObject.GetComponent<FixedTowerCombat>();
            towerInteractor.RegisterTower(tower);
            PrototypePulseEffect.Spawn(groundPoint + Vector3.up * 2f, PrototypeMaterialRole.Player, Vector3.one * 6f, 0.5f);
            SetBuildMode(false);
            TowerBuilt?.Invoke(tower);
            return tower;
        }

        private bool IsBuildableSurface(Collider candidate)
        {
            return candidate != null && Array.IndexOf(buildableSurfaces, candidate) >= 0;
        }

        /// <summary>沿射線找第一個「地面」：略過觸發器、玩家、敵人與塔的預覽。</summary>
        private bool TryFindGround(Vector3 origin, Vector3 direction, float distance, out RaycastHit result)
        {
            result = default;
            var count = Physics.RaycastNonAlloc(origin, direction, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            for (var index = 0; index < count; index++)
            {
                var hit = _hits[index];
                if (hit.distance >= best || IsIgnored(hit.collider))
                {
                    continue;
                }

                best = hit.distance;
                result = hit;
            }

            return best < float.MaxValue;
        }

        private bool TrySampleGround(Vector3 point, out RaycastHit hit)
        {
            const float rayStartHeight = 30f;
            return TryFindGround(point + Vector3.up * rayStartHeight, Vector3.down, rayStartHeight * 2f, out hit);
        }

        private bool IsIgnored(Collider candidate)
        {
            var hitTransform = candidate.transform;
            return hitTransform.IsChildOf(player.transform) ||
                   (_preview != null && hitTransform.IsChildOf(_preview)) ||
                   candidate.GetComponentInParent<EnemyAgent>() != null;
        }

        /// <summary>塔的體積（底座半徑的膠囊，從地面上方到塔頂）是否與地面以外的碰撞體重疊。</summary>
        private bool IsBlocked(Vector3 groundPoint, float radius)
        {
            const float lift = 0.4f;
            var bottom = groundPoint + Vector3.up * (radius + lift);
            var top = groundPoint + Vector3.up * Mathf.Max(radius + lift, TowerHeight - radius);
            var count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (var index = 0; index < count; index++)
            {
                var other = _overlaps[index];
                if (IsBuildableSurface(other) || other.GetComponentInParent<EnemyAgent>() != null ||
                    (_preview != null && other.transform.IsChildOf(_preview)))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private void EnsurePreview()
        {
            if (_preview != null)
            {
                return;
            }

            var root = new GameObject("Tower Build Preview");
            root.AddComponent<RangeIndicatorIgnored>();
            _preview = root.transform;

            var radius = FootprintRadius;
            var height = TowerHeight;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Ghost";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(_preview, false);
            body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            body.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var renderer = body.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _previewRenderers = new[] { renderer };

            _previewRange = GroundRangeIndicator.Create(_preview, "Preview Range", towerTemplate.Profile != null
                ? towerTemplate.Profile.GetAttackRange(1)
                : radius * 3f);
            root.SetActive(false);
        }

        private void UpdatePreview(Vector3 position, bool valid)
        {
            if (_preview == null)
            {
                return;
            }

            _preview.gameObject.SetActive(true);
            _preview.position = position;
            var material = valid ? validPreviewMaterial : invalidPreviewMaterial;
            if (material != null)
            {
                foreach (var renderer in _previewRenderers)
                {
                    renderer.sharedMaterial = material;
                }
            }

            if (_previewRange != null)
            {
                _previewRange.SetAlert(!valid);
            }
        }
    }
}
