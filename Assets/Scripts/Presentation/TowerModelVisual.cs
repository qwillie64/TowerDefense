using System.Collections.Generic;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Towers;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 塔的模型外觀與解鎖顏色：
    /// 1. 以 SM_Tower（塔身）與 SM_Tower_GemSocket（基座正面的寶石鑲座）取代灰盒的基座與塔身圓柱。
    ///    圓柱只隱藏畫面（Renderer.enabled = false），碰撞體保留，指向、互動與 NavMesh 不變。
    ///    塔不需要砲管：砲管物件整個停用（外觀與碰撞都移除）；砲塔樞紐與砲口照舊，鉚釘仍從砲口射出。
    /// 2. 封印（未修復）的塔整座呈黑灰色；修復進度越高越接近原色（白色乘上貼圖），修復完成為原色。
    ///    以 MaterialPropertyBlock 改 _BaseColor，不修改材質資產。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FixedTower))]
    public sealed class TowerModelVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField, Tooltip("塔身模型（Art/Tower/SM_Tower.fbx）。未設定時保留灰盒圓柱。")]
        private GameObject towerModel;

        [SerializeField, Tooltip("寶石鑲座模型（Art/Tower/SM_Tower_GemSocket.fbx），可不設定。")]
        private GameObject gemSocketModel;

        [SerializeField, Min(0.01f), Tooltip("模型的等比縮放（模型高 6.44、底部半徑 1.38）。")]
        private float modelScale = 2f;

        [SerializeField, Min(0f), Tooltip("沒有砲管後，砲口（鉚釘發射點）離塔中心的水平距離；預設在塔冠外緣。")]
        private float muzzleDistance = 2.4f;

        [SerializeField, Tooltip("塔號標籤在塔頂上方的高度。")]
        private float labelHeightAboveTop = 0.5f;

        [Header("解鎖顏色")]
        [SerializeField, Tooltip("封印（未修復）時乘上的顏色。")]
        private Color lockedColor = new Color(0.2f, 0.2f, 0.22f, 1f);

        [SerializeField, Tooltip("修復完成時乘上的顏色（白色 = 貼圖原色）。")]
        private Color unlockedColor = Color.white;

        [SerializeField, Min(0.01f), Tooltip("顏色追上修復進度的速度（每秒變化量）；修復瞬間完成時也會在這個速度下漸白。")]
        private float colorChangeSpeed = 1.5f;

        private readonly List<Renderer> _tinted = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private FixedTowerCombat _combat;
        private float _shown = -1f;

        /// <summary>目前顯示的解鎖程度（0 = 黑灰、1 = 原色）。</summary>
        public float UnlockAmount => Mathf.Max(0f, _shown);

        public Color CurrentColor => Color.Lerp(lockedColor, unlockedColor, UnlockAmount);

        private void Awake()
        {
            var geometry = GetComponent<FixedTower>();
            _combat = GetComponent<FixedTowerCombat>();
            var parts = new List<Transform>();
            if (towerModel != null)
            {
                var model = CreateModel(towerModel, "Tower Model");
                parts.AddRange(MeshParts(model));
                if (gemSocketModel != null)
                {
                    parts.AddRange(MeshParts(CreateModel(gemSocketModel, "Gem Socket Model")));
                }

                HideRenderer(geometry.BaseVisual);
                HideRenderer(geometry.BodyVisual);
                if (geometry.BarrelVisual != null)
                {
                    geometry.BarrelVisual.gameObject.SetActive(false);
                }

                // 砲口原本在砲管前端（塔身外 3.5）；沒有砲管後移到塔冠外緣，鉚釘從塔冠射出。
                if (geometry.Muzzle != null)
                {
                    var muzzlePosition = geometry.Muzzle.localPosition;
                    muzzlePosition.z = muzzleDistance;
                    geometry.Muzzle.localPosition = muzzlePosition;
                }

                // 塔號標籤原本在灰盒塔頂上方；模型較高，移到模型頂端上方。
                var label = GetComponentInChildren<TextMesh>(true);
                if (label != null)
                {
                    label.transform.localPosition = new Vector3(0f, geometry.TotalHeight + labelHeightAboveTop, 0f);
                }

                geometry.SetVisualParts(parts);
            }
            else
            {
                Debug.LogWarning($"{name} 的 TowerModelVisual 沒有設定塔身模型，保留灰盒外觀。", this);
                parts.Add(geometry.BaseVisual);
                parts.Add(geometry.BodyVisual);
                parts.Add(geometry.BarrelVisual);
            }

            foreach (var part in parts)
            {
                if (part != null && part.TryGetComponent<Renderer>(out var renderer))
                {
                    _tinted.Add(renderer);
                }
            }
        }

        private void Update()
        {
            var target = _combat == null || _combat.IsRepaired ? 1f : _combat.RepairProgress;
            var next = _shown < 0f ? target : Mathf.MoveTowards(_shown, target, colorChangeSpeed * Time.deltaTime);
            if (Mathf.Approximately(next, _shown))
            {
                return;
            }

            _shown = next;
            _block ??= new MaterialPropertyBlock();
            var color = CurrentColor;
            foreach (var renderer in _tinted)
            {
                if (renderer == null)
                {
                    continue;
                }

                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                renderer.SetPropertyBlock(_block);
            }
        }

        private Transform CreateModel(GameObject prefab, string objectName)
        {
            var instance = Instantiate(prefab, transform, false);
            instance.name = objectName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * modelScale;

            // 只保留 LOD0：外框與任務指引需要單一的 MeshFilter，塔的面數不高，不需要 LOD 切換。
            if (instance.TryGetComponent<LODGroup>(out var lodGroup))
            {
                Destroy(lodGroup);
            }

            foreach (var child in instance.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.EndsWith("_LOD1") || child.name.EndsWith("_LOD2"))
                {
                    child.gameObject.SetActive(false);
                }

                if (child.TryGetComponent<Collider>(out var collider))
                {
                    Destroy(collider);
                }
            }

            return instance.transform;
        }

        private static IEnumerable<Transform> MeshParts(Transform root)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.gameObject.activeSelf)
                {
                    yield return filter.transform;
                }
            }
        }

        private static void HideRenderer(Transform part)
        {
            if (part != null && part.TryGetComponent<Renderer>(out var renderer))
            {
                renderer.enabled = false;
            }
        }
    }
}
