using UnityEngine;

namespace CyberWizard.Data
{
    [CreateAssetMenu(
        fileName = "EnemyDefinition",
        menuName = "CyberWizard/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [SerializeField] private string enemyTypeId = "enemy_level0";
        [SerializeField] private string displayName = "Level 0 敵人";
        [SerializeField, Min(1f)] private float maxHealth = 50f;
        [SerializeField, Min(0.1f)] private float moveSpeed = 3f;
        [SerializeField, Min(0f)] private float contactDamage = 3f;
        [SerializeField, Min(0)] private int reward = 150;
        [SerializeField, Min(0.05f)] private float attackInterval = 1f;
        [SerializeField] private PrimitiveType prototypeShape = PrimitiveType.Capsule;
        [SerializeField] private Vector3 prototypeScale = new Vector3(0.8f, 1f, 0.8f);
        [SerializeField] private bool isBoss;

        [Header("外觀模型")]
        [SerializeField, Tooltip("敵人的外觀模型（例如 Art/GreySoldier/GreySoldier.fbx）；未設定時顯示 prototypeShape 幾何。" +
                                 "碰撞、尋路與受擊判定仍使用 prototypeShape 與 prototypeScale。")]
        private GameObject modelPrefab;

        [SerializeField, Min(0.1f), Tooltip("模型高度（世界單位）；模型依此等比例縮放，腳底對齊碰撞體底部。")]
        private float modelHeight = 2f;

        [Header("鉚釘傷害倍率（只影響防禦塔鉚釘，玩家攻擊不受影響）")]
        [SerializeField, Min(0f), Tooltip("平常受到鉚釘傷害的倍率；0.9 表示減傷 10%。")]
        private float rivetDamageMultiplier = 1f;

        [SerializeField, Tooltip("在蒸汽範圍內會被軟化（受到鉚釘傷害改用 steamRivetDamageMultiplier）。")]
        private bool softenedBySteam;

        [SerializeField, Min(0f), Tooltip("在蒸汽中受到鉚釘傷害的倍率（取代 rivetDamageMultiplier）；1.2 表示比原始傷害多 20%。")]
        private float steamRivetDamageMultiplier = 1f;

        public string EnemyTypeId => enemyTypeId;
        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float ContactDamage => contactDamage;
        public int Reward => reward;
        public float AttackInterval => attackInterval;
        public PrimitiveType PrototypeShape => prototypeShape;
        public Vector3 PrototypeScale => prototypeScale;
        public bool IsBoss => isBoss;
        public GameObject ModelPrefab => modelPrefab;
        public float ModelHeight => modelHeight;
        public float RivetDamageMultiplier => rivetDamageMultiplier;
        public bool SoftenedBySteam => softenedBySteam;
        public float SteamRivetDamageMultiplier => steamRivetDamageMultiplier;

        /// <summary>受到鉚釘傷害時的倍率：在蒸汽中且會被軟化時用蒸汽倍率，否則用平常的倍率。</summary>
        public float GetRivetDamageMultiplier(bool inSteam)
        {
            return softenedBySteam && inSteam ? steamRivetDamageMultiplier : rivetDamageMultiplier;
        }

        private void OnValidate()
        {
            maxHealth = Mathf.Max(1f, maxHealth);
            moveSpeed = Mathf.Max(0.1f, moveSpeed);
            contactDamage = Mathf.Max(0f, contactDamage);
            reward = Mathf.Max(0, reward);
            attackInterval = Mathf.Max(0.05f, attackInterval);
            rivetDamageMultiplier = Mathf.Max(0f, rivetDamageMultiplier);
            steamRivetDamageMultiplier = Mathf.Max(0f, steamRivetDamageMultiplier);
            prototypeScale.x = Mathf.Max(0.1f, prototypeScale.x);
            prototypeScale.y = Mathf.Max(0.1f, prototypeScale.y);
            prototypeScale.z = Mathf.Max(0.1f, prototypeScale.z);
        }
    }
}
