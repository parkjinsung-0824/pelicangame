using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 해적선(씬의 StylShip_Unity): 적 없이 상자만 싣고 섬 사이를 순서대로 천천히 돌아다님.
    /// - 뒤쪽 키(StylShip_Rudder)가 도는 방향에 맞춰 좌우로 움직임
    /// - 배 뒤·앞에 물살 (WaterFX.Wake)
    /// - 양쪽 옆구리에 그물: 붙으면 자동으로 기어올라 갑판에 올라섬 ([스페이스] 놓기). 그물 말고는 못 올라감
    /// - 갑판 위 펠리컨·물건은 배와 같이 움직임, 물에 떠 있는 펠리컨은 배 옆으로 밀려남
    [DefaultExecutionOrder(-100)] // 펠리컨이 움직이기 전에 배가 먼저 움직임
    public class PirateShip : MonoBehaviour
    {
        public static PirateShip I { get; private set; }

        [Tooltip("배 속도 (m/s)")] public float speed = 2f;
        [Tooltip("가장 빨리 도는 빠르기 (도/초)")] public float maxTurn = 5f;
        [Tooltip("섬 가장자리에서 이만큼 떨어져 지나감 (m)")] public float islandClearance = 45f;
        [Tooltip("다음 지점까지 이만큼 가까워지면 그다음 섬으로 (m)")] public float reachDist = 30f;
        [Tooltip("키(배 뒤 노)가 꺾이는 최대 각도")] public float rudderMax = 30f;
        [Tooltip("곧게 갈 때도 키가 좌우로 저어지는 각도 (도)")] public float rudderSway = 18f;
        [Tooltip("키가 한 번 왼쪽→오른쪽→왼쪽 오가는 시간 (초)")] public float rudderSwayTime = 2.6f;
        [Tooltip("그물 타고 오르는 속도 (m/s)")] public float climbSpeed = 2.5f;

        /// 씬의 해적선에 붙임 (StoryManager 가 게임 시작 때 부름)
        public static void Setup()
        {
            var go = GameObject.Find("StylShip_Unity");
            if (go == null) { Debug.LogWarning("[PirateShip] 씬에 StylShip_Unity 가 없음"); return; }
            if (go.GetComponent<PirateShip>() == null) go.AddComponent<PirateShip>();
        }

        Rigidbody rb;
        Transform rudder; Quaternion rudderRest; float rudderAngle;
        readonly List<Vector3> route = new List<Vector3>();
        int wp;
        float yaw, turnRate;

        // 배 모양 (배 기준 좌표)
        const float HullZ0 = -19.5f, HullZ1 = 23f;    // 물에 잠긴 몸통 앞뒤 끝
        float centerX = 1.03f, railTop = -1.54f, railL = -4.36f, railR = 6.42f, seaLocal;
        readonly float[] hullL = new float[64], hullR = new float[64]; // 물높이에서 몸통 왼쪽·오른쪽 끝 (z 1m 간격)

        void Awake() { I = this; RestorePose(); }

        void Start()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false; rb.interpolation = RigidbodyInterpolation.None; // 배 전체를 한 덩어리로 움직임
            yaw = transform.eulerAngles.y;
            rudder = transform.Find("StylShip_Rudder");
            if (rudder != null) rudderRest = rudder.localRotation;
            FixMidDeckCollider();
            if (loaded != null && loaded.spots.Count > 0) { PlaceChests(loaded.spots, loaded.paid); chestAge = loaded.chestAge; if (innerChest != null && loaded.innerPaid) { innerChest.paid = true; innerChest.open = true; } }
            else PlaceChests();
            ReadShape();
            BuildRoute();
            BuildNets();
            // 물살: 배가 느려서 물결 원이 한 자리에 겹쳐 하얗게 뭉침 → 뒤는 물결 원을 옅고 작게, 앞은 물보라만
            var stern = WaterFX.AttachWake(transform, new Vector3(centerX, 0f, -21f), 3f, 2.5f);  // 배 뒤 물살
            if (stern != null)
            {
                // 위로 솟구치는 물방울은 뺌 (물결 자국만 남김)
                foreach (var nm in new[] { "SmallDrops", "BigDrops" }) { var d = stern.transform.Find(nm); if (d != null) d.gameObject.SetActive(false); }
                var rp = stern.transform.Find("Ripple");
                var rps = rp != null ? rp.GetComponent<ParticleSystem>() : null;
                if (rps != null) { var m = rps.main; m.startSizeMultiplier *= 0.7f; var c = m.startColor; var col = c.color; col.a *= 0.3f; c.color = col; c.colorMin = new Color(c.colorMin.r, c.colorMin.g, c.colorMin.b, c.colorMin.a * 0.3f); c.colorMax = new Color(c.colorMax.r, c.colorMax.g, c.colorMax.b, c.colorMax.a * 0.3f); m.startColor = c; }
            }
            var bow = WaterFX.AttachWake(transform, new Vector3(centerX, 0f, 24f), 2.2f, 2.5f); // 뱃머리 물보라
            if (bow != null) { bow.amount = 0.7f; var rp = bow.transform.Find("Ripple"); if (rp != null) rp.gameObject.SetActive(false); }
        }

        // ---------- 상자: 가장 안쪽 방 상자(황금 열쇠)는 늘 그 자리, 나머지는 정해진 자리 중 무작위로 (전체 3~5개, 게임 켤 때마다) ----------
        [Tooltip("상자 전체 개수 (안쪽 방 상자 포함) 최소~최대")] public Vector2Int chestCount = new Vector2Int(3, 5);
        // 갑판 위 상자 자리 (배 기준 x, 바닥 높이, z, 보는 방향) — 계단·돛대·그물 오르는 자리와 안 겹치는 곳만
        static readonly Vector4[] ChestSpots =
        {
            new Vector4(4.2f, -3.884f, 6.3f, -90f),   // 가운데 갑판 오른쪽 (보이는 판자 높이. 충돌 상자는 0.39m 더 높음)
            new Vector4(-2.14f, -3.884f, 6.3f, 90f),  // 가운데 갑판 왼쪽
            new Vector4(1.03f, -1.82f, 19.5f, 180f),  // 앞 갑판 가운데
            new Vector4(3.6f, -1.82f, 17f, -90f),     // 앞 갑판 오른쪽
            new Vector4(-1.6f, -1.82f, 17f, 90f),     // 앞 갑판 왼쪽
            new Vector4(3.9f, 0.98f, -11.5f, -90f),   // 뒤 높은 갑판 오른쪽
            new Vector4(-1.9f, 0.98f, -11.5f, 90f),   // 뒤 높은 갑판 왼쪽
        };

        [Tooltip("배 상자를 다시 채우는 시간 (게임 시간, 초). 펠리컨이 배 근처(60m)에 없을 때만 채움")] public float chestRefill = 1800f;
        /// 지금 상자를 뽑은 뒤 지난 시간 (게임 시간, 초)
        [System.NonSerialized] public float chestAge;
        ChestToggle innerChest;
        readonly List<ChestToggle> chests = new List<ChestToggle>(); // 무작위 상자 (안쪽 방 상자 빼고)
        readonly List<int> chestSpots = new List<int>();              // 각 상자가 놓인 자리 번호

        /// 상자 놓기. spots 가 있으면 그 자리 그대로 (이어하기), 없으면 무작위로 3~5개
        void PlaceChests(List<int> spots = null, List<bool> paid = null)
        {
            var pool = new List<ChestToggle>();
            innerChest = null;
            foreach (var ch in GetComponentsInChildren<ChestToggle>(true))
                if (ch.goldKeyInside) innerChest = ch; else pool.Add(ch);
            if (pool.Count == 0) return;
            var template = pool[0];
            var order = new List<int>();
            if (spots != null) { foreach (int sp in spots) if (sp >= 0 && sp < ChestSpots.Length && !order.Contains(sp)) order.Add(sp); }
            else
            {
                int want = Random.Range(chestCount.x, chestCount.y + 1) - (innerChest != null ? 1 : 0);
                want = Mathf.Clamp(want, 0, ChestSpots.Length);
                var all = new List<int>(); for (int i = 0; i < ChestSpots.Length; i++) all.Add(i);
                for (int i = all.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int t = all[i]; all[i] = all[j]; all[j] = t; }
                for (int i = 0; i < want; i++) order.Add(all[i]);
            }
            chests.Clear(); chestSpots.Clear();
            for (int k = 0; k < Mathf.Max(order.Count, pool.Count); k++)
            {
                if (k >= order.Count) { pool[k].gameObject.SetActive(false); continue; } // 남는 상자는 이번엔 없음
                ChestToggle ch = k < pool.Count ? pool[k] : Instantiate(template, transform);
                if (!ch.gameObject.activeSelf) ch.gameObject.SetActive(true);
                ch.name = "해적선 상자 " + (k + 1);
                bool wasPaid = paid != null && k < paid.Count && paid[k];
                ch.paid = wasPaid; ch.open = wasPaid; // 이미 연 상자는 열린 채로 (보상 다시 안 나옴)
                Vector4 s = ChestSpots[order[k]];
                ch.transform.rotation = transform.rotation * Quaternion.Euler(0f, s.w, 0f);
                Vector3 floor = transform.TransformPoint(new Vector3(s.x, s.y, s.z));
                ch.transform.position = floor;
                float minY = float.MaxValue;
                foreach (var r in ch.GetComponentsInChildren<Renderer>()) if (ch.lid == null || !r.transform.IsChildOf(ch.lid)) minY = Mathf.Min(minY, r.bounds.min.y); // 뚜껑 빼고 몸통 바닥
                if (minY < float.MaxValue) ch.transform.position += Vector3.up * (floor.y - minY + 0.01f); // 바닥에 딱 놓음
                chests.Add(ch); chestSpots.Add(order[k]);
            }
        }

        /// 일정 시간마다 배 상자를 새로 뽑음 (펠리컨이 배 근처에 없을 때만, 눈앞에서 바뀌지 않게)
        void TickChestRefill(float dt)
        {
            chestAge += dt;
            if (chestAge < chestRefill) return;
            var gm = GameManager.I;
            if (gm != null && gm.player != null && Vector3.Distance(gm.player.transform.position, transform.position) < 60f) return;
            chestAge = 0f;
            if (innerChest != null) { innerChest.paid = false; innerChest.open = false; } // 안쪽 방 상자도 다시 채움 (황금 열쇠는 한 번만)
            PlaceChests();
        }

        // ---------- 이어하기 저장 ----------
        /// 저장용 지금 상태 (위치·향하는 섬·상자)
        public SaveGame.ShipSave Capture()
        {
            var d = new SaveGame.ShipSave { name = gameObject.name, pos = transform.position, yaw = yaw, wp = wp, chestAge = chestAge, innerPaid = innerChest != null && innerChest.paid };
            for (int i = 0; i < chests.Count; i++) { if (chests[i] == null) continue; d.spots.Add(chestSpots[i]); d.paid.Add(chests[i].paid); }
            return d;
        }

        SaveGame.ShipSave loaded;
        /// 이어하기: 저장된 위치로 바로 옮김 (Awake 에서, 펠리컨을 갑판 위에 내려놓기 전에)
        void RestorePose()
        {
            loaded = SaveGame.TakeShip(gameObject.name);
            if (loaded == null) return;
            transform.SetPositionAndRotation(loaded.pos, Quaternion.Euler(0f, loaded.yaw, 0f));
            Physics.SyncTransforms();
        }

        /// 가운데 갑판(StylShip_FloorMid) 충돌 상자 윗면이 보이는 판자보다 0.39m 높아서 펠리컨이 떠서 걸음 → 윗면을 판자 높이로 내림
        const float MidDeckTop = -3.884f; // 배 기준 보이는 판자 높이
        void FixMidDeckCollider()
        {
            var fm = transform.Find("StylShip_FloorMid");
            var box = fm != null ? fm.GetComponent<BoxCollider>() : null;
            if (box == null) return;
            float sy = Mathf.Max(1e-4f, fm.localScale.y);
            float top = (MidDeckTop - fm.localPosition.y) / sy; // FloorMid 기준
            float bottom = box.center.y - box.size.y * 0.5f;
            float oldTop = box.center.y + box.size.y * 0.5f;
            if (oldTop <= top + 0.01f || top <= bottom + 0.05f) return;
            box.size = new Vector3(box.size.x, top - bottom, box.size.z);
            box.center = new Vector3(box.center.x, (top + bottom) * 0.5f, box.center.z);
        }

        // ---------- 배 모양 읽기 ----------
        void ReadShape()
        {
            seaLocal = transform.InverseTransformPoint(new Vector3(transform.position.x, Sea.Level, transform.position.z)).y;
            var fence = transform.Find("StylShip_FencingMid");
            var mf = fence != null ? fence.GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null)
            {
                var b = mf.sharedMesh.bounds;
                railTop = fence.localPosition.y + b.max.y; railL = fence.localPosition.x + b.min.x; railR = fence.localPosition.x + b.max.x;
                centerX = fence.localPosition.x + b.center.x;
            }
            Physics.SyncTransforms();
            for (int i = 0; i < hullL.Length; i++)
            {
                float z = HullZ0 + i;
                hullL[i] = HullSide(-1f, seaLocal + 0.3f, z, centerX);
                hullR[i] = HullSide(1f, seaLocal + 0.3f, z, centerX);
            }
        }

        /// side 쪽(+1 오른쪽, -1 왼쪽) 바깥에서 안으로 쏴서 배 몸통 겉면 x (배 기준). 안 맞으면 fallback
        float HullSide(float side, float y, float z, float fallback)
        {
            Vector3 from = transform.TransformPoint(new Vector3(centerX + side * 25f, y, z));
            Vector3 dir = transform.TransformDirection(new Vector3(-side, 0f, 0f));
            float best = float.MaxValue; float x = fallback;
            foreach (var h in Physics.RaycastAll(from, dir, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || !h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance < best) { best = h.distance; x = transform.InverseTransformPoint(h.point).x; }
            }
            return x;
        }

        float HullAt(float[] arr, float z)
        {
            float f = Mathf.Clamp(z - HullZ0, 0f, arr.Length - 1.001f);
            int i = (int)f; return Mathf.Lerp(arr[i], arr[i + 1], f - i);
        }

        // ---------- 섬 사이 길 ----------
        void BuildRoute()
        {
            route.Clear();
            var sp = Spawner.I;
            var isl = new List<KeyValuePair<float, Vector3>>(); // 각도, 지점
            if (sp != null)
                foreach (var c in sp.extraIslands)
                {
                    if (c == null || c == sp.islandCollider) continue;
                    Vector3 ctr = c.bounds.center; ctr.y = 0f;
                    float r = Mathf.Max(c.bounds.extents.x, c.bounds.extents.z);
                    Vector3 dir = ctr.sqrMagnitude > 1f ? ctr.normalized : Vector3.forward;
                    Vector3 p = ctr - dir * (r + islandClearance); // 섬의 바다 안쪽(집 섬 쪽) 옆을 지나감
                    isl.Add(new KeyValuePair<float, Vector3>(Mathf.Atan2(ctr.z, ctr.x), p));
                }
            isl.Sort((a, b) => a.Key.CompareTo(b.Key)); // 섬 순서대로 한 바퀴
            var pts = new List<Vector3>();
            foreach (var kv in isl) pts.Add(PushClear(kv.Value));
            if (pts.Count == 0) { enabled = false; return; }
            // 지점 사이에 작은 섬·바위가 있으면 옆으로 비켜 가는 지점을 끼워 넣음
            for (int i = 0; i < pts.Count; i++) { route.Add(pts[i]); Detour(pts[i], pts[(i + 1) % pts.Count], 0); }
            // 비켜 가는 지점이 지그재그로 많으면 곧게: 건너뛰어도 막히지 않는 지점은 뺌 (섬 옆 지점은 남김)
            var keep = new HashSet<Vector3>(pts);
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < route.Count && route.Count > 3; i++)
                {
                    int j = (i + 1) % route.Count, k = (i + 2) % route.Count;
                    if (keep.Contains(route[j])) continue;
                    if (SegClear(route[i], route[k])) { route.RemoveAt(j); i--; if (i < -1) i = -1; }
                }
            // 지금 자리에서 가장 가까운 지점부터
            float bd = float.MaxValue;
            for (int i = 0; i < route.Count; i++) { float d = Flat(route[i] - transform.position); if (d < bd) { bd = d; wp = i; } }
            if (loaded != null && loaded.wp >= 0 && loaded.wp < route.Count) wp = loaded.wp; // 이어하기: 가던 섬 쪽으로 계속
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        const float ClearR = 20f; // 배가 지나갈 자리에 이 반경 안에 섬·바위가 없어야 함
        static readonly Collider[] clearBuf = new Collider[32];

        /// q 자리에 배가 지나갈 수 있는지 (움직이지 않는 땅·바위 콜라이더가 없는지). 막은 것 하나 돌려줌
        Collider Blocker(Vector3 q)
        {
            q.y = Sea.Level + 1.5f;
            int n = Physics.OverlapSphereNonAlloc(q, ClearR, clearBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = clearBuf[i];
                if (c == null || c.attachedRigidbody != null || c.transform.IsChildOf(transform) || c is CharacterController) continue;
                if (c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<WorldItem>() != null) continue;
                return c;
            }
            var sp = Spawner.I;
            if (sp != null && sp.GroundY(q) > Sea.Level - 2.5f) return sp.islandCollider; // 얕은 곳
            return null;
        }

        bool SegClear(Vector3 a, Vector3 b)
        {
            float len = Flat(b - a);
            for (float t = 0f; t <= len; t += 4f) if (Blocker(Vector3.Lerp(a, b, len > 0f ? t / len : 0f)) != null) return false;
            return Blocker(b) == null;
        }

        /// 막혀 있으면 막은 것에서 멀어지는 쪽으로 밀어냄
        Vector3 PushClear(Vector3 q)
        {
            for (int k = 0; k < 40; k++)
            {
                var c = Blocker(q);
                if (c == null) break;
                Vector3 away = q - c.bounds.center; away.y = 0f;
                if (away.sqrMagnitude < 1f) away = -q; away.y = 0f;
                if (away.sqrMagnitude < 1f) away = Vector3.forward;
                q += away.normalized * 5f;
            }
            q.y = 0f; return q;
        }

        /// a→b 사이가 막혀 있으면 옆으로 비켜 가는 지점을 route 에 넣음
        void Detour(Vector3 a, Vector3 b, int depth)
        {
            Vector3 d = b - a; d.y = 0f; float len = d.magnitude;
            if (len < 1f || depth > 4) return;
            Vector3 f = d / len, side = Vector3.Cross(Vector3.up, f);
            for (float t = 5f; t < len - 5f; t += 5f)
            {
                Vector3 q = a + f * t;
                if (Blocker(q) == null) continue;
                // 양옆으로 점점 멀리 비켜 보며 빈 자리 찾기
                for (float o = 10f; o <= 150f; o += 10f)
                    foreach (float sgn in new[] { 1f, -1f })
                    {
                        Vector3 m = q + side * o * sgn;
                        if (Blocker(m) != null) continue;
                        Detour(a, m, depth + 1); route.Add(m); Detour(m, b, depth + 1);
                        return;
                    }
                return;
            }
        }

        /// 지금 향하는 지점과 다음 지점 (테스트용)
        public Vector3 Target { get { return route.Count > 0 ? route[wp] : transform.position; } }
        public List<Vector3> Route { get { return route; } }

        // ---------- 매 프레임 ----------
        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || route.Count == 0) return;
            TickChestRefill(dt);
            Vector3 prevPos = transform.position; Quaternion prevRot = transform.rotation;

            // 다음 섬 쪽으로 천천히 돌면서 앞으로
            if (Flat(route[wp] - prevPos) < reachDist) wp = (wp + 1) % route.Count;
            Vector3 to = route[wp] - prevPos;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float err = Mathf.DeltaAngle(yaw, want);
            float wantTurn = Mathf.Clamp(err * 0.25f, -maxTurn, maxTurn);
            turnRate = Mathf.MoveTowards(turnRate, wantTurn, 1.5f * dt);
            yaw += turnRate * dt;
            float v = speed * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(Mathf.Abs(err) / 120f)); // 크게 돌 땐 느리게
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 pos = prevPos + rot * Vector3.forward * v * dt;
            transform.SetPositionAndRotation(pos, rot);

            // 키: 도는 쪽으로 꺾임 (오른쪽으로 돌 땐 키 뒤끝이 오른쪽)
            float wantRud = -Mathf.Clamp(turnRate / Mathf.Max(0.1f, maxTurn), -1f, 1f) * rudderMax;
            // 가만히 있지 않고 늘 좌우로 저음 (도는 방향 각도 위에 더해짐, 너무 꺾이지 않게 제한)
            float tt = Time.time * Mathf.PI * 2f / Mathf.Max(0.3f, rudderSwayTime);
            wantRud += (Mathf.Sin(tt) + Mathf.Sin(tt * 0.53f + 1.7f) * 0.35f) * rudderSway;
            wantRud = Mathf.Clamp(wantRud, -rudderMax - rudderSway * 0.5f, rudderMax + rudderSway * 0.5f);
            rudderAngle = Mathf.MoveTowards(rudderAngle, wantRud, 70f * dt);
            if (rudder != null) rudder.localRotation = Quaternion.AngleAxis(rudderAngle, Vector3.up) * rudderRest;

            Quaternion dRot = rot * Quaternion.Inverse(prevRot);
            CarryRiders(prevPos, prevRot, pos, dRot);
            PushCreaturesOut();
            Physics.SyncTransforms();
            TickPlayer(dt);
        }

        Vector3 Carry(Vector3 q, Vector3 prevPos, Quaternion prevRot, Vector3 pos)
        {
            return pos + transform.rotation * (Quaternion.Inverse(prevRot) * (q - prevPos));
        }

        /// 배 안·위 (제일 아래층 바닥 ~ 돛대 아래). 배 기준 좌표
        const float ShipFloorMin = -8.7f; // 제일 아래층 바닥(-8.08)보다 조금 아래 (물 위 헤엄치는 높이 -9.57 보다는 위)
        bool InShip(Vector3 l) { return l.x > railL - 0.2f && l.x < railR + 0.2f && l.z > -21f && l.z < 30f && l.y > ShipFloorMin && l.y < railTop + 8f; }

        /// 갑판 위(배 기준 상자 안)에 있는지
        bool OnDeck(Vector3 world)
        {
            Vector3 l = transform.InverseTransformPoint(world);
            return InShip(l);
        }

        static readonly Collider[] buf = new Collider[64];
        readonly HashSet<Rigidbody> moved = new HashSet<Rigidbody>();

        /// 갑판 위 펠리컨·물건을 배와 같이 옮김
        void CarryRiders(Vector3 prevPos, Quaternion prevRot, Vector3 pos, Quaternion dRot)
        {
            var gm = GameManager.I;
            var p = gm != null ? gm.player : null;
            var ctrl = p != null ? p.GetComponent<PelicanController>() : null;
            // 펠리컨 (그물 타는 중엔 TickPlayer 가 직접 옮김)
            if (p != null && ctrl != null && !ctrl.climbing && !ctrl.RidingBoat && !ctrl.flyMode)
            {
                // 판정은 옮기기 전 배 기준
                Vector3 l = Quaternion.Inverse(prevRot) * (p.transform.position - prevPos);
                bool on = InShip(l) && !ctrl.InWater; // 제일 아래층에 있어도 같이 움직임 (예전엔 빠져서 뒤로 밀림)
                if (on)
                {
                    p.transform.position = Carry(p.transform.position, prevPos, prevRot, pos);
                    p.transform.rotation = dRot * p.transform.rotation;
                }
            }
            // 갑판 위 물건 (동전·아이템·시체 등)
            moved.Clear();
            // 물건 콜라이더는 아직 옮기기 전 자리 → 옮기기 전 배 기준 상자로 찾음 (배 밑 물속은 안 넣음)
            float yMax = railTop + 8f;
            Vector3 cPrev = prevPos + prevRot * Vector3.Scale(new Vector3(centerX, (ShipFloorMin + yMax) * 0.5f, 4f), transform.lossyScale);
            Vector3 half = new Vector3((railR - railL) * 0.5f + 0.2f, (yMax - ShipFloorMin) * 0.5f, 26f);
            int n = Physics.OverlapBoxNonAlloc(cPrev, half, buf, prevRot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = buf[i];
                var r = col != null ? col.attachedRigidbody : null;
                if (r == null || r == rb || moved.Contains(r)) continue;
                if (PelicanRagdoll.IsOwnPart(col) || col is CharacterController) continue;
                if (p != null && r.transform.IsChildOf(p.transform)) continue; // 물고 있는 것
                var cr = r.GetComponent<Creature>();
                if (cr != null && (cr.grabbed || !cr.dead)) continue; // 살아 있는 생물은 스스로 움직임
                moved.Add(r);
                r.transform.position = Carry(r.transform.position, prevPos, prevRot, pos);
                r.transform.rotation = dRot * r.transform.rotation;
                if (!r.isKinematic) { r.position = r.transform.position; r.rotation = r.transform.rotation; }
            }
        }

        /// 배 밑을 지나가는 물 생물이 배 몸통(제일 아래층 바닥)을 뚫고 올라와 보이지 않게, 몸통 밖으로 밀어냄
        void PushCreaturesOut()
        {
            foreach (var cr in Creature.Alive)
            {
                if (cr == null || cr.grabbed || cr.dead) continue;
                Vector3 l = transform.InverseTransformPoint(cr.transform.position);
                if (l.z < HullZ0 - 2f || l.z > HullZ1 + 2f || l.y > ShipFloorMin || l.y < seaLocal - 4f) continue; // 갑판 위(던져 놓은 것)·깊은 곳은 그대로
                float rad = 0.5f;
                var box = cr.GetComponent<BoxCollider>();
                if (box != null) rad = Mathf.Max(box.size.x, box.size.z) * 0.5f * Mathf.Max(cr.transform.lossyScale.x, cr.transform.lossyScale.z);
                rad = Mathf.Min(rad, 6f);
                float zc = Mathf.Clamp(l.z, HullZ0, HullZ1);
                float L = HullAt(hullL, zc) - rad, R = HullAt(hullR, zc) + rad;
                if (l.z < HullZ0 - rad || l.z > HullZ1 + rad) continue;
                if (l.x <= L || l.x >= R) continue;
                l.x = (l.x - L < R - l.x) ? L : R;
                Vector3 np = transform.TransformPoint(l); np.y = cr.transform.position.y;
                cr.transform.position = np;
            }
        }

        // ---------- 그물 ----------
        class Net
        {
            public float side, z0, z1;
            public readonly List<float> ys = new List<float>(), xs = new List<float>();
            /// 몸 높이(y~y+h) 중 가장 바깥으로 튀어나온 그물 자리 (배 몸통이 위로 갈수록 벌어져서 머리가 먼저 닿음)
            public float XSpan(float y, float h)
            {
                float x = XAt(y);
                for (float t = 0.25f; t <= 1.001f; t += 0.25f) { float q = XAt(y + h * t); x = side > 0f ? Mathf.Max(x, q) : Mathf.Min(x, q); }
                return x;
            }
            public float XAt(float y)
            {
                if (y <= ys[0]) return xs[0];
                for (int i = 1; i < ys.Count; i++) if (y <= ys[i]) return Mathf.Lerp(xs[i - 1], xs[i], (y - ys[i - 1]) / (ys[i] - ys[i - 1]));
                return xs[xs.Count - 1];
            }
        }
        readonly List<Net> nets = new List<Net>();
        const float NetZ0 = -0.9f, NetZ1 = 4.0f, Cell = 0.55f, RopeW = 0.07f;

        void BuildNets()
        {
            Material mat = null;
            var body = transform.Find("StylShip_Body");
            var br = body != null ? body.GetComponent<Renderer>() : null;
            var sh = br != null && br.sharedMaterial != null ? br.sharedMaterial.shader : Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null)
            {
                mat = new Material(sh); mat.name = "그물 (밧줄)";
                var col = new Color(0.56f, 0.42f, 0.26f);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                var net = new Net { side = side, z0 = NetZ0, z1 = NetZ1 };
                float bottom = seaLocal - 0.8f;
                int rows = Mathf.Max(2, Mathf.CeilToInt((railTop - bottom) / Cell));
                for (int j = 0; j <= rows; j++)
                {
                    float y = Mathf.Lerp(bottom, railTop - 0.05f, j / (float)rows);
                    float x = side > 0f ? float.MinValue : float.MaxValue;
                    for (float z = NetZ0 - 0.3f; z <= NetZ1 + 0.31f; z += 0.4f) // 튀어나온 대포 구멍 뚜껑까지 피해서 바깥쪽에
                    {
                        float hx = HullSide(side, y, z, side > 0f ? railR : railL);
                        x = side > 0f ? Mathf.Max(x, hx) : Mathf.Min(x, hx);
                    }
                    net.ys.Add(y); net.xs.Add(x + side * 0.12f);
                }
                // 가장 튀어나온 줄(뱃전 띠) 위로는 곧게 늘어뜨림 (안쪽으로 꺾였다 나왔다 하지 않게)
                int far = 0;
                for (int j = 1; j < net.xs.Count; j++) if (side * net.xs[j] > side * net.xs[far]) far = j;
                for (int j = far + 1; j < net.xs.Count; j++) net.xs[j] = net.xs[far];
                nets.Add(net);
                var go = new GameObject(side > 0f ? "그물 (오른쪽)" : "그물 (왼쪽)");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = NetMesh(net);
                var mr = go.AddComponent<MeshRenderer>();
                if (mat != null) mr.sharedMaterial = mat;
            }
        }

        Mesh NetMesh(Net net)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var nm = new List<Vector3>();
            int cols = Mathf.Max(2, Mathf.RoundToInt((net.z1 - net.z0) / Cell));
            System.Func<int, int, Vector3> P = (i, j) => new Vector3(net.xs[j], net.ys[j], Mathf.Lerp(net.z0, net.z1, i / (float)cols));
            for (int j = 0; j < net.ys.Count; j++)
                for (int i = 0; i <= cols; i++)
                {
                    if (j + 1 < net.ys.Count) Rope(v, t, nm, P(i, j), P(i, j + 1));        // 세로 줄
                    if (i + 1 <= cols) Rope(v, t, nm, P(i, j), P(i + 1, j));               // 가로 줄
                }
            // 맨 위: 난간에 걸치는 줄
            Rope(v, t, nm, P(0, net.ys.Count - 1), new Vector3(net.side > 0f ? railR - 0.2f : railL + 0.2f, railTop + 0.05f, net.z0));
            Rope(v, t, nm, P(cols, net.ys.Count - 1), new Vector3(net.side > 0f ? railR - 0.2f : railL + 0.2f, railTop + 0.05f, net.z1));
            var m = new Mesh { name = "그물" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetTriangles(t, 0); m.SetNormals(nm); m.RecalculateBounds();
            return m;
        }

        /// a→b 밧줄 (네모난 가는 막대, 면마다 따로 정점 → 각진 로우폴리 모양)
        static void Rope(List<Vector3> v, List<int> t, List<Vector3> nm, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; if (d.sqrMagnitude < 1e-6f) return;
            Vector3 f = d.normalized;
            Vector3 u = Vector3.Cross(f, Mathf.Abs(f.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 w = Vector3.Cross(f, u).normalized;
            a -= f * RopeW * 0.5f; b += f * RopeW * 0.5f; // 매듭 자리 틈 없게
            Vector3[] o = { (u + w) * RopeW * 0.5f, (u - w) * RopeW * 0.5f, (-u - w) * RopeW * 0.5f, (-u + w) * RopeW * 0.5f };
            for (int k = 0; k < 4; k++)
            {
                Vector3 o0 = o[k], o1 = o[(k + 1) % 4];
                int s = v.Count;
                v.Add(a + o0); v.Add(a + o1); v.Add(b + o1); v.Add(b + o0);
                Vector3 n = ((o0 + o1) * 0.5f).normalized;
                nm.Add(n); nm.Add(n); nm.Add(n); nm.Add(n);
                t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); // 양면 (어느 쪽에서 봐도 보임)
            }
        }

        // ---------- 펠리컨: 그물 타기, 물에서 배에 밀려남 ----------
        Vector3 climbLocal; // 그물 탄 펠리컨의 배 기준 자리
        Net climbNet; int climbPhase; float overT; Vector3 overFrom, overTo; float letGoUntil;

        /// 지금 그물 타는 중인지 (테스트용)
        public bool Climbing { get { return climbNet != null; } }

        void TickPlayer(float dt)
        {
            var gm = GameManager.I;
            var p = gm != null ? gm.player : null;
            if (p == null) return;
            var ctrl = p.GetComponent<PelicanController>();
            var cc = p.GetComponent<CharacterController>();
            if (ctrl == null || cc == null) return;
            var rag = p.GetComponent<PelicanRagdoll>();
            bool down = p.IsDead || (rag != null && rag.IsDown) || ctrl.RidingBoat || ctrl.flyMode;
            float r = cc.radius * Mathf.Max(p.transform.lossyScale.x, p.transform.lossyScale.z);
            float bodyH = (cc.center.y + cc.height * 0.5f) * p.transform.lossyScale.y; // 발~머리 높이

            if (climbNet != null)
            {
                var k = Keyboard.current;
                bool blockedIn = gm.inputBlocked;
                bool letGo = !down && k != null && k.spaceKey.wasPressedThisFrame && !blockedIn;
                if (down || letGo) { EndClimb(ctrl, letGo ? p.transform.position + transform.TransformDirection(new Vector3(climbNet.side * 0.8f, 0f, 0f)) : p.transform.position); return; }
                Vector3 l = climbLocal; // 배 기준 자리를 따로 기억 (배가 움직여도 그물에 붙은 채로 같이 감)
                if (climbPhase == 0)
                {
                    float up = 0f;
                    if (k != null && !blockedIn) { if (k.wKey.isPressed) up += 1f; if (k.sKey.isPressed) up -= 1f; }
                    l.y += up * climbSpeed * dt; // W 누르는 동안만 오름, S 내려감, 안 누르면 매달려 있음
                    if (l.y < climbNet.ys[0] - 0.2f) { EndClimb(ctrl, transform.TransformPoint(new Vector3(l.x + climbNet.side * 0.3f, l.y, l.z))); return; } // 물까지 내려오면 놓음
                    l.x = climbNet.XSpan(l.y, bodyH) + climbNet.side * (r + 0.1f);
                    l.z = Mathf.Clamp(l.z, climbNet.z0 + 0.3f, climbNet.z1 - 0.3f);
                    if (l.y >= railTop + 0.15f)
                    {
                        climbPhase = 1; overT = 0f; overFrom = l;
                        float inX = (climbNet.side > 0f ? railR : railL) - climbNet.side * 2.2f;
                        overTo = new Vector3(inX, railTop + 0.6f, l.z);
                    }
                    climbLocal = l;
                    p.transform.position = transform.TransformPoint(l);
                }
                else
                {
                    overT += dt / 0.6f;
                    Vector3 q = Vector3.Lerp(overFrom, overTo, Mathf.Clamp01(overT));
                    q.y += Mathf.Sin(Mathf.Clamp01(overT) * Mathf.PI) * 0.4f; // 난간을 넘어가듯 살짝 위로
                    p.transform.position = transform.TransformPoint(q);
                    if (overT >= 1f)
                    {
                        // 갑판 바닥 찾아서 내려놓음
                        EndClimb(ctrl, FindLanding(overTo, r, bodyH));
                        return;
                    }
                }
                Vector3 face = transform.TransformDirection(new Vector3(-climbNet.side, 0f, 0f)); face.y = 0f; // 배 쪽을 봄
                if (face.sqrMagnitude > 1e-4f) p.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                return;
            }

            if (down) return;
            Vector3 lp = transform.InverseTransformPoint(p.transform.position);
            // 그물 앞에서 배 쪽으로 앞으로 가는 키(W)를 누르면 매달림
            Vector3 moveDir = Vector3.zero;
            {
                var k = Keyboard.current;
                var cam = ctrl.cam;
                if (k != null && cam != null && !gm.inputBlocked)
                {
                    float iy = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
                    float ix = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
                    Vector3 f = cam.forward; f.y = 0f; f.Normalize(); Vector3 rr = cam.right; rr.y = 0f; rr.Normalize();
                    moveDir = f * iy + rr * ix;
                    if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();
                }
            }
            if (Time.time > letGoUntil && moveDir.sqrMagnitude > 0.1f)
                foreach (var net in nets)
                {
                    Vector3 toHull = transform.TransformDirection(new Vector3(-net.side, 0f, 0f)); toHull.y = 0f;
                    if (Vector3.Dot(moveDir.normalized, toHull.normalized) < 0.5f) continue; // 배 쪽으로 가고 있어야 함
                    if (lp.z < net.z0 - 0.3f || lp.z > net.z1 + 0.3f) continue;
                    if (lp.y < net.ys[0] - 1.5f || lp.y > railTop - 0.4f) continue;
                    float outD = net.side * (lp.x - net.XSpan(lp.y, bodyH));
                    if (outD < -0.6f || outD > r + 0.5f) continue;
                    climbNet = net; climbPhase = 0; ctrl.climbing = true; climbLocal = lp;
                    IgnoreRagdoll(true); // 몸(래그돌)이 그물·난간에 걸려 머리가 끼지 않게
                    if (gm != null) gm.Toast("[W] 오르기  [S] 내려가기  [스페이스] 놓기");
                    return;
                }
            // 물에 떠 있는 펠리컨이 배 몸통 안으로 들어가지 않게 옆으로 밀어냄
            if (ctrl.InWater && lp.z > HullZ0 && lp.z < HullZ1 && lp.y < railTop)
            {
                float L = HullAt(hullL, lp.z) - r, R = HullAt(hullR, lp.z) + r;
                if (lp.x > L && lp.x < R)
                {
                    lp.x = (lp.x - L < R - lp.x) ? L : R;
                    Vector3 np = transform.TransformPoint(lp); np.y = p.transform.position.y;
                    p.transform.position = np;
                    Physics.SyncTransforms();
                }
            }
        }

        void EndClimb(PelicanController ctrl, Vector3 at)
        {
            climbNet = null; climbPhase = 0;
            ctrl.climbing = false;
            ctrl.Teleport(at, true);
            letGoUntil = Time.time + 1.2f;
            restoreRagdollAt = Time.time + 1f; // 몸이 제자리를 찾은 뒤 다시 배와 부딪히게
        }

        /// 그물을 넘어 내려설 갑판 자리: 몸(머리까지)이 아무것에도 안 끼는 곳을 안쪽으로 가며 찾음
        Vector3 FindLanding(Vector3 overTo, float r, float bodyH)
        {
            float side = climbNet != null ? climbNet.side : 1f;
            Vector3 fallback = transform.TransformPoint(overTo);
            for (int i = 0; i < 16; i++)
            {
                Vector3 l = overTo; l.x -= side * 0.3f * i; // 배 가운데 쪽으로 조금씩
                if (side * (l.x - centerX) < -2f) break;
                Vector3 top = transform.TransformPoint(new Vector3(l.x, railTop + 3f, l.z));
                float best = float.MaxValue; Vector3 floor = Vector3.zero; bool found = false;
                foreach (var h in Physics.RaycastAll(top, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.collider != null && h.collider.transform.IsChildOf(transform) && h.distance < best && h.normal.y > 0.6f) { best = h.distance; floor = h.point; found = true; }
                if (!found) continue;
                if (i == 0) fallback = floor + Vector3.up * 0.1f;
                float hh = Mathf.Max(bodyH * 1.6f, r * 2f + 0.1f); // 머리·부리까지 넉넉히
                Vector3 a = floor + Vector3.up * (r + 0.12f), b = floor + Vector3.up * Mathf.Max(r + 0.12f, hh - r);
                bool blocked = false;
                foreach (var c in Physics.OverlapCapsule(a, b, r * 1.1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c == null || c is CharacterController || PelicanRagdoll.IsOwnPart(c)) continue;
                    if (c.attachedRigidbody != null && c.attachedRigidbody != rb) continue; // 떨어진 물건은 괜찮음
                    blocked = true; break;
                }
                if (!blocked) return floor + Vector3.up * 0.1f;
            }
            return fallback;
        }

        // ---------- 그물 탈 때 몸(래그돌)과 배 충돌 끄기 ----------
        bool ragIgnored; float restoreRagdollAt = -1f;
        Collider[] shipCols;
        void IgnoreRagdoll(bool on)
        {
            if (ragIgnored == on) return;
            ragIgnored = on;
            if (shipCols == null) shipCols = GetComponentsInChildren<Collider>(true);
            foreach (var oc in PelicanRagdoll.OwnColliders)
                if (oc != null)
                    foreach (var sc in shipCols)
                        if (sc != null && !sc.isTrigger) Physics.IgnoreCollision(oc, sc, on);
        }

        void LateUpdate()
        {
            if (ragIgnored && climbNet == null && restoreRagdollAt > 0f && Time.time > restoreRagdollAt) { restoreRagdollAt = -1f; IgnoreRagdoll(false); }
        }

        void OnDestroy() { if (I == this) I = null; }
    }
}
