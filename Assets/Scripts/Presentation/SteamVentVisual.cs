using CyberWizard.Gameplay.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 蒸汽排氣孔的外觀：地面上的圓形格柵（帶碰撞，供玩家指向）、可由玩家開啟者另有一個開關
    /// （放在 SteamVent.Valve 指定的道路外側位置，帶碰撞供玩家指向；有設定拉桿模型時為拉桿，運作中扳到「開」，否則為閥門手輪），
    /// 運作中時噴出白色蒸汽柱（粒子）。狀態由同物件的 <see cref="SteamVent"/> 決定。
    /// 格柵與蒸汽都不作為射程圈的投影地面。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SteamVent))]
    public sealed class SteamVentVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("格柵與管口的材質。")] private Material grateMaterial;
        [SerializeField, Tooltip("閥門手輪的材質（只有玩家可開啟的排氣孔會顯示）。")] private Material valveMaterial;
        [SerializeField, Tooltip("蒸汽粒子材質。")] private Material steamMaterial;

        [Header("拉桿（取代閥門手輪）")]
        [SerializeField, Tooltip("拉桿模型（Art/Lever/Lever.prefab）；未設定時使用閥桿與手輪。")]
        private LeverVisual leverPrefab;

        [SerializeField, Min(0.1f), Tooltip("拉桿高度（世界單位）；拉桿模型的原始高度為 1。")]
        private float leverHeight = 1.6f;

        [Header("蒸汽（暫定值）")]
        [SerializeField, Min(1f)] private float emissionRate = 30f;
        [SerializeField, Min(0.1f)] private float steamLifetime = 2.2f;
        [SerializeField, Min(0.1f)] private float steamSpeed = 4f;
        [SerializeField] private Color steamColor = new Color(1f, 1f, 1f, 0.55f);

        private SteamVent _vent;
        private ParticleSystem _steam;
        private LeverVisual _lever;

        public ParticleSystem Steam => _steam;

        /// <summary>開關使用的拉桿；沒有設定拉桿模型或此排氣孔不能由玩家開啟時為 null。</summary>
        public LeverVisual Lever => _lever;

        private void Awake()
        {
            _vent = GetComponent<SteamVent>();
            if (GetComponent<RangeIndicatorIgnored>() == null)
            {
                gameObject.AddComponent<RangeIndicatorIgnored>();
            }

            BuildGrate();
            if (_vent.PlayerCanOpen)
            {
                BuildValve();
            }

            _steam = BuildSteam();
        }

        private void OnEnable()
        {
            _vent = GetComponent<SteamVent>();
            _vent.StateChanged += HandleStateChanged;
        }

        private void OnDisable()
        {
            _vent.StateChanged -= HandleStateChanged;
        }

        private void HandleStateChanged(bool active)
        {
            if (_lever != null)
            {
                _lever.SetOn(active);
            }

            if (_steam == null)
            {
                return;
            }

            if (active)
            {
                _steam.Play(true);
            }
            else
            {
                _steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void BuildGrate()
        {
            var grate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            grate.name = "Grate";
            grate.transform.SetParent(transform, false);
            grate.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            grate.transform.localScale = new Vector3(3f, 0.1f, 3f);
            ApplyMaterial(grate, grateMaterial);

            // 圓柱的膠囊碰撞體在扁平時不準確，改用方塊碰撞體供視角指向。
            Destroy(grate.GetComponent<Collider>());
            var box = grate.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, 3f, 1f);

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Pipe Mouth";
            rim.transform.SetParent(transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            rim.transform.localScale = new Vector3(1.4f, 0.25f, 1.4f);
            ApplyMaterial(rim, grateMaterial);
            Destroy(rim.GetComponent<Collider>());
        }

        private void BuildValve()
        {
            // 開關放在 SteamVent 指定的位置（道路外側）；沒有指定時退回排氣孔旁邊。
            var anchor = _vent.Valve;
            if (anchor == null)
            {
                anchor = new GameObject("Valve").transform;
                anchor.SetParent(transform, false);
                anchor.localPosition = new Vector3(2f, 0f, 0f);
            }

            if (anchor.GetComponent<RangeIndicatorIgnored>() == null)
            {
                anchor.gameObject.AddComponent<RangeIndicatorIgnored>();
            }

            if (leverPrefab != null)
            {
                _lever = Instantiate(leverPrefab, anchor, false);
                _lever.name = "Valve Lever";
                _lever.transform.localPosition = Vector3.zero;
                _lever.transform.localRotation = Quaternion.identity;
                _lever.transform.localScale = Vector3.one * leverHeight;
                _lever.SetOn(_vent.IsActive, true);
            }
            else
            {
                BuildValveWheel(anchor);
            }

            // 供視角指向的碰撞體：包住開關的方塊（比外觀稍大，較容易對準）。
            var hitBox = anchor.gameObject.GetComponent<BoxCollider>();
            if (hitBox == null)
            {
                hitBox = anchor.gameObject.AddComponent<BoxCollider>();
            }

            hitBox.center = new Vector3(0f, 0.75f, 0f);
            hitBox.size = new Vector3(1.4f, 1.6f, 1.4f);
        }

        private void BuildValveWheel(Transform anchor)
        {
            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "Valve Stem";
            stem.transform.SetParent(anchor, false);
            stem.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            stem.transform.localScale = new Vector3(0.25f, 0.6f, 0.25f);
            ApplyMaterial(stem, grateMaterial);
            Destroy(stem.GetComponent<Collider>());

            var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wheel.name = "Valve Wheel";
            wheel.transform.SetParent(anchor, false);
            wheel.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            wheel.transform.localScale = new Vector3(1.1f, 0.08f, 1.1f);
            ApplyMaterial(wheel, valveMaterial != null ? valveMaterial : grateMaterial);
            Destroy(wheel.GetComponent<Collider>());
        }

        private ParticleSystem BuildSteam()
        {
            var steamObject = new GameObject("Steam");
            steamObject.transform.SetParent(transform, false);
            steamObject.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            steamObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var steam = steamObject.AddComponent<ParticleSystem>();
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = steam.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startLifetime = steamLifetime;
            main.startSpeed = steamSpeed;
            main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startColor = steamColor;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;

            var emission = steam.emission;
            emission.rateOverTime = emissionRate;

            var shape = steam.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.7f;

            var size = steam.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));

            var color = steam.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = steamObject.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = steamMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return steam;
        }

        private static void ApplyMaterial(GameObject target, Material material)
        {
            var renderer = target.GetComponent<MeshRenderer>();
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
