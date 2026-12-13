using UnityEngine;

namespace Pelican
{
    /// 보물상자: E로 열면 돈(1,000~10,000원, 비싼 쪽은 드묾)과 아이템 하나가 튀어나옴. 한 번 열면 끝
    public class TreasureChest : Interactable
    {
        [Tooltip("고정 금액 (0이면 GameBalance 보물상자 확률로 무작위)")] public int fixedMoney;
        [Tooltip("같이 나오는 아이템 (예: 섬 업그레이드 미끼)")] public ShopItemData bonusItem;
        public Transform lid;
        public bool opened;

        public override string Prompt { get { return opened ? "" : "[E] Open chest"; } }
        public override float MaxHeightDiff { get { return 1.8f; } }

        public override void Interact(PelicanInteractor who)
        {
            if (opened) return;
            opened = true;
            var gm = GameManager.I;
            int money = fixedMoney > 0 ? fixedMoney : gm.balance.ChestMoneyAt(transform.position); // 집 섬에서 멀수록 많이
            Vector3 pos = transform.position + Vector3.up * 1.2f;
            var w = gm.SpawnCoins(pos, money);
            if (w != null && w.rb != null) w.rb.linearVelocity = (Vector3.up * 4f + Random.insideUnitSphere);
            if (bonusItem != null)
            {
                var b = gm.SpawnShopItem(bonusItem, pos + Vector3.up * 0.4f);
                if (b != null && b.rb != null) b.rb.linearVelocity = Vector3.up * 4.5f + Random.insideUnitSphere;
            }
            DropLoot(pos);
            if (lid != null) lid.localRotation = Quaternion.Euler(-110f, 0f, 0f);
            gm.Toast("보물상자에서 코인 " + money + " 이(가) 나왔다!");
        }

        // ---------- 상자 아이템 (상점 물건 중 하나, 비쌀수록 드묾) ----------
        /// 상자에서 나올 수 있는 물건인지 (섬 업그레이드·미끼·지도·배·나침반은 안 나옴)
        public static bool CanLoot(ShopItemData d)
        {
            if (d == null) return false;
            switch (d.kind)
            {
                case ItemKind.IslandUpgrade: case ItemKind.Bait: case ItemKind.Map: case ItemKind.Boat:
                case ItemKind.Treasure: case ItemKind.Prince: case ItemKind.Harpoon: case ItemKind.Coin: case ItemKind.Corpse: case ItemKind.Mushroom:
                case ItemKind.Compass: // 나침반은 상자에서 안 나옴
                case ItemKind.Worm: // 지렁이 미끼는 게임에서 삭제됨
                case ItemKind.Firewood: // 장작(석탄)은 게임에서 삭제됨
                    return false;
            }
            return true;
        }

        /// 상점 물건 중 하나를 고름: 확률은 가격^-1.3 에 비례 (500원짜리가 5000원짜리보다 약 20배 자주)
        public static ShopItemData RollLoot()
        {
            var gm = GameManager.I; var shop = HomeShop.I;
            if (gm == null || gm.database == null) return null;
            var items = new System.Collections.Generic.List<ShopItemData>(); var w = new System.Collections.Generic.List<float>();
            float sum = 0f;
            foreach (var d in gm.database.shopItems)
            {
                if (!CanLoot(d)) continue;
                int price = shop != null ? shop.PriceOf(d) : Mathf.RoundToInt(d.priceRareUnits * gm.balance.RareUnit);
                float wt = Mathf.Pow(Mathf.Max(100f, price), -1.3f);
                items.Add(d); w.Add(wt); sum += wt;
            }
            if (items.Count == 0) return null;
            float r = Random.value * sum;
            for (int i = 0; i < items.Count; i++) { r -= w[i]; if (r <= 0f) return items[i]; }
            return items[items.Count - 1];
        }

        /// 아이템 하나를 상자 위로 튀어나오게
        public static void DropLoot(Vector3 pos)
        {
            var d = RollLoot(); var gm = GameManager.I;
            if (d == null || gm == null) return;
            var it = gm.SpawnShopItem(d, pos + Vector3.up * 0.5f);
            if (it != null && it.rb != null) it.rb.linearVelocity = Vector3.up * 4.5f + Random.insideUnitSphere * 1.2f;
            gm.Toast(d.displayName + " 이(가) 같이 나왔다!");
        }
    }
}
