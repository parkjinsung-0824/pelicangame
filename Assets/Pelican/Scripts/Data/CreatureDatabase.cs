using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    [CreateAssetMenu(menuName = "Pelican/Database", fileName = "PelicanDatabase")]
    public class CreatureDatabase : ScriptableObject
    {
        public List<CreatureData> creatures = new List<CreatureData>();
        public List<ShopItemData> shopItems = new List<ShopItemData>();
        [Tooltip("바닥에 떨어지는 코인 모델 (비우면 임시 모델)")] public GameObject coinPrefab;
        [Tooltip("이 금액 이상이면 돈주머니 모델")] public int moneyBagFrom = 500;
        public GameObject moneyBagPrefab;
        [Tooltip("이 금액 이상이면 금괴 모델")] public int goldBarFrom = 3000;
        public GameObject goldBarPrefab;

        /// 금액에 맞는 돈 모델 (코인 → 돈주머니 → 금괴)
        public GameObject MoneyPrefab(int amount)
        {
            if (amount >= goldBarFrom && goldBarPrefab != null) return goldBarPrefab;
            if (amount >= moneyBagFrom && moneyBagPrefab != null) return moneyBagPrefab;
            return coinPrefab;
        }
    }
}
