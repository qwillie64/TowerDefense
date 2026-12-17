using CyberWizard.Gameplay.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 封印中廢塔的外觀：塔身中段纏著黃黑相間的封條（數圈略大於塔身的扁圓柱），
    /// 正面釘著一塊黃銅封牌。修復完成後隱藏。沒有碰撞體，不影響指向與射程圈投影。
    /// </summary>
    public sealed class TowerSealVisual : MonoBehaviour
    {
        private const int BandCount = 6;

        public bool IsSealed { get; private set; }

        /// <summary>在塔底下建立封條外觀（預設為封印狀態）。</summary>
        public static TowerSealVisual Create(Transform tower, FixedTower geometry)
        {
            var root = new GameObject("Seal Tape");
            root.transform.SetParent(tower, false);
            var visual = root.AddComponent<TowerSealVisual>();

            var bodyRadius = geometry != null ? geometry.BodyRadius : 3f;
            var baseHeight = geometry != null ? geometry.BaseHeight : 1f;
            var bodyHeight = geometry != null ? geometry.BodyHeight : 7f;
            var bandHeight = 0.35f;
            var startY = baseHeight + bodyHeight * 0.35f;
            var yellow = PrototypeMaterialLibrary.Get(PrototypeMaterialRole.SealTape);
            var black = PrototypeMaterialLibrary.Get(PrototypeMaterialRole.SealTapeDark);
            for (var index = 0; index < BandCount; index++)
            {
                var band = CreatePart(root.transform, $"Band {index}", PrimitiveType.Cylinder, index % 2 == 0 ? yellow : black);
                band.localPosition = new Vector3(0f, startY + index * bandHeight + bandHeight * 0.5f, 0f);
                band.localScale = new Vector3(bodyRadius * 2f + 0.12f, bandHeight * 0.5f, bodyRadius * 2f + 0.12f);
            }

            var plate = CreatePart(root.transform, "Seal Plate", PrimitiveType.Cube,
                PrototypeMaterialLibrary.Get(PrototypeMaterialRole.SealPlate));
            plate.localPosition = new Vector3(0f, startY + BandCount * bandHeight * 0.5f, bodyRadius + 0.12f);
            plate.localScale = new Vector3(1.2f, 0.9f, 0.12f);

            visual.IsSealed = true;
            return visual;
        }

        public void SetSealed(bool sealedState)
        {
            IsSealed = sealedState;
            gameObject.SetActive(sealedState);
        }

        private static Transform CreatePart(Transform parent, string name, PrimitiveType type, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            var renderer = part.GetComponent<MeshRenderer>();
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part.transform;
        }
    }
}
