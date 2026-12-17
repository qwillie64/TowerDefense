using CyberWizard.Data;
using CyberWizard.Gameplay.Enemies;
using UnityEngine;

namespace CyberWizard.Presentation
{
    /// <summary>
    /// 敵人寶石狀態的粒子特效（由 EnemySpawner 在生成敵人時加上）：
    /// - 寶石鉚釘命中時：一次噴出寶石顏色的火花。
    /// - 灼燒中：身上持續往上飄的火星。
    /// - 緩速中：腳下一圈緩慢下落的光點。
    /// 顏色取自命中寶石的 ItemDefinition.IconColor。只讀取敵人的狀態，不影響遊戲邏輯。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyStatusEffectVisual : MonoBehaviour
    {
        private const int HitBurstCount = 24;

        private EnemyAgent _agent;
        private ParticleSystem _burn;
        private ParticleSystem _slow;
        private ParticleSystem _hit;
        private float _radius = 0.6f;
        private float _height = 2f;

        public bool IsBurnPlaying => _burn != null && _burn.isEmitting;
        public bool IsSlowPlaying => _slow != null && _slow.isEmitting;
        public int HitBurstTotal { get; private set; }

        /// <summary>為敵人加上狀態特效；material 為加亮的粒子材質。</summary>
        public static EnemyStatusEffectVisual Attach(EnemyAgent agent, Material material)
        {
            var visual = agent.gameObject.AddComponent<EnemyStatusEffectVisual>();
            visual.Setup(agent, material);
            return visual;
        }

        private void Setup(EnemyAgent agent, Material material)
        {
            _agent = agent;
            var bounds = agent.TryGetComponent<Renderer>(out var body) ? body.bounds : new Bounds(transform.position, Vector3.one * 2f);
            _radius = Mathf.Max(0.3f, Mathf.Max(bounds.extents.x, bounds.extents.z));
            _height = Mathf.Max(0.5f, bounds.size.y);

            _burn = CreateSystem("Status Burn", material, new Color(1f, 0.5f, 0.15f, 1f));
            ConfigureBurn(_burn);
            _slow = CreateSystem("Status Slow", material, new Color(0.4f, 1f, 0.85f, 1f));
            ConfigureSlow(_slow);
            _hit = CreateSystem("Status Hit", material, Color.white);
            ConfigureHit(_hit);
            _agent.GemEffectApplied += HandleGemApplied;
        }

        private void OnDestroy()
        {
            if (_agent != null)
            {
                _agent.GemEffectApplied -= HandleGemApplied;
            }
        }

        private void Update()
        {
            if (_agent == null)
            {
                return;
            }

            var alive = _agent.IsAlive;
            SetEmitting(_burn, alive && _agent.Status.IsBurning);
            SetEmitting(_slow, alive && _agent.Status.IsSlowed);
        }

        private void HandleGemApplied(GemDefinition gem)
        {
            if (gem == null)
            {
                return;
            }

            var color = gem.IconColor;
            color.a = 1f;
            if (gem.HasBurn)
            {
                SetColor(_burn, color);
            }

            if (gem.HasSlow)
            {
                SetColor(_slow, color);
            }

            var emit = new ParticleSystem.EmitParams { startColor = color, applyShapeToPosition = true };
            _hit.Emit(emit, HitBurstCount);
            HitBurstTotal += HitBurstCount;
        }

        private static void SetEmitting(ParticleSystem system, bool emitting)
        {
            if (emitting && !system.isEmitting)
            {
                system.Play(true);
            }
            else if (!emitting && system.isEmitting)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static void SetColor(ParticleSystem system, Color color)
        {
            var main = system.main;
            main.startColor = color;
        }

        private ParticleSystem CreateSystem(string systemName, Material material, Color color)
        {
            var child = new GameObject(systemName);
            child.transform.SetParent(transform, false);
            // 敵人以 localScale 決定體型；粒子用世界尺寸，抵銷父物件縮放。
            var scale = transform.lossyScale;
            child.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f / Mathf.Max(0.01f, scale.z));
            var system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private void ConfigureBurn(ParticleSystem system)
        {
            var main = system.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.maxParticles = 80;
            var emission = system.emission;
            emission.rateOverTime = 40f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = _radius * 0.8f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.position = new Vector3(0f, -_height * 0.3f, 0f);
            FadeOut(system);
        }

        private void ConfigureSlow(ParticleSystem system)
        {
            var main = system.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.gravityModifier = 0.15f;
            main.maxParticles = 60;
            var emission = system.emission;
            emission.rateOverTime = 36f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = _radius * 1.2f;
            shape.radiusThickness = 0f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.position = new Vector3(0f, -_height * 0.25f, 0f);
            var orbit = system.velocityOverLifetime;
            orbit.enabled = true;
            orbit.space = ParticleSystemSimulationSpace.Local;
            orbit.orbitalZ = 2.5f;
            FadeOut(system);
        }

        private void ConfigureHit(ParticleSystem system)
        {
            var main = system.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.maxParticles = 60;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = _radius * 0.5f;
            FadeOut(system);
            system.Play(true);
        }

        private static void FadeOut(ParticleSystem system)
        {
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
        }
    }
}
