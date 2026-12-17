using System;
using System.Collections.Generic;
using CyberWizard.Core;
using CyberWizard.Data;
using CyberWizard.Gameplay.Combat;
using CyberWizard.Gameplay.GameFlow;
using CyberWizard.Gameplay.Level;
using CyberWizard.Gameplay.Player;
using CyberWizard.Presentation;
using UnityEngine;
using UnityEngine.AI;

namespace CyberWizard.Gameplay.Enemies
{
    /// <summary>
    /// 敵人的生命週期與行為：以 NavMeshAgent 依序走向路線上的每個路徑點，
    /// 途中玩家進入近戰距離時停下攻擊玩家，走完路線後攻擊防守目標（第一關為 3 號鍋爐）。
    /// 需要場景中已有 NavMesh（由 LevelNavMesh 建立）。
    /// 被鑲有寶石的塔命中時會附加狀態效果（<see cref="EnemyStatusEffects"/>）：灼燒傷害視為鉚釘傷害（套用鉚釘倍率），
    /// 緩速降低 NavMeshAgent 的移動速度。
    /// </summary>
    public sealed class EnemyAgent : MonoBehaviour, IDamageable, IRivetDamageReceiver, IGemEffectReceiver
    {
        /// <summary>走到路徑終點後停住，持續攻擊防守目標，不會自行離場。</summary>
        public const string SiegeObjective = "siege";

        private const float NavMeshSampleRadius = 4f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color SoftenedColor = new Color(0.75f, 0.72f, 0.68f, 1f);
        private static readonly Color BurningColor = new Color(1f, 0.45f, 0.2f, 1f);
        private static readonly Color SlowedColor = new Color(0.45f, 0.85f, 0.75f, 1f);

        private static readonly List<EnemyAgent> ActiveAgents = new List<EnemyAgent>();
        private static EnemyBehaviorSettings _defaultSettings;

        private Transform[] _route = Array.Empty<Transform>();
        private int _routeIndex;
        private bool _holdAtRouteEnd;
        private bool _reportedExit;
        private bool _halted;
        private PrototypePlayerController _player;
        private BaseCore _baseCore;
        private EnemyBehaviorSettings _settings;
        private NavMeshAgent _navAgent;
        private EnemyMeleeAttack _meleeAttack;
        private Vitality _vitality;
        private WorldHealthBar _healthBar;
        private EnemyDefinition _definition;
        private Renderer _bodyRenderer;
        private IReadOnlyList<Renderer> _modelRenderers;
        private float _modelTopHeight = float.NaN;
        private MaterialPropertyBlock _tintBlock;
        private int _tintState;
        private readonly EnemyStatusEffects _status = new EnemyStatusEffects();

        /// <summary>目前啟用中的敵人（含已死亡但尚未銷毀者，使用前請檢查 IsAlive）。</summary>
        public static IReadOnlyList<EnemyAgent> Active => ActiveAgents;

        public event Action<EnemyAgent> Exited;
        public event Action<EnemyAgent> Killed;

        /// <summary>被寶石鉚釘命中、套用狀態效果時觸發（特效用）。</summary>
        public event Action<GemDefinition> GemEffectApplied;

        public string WaveId { get; private set; }

        /// <summary>生成時的出生點 ID（路線箭頭用來判斷敵人走在哪條路線上）。</summary>
        public string SpawnPointId { get; private set; }

        /// <summary>生成時指定的道路 ID；沒有指定道路時為空字串。</summary>
        public string PathId { get; private set; }
        public string EnemyTypeId { get; private set; }
        public bool IsBoss { get; private set; }
        public int Reward { get; private set; }
        public bool IsAlive => _vitality != null && _vitality.IsAlive;
        public Faction Faction => Faction.Enemy;
        public Transform TargetTransform => transform;
        public float CurrentHealth => _vitality != null ? _vitality.Current : 0f;
        public float MaxHealth => _vitality != null ? _vitality.Maximum : 100f;

