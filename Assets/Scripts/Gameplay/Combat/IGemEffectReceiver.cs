using CyberWizard.Data;

namespace CyberWizard.Gameplay.Combat
{
    /// <summary>可被鑲有寶石的塔附加狀態效果（灼燒、緩速）的目標。</summary>
    public interface IGemEffectReceiver
    {
        void ApplyGemEffect(GemDefinition gem);
    }
}
