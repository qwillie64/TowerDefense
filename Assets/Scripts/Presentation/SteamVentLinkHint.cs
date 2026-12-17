using System.Collections.Generic;
using CyberWizard.Gameplay.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 蒸汽管線與開關的連線提示：玩家視角指向管線（路上的排氣孔）或它在道路外側的開關時，
    /// 以一條細線連接兩者，並在管線與開關顯示外框（沿用塔的反向外殼外框）。沒有開關的排氣孔不顯示。
    /// 只讀取 SteamVentInteractor.AimedVent，不影響互動規則。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SteamVentLinkHint : MonoBehaviour
    {
        private const string OutlineObjectName = "Vent Link Outline";

        [SerializeField] private SteamVentInteractor interactor;

        [Header("連線（暫定值）")]
        [SerializeField, Tooltip("連線材質（永遠畫在最上層，被物件擋住時仍看得到）。")] private Material lineMaterial;
        [SerializeField, Min(0.01f), Tooltip("連線寬度（世界單位）。")] private float lineWidth = 0.05f;
        [SerializeField, Tooltip("連線在管線端高於排氣孔中心的距離。")] private float pipeLineHeight = 0.4f;
        [SerializeField, Tooltip("連線在開關端高於開關底部的距離（約為手輪高度）。")] private float valveLineHeight = 1.25f;

        [Header("外框")]
        [SerializeField, Tooltip("外框材質（CyberWizard/TowerOutline）。")] private Material outlineMaterial;
        [SerializeField, Tooltip("外框遮罩材質（CyberWizard/TowerOutlineMask）。")] private Material outlineMaskMaterial;

        private readonly Dictionary<SteamVent, List<GameObject>> _outlines = new Dictionary<SteamVent, List<GameObject>>();
        private readonly List<Mesh> _createdMeshes = new List<Mesh>();
        private LineRenderer _line;
        private SteamVent _shown;

        /// <summary>目前顯示提示的排氣孔；沒有時為 null。</summary>
        public SteamVent ShownVent => _shown;

        public LineRenderer Line => _line;

        private void Awake()
        {
            if (interactor == null || lineMaterial == null || outlineMaterial == null || outlineMaskMaterial == null)
            {
                Debug.LogError($"{name} 的管線連線提示缺少 SteamVentInteractor 或材質參考，提示不會顯示。", this);
                enabled = false;
                return;
            }

            _line = CreateLine();
        }

        private void LateUpdate()
        {
            var vent = interactor.AimedVent;
            var target = vent != null && vent.Valve != null ? vent : null;
            if (target != _shown)
            {
                SetOutlineActive(_shown, false);
                _shown = target;
                SetOutlineActive(_shown, true);
            }

            _line.enabled = _shown != null;
            if (_shown != null)
            {
                _line.SetPosition(0, _shown.transform.position + Vector3.up * pipeLineHeight);
                _line.SetPosition(1, _shown.Valve.position + Vector3.up * valveLineHeight);
            }
        }

        private void OnDisable()
        {
            if (_line != null)
            {
                _line.enabled = false;
            }

            SetOutlineActive(_shown, false);
            _shown = null;
        }

        private void OnDestroy()
        {
            OutlineMeshUtility.DestroyMeshes(_createdMeshes);
        }

        /// <summary>指定排氣孔目前是否顯示連線外框。</summary>
        public bool IsOutlineVisible(SteamVent vent)
        {
            if (vent == null || !_outlines.TryGetValue(vent, out var outlines))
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

        private void SetOutlineActive(SteamVent vent, bool active)
        {
            if (vent == null)
            {
                return;
            }

            if (!_outlines.TryGetValue(vent, out var outlines))
            {
                if (!active)
                {
                    return;
                }

                outlines = new List<GameObject>();
                foreach (var filter in vent.GetComponentsInChildren<MeshFilter>(true))
                {
                    // 只描格柵、管口與開關，不描其他外框物件。
                    if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out _) || filter.name.EndsWith("Outline"))
                    {
                        continue;
                    }

                    var outline = OutlineMeshUtility.CreateOutline(
                        filter.transform, OutlineObjectName, outlineMaskMaterial, outlineMaterial, _createdMeshes);
                    if (outline != null)
                    {
                        outlines.Add(outline);
                    }
                }

                _outlines.Add(vent, outlines);
            }

            foreach (var outline in outlines)
            {
                if (outline != null)
                {
                    outline.SetActive(active);
                }
            }
        }

        private LineRenderer CreateLine()
        {
            var lineObject = new GameObject("Vent Link Line");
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
