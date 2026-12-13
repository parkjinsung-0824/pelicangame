using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public GameBalance balance;
        public CreatureDatabase database;
        [Tooltip("멀티플레이면 ESC 메뉴에서 일시정지하지 않음")] public bool isMultiplayer;

        [Header("런타임 상태")]
        public int coins;
        public int islandLevel = 1;
        [Header("바다 확장")]
        public bool hasBoat;
        [Tooltip("지도로 안내 중인 퀘스트 섬 번호 (0 = 1번 섬, -1 = 없음)")] public int navTarget = -1;
        [Tooltip("상인에게 첫 지도를 샀는지")] public bool firstMapBought;
        [Tooltip("퀘스트 섬이 아닌 곳 안내 (왕자가 있는 섬 등)")] public bool hasNavPoint;
        public Vector3 navPoint;
        public string navLabel;
        public bool isRaining;
        public bool inputBlocked;
        public bool endingReached;
        public PelicanStats player;

        public class CollectionEntry { public float bestSize; public SizeTier bestTier; }
        public readonly Dictionary<CreatureData, CollectionEntry> collection = new Dictionary<CreatureData, CollectionEntry>();

        public event System.Action OnChanged;
        public event System.Action<string> OnToast;

        void Awake()
        {
            Drunk.ResetAll(); // 전 판 취기 초기화
            I = this;
            SetUI(false, false);
            if (GetComponent<SaveGame>() == null) gameObject.AddComponent<SaveGame>(); // 이어하기 자동 저장
            if (GetComponent<HitVignette>() == null) gameObject.AddComponent<HitVignette>(); // 맞으면 화면 가장자리 빨갛게
        }

        public void Changed() { if (OnChanged != null) OnChanged(); }
        public void Toast(string msg) { Debug.Log("[Pelican] " + msg); } // 화면 알림 글씨는 없앰 (기록만 남김)

        /// 돈이 들어올 때 (얼마, 어디서, 자리가 있는지) → HUD 가 그 자리에서 황금물고기를 왼쪽 위 지갑으로 날림
        public event System.Action<int, Vector3, bool> OnCoinsGained;
        public void AddCoins(int amount) { AddCoinsAt(amount, Vector3.zero, false); }
        /// 돈을 넣으면서 그 돈이 생긴 자리(월드)를 알려 줌
        public void AddCoinsAt(int amount, Vector3 at) { AddCoinsAt(amount, at, true); }
        void AddCoinsAt(int amount, Vector3 at, bool hasPos)
        {
            coins = Mathf.Max(0, coins + amount); Changed();
            if (amount > 0 && OnCoinsGained != null) OnCoinsGained(amount, at, hasPos);
        }
        public bool TrySpend(int amount) { if (coins < amount) return false; coins -= amount; Changed(); return true; }

        public void UpgradeIsland()
        {
            islandLevel = Mathf.Min(islandLevel + 1, balance.maxIslandLevel);
            Toast("섬 업그레이드! Lv." + islandLevel);
            Changed();
        }

        /// UI 열림/닫힘. pause=true 이고 싱글이면 시간 정지
        public void SetUI(bool open, bool pause)
        {
            inputBlocked = open;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
            Time.timeScale = (open && pause && !isMultiplayer) ? 0f : 1f;
        }

        public void RegisterCatch(Creature c)
        {
            if (c == null || c.data == null) return;
            CollectionEntry e;
            if (!collection.TryGetValue(c.data, out e))
            {
                e = new CollectionEntry { bestSize = c.size, bestTier = c.tier };
                collection[c.data] = e;
                Toast("새로운 생물 발견: " + c.data.displayName + " (" + Names.GradeNames[(int)c.data.grade] + ")");
                NewCatchBanner.Show(c); // 화면 위쪽 가운데에 큰 "NEW!" 배너 + 잡은 생물 모습 (예전 생물 옆 작은 NEW! 대신)
            }
            else
            {
                if (c.size > e.bestSize) e.bestSize = c.size;
                if (c.tier > e.bestTier) e.bestTier = c.tier;
            }
            if (!endingReached && database != null && collection.Count >= database.creatures.Count)
            {
                endingReached = true;
                Toast("모든 생물을 모았다! 엔딩 달성");
            }
            Changed();
        }

        public WorldItem SpawnCoins(Vector3 pos, int amount)
        {
            var go = new GameObject("코인 " + amount);
            go.transform.position = pos;
            Vector3 csize = new Vector3(0.5f, 0.15f, 0.5f);
            var mp = database != null ? database.MoneyPrefab(amount) : null;
            if (mp != null) csize = ModelSize(Instantiate(mp, go.transform), csize);
            else Placeholder.ItemVisual(ItemKind.Coin, go.transform);
            var w = WorldItem.Setup(go, ItemKind.Coin, csize);
            w.coinAmount = amount;
            return w;
        }

        /// 아이템 모델 크기에 맞춘 충돌 상자 크기 (모델이 땅에 파묻히거나 떠 있지 않게)
        static Vector3 ModelSize(GameObject vis, Vector3 fallback)
        {
            var rs = vis.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return fallback;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var s = b.size; var ls = vis.transform.parent != null ? vis.transform.parent.lossyScale : Vector3.one;
            return new Vector3(s.x / Mathf.Max(1e-4f, ls.x), s.y / Mathf.Max(1e-4f, ls.y), s.z / Mathf.Max(1e-4f, ls.z));
        }

        public WorldItem SpawnShopItem(ShopItemData d, Vector3 pos)
        {
            var go = new GameObject(d.displayName);
            go.transform.position = pos;
            Vector3 isize = new Vector3(0.6f, 0.35f, 0.6f);
            if (d.prefab != null) { var vis = Instantiate(d.prefab, go.transform); Placeholder.StripColliders(vis); isize = ModelSize(vis, isize); }
            else Placeholder.ItemVisual(d.kind, go.transform);
            var w = WorldItem.Setup(go, d.kind, isize);
            w.shopData = d;
            return w;
        }
    }
}
