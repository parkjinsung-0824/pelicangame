using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 집 섬 상점: 상인이 늘 그 자리에 있고 [E] 로 상점을 엶. 모든 물건을 항상 팔고 구매 제한 없음.
    /// 지도는 지금 갈 수 있는 섬 것만, 배(나무배·보트·요트)는 종류마다 한 척씩
    public class HomeShop : Interactable
    {
        public static HomeShop I { get; private set; }
        public readonly List<ShopItemData> stock = new List<ShopItemData>();
        readonly HashSet<ShopItemData> ownedBoats = new HashSet<ShopItemData>();
        GameManager GM { get { return GameManager.I; } }

        protected override void OnEnable() { base.OnEnable(); I = this; }

        public override string Prompt { get { return ShopUI.I != null && !ShopUI.I.IsOpen ? "[E] Shop" : ""; } }
        public override void Interact(PelicanInteractor who) { if (ShopUI.I != null) ShopUI.I.Open(); }

        [Tooltip("상인 (이 앞 range m 안에서만 상점이 열림). 비우면 자식에서 NPC_Merchant 를 찾음")] public Transform merchant;
        [Tooltip("상인 중심에서 앞쪽으로 이만큼(m) 나간 곳(상인 앞면)부터 거리를 잼")] public float merchantFront = 0.8f;
        /// 거리 기준: 상인 바로 앞
        public override Vector3 InteractPoint
        {
            get
            {
                if (merchant == null) merchant = transform.Find("NPC_Merchant");
                if (merchant == null) return transform.position;
                Vector3 f = merchant.forward; f.y = 0f;
                return merchant.position + (f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.zero) * merchantFront;
            }
        }

        public bool Owned(ShopItemData d) { return false; } // 배는 개수 제한 없이 몇 척이든 살 수 있음

        public int PriceOf(ShopItemData d)
        {
            return d.fixedPrice > 0 ? d.fixedPrice : Mathf.RoundToInt(d.priceRareUnits * GM.balance.RareUnit);
        }

        static bool IsGun(ItemKind k) { return Names.IsGun(k); }

        /// 진열 목록 다시 만들기: 지도가 맨 앞, 나머지는 싼 것부터.
        /// 총 종류끼리, 배 종류끼리는 한 덩어리로 붙어 있음 (덩어리 자리는 그 안에서 제일 싼 것 가격 기준, 안에서도 싼 것부터)
        public void Refresh()
        {
            stock.Clear();
            var maps = new List<ShopItemData>();
            var guns = new List<ShopItemData>();
            var boats = new List<ShopItemData>();
            var ammo = new List<ShopItemData>();
            var groups = new List<List<ShopItemData>>();
            foreach (var it in GM.database.shopItems)
            {
                if (it == null || it.kind == ItemKind.IslandUpgrade || it.kind == ItemKind.Bait) continue;
                if (it.kind == ItemKind.Steroid || it.kind == ItemKind.Soju || it.kind == ItemKind.Beer) continue; // 스테로이드·술(소주·맥주)은 상점에서 안 팖
                if (it.kind == ItemKind.Map && (StoryManager.I == null || StoryManager.I.NextMapForSale() < 0)) continue; // 지금 갈 수 있는 섬 지도만
                if (it.kind == ItemKind.Map) maps.Add(it);
                else if (it.kind == ItemKind.Boat) boats.Add(it);
                else if (IsGun(it.kind)) guns.Add(it);
                else if (it.kind == ItemKind.Ammo) ammo.Add(it);
                else groups.Add(new List<ShopItemData> { it });
            }
            System.Comparison<ShopItemData> byPrice = (a, b) => PriceOf(a).CompareTo(PriceOf(b));
            // 총: 싼 것부터, 각 총 바로 뒤에 그 총 탄약
            guns.Sort(byPrice); ammo.Sort(byPrice);
            var gunBlock = new List<ShopItemData>();
            foreach (var g in guns)
            {
                gunBlock.Add(g);
                foreach (var a in ammo) if (a.ammoFor == g.kind) gunBlock.Add(a);
            }
            foreach (var a in ammo) if (!gunBlock.Contains(a)) gunBlock.Add(a); // 맞는 총이 없는 탄약은 맨 뒤
            if (gunBlock.Count > 0) groups.Add(gunBlock);
            if (boats.Count > 0) groups.Add(boats);
            foreach (var g in groups) if (g != gunBlock) g.Sort(byPrice);
            groups.Sort((a, b) => PriceOf(a[0]).CompareTo(PriceOf(b[0])));
            maps.Sort(byPrice);
            stock.AddRange(maps);
            foreach (var g in groups) stock.AddRange(g);
        }

        /// 산 배를 인벤토리로 (같은 배가 있는 칸에 쌓이거나 빈 칸에, 꽉 차면 앞에 떨어짐). 상인 배에서 사도 똑같음
        public static void GiveBoatItem(ShopItemData d, Vector3 fallbackPos)
        {
            var gm = GameManager.I;
            gm.hasBoat = true;
            var pl = gm.player;
            Vector3 bpos = pl != null ? pl.transform.position + Vector3.up * 1.5f : fallbackPos;
            var item = Boat.CreateItem(d, bpos);
            var inv = pl != null ? pl.GetComponent<PelicanInventory>() : null;
            int slot = inv != null ? inv.FindSlotFor(item) : -1;
            if (slot < 0 || !inv.Add(slot, item)) item.Drop(Vector3.up * 2f);
        }

        public void Buy(ShopItemData d)
        {
            if (d == null) return;
            int price = PriceOf(d);
            int mi = -1;
            if (d.kind == ItemKind.Map)
            {
                mi = StoryManager.I != null ? StoryManager.I.NextMapForSale() : -1;
                if (mi < 0) { GM.Toast("지금은 살 수 있는 지도가 없어요"); return; }
            }
            if (!GM.TrySpend(price)) { GM.Toast("돈이 부족해요"); return; }
            if (d.kind == ItemKind.Boat)
            {
                ownedBoats.Add(d);
                GiveBoatItem(d, transform.position + Vector3.up * 2f);
                GM.Toast(d.displayName + " 구매!");
                return;
            }
            var p = GM.player;
            Vector3 pos = p != null ? p.transform.position + p.transform.forward * 1.5f + Vector3.up * 1.5f : transform.position + Vector3.up * 2f;
            if (d.kind == ItemKind.Map)
            {
                StoryManager.I.SpawnMap(mi, pos);
                GM.Toast(StoryManager.MapName(mi) + " 구매!");
                return;
            }
            var item = GM.SpawnShopItem(d, pos);
            // 산 물건은 바로 인벤토리로 (같은 물건 칸에 쌓거나 빈 칸). 다른 물건으로 꽉 차 있으면 지금처럼 앞에 떨어짐
            var inv = p != null ? p.GetComponent<PelicanInventory>() : null;
            int slot = inv != null && item != null ? inv.FindSlotFor(item) : -1;
            if (slot >= 0) inv.Add(slot, item); // 못 넣으면 그대로 앞에 떨어짐
            GM.Toast(d.displayName + " 구매!");
        }
    }
}