        /// <summary>目前是否在蒸汽中被軟化（只有會被蒸汽軟化的敵人，例如巨獸）。</summary>
        public bool IsSoftened => _definition != null && _definition.SoftenedBySteam && SteamVent.IsInSteam(transform.position);

        /// <summary>寶石附加的狀態效果（灼燒、緩速）。</summary>
        public EnemyStatusEffects Status => _status;

        /// <summary>目前受到鉚釘傷害的倍率。</summary>
        public float CurrentRivetDamageMultiplier => _definition != null ? _definition.GetRivetDamageMultiplier(IsSoftened) : 1f;

        private Vector3 AttackOrigin => transform.position + Vector3.up * 0.7f;

        /// <param name="route">依序要走過的路徑點；最後一點是攻擊目標前的停留位置。</param>
        /// <param name="holdAtRouteEnd">true：走完路線後停住並持續攻擊目標（圍攻）；false：攻擊一次後離場。</param>
        public void Initialize(
            EnemyDefinition definition,
            string waveId,
            string spawnPointId,
            string pathId,
            Transform[] route,
            PrototypePlayerController player,
            BaseCore baseCore,
            EnemyBehaviorSettings settings,
            bool holdAtRouteEnd)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definition = definition;
            EnemyTypeId = definition.EnemyTypeId;
            IsBoss = definition.IsBoss;
            Reward = definition.Reward;
            WaveId = waveId;
            SpawnPointId = spawnPointId ?? string.Empty;
            PathId = pathId ?? string.Empty;
            _route = route ?? Array.Empty<Transform>();
            _holdAtRouteEnd = holdAtRouteEnd;
            _player = player;
            _baseCore = baseCore;
            _settings = settings != null ? settings : DefaultSettings;
            _meleeAttack = new EnemyMeleeAttack(definition.ContactDamage, definition.AttackInterval);

            _vitality = gameObject.AddComponent<Vitality>();
            _vitality.Changed += HandleVitalityChanged;
            _vitality.Depleted += HandleDepleted;
            _vitality.Initialize(definition.MaxHealth);
            if (IsBoss)
            {
                gameObject.AddComponent<BossAbilityController>().Configure(this, player);
            }

            _healthBar = WorldHealthBar.Create(
                transform,
                new Vector3(0f, HealthBarLocalHeight(), 0f),
                PrototypeMaterialRole.Enemy,
                IsBoss ? 4f : 1.5f);
            _healthBar.SetValue(CurrentHealth, MaxHealth);

            // 灰化視覺：走過的地面留下灰斑（只有外觀）。
            gameObject.AddComponent<GreyStainTrail>();

            if (CreateNavAgent(definition.MoveSpeed))
            {
                SetNextDestination();
            }
        }

