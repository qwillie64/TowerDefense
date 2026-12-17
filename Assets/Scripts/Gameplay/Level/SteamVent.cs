using System;
using System.Collections.Generic;
using CyberWizard.Core;
using UnityEngine;
using UnityEngine.AI;

namespace CyberWizard.Gameplay.Level
{
    /// <summary>
    /// 蒸汽排氣孔：運作中的排氣孔以 NavMeshObstacle 在 NavMesh 上挖洞（半徑 blockRadius），
    /// 敵人規劃路線時完全無法通過，會自動繞開；effectRadius 內視為「在蒸汽中」，
    /// 供受蒸汽影響的敵人（例如巨獸）查詢（<see cref="IsInSteam"/>）。
    /// 部分排氣孔一開始關閉，需要玩家靠近並指向後按 R 開啟（由 SteamVentInteractor 呼叫 <see cref="TryOpen"/>）。
    /// 這類排氣孔的開關（閥門）放在道路外側的 <see cref="Valve"/> 位置（子物件，啟動時同樣貼地），不擋在路上。
    /// 外觀由同物件上的 SteamVentVisual 負責；本元件只管理狀態與規則。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SteamVent : MonoBehaviour
    {
        private static readonly List<SteamVent> ActiveVents = new List<SteamVent>();

        [SerializeField, Tooltip("場景開始時是否已在噴蒸汽。")]
        private bool startActive = true;

        [SerializeField, Tooltip("玩家可以靠近並按 R 開啟（只能開啟，不能關閉）。")]
        private bool playerCanOpen;

        [SerializeField, Min(0.5f), Tooltip("敵人完全無法通過的半徑（NavMesh 挖洞範圍）。暫定值。")]
        private float blockRadius = 2.5f;

        [SerializeField, Min(0.5f), Tooltip("視為「在蒸汽中」的水平半徑；應大於 blockRadius，敵人貼著蒸汽繞過時才會受影響。暫定值。")]
        private float effectRadius = 4.5f;

        [SerializeField, Tooltip("啟動時把本物件貼到下方地面（Raycast）。")]
        private bool snapToGround = true;

        [SerializeField, Tooltip("玩家可開啟時：開關（閥門）的位置，應為本物件的子物件並放在道路外側。未設定時開關放在排氣孔旁邊。")]
        private Transform valve;

        private NavMeshObstacle _obstacle;
        private readonly RaycastHit[] _groundHits = new RaycastHit[16];

        /// <summary>運作狀態改變時觸發（參數為新的狀態）。</summary>
        public event Action<bool> StateChanged;

        public bool IsActive { get; private set; }
        public bool PlayerCanOpen => playerCanOpen;
        public bool CanBeOpenedByPlayer => playerCanOpen && !IsActive && !OpenLocked;

        /// <summary>尚未開放玩家開啟（由關卡流程控制，例如教學在巨獸接近時才開放）。</summary>
        public bool OpenLocked { get; set; }
        public float BlockRadius => blockRadius;
        public float EffectRadius => effectRadius;

        /// <summary>開關（閥門）的位置；未設定時為 null。</summary>
        public Transform Valve => valve;

        /// <summary>目前運作中的排氣孔。</summary>
        public static IReadOnlyList<SteamVent> Active => ActiveVents;

        /// <summary>世界座標的點是否在任一運作中排氣孔的蒸汽範圍內（只比較水平距離）。</summary>
        public static bool IsInSteam(Vector3 position)
        {
            for (var index = 0; index < ActiveVents.Count; index++)
            {
                var vent = ActiveVents[index];
                var offset = position - vent.transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude <= vent.effectRadius * vent.effectRadius)
                {
                    return true;
                }
            }

            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActiveVents() => ActiveVents.Clear();

        private void Awake()
        {
            _obstacle = gameObject.AddComponent<NavMeshObstacle>();
            _obstacle.shape = NavMeshObstacleShape.Capsule;
            _obstacle.radius = blockRadius;
            _obstacle.height = 4f;
            _obstacle.center = new Vector3(0f, 2f, 0f);
            _obstacle.carving = true;
            _obstacle.carveOnlyStationary = true;
            _obstacle.enabled = false;
        }

        // 在 Start 才貼地與套用初始狀態：地面與平台的碰撞網格在各自的 OnEnable 才產生（物件之間的 Awake 順序不固定），
        // LevelNavMesh（執行順序最前）也已在自己的 Start 建好 NavMesh。
        private void Start()
        {
            if (snapToGround)
            {
                transform.position = SnapToGround(transform.position, transform.position);
                if (valve != null)
                {
                    valve.position = SnapToGround(valve.position, valve.position);
                }
            }

            SetActive(startActive);
        }

        /// <summary>玩家開啟排氣孔；只有可由玩家開啟、目前關閉且未被鎖定時有效。</summary>
        public bool TryOpen()
        {
            if (!CanBeOpenedByPlayer)
            {
                return false;
            }

            SetActive(true);
            return true;
        }

        /// <summary>設定運作狀態：開始／停止噴蒸汽與阻擋敵人。</summary>
        public void SetActive(bool active)
        {
            if (_obstacle != null)
            {
                _obstacle.enabled = active;
            }

            var changed = IsActive != active;
            IsActive = active;
            ActiveVents.Remove(this);
            if (active && isActiveAndEnabled)
            {
                ActiveVents.Add(this);
            }

            if (changed)
            {
                StateChanged?.Invoke(active);
            }
        }

        private void OnEnable()
        {
            if (IsActive && !ActiveVents.Contains(this))
            {
                ActiveVents.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveVents.Remove(this);
        }

        private Vector3 SnapToGround(Vector3 position, Vector3 fallback)
        {
            var origin = position + Vector3.up * 20f;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 60f, ~0, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var result = fallback;
            for (var index = 0; index < count; index++)
            {
                var hit = _groundHits[index];
                if (hit.distance >= best || hit.collider.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<IDamageable>() != null)
                {
                    continue;
                }

                best = hit.distance;
                result = hit.point;
            }

            return result;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, blockRadius);
            Gizmos.color = new Color(0.6f, 0.9f, 1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, effectRadius);
        }
    }
}
