using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 世界空間的數值條（血量、彈藥等）：背景加上依比例縮放的填色，每幀面向攝影機。
    /// 使用不受光照影響的材質（Resources/WorldBars/WorldBarUnlit，URP Unlit），顏色在任何光照下都相同；
    /// 角色色（PrototypeMaterialRole）只取其 Base Color。相同顏色的材質副本共用，不會每個條各建一份。
    /// 可用 <see cref="CreateAttached"/> 在既有的條下方再掛一條（例如塔的彈藥條），跟著同一個條一起面向攝影機。
    /// </summary>
    public sealed class WorldHealthBar : MonoBehaviour
    {
        private const float DefaultWidth = 1.8f;
        private const float BackgroundHeight = 0.16f;
        private const float FillHeight = 0.11f;
        private const string UnlitMaterialPath = "WorldBars/WorldBarUnlit";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Dictionary<Color, Material> MaterialCache = new Dictionary<Color, Material>();
        private static Material _unlitTemplate;

        private Transform _fill;
        private MeshRenderer _fillRenderer;
        private float _width;
        private Camera _camera;

        /// <summary>填色比例（0～1）。</summary>
        public float Ratio { get; private set; } = 1f;

        /// <summary>填色的顏色。</summary>
        public Color FillColor { get; private set; }

        public MeshRenderer FillRenderer => _fillRenderer;

        public static WorldHealthBar Create(
            Transform owner,
            Vector3 localOffset,
            PrototypeMaterialRole fillRole,
            float width = DefaultWidth)
        {
            return Create(owner, localOffset, RoleColor(fillRole), width);
        }

        public static WorldHealthBar Create(
            Transform owner,
            Vector3 localOffset,
            Color fillColor,
            float width = DefaultWidth)
        {
            var root = new GameObject("World Health Bar");
            root.transform.SetParent(owner, false);
            root.transform.localPosition = localOffset;
            var ownerScale = owner.lossyScale;
            root.transform.localScale = new Vector3(
                ownerScale.x == 0f ? 1f : 1f / Mathf.Abs(ownerScale.x),
                ownerScale.y == 0f ? 1f : 1f / Mathf.Abs(ownerScale.y),
                ownerScale.z == 0f ? 1f : 1f / Mathf.Abs(ownerScale.z));

            var bar = root.AddComponent<WorldHealthBar>();
            bar._width = Mathf.Max(0.5f, width);
            bar.Build(fillColor);
            return bar;
        }

        /// <summary>
        /// 在 parent 條的正下方（間距 gap，世界單位）建立同寬的另一條，掛在 parent 底下、跟著一起面向攝影機。
        /// </summary>
        public static WorldHealthBar CreateAttached(WorldHealthBar parent, string name, Color fillColor, float gap = 0.06f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.localPosition = new Vector3(0f, -(BackgroundHeight + gap), 0f);

            var bar = root.AddComponent<WorldHealthBar>();
            bar._width = parent._width;
            bar.Build(fillColor);
            return bar;
        }

        /// <summary>角色材質的 Base Color（找不到材質時為白色）。</summary>
        public static Color RoleColor(PrototypeMaterialRole role)
        {
            var material = PrototypeMaterialLibrary.Get(role);
            return material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
        }

        private void Build(Color fillColor)
        {
            _camera = Camera.main;

            var background = CreatePart("Background", new Vector3(_width, BackgroundHeight, 0.08f));
            ApplyColor(background.GetComponent<MeshRenderer>(), RoleColor(PrototypeMaterialRole.Map));

            var fill = CreatePart("Fill", new Vector3(_width, FillHeight, 0.06f));
            fill.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            _fill = fill.transform;
            _fillRenderer = fill.GetComponent<MeshRenderer>();
            SetFillColor(fillColor);
        }

        public void SetValue(float current, float maximum)
        {
            if (_fill == null)
            {
                return;
            }

            Ratio = maximum <= 0f ? 0f : Mathf.Clamp01(current / maximum);
            var fillWidth = _width * Ratio;
            _fill.localScale = new Vector3(fillWidth, FillHeight, 0.06f);
            _fill.localPosition = new Vector3(-(_width - fillWidth) * 0.5f, 0f, -0.06f);
        }

        public void SetFillRole(PrototypeMaterialRole role)
        {
            SetFillColor(RoleColor(role));
        }

        public void SetFillColor(Color color)
        {
            FillColor = color;
            if (_fillRenderer != null)
            {
                ApplyColor(_fillRenderer, color);
            }
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                _camera = Camera.main;
            }

            if (_camera != null)
            {
                transform.rotation = _camera.transform.rotation;
            }
        }

        private GameObject CreatePart(string partName, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.transform.SetParent(transform, false);
            part.transform.localScale = scale;
            RemoveCollider(part);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part;
        }

        private static void ApplyColor(Renderer renderer, Color color)
        {
            var material = GetUnlitMaterial(color);
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
        }

        /// <summary>取得指定顏色的不受光照材質（同色共用一份）。</summary>
        private static Material GetUnlitMaterial(Color color)
        {
            if (MaterialCache.TryGetValue(color, out var cached) && cached != null)
            {
                return cached;
            }

            if (_unlitTemplate == null)
            {
                _unlitTemplate = Resources.Load<Material>(UnlitMaterialPath);
                if (_unlitTemplate == null)
                {
                    Debug.LogError($"找不到數值條材質 Resources/{UnlitMaterialPath}，數值條會沿用預設材質。");
                    return null;
                }
            }

            var material = new Material(_unlitTemplate) { name = $"WorldBarUnlit ({ColorUtility.ToHtmlStringRGB(color)})" };
            material.SetColor(BaseColorId, color);
            MaterialCache[color] = material;
            return material;
        }

        private static void RemoveCollider(GameObject target)
        {
            var collider = target.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
        }
    }
}