        private static EnemyBehaviorSettings DefaultSettings
        {
            get
            {
                if (_defaultSettings == null)
                {
                    _defaultSettings = ScriptableObject.CreateInstance<EnemyBehaviorSettings>();
                    _defaultSettings.hideFlags = HideFlags.HideAndDontSave;
                }

                return _defaultSettings;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActiveAgents() => ActiveAgents.Clear();

        private void OnEnable() => ActiveAgents.Add(this);

        private void OnDisable() => ActiveAgents.Remove(this);

        /// <summary>停止所有行動（移動與攻擊），例如關卡已判定失敗時。</summary>
        public void Halt()
        {
            _halted = true;
            SetMoving(false);
        }

        public void TakeDamage(float amount)
        {
            _vitality?.TakeDamage(amount);
        }

        /// <summary>防禦塔鉚釘的傷害：依敵人資料的鉚釘倍率（與是否在蒸汽中）調整。</summary>
        public void TakeRivetDamage(float amount)
        {
            _vitality?.TakeDamage(amount * CurrentRivetDamageMultiplier);
        }

        /// <summary>寶石效果：灼燒與緩速（見 <see cref="EnemyStatusEffects"/>）。</summary>
        public void ApplyGemEffect(GemDefinition gem)
        {
            if (IsAlive && gem != null)
            {
                _status.Apply(gem);
                GemEffectApplied?.Invoke(gem);
            }
        }

        private void Update()
        {
            if (!IsAlive || _halted || _navAgent == null)
            {
                return;
            }

            var burnDamage = _status.Tick(Time.deltaTime);
            if (burnDamage > 0f)
            {
                TakeRivetDamage(burnDamage);
                if (!IsAlive)
                {
                    return;
                }
            }

            _navAgent.speed = _definition.MoveSpeed * _status.SpeedMultiplier;
            UpdateTint();
            _meleeAttack.Tick(Time.deltaTime);
            if (_player != null && _player.IsAlive &&
                Vector3.Distance(transform.position, _player.transform.position) <= _settings.AttackDistance)
            {
                SetMoving(false);
                _meleeAttack.TryAttack(_player, AttackOrigin);
                return;
            }

            if (_routeIndex < _route.Length)
            {
                SetMoving(true);
                if (!_navAgent.pathPending &&
                    _navAgent.remainingDistance <= _settings.WaypointArrivalDistance)
                {
                    _routeIndex++;
                    SetNextDestination();
                }

                return;
            }

            SetMoving(false);
            AttackAtRouteEnd();
        }

        /// <summary>
        /// 路線走完後的行為。圍攻與 Boss：停在原地持續攻擊（目標已毀壞時仍留在原地）；
        /// 其他敵人：立即攻擊一次後離場。
        /// </summary>
        private void AttackAtRouteEnd()
        {
            if (_holdAtRouteEnd || IsBoss)
            {
                if (_baseCore != null)
                {
                    _meleeAttack.TryAttack(_baseCore, AttackOrigin);
                }

                return;
            }

            if (_baseCore != null)
            {
                _meleeAttack.AttackImmediately(_baseCore, AttackOrigin);
            }

            ReportExit();
            Destroy(gameObject);
        }

        private bool CreateNavAgent(float moveSpeed)
        {
            if (!NavMesh.SamplePosition(transform.position, out var hit, NavMeshSampleRadius, NavMesh.AllAreas))
            {
                Debug.LogError($"{name} 的出生點附近沒有 NavMesh，敵人無法移動。請確認場景中有 LevelNavMesh。", this);
                return false;
            }

            // NavMeshAgent 的位置是腳底；baseOffset 讓模型中心高於地面（以本地座標計算）。
            var bodyRenderer = GetComponent<Renderer>();
            var footOffset = bodyRenderer != null ? transform.position.y - bodyRenderer.bounds.min.y : 0f;

            // NavMeshAgent 啟用時會立刻把物件貼到 NavMesh 上；先停用物件，設定好 baseOffset 再啟用，
            // 避免出生當幀以 baseOffset = 0 貼地而半埋進地面。
            gameObject.SetActive(false);
            _navAgent = gameObject.AddComponent<NavMeshAgent>();
            _navAgent.baseOffset = footOffset / Mathf.Max(0.0001f, transform.lossyScale.y);
            _navAgent.speed = moveSpeed;
            _navAgent.acceleration = _settings.Acceleration;
            _navAgent.angularSpeed = _settings.AngularSpeed;
            _navAgent.stoppingDistance = 0f;
            _navAgent.obstacleAvoidanceType = _settings.AvoidOtherEnemies
                ? ObstacleAvoidanceType.LowQualityObstacleAvoidance
                : ObstacleAvoidanceType.NoObstacleAvoidance;
            transform.position = hit.position + Vector3.up * footOffset;
            gameObject.SetActive(true);
            return _navAgent.isOnNavMesh;
        }

        /// <summary>把目的地設為下一個有效路徑點；略過遺失或無法規劃路徑的點。</summary>
        private void SetNextDestination()
        {
            for (; _routeIndex < _route.Length; _routeIndex++)
            {
                var waypoint = _route[_routeIndex];
                if (waypoint == null)
                {
                    continue;
                }

                // 中途點不減速，直接轉向下一點；最後一點才煞車停在終點。
                _navAgent.autoBraking = _routeIndex == _route.Length - 1;
                if (_navAgent.SetDestination(waypoint.position))
                {
                    return;
                }

                Debug.LogWarning($"{name} 無法規劃到路徑點 {waypoint.name} 的路線，略過此點。", this);
            }
        }

        private void SetMoving(bool moving)
        {
            if (_navAgent == null || !_navAgent.isOnNavMesh || _navAgent.isStopped != moving)
            {
                return;
            }

            _navAgent.isStopped = !moving;
            if (!moving)
            {
                _navAgent.velocity = Vector3.zero;
            }
        }

        /// <summary>
        /// 外觀提示：被蒸汽軟化時調淡（讓玩家看得出鉚釘這時打得動），灼燒時偏橘、緩速時偏青綠。
        /// 同時有多種狀態時依軟化、灼燒、緩速的順序取一種。
        /// </summary>
        /// <summary>
        /// 使用外觀模型時，由生成者在 Initialize 之前設定模型的 Renderer：
        /// 狀態變色改套用在模型上，血條放在模型頂端上方。
        /// </summary>
        public void SetModel(IReadOnlyList<Renderer> renderers, float topHeight)
        {
            _modelRenderers = renderers;
            _modelTopHeight = topHeight;
        }

        /// <summary>血條的本地高度：有模型時放在模型頂端上方 0.4，否則沿用原本的固定高度。</summary>
        private float HealthBarLocalHeight()
        {
            var fallback = IsBoss ? 1.65f : 1.45f;
            if (float.IsNaN(_modelTopHeight))
            {
                return fallback;
            }

            return Mathf.Max(fallback, (_modelTopHeight + 0.4f - transform.position.y) / Mathf.Max(0.0001f, transform.lossyScale.y));
        }

        private void UpdateTint()
        {
            var state = IsSoftened ? 1 : _status.IsBurning ? 2 : _status.IsSlowed ? 3 : 0;
            if (state == _tintState)
            {
                return;
            }

            _tintState = state;
            if (_modelRenderers != null && _modelRenderers.Count > 0)
            {
                // 只變色身體（蒙皮網格）；半透明的煙霧片不變色，避免變成不透明色塊。
                foreach (var renderer in _modelRenderers)
                {
                    if (renderer is SkinnedMeshRenderer)
                    {
                        ApplyTint(renderer, state);
                    }
                }

                return;
            }

            _bodyRenderer ??= GetComponent<Renderer>();
            ApplyTint(_bodyRenderer, state);
        }

        private void ApplyTint(Renderer renderer, int state)
        {
            if (renderer == null)
            {
                return;
            }

            _tintBlock ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_tintBlock);
            if (state == 0)
            {
                _tintBlock.Clear();
            }
            else
            {
                _tintBlock.SetColor(BaseColorId, state == 1 ? SoftenedColor : state == 2 ? BurningColor : SlowedColor);
            }

            renderer.SetPropertyBlock(_tintBlock);
        }

        private void HandleVitalityChanged(float current, float maximum)
        {
            if (_healthBar != null) _healthBar.SetValue(current, maximum);
        }

        private void HandleDepleted()
        {
            Killed?.Invoke(this);
            ReportExit();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_vitality != null)
            {
                _vitality.Changed -= HandleVitalityChanged;
                _vitality.Depleted -= HandleDepleted;
            }

            ReportExit();
        }

        private void ReportExit()
        {
            if (_reportedExit)
            {
                return;
            }

            _reportedExit = true;
            Exited?.Invoke(this);
        }
    }
}
