using System.Collections.Generic;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Towers;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 替目前選取的塔（TowerUpgradeInteractor.CurrentTower：玩家靠近且視角指向）顯示外框。
    /// 作法是反向外殼（inverted hull）加 Stencil 遮罩：為塔的基座、塔身、砲管各建立一個子物件，
    /// 使用寫入平滑法線（UV3）的網格副本與兩個材質——先畫遮罩（TowerOutlineMask，標記整座塔的像素），
    /// 再畫外殼（TowerOutline，只畫在未標記處），因此只顯示整座塔的外輪廓、部位交界處沒有內部線條。
    /// 先後順序由兩個 Shader 的渲染佇列（Geometry+5、Geometry+10）保證。
    /// 外框物件在塔第一次被選取時才建立（OutlineMeshUtility），之後只切換啟用狀態，不會每幀配置記憶體。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TowerOutlineHighlighter : MonoBehaviour
    {
        private const string OutlineObjectName = "Selection Outline";

        [SerializeField] private TowerUpgradeInteractor interactor;
        [SerializeField, Tooltip("使用 CyberWizard/TowerOutline Shader 的材質（顏色與寬度在材質上調整）。")]
        private Material outlineMaterial;

        [SerializeField, Tooltip("使用 CyberWizard/TowerOutlineMask Shader 的材質；Stencil 參考值需與外框材質相同。")]
        private Material outlineMaskMaterial;

        private readonly Dictionary<FixedTowerCombat, List<GameObject>> _outlines =
            new Dictionary<FixedTowerCombat, List<GameObject>>();
        private readonly List<Mesh> _createdMeshes = new List<Mesh>();
        private FixedTowerCombat _highlighted;

        public FixedTowerCombat HighlightedTower => _highlighted;

        private void Awake()
        {
            if (interactor == null)
            {
                Debug.LogError($"{name} 缺少 TowerUpgradeInteractor，塔不會顯示外框。", this);
            }

            if (outlineMaterial == null || outlineMaskMaterial == null)
            {
                Debug.LogError($"{name} 缺少外框或外框遮罩材質，塔不會顯示外框。", this);
            }
        }

        private void LateUpdate()
        {
            var tower = interactor != null ? interactor.CurrentTower : null;
            if (tower == _highlighted)
            {
                return;
            }

            SetOutlineActive(_highlighted, false);
            _highlighted = tower;
            SetOutlineActive(_highlighted, true);
        }

        private void OnDisable()
        {
            SetOutlineActive(_highlighted, false);
            _highlighted = null;
        }

        private void OnDestroy()
        {
            OutlineMeshUtility.DestroyMeshes(_createdMeshes);
        }

        /// <summary>指定的塔目前是否有顯示外框。</summary>
        public bool IsOutlineVisible(FixedTowerCombat tower)
        {
            if (tower == null || !_outlines.TryGetValue(tower, out var outlines))
            {
                return false;
            }

            for (var index = 0; index < outlines.Count; index++)
            {
                if (outlines[index] != null && outlines[index].activeInHierarchy)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetOutlineActive(FixedTowerCombat tower, bool active)
        {
            if (tower == null || outlineMaterial == null || outlineMaskMaterial == null)
            {
                return;
            }

            if (!_outlines.TryGetValue(tower, out var outlines))
            {
                if (!active)
                {
                    return;
                }

                outlines = CreateOutlines(tower);
                _outlines.Add(tower, outlines);
            }

            for (var index = 0; index < outlines.Count; index++)
            {
                if (outlines[index] != null && outlines[index].activeSelf != active)
                {
                    outlines[index].SetActive(active);
                }
            }
        }

        private List<GameObject> CreateOutlines(FixedTowerCombat tower)
        {
            var outlines = new List<GameObject>(3);
            var fixedTower = tower.GetComponent<FixedTower>();
            if (fixedTower == null)
            {
                return outlines;
            }

            foreach (var part in fixedTower.VisualParts)
            {
                AddOutline(part, outlines);
            }

            if (outlines.Count == 0)
            {
                Debug.LogWarning($"{tower.name} 沒有可用的幾何物件（MeshFilter），無法顯示外框。", tower);
            }

            return outlines;
        }

        private void AddOutline(Transform visual, List<GameObject> outlines)
        {
            var outline = OutlineMeshUtility.CreateOutline(visual, OutlineObjectName, outlineMaskMaterial, outlineMaterial, _createdMeshes);
            if (outline != null)
            {
                outlines.Add(outline);
            }
        }
    }
}
