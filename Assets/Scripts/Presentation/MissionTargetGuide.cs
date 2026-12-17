using System.Collections.Generic;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 任務目標指引：任務需要與某個物件互動時，從玩家中心到目標物件中心畫一條黃色細線（LineRenderer），
    /// 並在目標物件加上半透明黃色外框；任務完成時由關卡流程呼叫 <see cref="Clear"/> 移除。
    /// 外框沿用塔外框的反向外殼做法（OutlineMeshUtility）：固定塔只描塔底、塔身、砲管，
    /// 其他物件描出底下所有網格（例如鉚釘箱、蒸汽閥）。外框物件在第一次指定時建立，之後只切換啟用狀態。
    /// 指引線使用永遠畫在最上層的材質，被建築擋住時仍看得到方向。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionTargetGuide : MonoBehaviour
    {
        private const string OutlineObjectName = "Mission Target Outline";

        [SerializeField] private PrototypePlayerController player;

        [Header("指引線（暫定值）")]
        [SerializeField, Tooltip("指引線材質（黃色、永遠畫在最上層）。")] private Material lineMaterial;
        [SerializeField, Min(0.01f), Tooltip("指引線寬度（世界單位）。")] private float lineWidth = 0.06f;

        [Header("外框")]
        [SerializeField, Tooltip("半透明黃色外框材質（CyberWizard/TowerOutline，混合模式為半透明）。")]
        private Material outlineMaterial;

        [SerializeField, Tooltip("外框遮罩材質（CyberWizard/TowerOutlineMask），與塔的選取外框共用。")]
        private Material outlineMaskMaterial;

        private readonly Dictionary<Transform, List<GameObject>> _outlines = new Dictionary<Transform, List<GameObject>>();
        private readonly List<Mesh> _createdMeshes = new List<Mesh>();
        private readonly List<MeshFilter> _filterBuffer = new List<MeshFilter>();
        private LineRenderer _line;
        private CharacterController _playerBody;
        private Vector3 _targetCenter;

        /// <summary>目前指引的目標；沒有時為 null。</summary>
        public Transform Target { get; private set; }

        /// <summary>目標物件的中心（所有描框網格的包圍盒中心）。</summary>
        public Vector3 TargetCenter => _targetCenter;

        public LineRenderer Line => _line;

        private void Awake()
        {
            if (player == null || lineMaterial == null || outlineMaterial == null || outlineMaskMaterial == null)
            {
                Debug.LogError($"{name} 的任務指引缺少玩家或材質參考，指引線或外框不會顯示。", this);
            }

            _playerBody = player != null ? player.GetComponent<CharacterController>() : null;
            _line = CreateLine();
        }

        private void LateUpdate()
        {
            if (Target == null || player == null)
            {
                return;
            }

            _line.SetPosition(0, PlayerCenter);
            _line.SetPosition(1, _targetCenter);
        }

        private void OnDestroy()
        {
            OutlineMeshUtility.DestroyMeshes(_createdMeshes);
        }

        /// <summary>指引到新的目標（取代原本的目標）；傳入 null 等同 Clear。</summary>
        public void SetTarget(Transform target)
        {
            if (target == Target)
            {
                return;
            }

            SetOutlineActive(Target, false);
            Target = target;
            if (target == null)
            {
                _line.enabled = false;
                return;
            }

            var visuals = GetOutlineVisuals(target);
            _targetCenter = ComputeCenter(target, visuals);
            SetOutlineActive(target, true);
            _line.enabled = player != null && lineMaterial != null;
            LateUpdate();
        }

        /// <summary>移除指引線與外框（任務完成或關卡結束）。</summary>
        public void Clear() => SetTarget(null);

        /// <summary>指定物件目前是否顯示任務外框。</summary>
        public bool IsOutlineVisible(Transform target)
        {
            if (target == null || !_outlines.TryGetValue(target, out var outlines))
            {
                return false;
            }

            foreach (var outline in outlines)
            {
                if (outline != null && outline.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 PlayerCenter => _playerBody != null ? _playerBody.bounds.center : player.transform.position;

        private void SetOutlineActive(Transform target, bool active)
        {
            if (target == null || outlineMaterial == null || outlineMaskMaterial == null)
            {
                return;
            }

            if (!_outlines.TryGetValue(target, out var outlines))
            {
                if (!active)
                {
                    return;
                }

                outlines = new List<GameObject>();
                foreach (var visual in GetOutlineVisuals(target))
                {
                    var outline = OutlineMeshUtility.CreateOutline(
                        visual.transform, OutlineObjectName, outlineMaskMaterial, outlineMaterial, _createdMeshes);
                    if (outline != null)
                    {
                        outlines.Add(outline);
                    }
                }

                _outlines.Add(target, outlines);
            }

            foreach (var outline in outlines)
            {
                if (outline != null)
                {
                    outline.SetActive(active);
                }
            }
        }

        /// <summary>要描框的網格：固定塔只取 FixedTower.VisualParts（塔身模型、鑲座、砲管）；其他物件取底下所有可見網格（不含外框本身）。</summary>
        private List<MeshFilter> GetOutlineVisuals(Transform target)
        {
            _filterBuffer.Clear();
            if (target.TryGetComponent<FixedTower>(out var tower))
            {
                foreach (var part in tower.VisualParts)
                {
                    AddVisual(part);
                }

                return _filterBuffer;
            }

            foreach (var filter in target.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && filter.TryGetComponent<MeshRenderer>(out _) &&
                    filter.name != OutlineObjectName && !filter.name.EndsWith("Outline"))
                {
                    _filterBuffer.Add(filter);
                }
            }

            return _filterBuffer;
        }

        private void AddVisual(Transform visual)
        {
            if (visual != null && visual.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
            {
                _filterBuffer.Add(filter);
            }
        }

        private static Vector3 ComputeCenter(Transform target, List<MeshFilter> visuals)
        {
            var hasBounds = false;
            var bounds = new Bounds(target.position, Vector3.zero);
            foreach (var filter in visuals)
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (hasBounds)
                {
                    bounds.Encapsulate(renderer.bounds);
                }
                else
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
            }

            return bounds.center;
        }

        private LineRenderer CreateLine()
        {
            var lineObject = new GameObject("Mission Guide Line");
            lineObject.transform.SetParent(transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = lineWidth;
            line.numCapVertices = 2;
            line.sharedMaterial = lineMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            line.enabled = false;
            return line;
        }
    }
}
