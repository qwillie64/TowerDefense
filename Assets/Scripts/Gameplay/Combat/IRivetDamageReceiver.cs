namespace CyberWizard.Gameplay.Combat
{
    /// <summary>
    /// 會依「傷害來自防禦塔鉚釘」調整受到傷害的目標（例如巨獸對鉚釘有減傷、在蒸汽中受到更多鉚釘傷害）。
    /// 鉚釘發射物命中時優先呼叫 <see cref="TakeRivetDamage"/>；其他傷害（例如玩家攻擊）仍走 IDamageable.TakeDamage，不受影響。
    /// </summary>
    public interface IRivetDamageReceiver
    {
        void TakeRivetDamage(float amount);
    }
}
