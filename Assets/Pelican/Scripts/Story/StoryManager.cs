using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 섬 스토리 (NPC섬 · 인어섬 · 해적섬 · 고래섬 · 펠리컨 섬)
    /// 지도 없이 처음부터 5개 섬 모두에 NPC가 있음. 순서 없이 아무 섬이나 가서 NPC에게 말을 걸면 그 섬 퀘스트 시작.
    /// 섬을 깨면 돈 보상 (집 섬 업그레이드는 없음). 펠리컨 섬(5번)을 깨면 엔딩 (다른 섬은 안 깨도 됨).
    /// 왕자도 처음부터 왕자 섬에 있음 (인어 퀘스트를 안 받아도).
    /// 난이도(보스 체력)는 섬마다 고정: 집에서 가까운 섬일수록 쉬움 (펠리컨 성장과 상관없음)
    public class StoryManager : MonoBehaviour
    {
        public static StoryManager I { get; private set; }
        public const int PrinceMap = 100;

        [Header("에셋 연결")]
        public GameObject pelicanModel;
        public ShopItemData baitItem;
        public ShopItemData mapItem;
        public CreatureData whaleData;

        [Header("위치")]
        [Tooltip("왕자가 있는 섬 (인어섬에서 먼 작은 섬)")] public Vector3 princeIsland = new Vector3(-713f, 3f, -27f);

        [Header("인어")]
        [Tooltip("인어에게 말을 걸면 하는 대사 (끝나면 바로 보스전. 왕자·왕자섬은 게임에서 삭제됨)")] public string[] mermaidFightLines = { "너도 우리를 방해하는거야?" };
        public float mermaidSpeed = 3f;
        [Tooltip("도망 다니는 시간 (초) → 그 다음 노래")] public float mermaidFleeTime = 7f;
        [Tooltip("노래 시간 (초)")] public float mermaidSongTime = 5f;
        [Tooltip("노래가 들리는 거리 (m)")] public float mermaidSongRange = 60f;
        [Tooltip("인어 몸통박치기 데미지 (펠리컨 최대 체력 비율)")] public float mermaidSlamPct = 0.15f;
        [Tooltip("인어 몸통박치기에 맞는 범위 (인어 몸 가운데에서 m)")] public float mermaidSlamRadius = 3f;
        [Tooltip("인어 체력: 1레벨 펠리컨이 이 횟수만큼 물어서 끝까지 흔들면 죽음")] public float mermaidHpBites = 30f;
        [Tooltip("인어 시체를 팔았을 때 값 (원)")] public int mermaidPrice = 5000;
        [Tooltip("인어 몸통박치기 간격 (초, 최소~최대 사이에서 매번 랜덤)")] public Vector2 mermaidSlamEvery = new Vector2(4f, 6f);
        [Tooltip("인어가 물에서 헤엄치는 속도")] public float mermaidSwimSpeed = 7f;
        [Tooltip("인어가 처음 바다로 다이빙할 때 뛰는 높이 (m)")] public float mermaidDiveHeight = 6f;
        [Tooltip("노래 중 이동·점프·물기를 하고 있으면 초당 데미지 (최대 체력 비율)")] public float songDamagePerSecPct = 0.15f;
        [Tooltip("노래 중 먹기·던지기·인벤토리 등을 한 번 누를 때 데미지 (최대 체력 비율)")] public float songDamageTapPct = 0.08f;
        [Tooltip("인어 체력 = 펠리컨 흔들기 몇 초 분량")] public float mermaidHpShakeSeconds = 12f;
        public float princeSpeed = 4.5f;

        [Header("해적")]
        public int crewCount = 4;
        public float crewSpeed = 3.5f;
        [Tooltip("선원 이동 빠르기 배율 (crewSpeed × 이 값). 펠리컨 달리기(약 6.4m/s)만큼")] public float crewMoveSpeedMult = 1.9f;
        [Tooltip("선원 모든 모션 재생 빠르기 배율 (공격·일어서기·총 꺼내기·쏘기 등)")] public float crewMotionSpeed = 2.2f;
        [Tooltip("선원 한 대 데미지 (최대 체력 비율)")] public float crewHitPct = 0.06f;
        public float crewHpShakeSeconds = 5f;
        [Tooltip("선원 체력 배율")] public float crewHpMult = 3f;
        [Tooltip("펠리컨이 물에 있을 때 선원 권총 한 발마다 무조건 맞는 데미지 (최대 체력 비율, 물에 들어간 벌)")] public float crewGunHitPct = 0.01f;
        [Tooltip("선원이 권총을 쏘는 최대 거리 (m)")] public float crewShootRange = 35f;

        [Header("고래섬")]
        public int whaleCount = 3;
        [Tooltip("작살 재사용 시간 (초)")] public float harpoonCooldown = 10f;

        [Header("펠리컨 섬")]
        public int babyCount = 10;
        public float babySpeed = 4f;
        public float babyAggroRange = 12f;
        [Tooltip("작은 펠리컨 크기 (내 펠리컨 크기 대비)")] public float babyScale = 1f;
        [Tooltip("어미 펠리컨 크기 (내 펠리컨 크기 대비)")] public float motherScale = 3f;

        [Header("해적선 선원 (StylShip_Unity)")]
        [Tooltip("배 선원 수")] public int shipCrewCount = 5;
        [Tooltip("배 선원 체력 배율 (해적섬 선원 체력 대비)")] public float shipCrewHpMult = 0.5f;
        [Tooltip("배 선원 한 번 찰 때 데미지 (최대 체력 비율)")] public float shipCrewHitPct = 0.04f;
        [Tooltip("배 선원 달리기 빠르기 (m/s, 해적섬 선원과 같게)")] public float shipCrewSpeed = 6.65f;
        [Tooltip("배 선원 공격 간격 (초)")] public float shipCrewAttackCooldown = 1f;

        [Header("해적선 해골 (지금은 안 씀 - 선원으로 바꿈)")]
        [Tooltip("해골 수")] public int skeletonCount = 5;
        [Tooltip("해골 체력 배율 (해적 선원 체력 대비)")] public float skeletonHpMult = 0.5f;
        [Tooltip("해골 한 번 벨 때 데미지 (최대 체력 비율)")] public float skeletonHitPct = 0.04f;
        [Tooltip("해골 달리기 빠르기 (m/s)")] public float skeletonSpeed = 5f;
        [Tooltip("해골 모션 재생 배율")] public float skeletonMotionSpeed = 1.5f;
        [Tooltip("해골 공격 간격 (초)")] public float skeletonAttackCooldown = 1.1f;
        [Tooltip("해골이 죽으면 떨어뜨리는 돈")] public int skeletonCoins = 500;
        [Tooltip("작은 펠리컨 쪼기 데미지 (최대 체력 비율)")] public float babyPeckPct = 0.03f;
        [Tooltip("어미에게 이 거리(m) 안으로 데려오면 인정")] public float deliverRange = 6f;
        public float motherSpeed = 4f;
        [Tooltip("어미 물기 데미지 (최대 체력 비율)")] public float motherBitePct = 0.1f;
        public float motherHpShakeSeconds = 15f;

        [Header("진행 상태")]
        public bool[] mapGiven = new bool[5];
        public bool[] cleared = new bool[5];
        public bool[] spawned = new bool[5];
        public enum MermaidRoute { None, Accepted, Refused, Done }
        public MermaidRoute mermaidRoute;
        public bool princeSpawned;
        public bool pirateFight;
        public int crewAlive;
        public int whaleStage, whalesAlive;
        public int babiesDelivered;
        public bool motherFight;
        [Tooltip("섬별로 미끼를 준 적 있는지")] public bool[] baitGiven = new bool[5];
        [Tooltip("섬별로 받은 미끼를 연못에 넣었는지 (넣었으면 다시 안 줌)")] public bool[] baitUsed = new bool[5];
        [Tooltip("섬별로 NPC에게 말을 걸어 퀘스트를 받았는지 (왼쪽 위 퀘스트 목록에 나옴)")] public bool[] started = new bool[5];

        [Header("섬 퀘스트 켜기")]
        [Tooltip("끄면 섬 퀘스트(안내인·인어·해적 선원·선장·고래)가 아예 안 생기고 퀘스트 목록도 비어 있음. 켜면 예전처럼")] public bool islandQuestsOn = false;

        [Header("섬 보상")]
        [Tooltip("섬을 깨면 주는 돈 (NPC섬, 인어섬, 해적섬, 고래섬, 펠리컨 섬 순)")] public int[] clearReward = { 5000, 10000, 15000, 25000, 40000 };
        [Tooltip("섬 난이도: 이 섬 차례에 예상되는 펠리컨 성장 (NPC섬 1배 ~ 펠리컨 섬 2.5배). 보스 체력은 이 성장의 흔드는 힘 기준으로 고정")] public float[] islandGrowth = { 1f, 1.375f, 1.75f, 2.125f, 2.5f };

        [Header("1번 섬 퀘스트")]
        [Tooltip("안내인에게 가져다줘야 하는 돈 (주면 열쇠를 줌)")] public int guideCoins = 3000;

        GameManager GM { get { return GameManager.I; } }
        readonly List<CrewBrain> crew = new List<CrewBrain>();
        Creature mermaid, mother;
        CreatureData babyData;
        ShopItemData harpoonItem;
        Vector3 visLocalPos, visLocalScale = Vector3.one; Quaternion visLocalRot = Quaternion.identity;

        void Awake() { I = this; }

        void Start()
        {
            // 펠리컨 모델이 플레이어에 붙어 있는 방식 그대로 (방향·크기)
            var pl = GM != null ? GM.player : FindFirstObjectByType<PelicanStats>();
            if (pl != null)
                foreach (Transform t in pl.transform)
                    if (t.name.Contains("Pelican_Rigged")) { visLocalPos = t.localPosition; visLocalRot = t.localRotation; visLocalScale = t.localScale; }
            harpoonItem = ScriptableObject.CreateInstance<ShopItemData>();
            harpoonItem.displayName = "고래용 작살"; harpoonItem.kind = ItemKind.Harpoon;
            SaveGame.ApplyStory(this); // 이어하기: 섬 이야기 진행 (NPC 세우기 전에)
            StartCoroutine(SpawnAllIslands());
        }

        /// 처음부터 5개 섬 모두에 NPC를 세움 (지도 없음). 땅 높이를 읽을 수 있게 몇 프레임 뒤에
        System.Collections.IEnumerator SpawnAllIslands()
        {
            yield return null; yield return null;
            for (int i = 0; i < spawned.Length; i++) SpawnIsland(i);
            // 왕자·왕자섬은 게임에서 삭제됨 (왕자섬 자리는 카지노섬)
            // 해적선(StylShip_Unity): 적 없이 상자만 싣고 섬 사이를 천천히 돌아다님 (선원은 이제 안 세움)
            PirateShip.Setup();
        }

        void SpawnIsland(int index)
        {
            if (!islandQuestsOn) return; // 섬 퀘스트 꺼짐: 섬 NPC·보스를 안 세움
            if (index < 0 || index >= spawned.Length || spawned[index]) return;
            spawned[index] = true;
            switch (index)
            {
                case 0: SpawnGuide(0); LockNpcChests(); break;
                case 1: SpawnMermaid(); break;
                case 2: SpawnPirates(); break;
                case 3: SpawnGuide(3); break;
                case 4: break; // 펠리컨 섬은 게임에서 삭제됨
            }
        }

        /// 섬 난이도에 맞춘 흔드는 힘 (보스 체력 계산용, 펠리컨이 실제로 얼마나 컸는지와 상관없음)
        public float IslandDps(int island)
        {
            var b = GM.balance;
            float g = island >= 0 && island < islandGrowth.Length ? islandGrowth[island] : 1f;
            return b.Interp(b.shakeDps, g) * GameBalance.NumberScale; // 보스 체력도 같은 숫자 배율
        }

        /// 섬 이름 (NPC 섬, 인어섬 등)
        public static string IslandName(int i) { return i >= 0 && i < IslandNamesEn.Length ? IslandNamesEn[i] : "Island " + (i + 1); }
        static readonly string[] IslandNamesEn = { "NPC Island", "Mermaid Island", "Pirate Island", "Whale Island", "Pelican Tribe Island" };

        // ================= 지도 =================
        /// 상점에서 파는 섬 지도: 이제 섬 지도는 안 팖 (늘 -1)
        public int NextMapForSale() { return -1; }

        public WorldItem SpawnMap(int index, Vector3 pos)
        {
            if (index >= 0 && index < mapGiven.Length) mapGiven[index] = true;
            if (index == 0 && GM != null) GM.firstMapBought = true;
            var w = GM.SpawnShopItem(mapItem, pos);
            w.mapIndex = index;
            return w;
        }

        public static string MapName(int index)
        {
            if (index == PrinceMap) return "Map (Prince's Island)";
            var q = QuestIsland.Get(index);
            return "Map (" + IslandName(index) + ")";
        }

        /// 지도를 펼쳤을 때 (왕자 섬 지도만 씀. 섬 NPC는 처음부터 다 있음)
        public void OnMapUsed(int index)
        {
            if (index == PrinceMap) return; // 왕자섬 지도: 왕자섬이 삭제되어 아무 일 없음
            SpawnIsland(index);
        }

        void Clear(int i)
        {
            if (cleared[i]) return;
            cleared[i] = true;
            var q = QuestIsland.Get(i);
            if (q != null) q.cleared = true;
            if (GM.navTarget == i) GM.navTarget = -1;
            if (i == 1) GM.hasNavPoint = false;
            // 보상: 돈 (집 섬 업그레이드는 안 함 — 연못에 미끼를 넣어야 업그레이드)
            int reward = i == 0 ? 0 : (i < clearReward.Length ? clearReward[i] : 0); // 1번 NPC 섬은 돈 대신 열쇠 (TalkGuide0)
            if (reward > 0) GM.AddCoins(reward);
            GM.Toast(IslandName(i) + " 이야기 완료! +" + reward.ToString("N0") + "원");
            // 엔딩: 펠리컨 섬이 삭제되어 지금은 엔딩 없음 (나중에 새 엔딩)
        }

        /// 선물(미끼·지도·작살)이 나오는 자리: NPC 몸 안이 아니라 NPC 앞 펠리컨 쪽으로 (크게 키운 NPC 몸에 끼어 안 보이던 문제)
        Vector3 GiftPoint(Vector3 at)
        {
            var pl = GM != null ? GM.player : null;
            Vector3 dir = pl != null ? pl.transform.position - at : Vector3.forward; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();
            float r = 1f;
            foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.5f, 0.3f))
            {
                var cc = c as CapsuleCollider;
                if (cc != null && c.GetComponent<QuestNPC>() != null) r = Mathf.Max(r, cc.radius * Mathf.Max(c.transform.lossyScale.x, c.transform.lossyScale.z) + 0.8f);
            }
            return at + dir * r + Vector3.up * 1.2f;
        }

        /// 미끼를 연못에 넣었을 때 (그 섬 미끼는 더 이상 다시 안 줌)
        public void OnBaitUsed(int island)
        {
            if (island >= 0 && island < baitUsed.Length) baitUsed[island] = true;
        }

        void GiveMapItem(int index, Vector3 pos)
        {
            var w = SpawnMap(index, GiftPoint(pos));
            if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 3f;
            GM.Toast(MapName(index) + "를 받았다!");
        }

        static void Say(string who, params string[] lines) { if (DialogUI.I != null) DialogUI.I.Say(who, lines); }
        static void SayThen(string who, System.Action then, params string[] lines) { if (DialogUI.I != null) DialogUI.I.Say(who, lines, then); }

        // ================= 섬 위치 =================
        static Vector3 IslandCenter(int i) { var q = QuestIsland.Get(i); return q != null ? q.transform.position : Vector3.zero; }
        static float IslandRadius(int i) { var q = QuestIsland.Get(i); return q != null ? q.radius : 20f; }

        /// 섬 위 땅 (rMin~rMax 거리)
        static Vector3 LandPoint(Vector3 center, float rMin, float rMax, float angleDeg = -1f)
        {
            var s = Spawner.I;
            for (int i = 0; i < 80; i++)
            {
                float a = (angleDeg >= 0f && i < 30 ? angleDeg + Random.Range(-25f, 25f) : Random.Range(0f, 360f)) * Mathf.Deg2Rad;
                float r = Random.Range(rMin, rMax);
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                float g = s != null ? s.GroundY(p) : center.y;
                if (g < Sea.Level + 0.4f) continue;
                p.y = g;
                if (s != null && i < 60 && s.SpawnBlocked(p)) continue;
                return p + Vector3.up * 0.1f;
            }
            float gc = s != null ? s.GroundY(center) : center.y;
            return new Vector3(center.x, Mathf.Max(gc, Sea.Level) + 0.1f, center.z);
        }

        /// 섬 꼭대기
        static Vector3 Summit(Vector3 center, float r)
        {
            var s = Spawner.I;
            Vector3 best = center; float by = -999f;
            for (int x = -12; x <= 12; x++)
                for (int z = -12; z <= 12; z++)
                {
                    Vector3 p = center + new Vector3(x, 0f, z) * (r / 12f);
                    float g = s != null ? s.GroundY(p) : center.y;
                    if (g > by) { by = g; best = new Vector3(p.x, g, p.z); }
                }
            return best + Vector3.up * 0.1f;
        }

        /// 사람 NPC 모델 (Resources/NPC/이름). 없으면 임시 모양.
        /// 모델은 "Visual" 빈 오브젝트 안에 넣음 → 다른 코드(인어 노래·파닥임 등)가 Visual 크기를 바꿔도 프리팹 크기는 그대로
        public static GameObject ModelVisual(string res, System.Func<GameObject> fallback)
        {
            var m = Resources.Load<GameObject>("NPC/" + res);
            if (m == null) return fallback != null ? fallback() : Root();
            var v = Root();
            var inst = Instantiate(m, v.transform); inst.name = "Model";
            return v;
        }

        /// NPC 자리에 붙은 대화 카메라 자리 (없으면 null)
        static Transform SpotCam(NPCSpot s)
        {
            if (s == null) return null;
            var tc = s.GetComponentInChildren<TalkCameraSpot>();
            return tc != null ? tc.transform : null;
        }

        // ================= 모양 (임시 모델 - 교체 예정) =================
        static GameObject Root() { return new GameObject("Visual"); }

        static GameObject Humanoid(Color body, Color head, Color hat, bool bigHat = false)
        {
            var v = Root(); var t = v.transform;
            Placeholder.Part(PrimitiveType.Capsule, t, new Vector3(0f, 0.6f, 0f), new Vector3(0.55f, 0.6f, 0.45f), body);
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(0f, 1.45f, 0f), Vector3.one * 0.42f, head);
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(-0.09f, 1.5f, 0.18f), Vector3.one * 0.07f, Color.black);
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(0.09f, 1.5f, 0.18f), Vector3.one * 0.07f, Color.black);
            if (bigHat)
            {
                Placeholder.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.68f, 0f), new Vector3(0.75f, 0.03f, 0.75f), hat);
                Placeholder.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.8f, 0f), new Vector3(0.4f, 0.13f, 0.4f), hat);
            }
            else Placeholder.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.7f, 0f), new Vector3(0.45f, 0.06f, 0.45f), hat);
            return v;
        }

        static GameObject UglyMermaid()
        {
            var v = Root(); var t = v.transform;
            var skin = new Color(0.45f, 0.55f, 0.42f);
            Placeholder.Part(PrimitiveType.Capsule, t, new Vector3(0f, 0.95f, 0f), new Vector3(0.75f, 0.5f, 0.6f), skin);
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(0f, 1.65f, 0.05f), new Vector3(0.7f, 0.6f, 0.62f), new Color(0.5f, 0.45f, 0.5f));
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(-0.18f, 1.78f, 0.27f), Vector3.one * 0.22f, new Color(1f, 0.9f, 0.3f));
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(0.2f, 1.72f, 0.27f), Vector3.one * 0.16f, new Color(1f, 0.9f, 0.3f));
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(-0.18f, 1.78f, 0.37f), Vector3.one * 0.08f, Color.black);
            Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(0.2f, 1.72f, 0.34f), Vector3.one * 0.06f, Color.black);
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 1.5f, 0.32f), new Vector3(0.36f, 0.08f, 0.05f), new Color(0.25f, 0.08f, 0.1f), new Vector3(0f, 0f, 8f));
            for (int i = 0; i < 6; i++)
                Placeholder.Part(PrimitiveType.Sphere, t, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.75f, 2f), Random.Range(-0.3f, 0.05f)), Vector3.one * Random.Range(0.18f, 0.3f), new Color(0.15f, 0.3f, 0.15f));
            Placeholder.Part(PrimitiveType.Capsule, t, new Vector3(0f, 0.35f, -0.45f), new Vector3(0.45f, 0.6f, 0.4f), new Color(0.3f, 0.5f, 0.45f), new Vector3(70f, 0f, 0f));
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.2f, -1.1f), new Vector3(0.9f, 0.06f, 0.45f), new Color(0.25f, 0.42f, 0.4f));
            return v;
        }

        GameObject PelicanVisual(float scale)
        {
            if (pelicanModel == null)
            {
                var v0 = Root(); var t0 = v0.transform;
                Placeholder.Part(PrimitiveType.Sphere, t0, new Vector3(0f, 0.4f, 0f), new Vector3(0.5f, 0.5f, 0.8f) * scale, Color.white);
                Placeholder.Part(PrimitiveType.Cube, t0, new Vector3(0f, 0.55f * scale, 0.6f * scale), new Vector3(0.12f, 0.12f, 0.5f) * scale, new Color(1f, 0.7f, 0.2f));
                return v0;
            }
            var v = Root();
            var m = Instantiate(pelicanModel, v.transform);
            m.transform.localPosition = visLocalPos * scale;
            m.transform.localRotation = visLocalRot;
            m.transform.localScale = visLocalScale * scale;
            foreach (var mb in m.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            foreach (var an in m.GetComponentsInChildren<Animator>()) Destroy(an);
            return v;
        }

        /// 펠리컨(플레이어)이 죽은 자리에 남는 시체. 흐느적 쓰러진 모양 그대로 남고, 다른 시체처럼 먹을 수 있음
        /// visual = PelicanRagdoll.BakeBodySnapshot(pos) 로 만든 그 순간의 몸 모양
        public WorldItem SpawnPlayerCorpse(Vector3 pos, GameObject visual)
        {
            var data = ScriptableObject.CreateInstance<CreatureData>();
            data.displayName = "펠리컨 (내 시체)"; data.habitat = Habitat.Land; data.grade = Grade.Rare; data.sizeClass = SizeClass.M; data.visualLength = 1f;
            var c = SpawnNPC("펠리컨 (내 시체)", Habitat.Land, pos, 1f, visual, data);
            c.transform.rotation = Quaternion.identity; // 쓰러진 자세 그대로
            var col = c.GetComponent<BoxCollider>(); if (col != null) FitBox(c.gameObject, col);
            c.MakeCorpse(false, true);
            return c.GetComponent<WorldItem>();
        }

        // ================= NPC 만들기 =================
        /// 싸우거나 잡을 수 있는 퀘스트 생물
        public Creature SpawnNPC(string name, Habitat habitat, Vector3 pos, float hp, GameObject visual, CreatureData data = null)
        {
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<CreatureData>();
                data.displayName = name; data.habitat = habitat; data.grade = Grade.Rare; data.sizeClass = SizeClass.M; data.visualLength = 1f;
            }
            var go = new GameObject(name);
            go.transform.position = pos;
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            var col = go.AddComponent<BoxCollider>(); col.isTrigger = true;
            visual.transform.SetParent(go.transform, false);
            FitBox(go, col);
            var c = go.AddComponent<Creature>();
            c.Init(data, 1f / Creature.VisualScale, SizeTier.Normal);
            hp *= GameBalance.NumberScale; // 숫자 배율 (아래에서 따로 체력을 정하는 보스는 이미 배율이 들어간 값으로 덮어씀)
            c.size = 1f; c.maxHp = hp; c.hp = hp; c.persistent = true; c.questNPC = true; c.name = name;
            FitBox(go, col);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            return c;
        }

        /// 모델을 몸 가운데가 중심점이 되게 옮김 → 생선처럼 굴러도 땅에 안 박히고, 시체를 물면 몸 가운데를 묾
        static void CenterPivot(Creature c)
        {
            var model = c.transform.Find("Visual/Model");
            if (model == null) return;
            var rs = model.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float cy = b.center.y - c.transform.position.y;
            model.position -= Vector3.up * cy;
            c.transform.position += Vector3.up * cy;
            var box = c.GetComponent<BoxCollider>(); if (box != null) FitBox(c.gameObject, box);
            c.RefitBody();
        }

        static void FitBox(GameObject go, BoxCollider col)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var keep = go.transform.rotation; go.transform.rotation = Quaternion.identity;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var ls = go.transform.lossyScale;
            col.center = go.transform.InverseTransformPoint(b.center);
            col.size = new Vector3(b.size.x / ls.x, b.size.y / ls.y, b.size.z / ls.z);
            go.transform.rotation = keep;
        }

        static T AddBrain<T>(Creature c) where T : QuestBrain
        {
            var b = c.gameObject.AddComponent<T>(); b.C = c; c.brain = b; return b;
        }

        static QuestNPC AddTalk(GameObject go, string name, System.Action talk, System.Func<bool> can = null)
        {
            var n = go.AddComponent<QuestNPC>(); n.npcName = name; n.talk = talk; n.canTalk = can; n.range = 3.5f; return n;
        }

        /// 싸우지 않는 NPC (안내인·선장)
        static GameObject StaticNPC(string name, GameObject visual, Vector3 pos, Vector3 faceTo)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            Vector3 d = faceTo - pos; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(d);
            visual.transform.SetParent(go.transform, false);
            var col = go.AddComponent<CapsuleCollider>(); col.center = new Vector3(0f, 0.9f, 0f); col.height = 1.8f; col.radius = 0.35f;
            // 모델 크기에 맞춤 (크게 키운 NPC 도 몸에 딱 맞게 → 물건이 보이지 않는 머리 위 판정에 걸리지 않음)
            var rs = visual.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Vector3 lc = go.transform.InverseTransformPoint(b.center);
                float h = b.size.y, rad = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.6f, 0.2f, h * 0.5f);
                col.center = new Vector3(0f, lc.y, 0f); col.height = Mathf.Max(h, rad * 2f); col.radius = rad;
            }
            return go;
        }

        [Tooltip("안내인 모델 (비우면 Resources/NPC/NPC1_Guide 를 씀, 그것도 없으면 임시 모양)")] public GameObject guideModel;
        GameObject GuideVisual()
        {
            var m = guideModel != null ? guideModel : Resources.Load<GameObject>("NPC/NPC1_Guide");
            if (m == null) return Humanoid(new Color(0.35f, 0.6f, 0.35f), new Color(0.95f, 0.8f, 0.65f), new Color(0.9f, 0.8f, 0.45f), true);
            var v = Instantiate(m); v.name = "Visual"; return v;
        }

        // ================= 1번 섬 · 3번(고래섬): 안내인 =================
        void SpawnGuide(int island)
        {
            Vector3 c = IslandCenter(island);
            Vector3 pos = LandPoint(c, 2f, IslandRadius(island) * 0.4f);
            var spot = NPCSpot.Find(island, "안내인"); // 씬에 정해둔 자리가 있으면 그 자리·방향에 서 있음
            if (spot != null) pos = spot.transform.position;
            var npc = StaticNPC("안내인", GuideVisual(), pos, c + Vector3.forward * 30f);
            if (spot != null) npc.transform.rotation = Quaternion.Euler(0f, spot.transform.eulerAngles.y, 0f);
            if (island == 0) AddTalk(npc, "안내인", () => TalkGuide0(npc.transform.position));
            else AddTalk(npc, "안내인", () => TalkGuide3(npc.transform.position));
            var qn = npc.GetComponent<QuestNPC>(); // 씬에 정해둔 대화 카메라 자리
            if (spot != null && qn != null) { var tc = spot.GetComponentInChildren<TalkCameraSpot>(); if (tc != null) qn.talkCamera = tc.transform; }
        }

        void TalkGuide0(Vector3 at)
        {
            started[0] = true;
            if (cleared[0])
            {
                Say("안내인", "고마워! 덕분에 이 섬을 나갈 수 있겠어.");
                return;
            }
            if (GM.coins >= guideCoins)
            {
                GM.coins -= guideCoins;
                GM.Changed();
                GM.Toast("돈 " + guideCoins.ToString("N0") + "원을 줬다");
                SayThen("안내인", () => { Clear(0); GiveKey(at); }, "고마워! 이건 내 선물이야.");
                return;
            }
            SayThen("안내인", () => GM.Toast("안내인에게 돈 " + guideCoins.ToString("N0") + "원을 가져다주자 (지금 " + GM.coins.ToString("N0") + "원)"),
                "돈이 없어서 이 섬에서 나갈 수 없어", "돈을 좀 가져다 줘");
        }

        // ---------- 1번 NPC 섬 열쇠·상자 ----------
        public const string KeyDataName = "Key";
        static ShopItemData keyData;
        /// 열쇠 아이템 데이터 (Resources/Items/Key, 상점에는 없음)
        public static ShopItemData KeyData { get { if (keyData == null) keyData = Resources.Load<ShopItemData>("Items/" + KeyDataName); return keyData; } }
        /// 황금 열쇠 (나중에 비밀의 방용, 아직 얻는 곳 없음). Resources/Items/GoldKey, 상점에는 없음
        public const string GoldKeyDataName = "GoldKey";
        static ShopItemData goldKeyData;
        public static ShopItemData GoldKeyData { get { if (goldKeyData == null) goldKeyData = Resources.Load<ShopItemData>("Items/" + GoldKeyDataName); return goldKeyData; } }
        /// 1번 NPC 섬 상자를 열쇠로 열었는지 (저장됨)
        [System.NonSerialized] public bool npcChestUnlocked;
        /// 해적선 가장 안쪽 상자에서 황금 열쇠를 이미 받았는지 (한 번만)
        [System.NonSerialized] public bool shipGoldKeyTaken;

        /// 해적선 안쪽 상자: 처음 열 때 한 번만 황금 열쇠가 나옴
        public void GiveShipGoldKey(Vector3 at)
        {
            if (shipGoldKeyTaken) return;
            var d = GoldKeyData;
            if (d == null) { Debug.LogWarning("[StoryManager] 황금 열쇠 데이터(Resources/Items/GoldKey)가 없음"); return; }
            shipGoldKeyTaken = true;
            var w = GM.SpawnShopItem(d, at);
            if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 3f;
            GM.Toast("상자 안에서 황금 열쇠를 찾았다!");
        }

        /// 안내인 퀘스트 보상: 열쇠 (안내인 앞 펠리컨 쪽 땅에 떨어짐)
        void GiveKey(Vector3 at)
        {
            var d = KeyData;
            if (d == null) { Debug.LogWarning("[StoryManager] 열쇠 데이터(Resources/Items/Key)가 없음"); return; }
            var w = GM.SpawnShopItem(d, GiftPoint(at));
            if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 3f;
            GM.Toast("안내인에게 열쇠를 받았다! 섬의 상자를 열 수 있다");
        }

        /// 1번 NPC 섬 상자는 열쇠가 있어야 열림 (이미 열쇠로 열었으면 그대로)
        void LockNpcChests()
        {
            if (npcChestUnlocked) return;
            Vector3 c = IslandCenter(0); float r = IslandRadius(0) + 10f;
            foreach (var ch in FindObjectsOfType<ChestToggle>())
            {
                Vector3 d = ch.transform.position - c; d.y = 0f;
                if (d.magnitude > r) continue;
                ch.needsKey = true;
                ch.open = false; ch.paid = false; // 처음엔 닫혀 있고, 열쇠로 처음 열 때 코인·아이템
            }
        }

        public void OnChestUnlocked(ChestToggle ch) { npcChestUnlocked = true; GM.Toast("열쇠로 상자를 열었다"); }

        void TalkGuide3(Vector3 at)
        {
            started[3] = true;
            if (cleared[3]) { Say("안내인", "크하하, 또 보자고."); return; }
            if (whaleStage == 0)
            {
                SayThen("안내인", () => { GiveHarpoon(at); SpawnWhales(); whaleStage = 1; },
                    "아 또 보는군, 우선 이걸 받고 나를 도와줘", "이 근처 고래들을 전부 잡아줘. 작살을 맞추면 1초 뒤에 터진다고.");
                return;
            }
            if (whalesAlive > 0)
            {
                if (!HasHarpoon()) { SayThen("안내인", () => GiveHarpoon(at), "작살을 잃어버렸나? 하나 더 주지."); return; }
                Say("안내인", "고래가 아직 " + whalesAlive + "마리 남았어.");
                return;
            }
            SayThen("안내인", () => { RemoveHarpoons(); Clear(3); }, "크하하, 역시 매번 고맙다니까");
        }

        // ================= 2번 인어섬 =================
        void SpawnMermaid()
        {
            Vector3 c = IslandCenter(1);
            var spot = NPCSpot.Find(1, "인어"); // 씬에 정해둔 자리
            Vector3 pos = spot != null ? spot.transform.position : LandPoint(c, 2f, IslandRadius(1) * 0.4f);
            mermaid = SpawnNPC("인어", Habitat.Land, pos, 300f, ModelVisual("NPC_Mermaid", UglyMermaid));
            if (spot != null) spot.ApplyPose(mermaid.transform.Find("Visual/Model")); // 씬에서 직접 잡은 자세 (인어 자리 > 자세 ...)
            if (spot != null) mermaid.transform.rotation = Quaternion.Euler(0f, spot.transform.eulerAngles.y, 0f);
            if (spot != null) { var idle = mermaid.GetComponentInChildren<NPCIdle>(); if (idle != null) foreach (var st in spot.GetComponentsInChildren<Transform>(true)) if (st.name == "앉는 자리") idle.seat = st; } // 바위에 걸터앉음
            CenterPivot(mermaid); mermaid.priceOverride = mermaidPrice; mermaid.flopVigor = 1f; // 인어도 일반 생선만큼 팔딱 (2.5 는 진동처럼 보였음)

            var b = AddBrain<MermaidBrain>(mermaid); b.home = c;
            var mq = AddTalk(mermaid.gameObject, "인어", TalkMermaid, () => mermaid != null && !mermaid.dead && !b.fighting);
            mq.talkCamera = SpotCam(spot);
        }

        void TalkMermaid()
        {
            var at = mermaid.transform.position;
            started[1] = true;
            // 왕자 없이 싸움만: 말을 걸면 대사 후 바로 보스전 (예전 저장의 "수락" 상태도 똑같이)
            switch (mermaidRoute)
            {
                case MermaidRoute.None:
                case MermaidRoute.Accepted:
                    mermaidRoute = MermaidRoute.Refused;
                    SayThen("인어", () => mermaid.GetComponent<MermaidBrain>().StartFight(), mermaidFightLines != null && mermaidFightLines.Length > 0 ? mermaidFightLines : new[] { "..." });
                    break;
                default: Say("인어", "호호..."); break;
            }
        }

        public void OnMermaidKilled(Vector3 at)
        {
            GM.Toast("인어를 물리쳤다!");
            Clear(1); // 인어를 죽이면 바로 섬 클리어 (왕자는 고맙다는 말만)
        }

        void SpawnPrince()
        {
            princeSpawned = true;
            Vector3 pos = LandPoint(princeIsland, 6f, 9f); // 가운데 큰 바위 위는 못 올라가니 바위 둘레에
            var prince = SpawnNPC("왕자", Habitat.Land, pos, 100f, Humanoid(new Color(0.25f, 0.4f, 0.9f), new Color(0.98f, 0.85f, 0.75f), new Color(1f, 0.82f, 0.2f)));
            var p = GM.player;
            float hp = Mathf.Max(30f * GameBalance.NumberScale, IslandDps(1) * 3f); // 5번 정도 물고 흔들면 기절 (인어섬 난이도로 고정)
            prince.maxHp = hp; prince.hp = hp;
            var b = AddBrain<PrinceBrain>(prince); b.home = princeIsland;
            AddTalk(prince.gameObject, "왕자", () => TalkPrince(prince), () => prince != null && !prince.dead);
        }

        void TalkPrince(Creature prince)
        {
            started[1] = true;
            if (mermaidRoute == MermaidRoute.Refused)
            {
                if (cleared[1]) { Say("왕자", "정말 고마워!"); return; }
                SayThen("왕자", () => Clear(1), "고마워!");
                return;
            }
            SayThen("왕자", () => { var b = prince.GetComponent<PrinceBrain>(); if (b != null) b.runAway = true; }, "싫어! 싫어!");
        }

        // ================= 3번 해적섬 =================
        Vector3 pirateCenter;
        GameObject captain;

        void SpawnPirates()
        {
            pirateCenter = IslandCenter(2);
            float r = IslandRadius(2);
            float a = Random.Range(0f, 360f);
            Vector3 camp = LandPoint(pirateCenter, 2f, r * 0.3f, a);
            crew.Clear();
            // 씬에 정해둔 선원 자리가 있으면 그 자리·방향에 (자리보다 선원이 많으면 남는 선원은 자리 근처에)
            var crewSpots = NPCSpot.FindAll(2, "해적 선원");
            if (crewSpots.Count > 0) { camp = Vector3.zero; foreach (var sp in crewSpots) camp += sp.transform.position; camp /= crewSpots.Count; }
            for (int i = 0; i < crewCount; i++)
            {
                Vector3 pos = crewSpots.Count == 0 ? LandPoint(camp, 1.5f, 4f)
                    : (i < crewSpots.Count ? crewSpots[i].transform.position : LandPoint(crewSpots[i % crewSpots.Count].transform.position, 1f, 2.5f));
                var c = SpawnNPC("해적 선원", Habitat.Land, pos, 150f, ModelVisual("NPC_PirateCrew", () => Humanoid(new Color(0.55f, 0.4f, 0.28f), new Color(0.9f, 0.75f, 0.6f), new Color(0.8f, 0.15f, 0.15f))));
                if (i < crewSpots.Count) c.transform.rotation = Quaternion.Euler(0f, crewSpots[i].transform.eulerAngles.y, 0f);
                var b = AddBrain<CrewBrain>(c); b.home = pirateCenter;
                crew.Add(b);
                AddTalk(c.gameObject, "해적 선원", () => TalkCrew(b), () => !pirateFight);
            }
            crewAlive = crewCount;
            var capSpot = NPCSpot.Find(2, "선장"); // 씬에 정해둔 선장 자리
            Vector3 cp = capSpot != null ? capSpot.transform.position : LandPoint(pirateCenter, r * 0.45f, r * 0.7f, (a + 180f) % 360f);
            var capVis = ModelVisual("NPC_PirateCaptain", () =>
            {
                var pv = Humanoid(new Color(0.12f, 0.12f, 0.15f), new Color(0.9f, 0.75f, 0.6f), new Color(0.1f, 0.1f, 0.1f), true);
                pv.transform.localPosition = new Vector3(0f, -0.35f, 0f); // 앉아 있음 (임시 모양)
                Placeholder.Part(PrimitiveType.Cube, pv.transform, new Vector3(0f, 0.15f, -0.1f), new Vector3(0.7f, 0.3f, 0.7f), new Color(0.45f, 0.3f, 0.18f));
                return pv;
            });
            captain = StaticNPC("선장", capVis, cp, camp);
            if (capSpot != null) captain.transform.rotation = Quaternion.Euler(0f, capSpot.transform.eulerAngles.y, 0f);
            var cq = AddTalk(captain, "선장", TalkCaptain);
            cq.talkCamera = SpotCam(capSpot);
        }

        void TalkCrew(CrewBrain who)
        {
            if (who != null) who.PlaceTalkCamera(); // 말 건 선원 얼굴 정면으로 카메라
            SayThen("해적 선원", StartPirateFight, "못 보던 펠리컨이군.", "바다거북 수프 이야기를 알고 있나?", "선장이 며칠째 밥을 먹지 않아.", "하지만 너를 잡아서 요리하면 먹을 수 있겠군.");
        }

        public void StartPirateFight()
        {
            started[2] = true;
            if (pirateFight) return;
            pirateFight = true;
            foreach (var b in crew) if (b != null && b.C != null && !b.C.dead) b.StartFight();
            GM.Toast("해적 선원들이 덤벼든다!");
        }

        public void OnCrewKilled()
        {
            crewAlive = Mathf.Max(0, crewAlive - 1);
            if (crewAlive == 0) GM.Toast("선원들을 모두 물리쳤다! 선장에게 말을 걸어보자");
        }

        void TalkCaptain()
        {
            started[2] = true;
            if (crewAlive > 0 || cleared[2]) { Say("선장", "......"); return; }
            SayThen("선장", () => { Clear(2); GivePiratePistol(captain != null ? captain.transform.position : GM.player.transform.position); }, "인간이길 포기한 자들이다.", "이걸 가져가라, 앞으로 도움이 될 거다.", "난 이만 쉬어야겠어.");
        }

        /// 해적섬 클리어 보상: 해적 권총 (10발, 맞은 자리 폭발). 선장 앞 펠리컨 쪽 땅에 떨어짐. 돈은 Clear 에서 clearReward 만큼
        void GivePiratePistol(Vector3 at)
        {
            var w = PiratePistol.Spawn(GiftPoint(at));
            if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 3f;
            GM.Toast("선장에게 해적 권총을 받았다!");
        }

        // ================= 4번 고래섬 =================
        void GiveHarpoon(Vector3 at)
        {
            var w = GM.SpawnShopItem(harpoonItem, GiftPoint(at));
            if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 3f;
            GM.Toast("고래용 작살을 받았다! 인벤토리에 넣었다가 꺼내서 좌클릭으로 쏴요");
        }

        void SpawnWhales()
        {
            Vector3 c = IslandCenter(3);
            float R = IslandRadius(3) + 30f;
            whalesAlive = 0;
            for (int i = 0; i < whaleCount; i++)
            {
                float ang = i * Mathf.PI * 2f / whaleCount;
                Vector3 pos = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * R;
                pos.y = (Spawner.I != null ? Spawner.I.WaterY : Sea.Level) - 1.5f;
                if (whaleData == null || Spawner.I == null) break;
                var w = Spawner.I.Spawn(whaleData, pos, 1f, SizeTier.Normal);
                w.persistent = true; w.questNPC = true;
                var b = AddBrain<WhaleBrain>(w); b.center = c; b.radius = R + Random.Range(-5f, 10f); b.angle = ang; b.dir = Random.value < 0.5f ? 1f : -1f;
                whalesAlive++;
            }
            GM.Toast("고래 " + whalesAlive + "마리가 나타났다!");
        }

        public void OnWhaleKilled()
        {
            whalesAlive = Mathf.Max(0, whalesAlive - 1);
            GM.Toast(whalesAlive > 0 ? "고래를 잡았다! 남은 고래 " + whalesAlive + "마리" : "고래를 모두 잡았다! 안내인에게 가 보자");
        }

        bool HasHarpoon()
        {
            var inter = GM.player != null ? GM.player.GetComponent<PelicanInteractor>() : null;
            var inv = GM.player != null ? GM.player.GetComponent<PelicanInventory>() : null;
            if (inter != null && inter.heldItem != null && inter.heldItem.kind == ItemKind.Harpoon) return true;
            if (inv != null) foreach (var s in inv.slots) if (s != null && s.kind == ItemKind.Harpoon) return true;
            foreach (var w in WorldItem.All) if (w != null && w.kind == ItemKind.Harpoon) return true;
            return false;
        }

        /// 작살 회수: 들고 있든, 인벤토리든, 어디 던져놨든 다 없앰
        void RemoveHarpoons()
        {
            while (TakePlayerItem(ItemKind.Harpoon)) { }
            foreach (var w in new List<WorldItem>(WorldItem.All)) if (w != null && w.kind == ItemKind.Harpoon) Destroy(w.gameObject);
            GM.Toast("작살을 돌려줬다");
        }

        // ================= 5번 펠리컨 섬 =================
        Vector3 pelicanCenter;

        void SpawnPelicans()
        {
            pelicanCenter = IslandCenter(4);
            float r = IslandRadius(4);
            Vector3 top = Summit(pelicanCenter, r * 0.8f);
            Vector3 nestAt;
            if (NestPoint(out nestAt)) top = nestAt; // 씬에 둥지가 있으면 어미는 둥지 가운데에 (없으면 섬 정상)
            babyData = ScriptableObject.CreateInstance<CreatureData>();
            babyData.displayName = "작은 펠리컨"; babyData.habitat = Habitat.Land; babyData.grade = Grade.Uncommon; babyData.visualLength = 0.6f;
            var p = GM.player;
            for (int i = 0; i < babyCount; i++)
            {
                Vector3 pos = LandPoint(pelicanCenter, r * 0.2f, r * 0.75f);
                var c = SpawnNPC("작은 펠리컨", Habitat.Land, pos, 40f, PelicanVisual(babyScale * (p != null ? p.size : 1f)), babyData);
                float hp = Mathf.Max(30f * GameBalance.NumberScale, IslandDps(4) * 2f); // 펠리컨 섬 난이도로 고정
                c.maxHp = hp; c.hp = hp;
                var b = AddBrain<BabyPelicanBrain>(c); b.home = pos; b.center = pelicanCenter;
            }
            motherTop = top; SpawnMother();
        }

        Vector3 motherTop;

        // ================= 해적선 선원 =================
        /// 씬의 해적선(StylShip_Unity) 갑판에 선원을 세움 (한 번만, 다시 안 생김)
        void SpawnShipCrew()
        {
            var ship = GameObject.Find("StylShip_Unity");
            if (ship == null || shipCrewCount <= 0) return;
            // 갑판 바닥(이름에 Floor) 위 자리들: 바닥 위에서 내려다봐서 처음 닿는 게 그 바닥이고, 위가 1.8m 비어 있는 곳
            var spots = new System.Collections.Generic.List<Vector3>();
            foreach (var col in ship.GetComponentsInChildren<Collider>())
            {
                if (!col.name.Contains("Floor") || col.isTrigger) continue;
                // 가운데·앞 갑판에만 (뒤 갑판·선실은 난간·계단에 막혀 펠리컨에게 못 옴)
                if (!col.name.Contains("FloorMid") && !col.name.Contains("FloorFront")) continue;
                var b = col.bounds;
                for (int i = 0; i < 60; i++)
                {
                    Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), b.max.y + 2.2f, Random.Range(b.min.z, b.max.z));
                    RaycastHit h;
                    if (!Physics.Raycast(p, Vector3.down, out h, 6f, ~0, QueryTriggerInteraction.Ignore) || h.collider != col || h.normal.y < 0.8f) continue;
                    Vector3 q = h.point;
                    if (Physics.CheckCapsule(q + Vector3.up * 0.9f, q + Vector3.up * 2.6f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue; // 기둥·계단·벽 안은 빼고 (선원 키 약 2.8m)
                    bool near = false; foreach (var s in spots) if ((s - q).magnitude < 3.5f) { near = true; break; }
                    if (!near) spots.Add(q);
                }
            }
            if (spots.Count == 0) { Debug.LogWarning("[StoryManager] 해적선 갑판에서 선원 자리를 못 찾음"); return; }
            for (int i = spots.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = spots[i]; spots[i] = spots[j]; spots[j] = t; }
            var data = ScriptableObject.CreateInstance<CreatureData>();
            data.displayName = "배 선원"; data.habitat = Habitat.Land; data.grade = Grade.Uncommon; data.sizeClass = SizeClass.M; data.visualLength = 1f;
            float crewHp = Mathf.Max(120f * GameBalance.NumberScale, IslandDps(2) * crewHpShakeSeconds) * crewHpMult;
            for (int i = 0; i < Mathf.Min(shipCrewCount, spots.Count); i++)
            {
                var c = SpawnNPC("배 선원", Habitat.Land, spots[i], 100f, ModelVisual("NPC_PirateCrew", () => Humanoid(new Color(0.55f, 0.4f, 0.28f), new Color(0.9f, 0.75f, 0.6f), new Color(0.8f, 0.15f, 0.15f))), data);
                c.brainOwnsHeight = true;
                float hp = crewHp * shipCrewHpMult; c.maxHp = hp; c.hp = hp;
                c.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var b = AddBrain<ShipCrewBrain>(c); b.ship = ship.transform; b.post = spots[i];
            }
        }

        /// 5번 섬(펠리컨 섬) 밑에 켜져 있는 둥지(이름에 "둥지")의 가운데 땅 위 점
        bool NestPoint(out Vector3 at)
        {
            at = Vector3.zero;
            var q = QuestIsland.Get(4);
            if (q == null) return false;
            foreach (var t in q.GetComponentsInChildren<Transform>())
            {
                if (!t.name.Contains("둥지") || !t.gameObject.activeInHierarchy) continue;
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Vector3 c = b.center;
                float g = Spawner.I != null ? Spawner.I.GroundY(c) : b.min.y;
                at = new Vector3(c.x, (g > -50f ? Mathf.Max(g, b.min.y) : b.min.y) + 0.1f, c.z);
                return true;
            }
            return false;
        }
        void SpawnMother()
        {
            var p = GM.player;
            mother = SpawnNPC("어미 펠리컨", Habitat.Land, motherTop, 500f, PelicanVisual(motherScale * (p != null ? p.size : 1f)));
            var mb = AddBrain<MotherPelicanBrain>(mother); mb.home = motherTop; mb.center = pelicanCenter;
            AddTalk(mother.gameObject, "어미 펠리컨", TalkMother, () => mother != null && !mother.dead && !motherFight);
        }

        // ================= 보스전 중 죽었을 때 =================
        /// 지금 보스전 중인 섬 번호 (없으면 -1)
        public int BossIsland()
        {
            if (mermaid != null && !mermaid.dead) { var b = mermaid.brain as MermaidBrain; if (b != null && b.fighting) return 1; }
            if (pirateFight && crewAlive > 0) return 2;
            if (whaleStage == 1 && whalesAlive > 0)
                foreach (var c in Creature.Alive) if (c != null && !c.dead && c.brain is WhaleBrain && c.brain.BossFighting) return 3;
            if (motherFight && mother != null && !mother.dead) return 4;
            return -1;
        }

        /// 보스전 중에 죽었으면: 보스를 대화 전 상태(제자리·체력 가득)로 되돌리고 그 섬의 부활 자리를 돌려줌. 보스전이 아니면 false (집 섬에서 부활)
        public bool ResetBossFight(out Vector3 respawn) { return ResetBossFight(out respawn, false); }

        [Tooltip("보스전 중 펠리컨이 보스 섬 가장자리에서 이만큼(m) 넘게 도망치면 (보스와도 이만큼 떨어져 있으면) 보스가 제자리로 돌아가고 싸움이 처음부터")]
        public float bossLeashDistance = 100f;

        /// 보스전 중 너무 멀리 도망쳤는지 (섬 가장자리와 가장 가까운 보스 둘 다에서 멀어야 함 → 고래처럼 바다로 쫓아가는 건 괜찮음)
        void CheckBossLeash()
        {
            if (GM == null || GM.player == null || GM.player.IsDead) return;
            int i = BossIsland();
            if (i < 0) return;
            Vector3 pp = GM.player.transform.position;
            Vector3 dc = pp - IslandCenter(i); dc.y = 0f;
            if (dc.magnitude < IslandRadius(i) + bossLeashDistance) return;
            float nearBoss = float.MaxValue;
            foreach (var c in Creature.Alive)
            {
                if (c == null || c.dead || c.brain == null || !c.brain.BossFighting) continue;
                Vector3 d = c.transform.position - pp; d.y = 0f;
                nearBoss = Mathf.Min(nearBoss, d.magnitude);
            }
            if (nearBoss < bossLeashDistance) return;
            Vector3 dummy;
            ResetBossFight(out dummy, true);
        }

        bool ResetBossFight(out Vector3 respawn, bool fled)
        {
            respawn = Vector3.zero;
            int i = BossIsland();
            if (i < 0) return false;
            switch (i)
            {
                case 1:
                    Destroy(mermaid.gameObject); mermaid = null; mermaidRoute = MermaidRoute.None;
                    SpawnMermaid();
                    break;
                case 2:
                    foreach (var b in crew) if (b != null && b.C != null && !b.C.dead) Destroy(b.gameObject);
                    crew.Clear();
                    if (captain != null) Destroy(captain);
                    pirateFight = false;
                    SpawnPirates();
                    break;
                case 3:
                    foreach (var c in new List<Creature>(Creature.Alive)) if (c != null && !c.dead && c.brain is WhaleBrain) Destroy(c.gameObject);
                    whalesAlive = 0; whaleStage = 0;
                    while (TakePlayerItem(ItemKind.Harpoon)) { }
                    foreach (var w in new List<WorldItem>(WorldItem.All)) if (w != null && w.kind == ItemKind.Harpoon) Destroy(w.gameObject);
                    break;
                case 4:
                    Destroy(mother.gameObject); mother = null; motherFight = false;
                    SpawnMother();
                    break;
            }
            Vector3 c0 = IslandCenter(i); float r0 = IslandRadius(i);
            respawn = LandPoint(c0, r0 * 0.25f, r0 * 0.6f) + Vector3.up * 1f;
            GM.Toast(fled ? "너무 멀리 도망쳤다. 보스가 제자리로 돌아갔다 (다시 말을 걸어야 시작된다)" : "보스전이 처음으로 돌아갔다. 다시 말을 걸어야 시작된다");
            return true;
        }

        // ================= 화면 왼쪽 위 퀘스트 글씨 =================
        /// 받은 퀘스트 목록 (NPC에게 말을 걸어 받은 섬만, 깬 섬은 빠짐). 한 줄에 한 섬. 없으면 빈 글자
        public string CurrentQuest
        {
            get
            {
                if (!islandQuestsOn) return ""; // 섬 퀘스트 꺼짐: 목록 비움 (예전 저장에서 받은 퀘스트도 안 보임)
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < cleared.Length; i++)
                {
                    if (!started[i] || cleared[i]) continue;
                    if (i == 4) continue; // 펠리컨 섬은 게임에서 삭제됨 (예전 저장에서 받은 퀘스트도 안 보임)
                    string line = QuestLine(i);
                    if (string.IsNullOrEmpty(line)) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(IslandName(i)).Append(" · ").Append(line);
                }
                return sb.ToString();
            }
        }

        /// 그 섬에서 지금 할 일 한 줄
        string QuestLine(int i)
        {
            switch (i)
            {
                case 0: return "Bring " + guideCoins.ToString("N0") + " coins to the guide (" + (GM != null ? GM.coins : 0).ToString("N0") + " / " + guideCoins.ToString("N0") + ")";
                case 1:
                    if (mermaidRoute == MermaidRoute.None || mermaidRoute == MermaidRoute.Accepted) return "Talk to the mermaid";
                    return "Defeat the mermaid";
                case 2:
                    if (!pirateFight) return "Talk to the pirate crew";
                    return crewAlive > 0 ? "Defeat the pirate crew (" + crewAlive + " left)" : "Talk to the captain";
                case 3:
                    if (whaleStage == 0) return "Talk to the guide";
                    return whalesAlive > 0 ? "Hunt the whales (" + whalesAlive + " left)" : "Return to the guide";
                default:
                    if (babiesDelivered < babyCount) return "Bring the baby pelicans to their mother (" + babiesDelivered + " / " + babyCount + ")";
                    return motherFight ? "Defeat the mother pelican" : "Talk to the mother pelican";
            }
        }

        public void ScaleMother(Creature c, float s)
        {
            var vis = c.transform.Find("Visual");
            if (vis != null) { vis.SetParent(null, false); Destroy(vis.gameObject); } // 크기 맞출 때 예전 모양이 안 섞이게 먼저 떼어냄
            var v = PelicanVisual(s);
            v.transform.SetParent(c.transform, false);
            var col = c.GetComponent<BoxCollider>();
            if (col != null) FitBox(c.gameObject, col);
        }

        void TalkMother()
        {
            started[4] = true;
            if (babiesDelivered < babyCount) { Say("어미 펠리컨", "아이들을 데려오렴... (" + babiesDelivered + "/" + babyCount + ")"); return; }
            SayThen("어미 펠리컨", () =>
            {
                motherFight = true;
                mother.GetComponent<MotherPelicanBrain>().StartFight();
                GM.Toast("펠리컨 게임 시작!");
            }, "둥지가 깔끔해졌구나", "펠리컨들의 습성을 알고 있어?", "펠리컨의 둥지는 한 마리만 있어야해, 약하면 자연스럽게 도태 당하고 먹히는거지", "이게 바로 펠리컨 게임이란다", "펠리컨 게임을 시작하자");
        }

        public void OnMotherKilled(Vector3 at)
        {
            GM.Toast("펠리컨 게임에서 이겼다!");
            Clear(4); // 펠리컨 섬을 깨면 Clear 안에서 엔딩
        }

        void Update()
        {
            CheckBossLeash();
            // 왕자를 물고 있거나 인벤토리에 넣고 있으면 인어섬 위치 표시 (데려다주면 끔)
            if (GM != null)
            {
                bool carry = false;
                if (mermaidRoute == MermaidRoute.Accepted)
                    foreach (var pw in WorldItem.All) if (pw != null && pw.kind == ItemKind.Prince && (pw.held || pw.stored)) { carry = true; break; }
                if (carry && (!GM.hasNavPoint || GM.navLabel != "Mermaid Island")) { GM.hasNavPoint = true; GM.navPoint = IslandCenter(1); GM.navLabel = "Mermaid Island"; GM.Toast("인어섬 위치가 표시된다"); }
                else if (mermaidRoute != MermaidRoute.Accepted && GM.hasNavPoint && GM.navLabel == "Mermaid Island") GM.hasNavPoint = false;
            }
            // 작은 펠리컨 시체(또는 물고 있는 것)를 어미 근처로 가져오면 인정
            if (babyData == null || mother == null || mother.dead || babiesDelivered >= babyCount) return;
            Vector3 mp = mother.transform.position;
            foreach (var w in new List<WorldItem>(WorldItem.All))
            {
                if (w == null || w.kind != ItemKind.Corpse || w.creature == null || w.creature.data != babyData) continue;
                Vector3 d = w.transform.position - mp; d.y = 0f;
                if (d.magnitude > deliverRange) continue;
                Destroy(w.gameObject);
                babiesDelivered++;
                GM.Toast("작은 펠리컨을 데려왔다 (" + babiesDelivered + "/" + babyCount + ")" + (babiesDelivered >= babyCount ? " 어미에게 말을 걸어보자" : ""));
            }
        }

        // ================= 공용 =================
        /// 펠리컨이 물고 있거나 인벤토리에 있는 그 종류의 물건 하나를 가져감
        public bool TakePlayerItem(ItemKind kind)
        {
            var pl = GM.player;
            if (pl == null) return false;
            var inter = pl.GetComponent<PelicanInteractor>();
            if (inter != null && inter.heldItem != null && inter.heldItem.kind == kind)
            {
                var w = inter.heldItem; inter.heldItem = null; inter.handGrab = false; Destroy(w.gameObject); return true;
            }
            var inv = pl.GetComponent<PelicanInventory>();
            if (inv != null && inv.RemoveOneOfKind(kind)) return true; // 쌓여 있으면 하나만 가져감
            return false;
        }
    }
}
