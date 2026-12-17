using UnityEngine;

namespace CyberWizard.Data
{
    /// <summary>
    /// 可鑲嵌在塔頂的寶石。鑲嵌後，該塔的鉚釘命中敵人時附加本寶石的效果：
    /// 灼燒（每秒傷害，持續 burnDuration 秒）與緩速（移動速度乘上 slowMultiplier，持續 slowDuration 秒）。
    /// 數值為 0 的效果不套用，所以火屬性只設定灼燒、風屬性只設定緩速。所有數值皆為暫定值。
    /// </summary>
    [CreateAssetMenu(menuName = "CyberWizard/Gem Definition", fileName = "Gem")]
    public sealed class GemDefinition : ItemDefinition
    {
        [Header("塔頂外觀")]
        [SerializeField, Tooltip("鑲在塔頂的寶石材質。使用寶石模型時建議用受光（Lit）並帶發光的材質，才看得出切面。")]
        private Material gemMaterial;

        [SerializeField, Tooltip("鑲在塔頂的寶石模型（例如 Art/Gem/Gem.fbx 中的網格）；未設定時使用旋轉 45° 的方塊。")]
        private Mesh gemMesh;

        [SerializeField, Min(0.1f), Tooltip("寶石模型最長邊的大小（世界單位），模型會依網格邊界自動縮放到這個大小。")]
        private float gemModelSize = 1.8f;

        [Header("灼燒（暫定值）")]
        [SerializeField, Min(0f), Tooltip("每秒灼燒傷害；0 表示沒有灼燒。")]
        private float burnDamagePerSecond;

        [SerializeField, Min(0f), Tooltip("灼燒持續秒數；再次命中時重新計時（不疊加）。")]
        private float burnDuration;

        [Header("緩速（暫定值）")]
        [SerializeField, Range(0.05f, 1f), Tooltip("緩速時的移動速度倍率；1 表示沒有緩速。")]
        private float slowMultiplier = 1f;

        [SerializeField, Min(0f), Tooltip("緩速持續秒數；再次命中時重新計時（不疊加）。")]
        private float slowDuration;

        public Material GemMaterial => gemMaterial;
        public Mesh GemMesh => gemMesh;
        public float GemModelSize => gemModelSize;
        public float BurnDamagePerSecond => burnDamagePerSecond;
        public float BurnDuration => burnDuration;
        public float SlowMultiplier => slowMultiplier;
        public float SlowDuration => slowDuration;
        public bool HasBurn => burnDamagePerSecond > 0f && burnDuration > 0f;
        public bool HasSlow => slowMultiplier < 1f && slowDuration > 0f;
    }
}
