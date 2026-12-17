using System;
using CyberWizard.Gameplay.Player;
using CyberWizard.Infrastructure;
using UnityEngine;

namespace CyberWizard.Gameplay.Level
{
    /// <summary>
    /// 玩家開啟蒸汽閥：視角指向排氣孔（管線）或它在道路外側的開關，且玩家與其中之一的水平距離在 interactionRadius 內時，按 R 開啟。
    /// 只有設定為「玩家可開啟」且目前關閉的排氣孔有效。目前指向的排氣孔透過 CurrentVent 提供給 HUD；
    /// 不論距離、只要視角指向的排氣孔透過 AimedVent 提供給開關與管線的連線提示。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SteamVentInteractor : MonoBehaviour
    {
        [SerializeField] private PrototypePlayerController player;

        [SerializeField, Tooltip("視角 Raycast 的來源攝影機；未設定時使用 Camera.main。")]
        private Camera viewCamera;

        [SerializeField, Min(0.5f), Tooltip("玩家與排氣孔中心的水平距離小於此值時可操作。暫定值。")]
        private float interactionRadius = 6f;

        [SerializeField, Min(1f)] private float aimRayDistance = 40f;
        [SerializeField] private LayerMask aimLayers = Physics.DefaultRaycastLayers;

        private readonly RaycastHit[] _aimHits = new RaycastHit[16];

        /// <summary>玩家成功開啟排氣孔時觸發。</summary>
        public event Action<SteamVent> VentOpened;

        /// <summary>靠近且指向的排氣孔（不論是否可開啟）；沒有則為 null。</summary>
        public SteamVent CurrentVent { get; private set; }

        /// <summary>視角指向的排氣孔（管線或開關，不限距離）；沒有則為 null。</summary>
        public SteamVent AimedVent { get; private set; }

        private void Update()
        {
            RefreshCurrentVent();
            if (CurrentVent != null && GameInput.InteractPressed)
            {
                TryOpenCurrentVent();
            }
        }

        /// <summary>立即重新判斷目前指向的排氣孔。</summary>
        public void RefreshCurrentVent()
        {
            AimedVent = FindAimedVent();
            CurrentVent = AimedVent != null && IsWithinReach(AimedVent) ? AimedVent : null;
        }

        /// <summary>開啟目前指向的排氣孔；不可開啟或沒有指向時回傳 false。</summary>
        public bool TryOpenCurrentVent()
        {
            var vent = CurrentVent;
            if (vent == null || !vent.TryOpen())
            {
                return false;
            }

            VentOpened?.Invoke(vent);
            return true;
        }

        private bool IsWithinReach(SteamVent vent)
        {
            var playerPosition = player.transform.position;
            return PlayerAim.IsWithinHorizontalRadius(vent.transform.position, playerPosition, interactionRadius) ||
                   (vent.Valve != null && PlayerAim.IsWithinHorizontalRadius(vent.Valve.position, playerPosition, interactionRadius));
        }

        private SteamVent FindAimedVent()
        {
            if (player == null || !player.IsAlive || !player.InputEnabled)
            {
                return null;
            }

            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }

            var aimed = PlayerAim.FindAimedCollider(viewCamera, player.transform, aimRayDistance, aimLayers, _aimHits);
            return aimed != null ? aimed.GetComponentInParent<SteamVent>() : null;
        }
    }
}
