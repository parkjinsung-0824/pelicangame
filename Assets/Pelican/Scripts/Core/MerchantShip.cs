using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 상인 배: shipInterval(10분)마다 와서 shipStay(5분) 정박. 도착 시간은 화면에 표시하지 않음.
    public class MerchantShip : MonoBehaviour
    {
        public static MerchantShip I { get; private set; }
        public enum State { Away, Arriving, Docked, Leaving }

        public Transform shipVisual;
        public Vector3 dockPosition = new Vector3(0, 0, -16f);
        public Vector3 awayPosition = new Vector3(0, 0, -75f);
        public float sailSpeed = 10f;
        public float interactRange = 7f;

        [Header("런타임")]
        public State state;
        public float timer;

        [System.Serializable]
        public class Entry { public ShopItemData data; public int remaining; }
        public readonly List<Entry> stock = new List<Entry>();

        GameManager GM { get { return GameManager.I; } }

        [Header("배 상인")]
        [Tooltip("상인 체력")] public float merchantHp = 250f;
        Creature merchant;
        bool merchantHurt;
        Transform shipTemplate;

        void Awake() { I = this; }

        void Start()
        {
            state = State.Away;
            timer = GM.balance.shipInterval;
            if (shipVisual != null)
            {
                // 상인 배를 빼앗겨도 다음 상인이 새 배를 타고 오도록 원본을 복사해 둠
                shipTemplate = Instantiate(shipVisual, transform);
                shipTemplate.name = shipVisual.name;
                shipTemplate.gameObject.SetActive(false);
                shipVisual.position = awayPosition; shipVisual.gameObject.SetActive(false);
            }
        }

        // ---------- 배 상인 (때리면 도망, 죽이면 배를 빼앗음) ----------
        void SpawnMerchant()
        {
            if (StoryManager.I == null || shipVisual == null) return;
            merchantHurt = false;
            var sp = Spawner.I;
            Vector3 from = shipVisual.position; Vector3 to = Vector3.zero;
            Vector3 stand = from;
            for (float f = 0f; f <= 1f; f += 0.02f)
            {
                Vector3 q = Vector3.Lerp(from, to, f);
                float g = sp != null ? sp.GroundY(q) : -100f;
                if (g > Sea.Level + 0.3f) { stand = Vector3.Lerp(from, to, Mathf.Min(1f, f + 0.03f)); stand.y = sp.GroundY(stand) + 0.1f; break; }
            }
            // 상인 모델 (Resources/NPC/NPC_Merchant). 없으면 임시 모양
            var v = StoryManager.ModelVisual("NPC_Merchant", () =>
            {
                var v0 = new GameObject("Visual"); var t = v0.transform;
                Placeholder.Part(PrimitiveType.Capsule, t, new Vector3(0f, 0.6f, 0f), new Vector3(0.55f, 0.6f, 0.45f), new Color(0.5f, 0.3f, 0.6f));
                Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(0f, 1.45f, 0f), Vector3.one * 0.42f, new Color(0.95f, 0.8f, 0.65f));
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.75f, -0.35f), new Vector3(0.45f, 0.55f, 0.25f), new Color(0.55f, 0.38f, 0.2f));
                Placeholder.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.72f, 0f), new Vector3(0.5f, 0.08f, 0.5f), new Color(0.3f, 0.15f, 0.35f));
                return v0;
            });
            merchant = StoryManager.I.SpawnNPC("배 상인", Habitat.Land, stand, merchantHp, v);
            var b = merchant.gameObject.AddComponent<MerchantBrain>();
            b.C = merchant; merchant.brain = b; b.ship = this; b.stand = stand;
        }

        public void OnMerchantHurt()
        {
            if (merchantHurt) return;
            merchantHurt = true;
            GM.Toast("상인이 배로 도망간다! 놓치기 전에 잡으세요");
        }

        /// 상인이 도망쳐서 배에 탐 → 바로 떠남
        public void MerchantBoarded()
        {
            merchant = null;
            if (state == State.Docked || state == State.Arriving) { state = State.Leaving; GM.Toast("상인 배가 도망친다"); }
        }

        /// 상인을 죽이면 상인 배를 그대로 빼앗음 (상인은 다음에 새 배를 타고 다시 옴)
        public void OnMerchantKilled()
        {
            merchant = null;
            if (shipVisual == null || !shipVisual.gameObject.activeSelf) return;
            var stolen = shipVisual;
            stolen.SetParent(null, true);
            stolen.name = "빼앗은 배";
            var boat = stolen.gameObject.AddComponent<Boat>();
            boat.seat = new Vector3(0f, 2.5f, 0f);
            boat.range = 7f;
            GM.hasBoat = true;
            GM.Toast("상인을 쓰러뜨리고 배를 빼앗았다! ([E] 타기)");
            if (shipTemplate != null)
            {
                shipVisual = Instantiate(shipTemplate, transform);
                shipVisual.name = shipTemplate.name;
                shipVisual.position = awayPosition;
                shipVisual.gameObject.SetActive(false);
            }
            else shipVisual = null;
            state = State.Away;
            timer = GM.balance.shipInterval;
        }

        void Update()
        {
            if (shipVisual == null) return;
            timer -= Time.deltaTime;
            switch (state)
            {
                case State.Away:
                    if (timer <= 0) { state = State.Arriving; shipVisual.gameObject.SetActive(true); }
                    break;
                case State.Arriving:
                    shipVisual.position = Vector3.MoveTowards(shipVisual.position, dockPosition, sailSpeed * Time.deltaTime);
                    if ((shipVisual.position - dockPosition).sqrMagnitude < 0.01f)
                    {
                        state = State.Docked;
                        timer = GM.balance.shipStay;
                        GenerateStock();
                        SpawnMerchant();
                        GM.Toast("상인 배가 도착했다!");
                    }
                    break;
                case State.Docked:
                    if (timer <= 0)
                    {
                        state = State.Leaving; GM.Toast("상인 배가 떠난다");
                        if (merchant != null && !merchant.dead && !merchant.grabbed) { Destroy(merchant.gameObject); merchant = null; } // 상인도 배에 타고 떠남
                    }
                    break;
                case State.Leaving:
                    shipVisual.position = Vector3.MoveTowards(shipVisual.position, awayPosition, sailSpeed * Time.deltaTime);
                    if ((shipVisual.position - awayPosition).sqrMagnitude < 0.01f)
                    {
                        state = State.Away;
                        timer = GM.balance.shipInterval;
                        shipVisual.gameObject.SetActive(false);
                        if (merchant != null && !merchant.dead) { Destroy(merchant.gameObject); merchant = null; }
                    }
                    break;
            }
        }

        [ContextMenu("지금 바로 도착 (테스트)")]
        public void ArriveNow() { if (state == State.Away) timer = 0f; }

        public bool CanShop(Vector3 p)
        {
            if (state != State.Docked || shipVisual == null) return false;
            if (StoryManager.I != null && (merchant == null || merchant.dead || merchantHurt)) return false; // 상인이 있어야 장사함
            if (merchant != null) { Vector3 dm = p - merchant.transform.position; dm.y = 0; if (dm.magnitude < 4f) return true; } // 상인 앞에서도 상점 열림
            Vector3 d = p - shipVisual.position; d.y = 0;
            return d.magnitude < interactRange;
        }

        void GenerateStock()
        {
            stock.Clear();
            var others = new List<ShopItemData>();
            foreach (var it in GM.database.shopItems)
            {
                if (it == null) continue;
                if (it.kind == ItemKind.IslandUpgrade) continue; // 섬 업그레이드는 이제 상인이 안 팖 (퀘스트 미끼로)
                if (it.kind == ItemKind.Steroid || it.kind == ItemKind.Soju || it.kind == ItemKind.Beer) continue; // 스테로이드·술(소주·맥주)은 상점에서 안 팖
                if (it.kind == ItemKind.Boat && GM.hasBoat) continue;   // 보트는 한 번 사면 끝
                if (it.kind == ItemKind.Map && (StoryManager.I != null ? StoryManager.I.NextMapForSale() < 0 : GM.firstMapBought)) continue; // 지금 갈 수 있는 섬 지도만 팖
                if (it.alwaysListed) stock.Add(new Entry { data = it, remaining = it.limitPerVisit });
                else others.Add(it);
            }
            for (int i = others.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var tmp = others[i]; others[i] = others[j]; others[j] = tmp; }
            foreach (var it in others)
            {
                if (stock.Count >= GM.balance.shopSlots) break;
                float chance = it.kind == ItemKind.Sniper ? GM.balance.sniperListChance : it.listChance;
                if (Random.value <= chance) stock.Add(new Entry { data = it, remaining = it.limitPerVisit });
            }
        }

        public int PriceOf(Entry e)
        {
            var B = GM.balance;
            int lv = GM.islandLevel;
            if (e.data.kind == ItemKind.IslandUpgrade) return B.UpgradePriceCoins(lv);
            return Mathf.RoundToInt(e.data.priceRareUnits * B.RareUnit); // 섬 레벨이 올라도 가격 그대로
        }

        public void Buy(int i)
        {
            if (i < 0 || i >= stock.Count) return;
            var e = stock[i];
            if (e.remaining <= 0) { GM.Toast("더 이상 살 수 없어요"); return; }
            if (e.data.kind == ItemKind.Boat && GM.hasBoat) { GM.Toast("이미 보트가 있어요"); return; }
            if (e.data.kind == ItemKind.IslandUpgrade && GM.islandLevel >= GM.balance.maxIslandLevel) { GM.Toast("섬이 최대 단계예요"); return; }
            int price = PriceOf(e);
            if (!GM.TrySpend(price)) { GM.Toast("코인이 부족해요"); return; }
            e.remaining--;
            if (e.data.kind == ItemKind.IslandUpgrade) { GM.UpgradeIsland(); return; }
            if (e.data.kind == ItemKind.Boat)
            {
                GM.hasBoat = true;
                if (Boat.I == null) Boat.Create(Boat.HomeDockPosition(), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                GM.Toast("보트 구매! 집 섬 물가에 보트가 생겼어요 ([E] 타기)");
                return;
            }
            var p = GM.player;
            Vector3 pos = p != null ? p.transform.position + p.transform.forward * 1.5f + Vector3.up * 1.5f : dockPosition + Vector3.up * 2f;
            if (e.data.kind == ItemKind.Map && StoryManager.I != null)
            {
                int mi = StoryManager.I.NextMapForSale();
                if (mi < 0) { GM.Toast("지금은 살 수 있는 지도가 없어요"); e.remaining++; GM.AddCoins(price); return; }
                StoryManager.I.SpawnMap(mi, pos);
                GM.Toast(StoryManager.MapName(mi) + " 구매!");
                return;
            }
            if (e.data.kind == ItemKind.Map) GM.firstMapBought = true;
            GM.SpawnShopItem(e.data, pos);
            GM.Toast(e.data.displayName + " 구매!");
        }
    }
}
