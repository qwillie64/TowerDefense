using CyberWizard.Data;
using UnityEngine;

namespace CyberWizard.Gameplay.Enemies
{
    /// <summary>
    /// 敵人身上的寶石狀態效果（純計時邏輯，不是 MonoBehaviour，由 EnemyAgent 每幀推進）：
    /// - 灼燒：持續期間每秒造成 DamagePerSecond 傷害；再次命中時重新計時，取較高的每秒傷害（不疊加）。
    /// - 緩速：持續期間移動速度乘上倍率；再次命中時重新計時，取較強（較小）的倍率（不疊加）。
    /// </summary>
    public sealed class EnemyStatusEffects
    {
        private float _burnRemaining;
        private float _burnDamagePerSecond;
        private float _slowRemaining;
        private float _slowMultiplier = 1f;

        public bool IsBurning => _burnRemaining > 0f;
        public bool IsSlowed => _slowRemaining > 0f;
        public float BurnDamagePerSecond => IsBurning ? _burnDamagePerSecond : 0f;

        /// <summary>目前的移動速度倍率（沒有緩速時為 1）。</summary>
        public float SpeedMultiplier => IsSlowed ? _slowMultiplier : 1f;

        public void Apply(GemDefinition gem)
        {
            if (gem == null)
            {
                return;
            }

            if (gem.HasBurn)
            {
                _burnDamagePerSecond = IsBurning ? Mathf.Max(_burnDamagePerSecond, gem.BurnDamagePerSecond) : gem.BurnDamagePerSecond;
                _burnRemaining = Mathf.Max(_burnRemaining, gem.BurnDuration);
            }

            if (gem.HasSlow)
            {
                _slowMultiplier = IsSlowed ? Mathf.Min(_slowMultiplier, gem.SlowMultiplier) : gem.SlowMultiplier;
                _slowRemaining = Mathf.Max(_slowRemaining, gem.SlowDuration);
            }
        }

        /// <summary>推進 deltaTime 秒；回傳這段時間的灼燒傷害（尚未套用到血量）。</summary>
        public float Tick(float deltaTime)
        {
            deltaTime = Mathf.Max(0f, deltaTime);
            var burnDamage = 0f;
            if (IsBurning)
            {
                burnDamage = _burnDamagePerSecond * Mathf.Min(deltaTime, _burnRemaining);
                _burnRemaining -= deltaTime;
            }

            if (IsSlowed)
            {
                _slowRemaining -= deltaTime;
            }

            return burnDamage;
        }
    }
}
