using CyberWizard.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 鑲在塔頂的寶石外觀：塔身頂端上方一顆緩慢旋轉、上下浮動的寶石，使用寶石資料的模型與材質
    /// （沒有設定模型時改用旋轉 45° 的方塊）。
    /// 沒有碰撞體，不影響指向與射程圈投影。
    /// </summary>
    public sealed class TowerGemVisual : MonoBehaviour
    {
        private const float Size = 1.3f;
        private const float HoverHeight = 1.1f;
        private const float SpinDegreesPerSecond = 60f;
        private const float BobAmplitude = 0.15f;
        private const float BobFrequency = 1.2f;

        private Transform _gem;
        private float _baseY;

        public GemDefinition Gem { get; private set; }

        public static TowerGemVisual Create(Transform tower, float towerHeight, GemDefinition gem)
        {
            var root = new GameObject("Socketed Gem");
            root.transform.SetParent(tower, false);
            root.transform.localPosition = new Vector3(0f, towerHeight + HoverHeight, 0f);
            if (root.GetComponent<RangeIndicatorIgnored>() == null)
            {
                root.AddComponent<RangeIndicatorIgnored>();
            }

            var visual = root.AddComponent<TowerGemVisual>();
            visual.Gem = gem;
            visual._baseY = root.transform.localPosition.y;

            var shape = gem != null && gem.GemMesh != null ? CreateModel(gem) : CreateFallbackCube();
            shape.transform.SetParent(root.transform, false);
            var renderer = shape.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (gem != null && gem.GemMaterial != null)
            {
                renderer.sharedMaterial = gem.GemMaterial;
            }
            else
            {
                Debug.LogWarning($"寶石 {(gem != null ? gem.name : "null")} 沒有設定材質，塔頂寶石使用預設材質。", tower);
            }

            visual._gem = root.transform;
            return visual;
        }

        /// <summary>寶石模型：依網格邊界縮放到 GemModelSize，並讓網格中心對齊浮動中心（旋轉時不偏擺）。</summary>
        private static GameObject CreateModel(GemDefinition gem)
        {
            var mesh = gem.GemMesh;
            var shape = new GameObject("Gem", typeof(MeshFilter), typeof(MeshRenderer));
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            var size = mesh.bounds.size;
            var longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            var scale = longest > 0f ? gem.GemModelSize / longest : 1f;
            shape.transform.localScale = Vector3.one * scale;
            shape.transform.localPosition = -mesh.bounds.center * scale;
            return shape;
        }

        /// <summary>沒有設定模型時的備用外觀：旋轉 45° 的方塊（菱形）。</summary>
        private static GameObject CreateFallbackCube()
        {
            var shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shape.name = "Gem";
            Destroy(shape.GetComponent<Collider>());
            shape.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            shape.transform.localScale = Vector3.one * Size;
            return shape;
        }

        private void Update()
        {
            var position = _gem.localPosition;
            position.y = _baseY + Mathf.Sin(Time.time * BobFrequency * Mathf.PI * 2f) * BobAmplitude;
            _gem.localPosition = position;
            _gem.Rotate(0f, SpinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
        }
    }
}
