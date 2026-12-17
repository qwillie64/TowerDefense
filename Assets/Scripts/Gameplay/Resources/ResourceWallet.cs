using UnityEngine;

namespace CyberWizard.Gameplay.Resources
{
    public sealed class ResourceWallet : MonoBehaviour
    {
        [SerializeField, Min(0)] private int startingBalance = 100;

        public int Balance { get; private set; }

        private void Awake()
        {
            Balance = startingBalance;
        }

        public bool CanAfford(int amount)
        {
            return amount >= 0 && Balance >= amount;
        }

        public bool TrySpend(int amount)
        {
            if (!CanAfford(amount))
            {
                return false;
            }

            Balance -= amount;
            return true;
        }

        /// <summary>Debug 跳躍用：直接設定能量（不小於 0）。</summary>
        public void DebugSetBalance(int amount)
        {
            Balance = Mathf.Max(0, amount);
        }

        public void Add(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Balance += amount;
        }
    }
}
