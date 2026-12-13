using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Pelican
{
    /// 이어하기: 방(방 코드)마다 게임 상태를 파일로 저장해 두고, 로비 play 화면의 continue 로 다시 불러옴.
    /// 자동 저장: 몇 분마다 + ESC 메뉴로 나갈 때 + 게임을 끌 때.
    /// 저장하는 것: 돈·섬 레벨·컬렉션·펠리컨 성장/체력/배고픔/위치·인벤토리(장전 탄 포함)·총알 주머니·섬 이야기 진행·바다에 둔 배·띄운 드론.
    /// 보스전 도중 상태(싸우는 중·남은 선원 수 등)는 저장하지 않음 → 이어하면 그 섬은 대화 전 상태로 돌아감
    [DefaultExecutionOrder(-1500)]
    public class SaveGame : MonoBehaviour
    {
        [System.Serializable] public class ItemSave { public int slot; public string shop; public int kind; public int map = -1; public int bait = -1; public bool cooked; public int ammo = -1; }
        [System.Serializable] public class CollSave { public string creature; public float size; public int tier; }
        [System.Serializable] public class BoatSave { public string shop; public Vector3 pos; public float yaw; }
        [System.Serializable] public class RoundSave { public int gun; public int n; }
        [System.Serializable] public class DroneSave { public string shop; public Vector3 ground; }
        /// 돌아다니는 배 (해적선): 위치·가던 섬·상자 상태
        [System.Serializable] public class ShipSave { public string name; public Vector3 pos; public float yaw; public int wp = -1; public float chestAge; public bool innerPaid; public List<int> spots = new List<int>(); public List<bool> paid = new List<bool>(); }

        [System.Serializable]
        public class Data
        {
            public string room; public string savedAt; public long savedTicks;
            public int coins, islandLevel = 1, navTarget = -1;
            public bool hasBoat, firstMapBought, hasNavPoint, endingReached;
            public Vector3 navPoint; public string navLabel;
            public float growthXP, hp = -1f, hunger = -1f;
            public float numberScale; // 저장할 때의 체력·데미지 숫자 배율 (0 = 배율 생기기 전 저장)
            public bool hasPos; public Vector3 pos; public float yaw;
            public List<ItemSave> items = new List<ItemSave>();
            public List<RoundSave> rounds = new List<RoundSave>();
            public List<CollSave> collection = new List<CollSave>();
            public List<BoatSave> boats = new List<BoatSave>();
            public List<DroneSave> drones = new List<DroneSave>();
            public bool[] mapGiven, cleared, started, baitGiven, baitUsed;
            public int mermaidRoute;
            public bool npcChestUnlocked; // 1번 NPC 섬 상자를 열쇠로 열었는지
            public bool shipGoldKeyTaken; // 해적선 안쪽 상자에서 황금 열쇠를 받았는지
            public List<ShipSave> ships = new List<ShipSave>();
            public List<string> openedChests = new List<string>(); // 이미 연 섬 상자 (다시 보상 안 나오게)
        }

        /// 이어하기로 불러올 배 상태 (배가 생길 때 이름으로 꺼내 감)
        static List<ShipSave> shipsToApply;
        public static ShipSave TakeShip(string name)
        {
            if (shipsToApply == null) return null;
            for (int i = 0; i < shipsToApply.Count; i++)
                if (shipsToApply[i] != null && shipsToApply[i].name == name) { var r = shipsToApply[i]; shipsToApply.RemoveAt(i); return r; }
            return null;
        }

        /// 섬 상자 이름표: 씬 안 경로 + 자리 (같은 이름 상자도 구분)
        static string ChestKey(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            Vector3 v = t.position;
            sb.Append("@").Append(Mathf.RoundToInt(v.x)).Append(",").Append(Mathf.RoundToInt(v.y)).Append(",").Append(Mathf.RoundToInt(v.z));
            return sb.ToString();
        }

        public static string Dir { get { return Path.Combine(Application.persistentDataPath, "saves"); } }
        static string PathOf(string room) { return Path.Combine(Dir, room + ".json"); }

        /// 로비에서 이어하기로 고른 저장 (게임 씬이 열리면 적용)
        public static Data Pending;
        public static SaveGame I { get; private set; }

        [Tooltip("자동 저장 간격 (초)")] public float interval = 120f;
        float nextSave;
        bool applied;

        void Awake() { I = this; nextSave = Time.unscaledTime + interval; shipsToApply = Pending != null && Pending.ships != null ? new List<ShipSave>(Pending.ships) : null; }

        System.Collections.IEnumerator Start()
        {
            // 섬 NPC·플레이어가 다 준비된 뒤에 적용
            yield return null; yield return null; yield return null;
            if (Pending != null) { ApplyWorld(Pending); Pending = null; }
            applied = true;
        }

        void Update()
        {
            if (applied && Time.unscaledTime >= nextSave) { nextSave = Time.unscaledTime + interval; SaveNow(); }
        }

        void OnApplicationQuit() { if (applied) SaveNow(); }

        // ---------------- 로비용 ----------------
        /// 저장된 방 전부 (최근 저장 순)
        public static List<Data> All()
        {
            var list = new List<Data>();
            try
            {
                if (!Directory.Exists(Dir)) return list;
                foreach (var f in Directory.GetFiles(Dir, "*.json"))
                {
                    var d = JsonUtility.FromJson<Data>(File.ReadAllText(f));
                    if (d != null && !string.IsNullOrEmpty(d.room)) list.Add(d);
                }
                list.Sort((a, b) => b.savedTicks.CompareTo(a.savedTicks));
            }
            catch (System.Exception e) { Debug.LogWarning("[Pelican] 저장 읽기 실패: " + e.Message); }
            return list;
        }

        /// 가장 최근 저장 (없으면 null)
        public static Data Latest()
        {
            try
            {
                if (!Directory.Exists(Dir)) return null;
                Data best = null;
                foreach (var f in Directory.GetFiles(Dir, "*.json"))
                {
                    var d = JsonUtility.FromJson<Data>(File.ReadAllText(f));
                    if (d != null && !string.IsNullOrEmpty(d.room) && (best == null || d.savedTicks > best.savedTicks)) best = d;
                }
                return best;
            }
            catch (System.Exception e) { Debug.LogWarning("[Pelican] 저장 읽기 실패: " + e.Message); return null; }
        }

        // ---------------- 저장 ----------------
        /// 지금 상태 저장 (방 코드가 없으면 = 로비를 거치지 않고 바로 게임 씬을 켰으면 저장 안 함)
        public static void SaveNow()
        {
            string room = MainMenu.RoomCode;
            var gm = GameManager.I;
            if (string.IsNullOrEmpty(room) || gm == null) return;
            try
            {
                var d = Capture(gm, room);
                Directory.CreateDirectory(Dir);
                File.WriteAllText(PathOf(room), JsonUtility.ToJson(d, true));
            }
            catch (System.Exception e) { Debug.LogWarning("[Pelican] 저장 실패: " + e.Message); }
        }

        static Data Capture(GameManager gm, string room)
        {
            var d = new Data { room = room, savedAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"), savedTicks = System.DateTime.Now.Ticks };
            d.coins = gm.coins; d.islandLevel = gm.islandLevel; d.navTarget = gm.navTarget;
            d.hasBoat = gm.hasBoat; d.firstMapBought = gm.firstMapBought; d.hasNavPoint = gm.hasNavPoint; d.navPoint = gm.navPoint; d.navLabel = gm.navLabel; d.endingReached = gm.endingReached;
            foreach (var kv in gm.collection) if (kv.Key != null) d.collection.Add(new CollSave { creature = kv.Key.name, size = kv.Value.bestSize, tier = (int)kv.Value.bestTier });
            var p = gm.player;
            if (p != null)
            {
                d.growthXP = p.growthXP; d.hp = p.hp; d.hunger = p.hunger; d.numberScale = GameBalance.NumberScale;
                if (!p.IsDead) { d.hasPos = true; d.pos = p.transform.position; d.yaw = p.transform.eulerAngles.y; }
                var inv = p.GetComponent<PelicanInventory>();
                if (inv != null)
                {
                    for (int i = 0; i < PelicanInventory.Max; i++)
                    {
                        int n = inv.Count(i);
                        // 같은 칸에 쌓인 개수만큼 (대표 물건 정보로)
                        for (int k = 0; k < n && inv.slots[i] != null; k++)
                        {
                            var w = inv.slots[i];
                            if (w.kind == ItemKind.Prince || w.kind == ItemKind.Corpse || w.kind == ItemKind.Coin) break;
                            d.items.Add(new ItemSave { slot = i, shop = w.shopData != null ? w.shopData.name : "", kind = (int)w.kind, map = w.mapIndex, bait = w.baitIsland, cooked = w.cookedItem, ammo = k == 0 ? w.ammo : -1 });
                        }
                    }
                    foreach (ItemKind g in new[] { ItemKind.Pistol, ItemKind.Rifle, ItemKind.Shotgun, ItemKind.Sniper })
                    { int r = inv.Rounds(g); if (r > 0) d.rounds.Add(new RoundSave { gun = (int)g, n = r }); }
                }
            }
            foreach (var b in FindObjectsByType<Boat>(FindObjectsSortMode.None))
                if (b != null && b.data != null) d.boats.Add(new BoatSave { shop = b.data.name, pos = b.transform.position, yaw = b.transform.eulerAngles.y });
            foreach (var dr in DroneUnit.Deployed)
                if (dr != null && dr.Data != null) d.drones.Add(new DroneSave { shop = dr.Data.name, ground = dr.Ground });
            foreach (var ps in FindObjectsByType<PirateShip>(FindObjectsSortMode.None)) if (ps != null) d.ships.Add(ps.Capture());
            foreach (var ch in FindObjectsByType<ChestToggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ch != null && ch.paid && ch.GetComponentInParent<PirateShip>() == null) d.openedChests.Add(ChestKey(ch.transform)); // 배 상자는 배 저장에 따로
            foreach (var tc in FindObjectsByType<TreasureChest>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (tc != null && tc.opened) d.openedChests.Add(ChestKey(tc.transform));
            var sm = StoryManager.I;
            if (sm != null)
            {
                d.mapGiven = (bool[])sm.mapGiven.Clone(); d.cleared = (bool[])sm.cleared.Clone(); d.started = (bool[])sm.started.Clone();
                d.baitGiven = (bool[])sm.baitGiven.Clone(); d.baitUsed = (bool[])sm.baitUsed.Clone();
                d.mermaidRoute = (int)sm.mermaidRoute;
                d.npcChestUnlocked = sm.npcChestUnlocked;
                d.shipGoldKeyTaken = sm.shipGoldKeyTaken;
            }
            return d;
        }

        // ---------------- 불러오기 ----------------
        /// 섬 이야기 진행 (StoryManager 가 섬 NPC를 세우기 전에 부름)
        public static void ApplyStory(StoryManager sm)
        {
            var d = Pending;
            if (d == null || sm == null) return;
            Copy(d.mapGiven, sm.mapGiven); Copy(d.cleared, sm.cleared); Copy(d.started, sm.started);
            Copy(d.baitGiven, sm.baitGiven); Copy(d.baitUsed, sm.baitUsed);
            // 인어: 수락했거나 끝난 상태만 이어감 (싸우던 중이면 대화 전으로)
            var route = (StoryManager.MermaidRoute)d.mermaidRoute;
            sm.mermaidRoute = route == StoryManager.MermaidRoute.Refused ? StoryManager.MermaidRoute.None : route;
            sm.npcChestUnlocked = d.npcChestUnlocked;
            sm.shipGoldKeyTaken = d.shipGoldKeyTaken;
            for (int i = 0; i < sm.cleared.Length; i++) { var q = QuestIsland.Get(i); if (q != null) q.cleared = sm.cleared[i]; }
        }

        static void Copy(bool[] from, bool[] to) { if (from == null || to == null) return; for (int i = 0; i < Mathf.Min(from.Length, to.Length); i++) to[i] = from[i]; }

        static ShopItemData Shop(GameManager gm, string name)
        {
            if (string.IsNullOrEmpty(name) || gm.database == null) return null;
            foreach (var s in gm.database.shopItems) if (s != null && s.name == name) return s;
            if (name == PiratePistol.DataName) return PiratePistol.Data; // 상점에 없는 특수 아이템
            if (name == StoryManager.KeyDataName) return StoryManager.KeyData;
            if (name == StoryManager.GoldKeyDataName) return StoryManager.GoldKeyData;
            // 버섯: 상점 목록에 없음 → 씬의 버섯 자리에서 찾음 (예전엔 이어하면 버섯이 사라짐)
            foreach (var ms in FindObjectsByType<MushroomSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ms != null && ms.item != null && ms.item.name == name) return ms.item;
            return null;
        }

        void ApplyWorld(Data d)
        {
            var gm = GameManager.I;
            if (gm == null) return;
            gm.coins = d.coins; gm.islandLevel = d.islandLevel; gm.navTarget = d.navTarget;
            gm.hasBoat = d.hasBoat; gm.firstMapBought = d.firstMapBought; gm.hasNavPoint = d.hasNavPoint; gm.navPoint = d.navPoint; gm.navLabel = d.navLabel; gm.endingReached = d.endingReached;
            gm.collection.Clear();
            if (gm.database != null)
                foreach (var c in d.collection)
                    foreach (var cd in gm.database.creatures)
                        if (cd != null && cd.name == c.creature) { gm.collection[cd] = new GameManager.CollectionEntry { bestSize = c.size, bestTier = (SizeTier)c.tier }; break; }
            PirateShip.Setup(); // 해적선을 저장된 자리로 먼저 옮김 (갑판 위에 저장된 펠리컨이 바다로 떨어지지 않게)
            // 이미 연 섬 상자: 열린 채로, 보상 다시 안 나옴
            if (d.openedChests != null && d.openedChests.Count > 0)
            {
                var opened = new HashSet<string>(d.openedChests);
                foreach (var ch in FindObjectsByType<ChestToggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (ch != null && ch.GetComponentInParent<PirateShip>() == null && opened.Contains(ChestKey(ch.transform))) { ch.paid = true; ch.open = true; ch.needsKey = false; }
                foreach (var tc in FindObjectsByType<TreasureChest>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (tc != null && !tc.opened && opened.Contains(ChestKey(tc.transform))) { tc.opened = true; if (tc.lid != null) tc.lid.localRotation = Quaternion.Euler(-110f, 0f, 0f); }
            }
            var p = gm.player;
            if (p != null)
            {
                if (d.growthXP > p.growthXP) p.AddGrowth(d.growthXP - p.growthXP);
                // 저장할 때와 체력·데미지 숫자 배율이 다르면 같은 비율로 맞춤 (0 = 배율이 생기기 전 저장 → 배율 1)
                float savedHp = d.hp > 0f ? d.hp * GameBalance.NumberScale / (d.numberScale > 0f ? d.numberScale : 1f) : d.hp;
                if (savedHp > 0f) p.hp = Mathf.Min(savedHp, p.MaxHp); else p.hp = p.MaxHp * 0.5f;
                if (d.hunger >= 0f) p.hunger = Mathf.Min(d.hunger, p.MaxHunger);
                if (d.hasPos)
                {
                    var ctrl = p.GetComponent<PelicanController>();
                    if (ctrl != null) ctrl.Teleport(d.pos + Vector3.up * 0.2f); else p.transform.position = d.pos;
                    p.transform.rotation = Quaternion.Euler(0f, d.yaw, 0f);
                    var rag = p.GetComponent<PelicanRagdoll>(); if (rag != null) rag.Snap();
                }
                var inv = p.GetComponent<PelicanInventory>();
                if (inv != null)
                {
                    Vector3 at = p.transform.position + Vector3.up * 2f;
                    foreach (var it in d.items)
                    {
                        WorldItem w = null;
                        var kind = (ItemKind)it.kind;
                        if (kind == ItemKind.Worm || kind == ItemKind.Firewood || kind == ItemKind.Prince || kind == ItemKind.Bait) continue; // 지렁이 미끼·장작(석탄)·왕자·섬 업그레이드 미끼는 게임에서 삭제됨 → 예전 저장에 있어도 없앰
                        if (kind == ItemKind.Map && it.map == StoryManager.PrinceMap) continue; // 왕자섬 지도: 왕자섬이 삭제됨
                        if (kind == ItemKind.Map && StoryManager.I != null) w = StoryManager.I.SpawnMap(it.map, at);
                        else
                        {
                            var sd = Shop(gm, it.shop);
                            if (sd == null) continue;
                            w = kind == ItemKind.Boat ? Boat.CreateItem(sd, at) : gm.SpawnShopItem(sd, at);
                        }
                        if (w == null) continue;
                        w.baitIsland = it.bait; w.cookedItem = it.cooked;
                        if (it.ammo >= 0) w.ammo = it.ammo;
                        if (!inv.Add(it.slot, w)) { int s = inv.FindSlotFor(w); if (s < 0 || !inv.Add(s, w)) w.transform.position = at; }
                    }
                    foreach (var r in d.rounds) inv.AddRounds((ItemKind)r.gun, r.n);
                }
            }
            foreach (var b in d.boats) { var sd = Shop(gm, b.shop); if (sd != null) Boat.Create(new Vector3(b.pos.x, Sea.Level, b.pos.z), Quaternion.Euler(0f, b.yaw, 0f), sd); }
            foreach (var dr in d.drones) { var sd = Shop(gm, dr.shop); if (sd != null) DroneUnit.SpawnDeployed(sd, dr.ground); }
            gm.Changed();
            Debug.Log("[Pelican] 이어하기: 방 " + d.room + " (" + d.savedAt + ")");
        }
    }
}
