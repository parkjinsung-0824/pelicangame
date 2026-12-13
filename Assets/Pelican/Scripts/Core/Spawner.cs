using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    public class Spawner : MonoBehaviour
    {
        public static Spawner I { get; private set; }

        [Header("맵")]
        public float islandRadius = 12f;
        public float islandTopY = 0.5f;
        [Tooltip("보이지 않는 벽 반경")] public float boundaryRadius = 45f;
        [Tooltip("해수면 기준 물 생물 깊이")] public float waterDepth = -0.5f;
        /// 물 생물이 다니는 실제 높이 (해수면 + waterDepth)
        public float WaterY { get { return Sea.Level + waterDepth; } }

        [Header("생물 크기")]
        [Tooltip("모든 생물의 보이는 크기 배율 (도감에 기록되는 크기 값은 그대로)")] public float creatureScale = 2f;

        [Header("바다 확장")]
        [Tooltip("집 근처에서 물 생물이 생기는 반경 (예전 보이지 않는 벽 반경)")] public float homeSpawnRadius = 115f;
        [Tooltip("집 섬에서 이 거리보다 멀리 나가면 물 생물이 펠리컨 주변에 생김")] public float farFromHome = 160f;
        [Tooltip("펠리컨 주변에 생기는 거리 (최소~최대, m)")] public Vector2 aroundPlayerSpawn = new Vector2(25f, 90f);
        [Tooltip("펠리컨에게서 이보다 멀어진 물 생물은 사라짐 (집 근처 제외)")] public float despawnDistance = 220f;
        [Tooltip("다른 섬들의 지형 콜라이더 (퀘스트 섬·보물상자 섬)")] public List<Collider> extraIslands = new List<Collider>();

        [Header("동시에 있는 생물 수")]
        public int waterCount = 30;
        public int landCount = 3;
        [Tooltip("육지 생물이 줄었을 때 다음 한 마리가 생기기까지 걸리는 시간 (초). 길수록 드물게 나옴 (독수리·수달은 상관없음)")] public float landRespawnDelay = 60f;
        float landTimer;

        float eagleTimer;
        GameManager GM { get { return GameManager.I; } }

        void Awake() { I = this; }

        void Start()
        {
            eagleTimer = GM.balance.eagleInterval;
            for (int i = 0; i < waterCount; i++) SpawnRandom(Habitat.Water);
            for (int i = 0; i < landCount; i++) SpawnRandom(Habitat.Land);
        }

        void Update()
        {
            int w = 0, l = 0, s = 0;
            foreach (var c in Creature.Alive)
            {
                if (c == null || c.gone || c.data == null || c.questNPC) continue;
                if (c.data.habitat == Habitat.Water) w++;
                else if (c.data.habitat == Habitat.Land) l++;
                else s++;
            }
            DespawnFar();
            // 물고기: 모자라면 한 프레임에 여러 마리씩 채움 (배로 빨리 이동해도 주변이 비지 않게)
            for (int i = 0; i < 4 && w < waterCount; i++, w++) SpawnRandom(Habitat.Water);
            // 육지 생물: 모자라도 바로 안 채우고 한참 뒤에 한 마리씩
            if (l < landCount) { landTimer -= Time.deltaTime; if (landTimer <= 0f) { SpawnRandom(Habitat.Land); landTimer = landRespawnDelay; } }
            else landTimer = landRespawnDelay;

            eagleTimer -= Time.deltaTime;
            if (eagleTimer <= 0)
            {
                eagleTimer = GM.balance.eagleInterval;
                if (s == 0 && SpawnRandom(Habitat.Sky) != null) GM.Toast("독수리가 나타났다! 잡고 흔들어서 쫓아내세요");
            }
        }

        /// 펠리컨에게서 너무 먼 물 생물 정리 (집 근처, 잡힌 것, 보스·퀘스트 생물은 제외)
        void DespawnFar()
        {
            var pl = GM.player;
            if (pl == null) return;
            Vector3 pp = pl.transform.position;
            for (int i = Creature.Alive.Count - 1; i >= 0; i--)
            {
                var c = Creature.Alive[i];
                if (c == null || c.grabbed || c.persistent || c.data == null || c.data.habitat != Habitat.Water) continue;
                Vector3 cp = c.transform.position;
                // 집 근처 물고기는 내가 집 근처에 있을 때만 남겨 둠 (멀리 나가면 정리해서 그 수만큼 내 주변에 다시 생김)
                bool away = PlayerAway(pp);
                if (!away && new Vector2(cp.x, cp.z).magnitude < homeSpawnRadius) continue;
                float dd = away ? Mathf.Min(despawnDistance, aroundPlayerSpawn.y * 1.5f) : despawnDistance;
                if ((new Vector2(cp.x - pp.x, cp.z - pp.z)).magnitude > dd) Destroy(c.gameObject);
            }
        }

        /// 펠리컨이 집 바다 밖으로 나갔는지 (나가면 물고기가 펠리컨 주변에 생김)
        bool PlayerAway(Vector3 pp) { return new Vector2(pp.x, pp.z).magnitude > Mathf.Min(farFromHome, homeSpawnRadius); }

        /// 이 위치의 구역 (0 = 집 근처 ... 5 = 5번 섬 근처). 집 섬 레벨이 오르면 그만큼 희귀한 게 집 근처에도 나옴
        public int ZoneAt(Vector3 p)
        {
            int z = GM.balance.ZoneOf(new Vector2(p.x, p.z).magnitude);
            return Mathf.Clamp(Mathf.Max(z, GM.islandLevel - 1), 0, 5);
        }

        [ContextMenu("독수리 소환 (테스트)")]
        public void SpawnEagleNow() { SpawnRandom(Habitat.Sky); }

        public Creature SpawnRandom(Habitat h)
        {
            Vector3 pos;
            switch (h)
            {
                case Habitat.Land: pos = RandomLandPos(); break;
                case Habitat.Sky: pos = (GM.player != null ? GM.player.transform.position : Vector3.zero) + new Vector3(15f, 10f, 15f); break;
                default: pos = RandomWaterPos(); break;
            }
            var d = Pick(h, h == Habitat.Water ? ZoneAt(pos) : -1);
            if (d == null) return null;
            var tier = h == Habitat.Sky ? SizeTier.Normal : RollTier();
            var range = GM.balance.tierSizeRange[(int)tier];
            float size = h == Habitat.Sky ? 1f : Random.Range(range.x, range.y);
            var leader = Spawn(d, pos, size, tier);
            // 무리 지어 다니는 물고기 (피라냐 등): 대장 주변에 몇 마리 더 만들어서 대장을 따라다니게
            if (h == Habitat.Water && leader != null && d.school.y > 1)
            {
                int n = Random.Range(Mathf.Max(1, d.school.x), d.school.y + 1) - 1;
                float gap = Mathf.Max(0.6f, d.visualLength * creatureScale * 1.2f);
                for (int i = 0; i < n; i++)
                {
                    // 대장 뒤쪽 양옆으로 V자 비슷하게 (조금씩 흐트러지게)
                    int row = i / 2 + 1; float side = (i % 2 == 0 ? -1f : 1f) * row;
                    var off = new Vector3(side * gap * 0.8f + Random.Range(-0.3f, 0.3f) * gap, 0f, -row * gap + Random.Range(-0.3f, 0.3f) * gap);
                    Vector3 fp = ClampToWater(pos + leader.transform.rotation * off);
                    var ftier = RollTier(); var fr = GM.balance.tierSizeRange[(int)ftier];
                    var f = Spawn(d, fp, Random.Range(fr.x, fr.y), ftier);
                    if (f != null) { f.schoolLeader = leader; f.schoolOffset = off; }
                }
            }
            return leader;
        }

        /// zone >= 0 이면 구역별 등급 확률 (바다), -1 이면 예전 방식
        public CreatureData Pick(Habitat h, int zone = -1)
        {
            var probs = zone >= 0 ? GM.balance.ZoneGradeProbabilities(zone) : GM.balance.GradeProbabilities(GM.islandLevel);
            var cands = new List<CreatureData>();
            var perGrade = new int[6];
            foreach (var c in GM.database.creatures)
            {
                if (c != null && c.habitat == h) { cands.Add(c); perGrade[(int)c.grade]++; }
            }
            if (cands.Count == 0) return null;
            var weights = new float[cands.Count];
            float total = 0f;
            for (int i = 0; i < cands.Count; i++)
            {
                int g = (int)cands[i].grade;
                weights[i] = probs[g] / perGrade[g];
                total += weights[i];
            }
            if (total <= 0f) return cands[Random.Range(0, cands.Count)];
            float r = Random.value * total;
            for (int i = 0; i < cands.Count; i++) { r -= weights[i]; if (r <= 0f) return cands[i]; }
            return cands[cands.Count - 1];
        }

        SizeTier RollTier()
        {
            var B = GM.balance;
            float m = GM.isRaining ? B.rainTierMultiplier : 1f;
            float r = Random.value;
            if (r < B.tierChance[3] * m) return SizeTier.Neon; r -= B.tierChance[3] * m;
            if (r < B.tierChance[2] * m) return SizeTier.Gold; r -= B.tierChance[2] * m;
            if (r < B.tierChance[1] * m) return SizeTier.Purple;
            return SizeTier.Normal;
        }

        [Header("지형")]
        [Tooltip("섬 지형 콜라이더 (지형 높이 판정용). 비우면 원형 섬으로 계산")] public Collider islandCollider;
        [Tooltip("바닥이 이 깊이보다 깊은 곳에만 물 생물이 생김")] public float minSpawnDepth = 1.5f;
        [Tooltip("이 높이보다 높은 땅에만 육지 생물이 생김")] public float minLandHeight = 0.3f;
        [Tooltip("생물이 생길 자리 주변에 이 반경만큼 다른 물체(바위·나무·상자·연못 등)가 없어야 함")] public float spawnClearance = 0.7f;

        Pond[] ponds;

        /// 연못 안이거나 다른 콜라이더와 겹치면 true
        public bool SpawnBlocked(Vector3 p)
        {
            if (ponds == null) ponds = FindObjectsByType<Pond>(FindObjectsSortMode.None);
            foreach (var pond in ponds)
            {
                if (pond == null) continue;
                Vector3 d = p - pond.transform.position; d.y = 0f;
                if (d.magnitude < pond.exitRadius) return true;
            }
            Vector3 c = p + Vector3.up * (spawnClearance + 0.05f);
            foreach (var col in Physics.OverlapSphere(c, spawnClearance, ~0, QueryTriggerInteraction.Collide))
            {
                if (IsIsland(col)) continue;
                if (PelicanRagdoll.IsOwnPart(col)) continue;
                if (col.GetComponentInParent<Creature>() != null) continue;
                if (col.isTrigger && col.GetComponentInParent<Pond>() == null) continue;
                return true;
            }
            return false;
        }

        /// 지형 높이 (섬 콜라이더 기준). 섬이 없는 곳은 아주 깊은 값
        public float GroundY(Vector3 p)
        {
            Vector3 n;
            return GroundY(p, out n);
        }

        public bool IsIsland(Collider c) { return c != null && (c == islandCollider || extraIslands.Contains(c)); }

        /// 지형 높이 + 지면 기울기(법선)
        public float GroundY(Vector3 p, out Vector3 normal)
        {
            normal = Vector3.up;
            if (islandCollider == null && extraIslands.Count == 0)
                return new Vector2(p.x, p.z).magnitude <= islandRadius ? islandTopY : -100f;
            float best = -100f;
            var ray = new Ray(new Vector3(p.x, 200f, p.z), Vector3.down);
            RaycastHit hit;
            if (islandCollider != null && islandCollider.Raycast(ray, out hit, 400f) && hit.point.y > best) { best = hit.point.y; normal = hit.normal; }
            for (int i = 0; i < extraIslands.Count; i++)
            {
                var c = extraIslands[i];
                if (c == null) continue;
                var b = c.bounds;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                if (c.Raycast(ray, out hit, 400f) && hit.point.y > best) { best = hit.point.y; normal = hit.normal; }
            }
            return best;
        }

        /// fromY 높이에서 아래로 내려다본 땅 높이 (머리 위에 있는 바위·아치 지붕은 안 셈, 없으면 -100)
        public float GroundBelow(Vector3 p, float fromY)
        {
            if (islandCollider == null && extraIslands.Count == 0) return GroundY(p);
            float best = -100f;
            var ray = new Ray(new Vector3(p.x, fromY, p.z), Vector3.down);
            float len = fromY + 300f;
            RaycastHit hit;
            if (islandCollider != null && islandCollider.Raycast(ray, out hit, len) && hit.point.y > best) best = hit.point.y;
            for (int i = 0; i < extraIslands.Count; i++)
            {
                var c = extraIslands[i];
                if (c == null) continue;
                var b = c.bounds;
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                if (c.Raycast(ray, out hit, len) && hit.point.y > best) best = hit.point.y;
            }
            return best;
        }

        public Vector3 RandomWaterPos()
        {
            var pl = GM != null ? GM.player : null;
            if (pl != null && PlayerAway(pl.transform.position))
            {
                Vector3 pp = pl.transform.position;
                for (int i = 0; i < 40; i++)
                {
                    Vector2 d = Random.insideUnitCircle.normalized * Random.Range(aroundPlayerSpawn.x, aroundPlayerSpawn.y);
                    var q = new Vector3(pp.x + d.x, WaterY, pp.z + d.y);
                    if (new Vector2(q.x, q.z).magnitude > boundaryRadius - 3f) continue;
                    if (GroundY(q) < WaterY - minSpawnDepth && !SpawnBlocked(q)) return q;
                }
            }
            for (int i = 0; i < 60; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float r = Random.Range(islandRadius * 0.6f, homeSpawnRadius - 3f);
                var p = new Vector3(Mathf.Cos(a) * r, WaterY, Mathf.Sin(a) * r);
                if (GroundY(p) < WaterY - minSpawnDepth && !SpawnBlocked(p)) return p;
            }
            float b = Random.value * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * (homeSpawnRadius - 5f) + Vector3.up * WaterY;
        }

        public Vector3 RandomLandPos()
        {
            for (int i = 0; i < 60; i++)
            {
                var c = Random.insideUnitCircle * islandRadius;
                float y = GroundY(new Vector3(c.x, 0f, c.y));
                if (y > Sea.Level + minLandHeight && !SpawnBlocked(new Vector3(c.x, y, c.y))) return new Vector3(c.x, y + 0.1f, c.y);
            }
            return new Vector3(0f, GroundY(Vector3.zero) + 0.1f, 0f);
        }

        public Vector3 ClampToWater(Vector3 p)
        {
            var h = new Vector2(p.x, p.z);
            float m = h.magnitude;
            if (m > boundaryRadius - 1f) h = h / m * (boundaryRadius - 1f);
            Vector2 center = NearestIslandCenter(new Vector3(h.x, 0f, h.y));
            var away = h - center;
            var dir = away.sqrMagnitude < 0.01f ? Vector2.right : away.normalized;
            for (int i = 0; i < 40 && GroundY(new Vector3(h.x, 0f, h.y)) > WaterY - 0.5f; i++) h += dir * 1.5f;
            return new Vector3(h.x, WaterY, h.y);
        }

        /// 가장 가까운 섬의 중심 (집 섬 = 원점)
        public Vector2 NearestIslandCenter(Vector3 p)
        {
            Vector2 q = new Vector2(p.x, p.z), best = Vector2.zero;
            float bd = q.magnitude;
            foreach (var c in extraIslands)
            {
                if (c == null) continue;
                Vector2 cc = new Vector2(c.bounds.center.x, c.bounds.center.z);
                float d = (q - cc).magnitude;
                if (d < bd) { bd = d; best = cc; }
            }
            return best;
        }

        /// 지렁이 미끼 등: 지정한 위치 주변에 더 희귀한 물고기들을 불러옴
        public void SpawnLured(Vector3 center, int count, int zoneBonus, float tierMult, float duration)
        {
            int zone = Mathf.Clamp(ZoneAt(center) + zoneBonus, 0, 5);
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = center;
                for (int k = 0; k < 20; k++)
                {
                    Vector2 d = Random.insideUnitCircle.normalized * Random.Range(10f, 22f);
                    var q = new Vector3(center.x + d.x, WaterY, center.z + d.y);
                    if (GroundY(q) < WaterY - minSpawnDepth) { pos = q; break; }
                }
                var data = Pick(Habitat.Water, zone);
                if (data == null) continue;
                var B = GM.balance;
                SizeTier tier = SizeTier.Normal;
                float r = Random.value;
                if (r < B.tierChance[3] * tierMult) tier = SizeTier.Neon;
                else if (r < (B.tierChance[3] + B.tierChance[2]) * tierMult) tier = SizeTier.Gold;
                else if (r < (B.tierChance[3] + B.tierChance[2] + B.tierChance[1]) * tierMult) tier = SizeTier.Purple;
                var range = B.tierSizeRange[(int)tier];
                var c = Spawn(data, pos, Random.Range(range.x, range.y), tier); // 크기는 보통처럼 무작위 (예전엔 큰 쪽만)
                c.SetLure(center, duration);
            }
            foreach (var c in Creature.Alive)
                if (c != null && c.data != null && c.data.habitat == Habitat.Water && !c.grabbed && (c.transform.position - center).magnitude < 40f) c.SetLure(center, duration);
        }

        public Creature Spawn(CreatureData d, Vector3 pos, float size, SizeTier tier)
        {
            var go = new GameObject(d.displayName);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None; // 생물은 스크립트로 움직임 → 보간이 위치를 되돌리며 떨림·튐을 만들어서 끔
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            float L = d.visualLength;
            col.size = new Vector3(0.6f * L, 0.5f * L, L);
            Placeholder.CreatureVisual(d, go.transform);
            var c = go.AddComponent<Creature>();
            c.Init(d, size, tier);
            return c;
        }

        public Creature SpawnCorpse(EatenRecord r, Vector3 pos)
        {
            if (r.visual != null) return SpawnCorpseWithVisual(r, pos);
            var c = Spawn(r.data, pos, r.size, r.tier);
            c.escapes = r.escapes; c.killedByGun = r.gun; c.cooked = r.cooked; c.vomitCount = r.vomitCount + 1;
            c.MakeCorpse(false);
            if (r.cooked) Campfire.CookLook(c.GetComponent<WorldItem>(), c); // 구운 걸 토하면 처음부터 구운 색 (생물 전용 색 처리가 없는 몸)
            return c;
        }

        /// 자기 모델을 가진 생물(인어 등)을 먹었다 토할 때: 도형 대신 먹기 전 모습 그대로
        Creature SpawnCorpseWithVisual(EatenRecord r, Vector3 pos)
        {
            var go = new GameObject(r.data != null ? r.data.displayName : "시체");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            var col = go.AddComponent<BoxCollider>(); col.isTrigger = true;
            var v = Instantiate(r.visual, go.transform, false);
            v.name = "Visual"; v.transform.localPosition = Vector3.zero; v.SetActive(true);
            var c = go.AddComponent<Creature>();
            c.Init(r.data, r.rootScale / Creature.VisualScale, r.tier); // 먹기 전과 같은 크기
            c.size = r.size; c.keepOwnVisual = true;
            c.escapes = r.escapes; c.killedByGun = r.gun; c.cooked = r.cooked; c.vomitCount = r.vomitCount + 1;
            c.RefitBody();
            c.MakeCorpse(false);
            if (r.cooked) Campfire.CookLook(c.GetComponent<WorldItem>(), c); // 구운 걸 먹었으면 토해도 구운 색 그대로
            Destroy(r.visual); r.visual = null;
            return c;
        }
    }
}
