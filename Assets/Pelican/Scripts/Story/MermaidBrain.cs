using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 인어: 평소엔 바위에 앉아 있음. 거절하면 높이 뛰어 바다로 다이빙 → 보스전 시작.
    /// 보스전: 물에서 펠리컨 주변을 빙빙 헤엄치다가 ① 몸통박치기(펠리컨을 향해 뛰어올라 덮침) ② 노래(노래 중에 움직이면 데미지)
    /// 박치기하다 땅에 떨어지면 파닥이며 물로 돌아감 (그때가 물 기회)
    [DefaultExecutionOrder(1000)] // 다른 스크립트(파닥이기·뼈 움직임)가 몸을 움직인 뒤에 땅 뚫림을 검사
    public class MermaidBrain : QuestBrain
    {
        public Vector3 home;
        public bool fighting;
        public bool singing;

        enum St { Idle, Intro, Swim, Windup, Slam, Land, LandHop, Return }
        [Tooltip("헤엄칠 때 물가(섬 끝)에서 이만큼(m) 바깥으로만 돎")] public float shoreGap = 3f;
        float[] shore; // 섬 중심에서 각도별 물가까지 거리 (처음 쓸 때 잼)

        /// 섬 중심에서 이 각도 방향으로 물가(물 깊이 0.5m 이상 시작)까지 거리
        float ShoreRadius(float ang)
        {
            const int N = 72;
            if (shore == null)
            {
                shore = new float[N];
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float r = 0f, last = 0f;
                    for (; r < 60f; r += 0.5f) if (!Deep(home + dir * r, 0.5f)) last = r; // 가장 바깥 땅(바위)까지
                    shore[i] = last + 0.5f;
                }
            }
            float f = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f) * N;
            int i0 = Mathf.FloorToInt(f) % N, i1 = (i0 + 1) % N;
            // 옆 각도들 중 가장 먼 것도 반영 (튀어나온 바위 끝을 스치지 않게)
            float r0 = Mathf.Max(shore[i0], Mathf.Max(shore[(i0 + N - 1) % N], shore[i1]) * 0.85f);
            float r1 = Mathf.Max(shore[i1], Mathf.Max(shore[i0], shore[(i1 + 1) % N]) * 0.85f);
            return Mathf.Lerp(r0, r1, f - Mathf.Floor(f));
        }
        float wiggleT; int hopsLeft;
        [Tooltip("땅에 떨어지면 누워서 파닥이는 시간 (초, 최소~최대)")] public Vector2 landWiggle = new Vector2(0.9f, 1.4f);
        [Tooltip("땅에서 물로 돌아갈 때 뛰는 높이 (m)")] public float landHopHeight = 2.8f;

        /// 땅에 떨어짐: 잠깐 누워서 파닥 → 높이 한두 번 뛰어서 물로
        void EnterLand()
        {
            st = St.Land; landT = 0f; C.StopFlop();
            wiggleT = Random.Range(landWiggle.x, landWiggle.y);
            hopsLeft = 2;
        }
        float swimPh, lastYaw, bank;
        St st = St.Idle;
        float phaseT, noteT, slamT, stT, landT, lastTick = -1f, orbitAng, orbitDir = 1f;
        Vector3 leapFrom, leapTo, prevPos; float leapDur, leapH, leapS; bool slamHit;
        Transform vis;
        NPCIdle idle;

        void Start()
        {
            vis = transform.Find("Visual");
            if (C != null)
            {
                C.hangGroundBelow = true; // 물렸을 때 휘둘리는 건 고래와 같은 기본 물리 (머리 위 바위만 땅으로 안 봄)
                C.gripEndPicker = PickGripEnd; // 머리·꼬리 중 가까운 쪽을 묾
                C.hangNoLift = true; // 땅에 걸려도 부리에서 떼어 올리지 않음 (허공을 물지 않게)
                C.hangSkinProbesOnly = true; C.hangProbeIgnore = IsLimpPoint; // 늘어진 팔·꼬리는 스스로 땅 위에 얹히니 몸 땅 검사에서는 뺌
            }
        }

        /// 이 몸 겉면 점(월드)이 물렸을 때 축 늘어지는 팔·(안 물린) 꼬리에 붙은 점인지 (가장 가까운 뼈로 판단)
        bool IsLimpPoint(Vector3 w)
        {
            if (gSmr == null) gSmr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (gSmr == null) return false;
            Transform best = null; float bd = float.MaxValue;
            foreach (var b in gSmr.bones)
            {
                if (b == null) continue;
                float d = (b.position - w).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            if (best == null) return false;
            string n = best.name;
            if (n.Contains("UpperArm") || n.Contains("LowerArm") || n.Contains("Hand")) return true;
            if (heldEnd != 2 && (n == "Tail2" || n == "Tail3" || n == "TailFin")) return true;
            return false;
        }

        /// 물린 쪽: 0 = 없음, 1 = 머리, 2 = 꼬리 (NPCIdle 이 물린 쪽은 축 늘어뜨리지 않음)
        [System.NonSerialized] public int heldEnd;
        Transform gHead, gChest, gFin, gFinEnd; SkinnedMeshRenderer gSmr; Mesh gBake;
        readonly System.Collections.Generic.List<Vector3> gVerts = new System.Collections.Generic.List<Vector3>();

        /// 어디를 물든 머리·꼬리 중 부리에 더 가까운 쪽의 몸 겉면(실제 모델의 점)을 묾
        void PickGripEnd(Vector3 tip)
        {
            heldEnd = 0;
            if (gSmr == null)
            {
                gSmr = GetComponentInChildren<SkinnedMeshRenderer>();
                foreach (var b in GetComponentsInChildren<Transform>(true))
                {
                    if (b.name == "Head") gHead = b; else if (b.name == "Chest") gChest = b;
                    else if (b.name == "TailFin") gFin = b; else if (b.name == "TailFin_end") gFinEnd = b;
                }
            }
            if (gSmr == null || gSmr.sharedMesh == null || gHead == null || gChest == null || gFin == null || gFinEnd == null) return;
            if (gBake == null) gBake = new Mesh();
            gSmr.BakeMesh(gBake, true);
            gBake.GetVertices(gVerts);
            if (gVerts.Count == 0) return;
            Matrix4x4 M = gSmr.transform.localToWorldMatrix;
            float sc = Mathf.Max(0.01f, transform.lossyScale.x);
            // 머리: 머리 뼈 근처 점 중 몸 위쪽(가슴 → 머리 방향)으로 가장 끝 = 정수리
            Vector3 hp = gHead.position, hdir = (gHead.position - gChest.position).normalized;
            // 꼬리: 꼬리지느러미 끝 근처에서 가장 가까운 실제 점
            Vector3 fq = Vector3.Lerp(gFin.position, gFinEnd.position, 0.85f);
            Vector3 headPt = Vector3.zero, tailPt = Vector3.zero; float hb = float.MinValue, tb = float.MaxValue;
            float hr2 = (0.75f * sc) * (0.75f * sc);
            for (int i = 0; i < gVerts.Count; i++)
            {
                Vector3 w = M.MultiplyPoint3x4(gVerts[i]);
                if ((w - hp).sqrMagnitude < hr2) { float d = Vector3.Dot(w - hp, hdir); if (d > hb) { hb = d; headPt = w; } }
                float td = (w - fq).sqrMagnitude; if (td < tb) { tb = td; tailPt = w; }
            }
            if (hb == float.MinValue) return;
            bool head = (tip - headPt).sqrMagnitude <= (tip - tailPt).sqrMagnitude;
            Transform bone = head ? gHead : gFin;
            heldEnd = head ? 1 : 2;
            C.SetGripBone(bone, bone.InverseTransformPoint(head ? headPt : tailPt));
        }

        /// 다이빙이 끝난 뒤부터 보스전 (화면 위 체력바)
        public override bool BossFighting { get { return fighting && st != St.Intro; } }
        public override bool ExplodeOnDeath { get { return true; } } // 보스: 죽으면 몸이 터짐

        /// 인어는 평소엔 대화하는 NPC: 총·물기·작살 다 안 통함. 대화에서 거절해서 싸움이 시작됐을 때만 공격할 수 있음
        public override bool Invulnerable { get { return !fighting; } }

        // 싸우기 전(평소)엔 처음 나온 자리·방향 그대로 (땅 기울기 맞추기·밀림 등으로 몸이 돌거나 움직이지 않게, 숨쉬기만)
        Vector3 sitPos; Quaternion sitRot; bool hasSitPos;
        void LateUpdate()
        {
            if (C == null || !C.grabbed) heldEnd = 0;
            if (C != null && C.grabbed && !C.dead && transform.parent != null)
            {
                // 물려 있을 때: 펠리컨 부리가 이번 프레임에 다 움직인 뒤에 한 번 더 부리 끝에 맞춤 (부리와 물린 곳이 안 벌어지게)
                C.SnapGripToHolder();
                if (idle == null) idle = GetComponentInChildren<NPCIdle>();
                if (idle != null) idle.ClampHeldLimbs(); // 그 자리에서 늘어진 팔·꼬리가 땅을 안 뚫게
            }
            bool still = !fighting && C != null && !C.dead && !C.grabbed;
            if (!still)
            {
                hasSitPos = false;
                if (fighting && C != null && !C.dead && !C.grabbed) KeepBodyOutOfGround();
                return;
            }
            if (!hasSitPos) { sitPos = transform.position; sitRot = transform.rotation; hasSitPos = true; }
            transform.position = sitPos; transform.rotation = sitRot;
        }

        // ---------- 보스전 중 몸이 땅·바위를 뚫지 않게 ----------
        [Tooltip("뛰어오를 때 몸이 땅 위로 이만큼(m)은 떠서 지나가게 포물선을 높임")] public float leapClearance = 1.0f;
        [Tooltip("몸 겉면에서 땅 검사에 쓰는 점 개수")] public int groundProbeCount = 160;
        [Tooltip("땅을 넘느라 들어 올린 몸이 다시 내려오는 빠르기 (m/초)")] public float liftSettleSpeed = 5f;
        float leapLift; // 뛰는 중 땅을 넘느라 들어 올린 높이 (천천히 줄어듦)
        float landY; int landYFrame = -10;
        SkinnedMeshRenderer bodySmr;
        Mesh bakeMesh;
        int[] probeIdx;
        readonly System.Collections.Generic.List<Vector3> bakeVerts = new System.Collections.Generic.List<Vector3>();

        /// 몸 메쉬에서 고르게 퍼진 점들을 골라 둠 (머리·꼬리·팔 끝까지)
        void InitProbes()
        {
            bodySmr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (bodySmr == null || bodySmr.sharedMesh == null) return;
            bakeMesh = new Mesh();
            bodySmr.BakeMesh(bakeMesh, true); // 원본 메쉬는 읽기 금지라 구운 모양에서 고름 (정점 순서는 같음)
            var v = bakeMesh.vertices;
            int n = v.Length; if (n == 0) return;
            int k = Mathf.Clamp(groundProbeCount, 8, n);
            var idx = new int[k];
            var dist = new float[n];
            for (int i = 0; i < n; i++) dist[i] = float.MaxValue;
            // 가장 낮은 점부터 시작해서, 지금까지 고른 점들과 가장 먼 점을 하나씩 추가 (고르게 퍼짐)
            int cur = 0; for (int i = 1; i < n; i++) if (v[i].y < v[cur].y) cur = i;
            for (int j = 0; j < k; j++)
            {
                idx[j] = cur;
                int far = 0; float best = -1f;
                for (int i = 0; i < n; i++)
                {
                    float d = (v[i] - v[cur]).sqrMagnitude;
                    if (d < dist[i]) dist[i] = d;
                    if (dist[i] > best) { best = dist[i]; far = i; }
                }
                cur = far;
            }
            probeIdx = idx;
        }

        /// 지금 몸 모양 그대로 겉면 점들을 땅과 비교: 몸 전체를 위로 얼마나 옮기면 가장 낮게 박힌 점이 땅에 딱 닿는지 (+ 박힘, − 떠 있음)
        bool BodyGroundOffset(out float offset)
        {
            offset = float.MinValue;
            if (probeIdx == null) InitProbes();
            if (probeIdx == null || bodySmr == null || Spawner.I == null) return false;
            bodySmr.BakeMesh(bakeMesh, true);
            bakeMesh.GetVertices(bakeVerts);
            Matrix4x4 m = bodySmr.transform.localToWorldMatrix;
            bool any = false;
            for (int j = 0; j < probeIdx.Length; j++)
            {
                int i = probeIdx[j]; if (i >= bakeVerts.Count) continue;
                Vector3 w = m.MultiplyPoint3x4(bakeVerts[i]);
                float g = Spawner.I.GroundBelow(w, w.y + 1.5f); // 머리 위 바위·아치 지붕은 땅으로 안 봄 (그 위로 순간이동하지 않게)
                if (g < -50f) continue; // 섬 밖(바다 위)
                float d = g + 0.03f - w.y;
                if (d > offset) offset = d;
                any = true;
            }
            return any;
        }

        void KeepBodyOutOfGround()
        {
            float off;
            if (!BodyGroundOffset(out off)) return;
            if (st == St.Land)
            {
                // 땅에 누워 파닥일 때: 몸에서 가장 낮은 곳이 땅에 닿는 높이로, 파닥일 때마다 위아래로 떨지 않게 부드럽게 따라감
                float exact = transform.position.y + off;
                if (Time.frameCount - landYFrame > 2) landY = exact; // 막 땅에 떨어짐
                landY = Mathf.Lerp(landY, exact, 1f - Mathf.Exp(-10f * Time.deltaTime));
                landY = Mathf.Max(landY, exact - 0.2f); // 크게 박히지는 않게
                landYFrame = Time.frameCount;
                Vector3 p = transform.position; p.y = landY; transform.position = p;
            }
            else if (st == St.Intro || st == St.Slam || st == St.LandHop || st == St.Return)
            {
                // 뛰는 중: 포물선 위치는 매 프레임 새로 정해짐 → 박히는 만큼 들어 올리고, 넘은 뒤엔 툭 떨어지지 않게 천천히 원래 궤도로
                float want = Mathf.Max(off, leapLift - liftSettleSpeed * Time.deltaTime, 0f);
                // 이미 이번 프레임 위치에 반영할 높이: 지금 박힌 양(off)은 들어 올림이 없는 위치 기준
                leapLift = want;
                if (want > 0f) transform.position += Vector3.up * want;
            }
            else if (off > 0f)
            {
                // 헤엄 중 등: 박히는 만큼만 들어 올림
                transform.position += Vector3.up * off;
            }
        }

        /// 포물선이 지나는 길의 땅(바위·언덕)을 넘을 수 있게 높이를 올림
        float ClearLeapHeight(Vector3 from, Vector3 to, float height)
        {
            if (Spawner.I == null) return height;
            float need = height;
            const int N = 24;
            Vector3 fl = to - from; fl.y = 0f; float flat = fl.magnitude;
            Vector3 dirF = flat > 0.01f ? fl / flat : Vector3.zero;
            float half = BodyHalfLength();
            for (int i = 1; i < N; i++)
            {
                float s = i / (float)N;
                Vector3 b = Vector3.Lerp(from, to, s);
                // 몸이 진행 방향으로 길게 누워서 날아가므로 몸 앞뒤 끝 아래 땅까지 봄
                float g = -100f;
                for (int k = -2; k <= 2; k++) g = Mathf.Max(g, Spawner.I.GroundY(b + dirF * (half * k * 0.5f)));
                if (g < -50f) continue;
                float arc = 4f * s * (1f - s);
                float h = (g + leapClearance - b.y) / Mathf.Max(arc, 0.15f);
                if (h > need) need = h;
            }
            return Mathf.Min(need, height + 12f); // 너무 높게는 안 뜀 (남는 건 매 프레임 들어 올리기로)
        }

        float bodyHalfLen = -1f;
        float BodyHalfLength()
        {
            if (bodyHalfLen > 0f) return bodyHalfLen;
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            bodyHalfLen = smr != null ? Mathf.Max(smr.bounds.extents.x, Mathf.Max(smr.bounds.extents.y, smr.bounds.extents.z)) : 1.5f;
            return bodyHalfLen;
        }

        static bool Deep(Vector3 q, float depth) { var s = Spawner.I; return s == null || s.GroundY(q) < Sea.Level - depth; }

        /// p 에서 섬 바깥쪽으로 가장 가까운 물 (깊이 depth 이상), 거기서 extra 만큼 더 바깥
        Vector3 WaterNear(Vector3 p, float depth, float extra)
        {
            Vector3 dir = p - home; dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? transform.forward : dir.normalized;
            Vector3 q = p;
            for (int i = 0; i < 80 && !Deep(q, depth); i++) q += dir * 1.5f;
            q += dir * extra; q.y = Sea.Level;
            return q;
        }

        void BeginLeap(Vector3 from, Vector3 to, float height, float dur)
        {
            leapFrom = from; leapTo = to; leapH = ClearLeapHeight(from, to, height); leapDur = Mathf.Max(0.3f, dur); leapS = 0f; prevPos = from; leapLift = 0f;
        }

        /// 포물선으로 뜀 (머리가 가는 방향을 향함). 끝나면 true
        bool LeapStep(float dt)
        {
            leapS += dt / leapDur;
            float s = Mathf.Clamp01(leapS);
            Vector3 pos = Vector3.Lerp(leapFrom, leapTo, s);
            pos.y += 4f * leapH * s * (1f - s);
            Vector3 v = pos - prevPos; prevPos = pos;
            transform.position = pos;
            if (v.sqrMagnitude > 1e-6f)
            {
                Vector3 f = leapTo - leapFrom; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = transform.forward;
                // 머리(모델 위쪽)가 진행 방향, 배가 아래
                Quaternion want = Quaternion.LookRotation(v.normalized, Vector3.Cross(Vector3.Cross(v, Vector3.up), v).sqrMagnitude > 1e-8f ? Vector3.up : f.normalized) * Quaternion.Euler(90f, 0f, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 14f * dt);
            }
            return leapS >= 1f;
        }

        public void StartFight()
        {
            fighting = true; singing = false;
            // 씬에서 잡은 앉은 자세를 버리고 원래(꼬리를 쭉 편) 뼈대로 → 물고기처럼 헤엄·파닥
            var mem = GetComponentInChildren<NPCPoseRestore>(); if (mem != null) mem.Restore();
            // 위치를 코드로 직접 옮기므로 물리 보간을 끔 (보간이 켜져 있으면 매 프레임 이전 자리로 되돌려져 느리게·덜덜 움직임)
            var rbody = GetComponent<Rigidbody>(); if (rbody != null) rbody.interpolation = RigidbodyInterpolation.None;
            idle = GetComponentInChildren<NPCIdle>();
            var p = Player;
            // 체력: 1레벨 펠리컨이 mermaidHpBites 번 물어서 끝까지 흔들어야 죽는 양 (펠리컨이 커져도 그대로)
            var bal = GM.balance;
            float hp = Mathf.Max(1f, StoryManager.I.mermaidHpBites * StoryManager.I.IslandDps(1) * bal.holdTime); // 인어섬 난이도로 고정
            C.maxHp = hp; C.hp = hp;
            C.brainOwnsHeight = true; // 높이는 여기서 직접 맞춤 (물속·공중)
            // 높이 뛰어서 바다로 다이빙 (카메라가 따라감) → 끝나면 보스전
            Vector3 here = transform.position;
            Vector3 w = WaterNear(here, 1.2f, 4f);
            Vector3 to = new Vector3(w.x, Sea.Level - 0.8f, w.z);
            float dist = Flat(here, to);
            BeginLeap(here, to, StoryManager.I.mermaidDiveHeight, Mathf.Clamp(dist / 8f, 1.8f, 3.5f));
            st = St.Intro; lastTick = Time.time;
            ThirdPersonCamera.Follow(transform, leapDur + 0.9f);
            phaseT = StoryManager.I.mermaidFleeTime;
            slamT = NextSlam();
        }

        float NextSlam() { var e = StoryManager.I.mermaidSlamEvery; return Random.Range(Mathf.Min(e.x, e.y), Mathf.Max(e.x, e.y)); }

        void EnterSwim()
        {
            st = St.Swim;
            var p = Player;
            Vector3 d = transform.position - (p != null ? p.transform.position : home);
            d = transform.position - home; // 섬 중심 기준 각도에서 이어서 돎
            orbitAng = Mathf.Atan2(d.z, d.x);
            slamT = Mathf.Max(slamT, 1.5f);
        }

        void StopSong()
        {
            singing = false;
            if (vis != null) vis.localScale = Vector3.one;
        }

        /// 물렸다 놓였을 때 등: 지금 있는 곳에 맞춰 다시 시작 (예전 뜀을 이어서 날아가지 않게)
        void Resync()
        {
            C.StopFlop();
            if (Deep(transform.position, 0.5f)) EnterSwim();
            else { EnterLand(); StopSong(); }
        }

        public override void Tick(float dt)
        {
            var p = Player;
            if (!fighting)
            {
                // 평소엔 씬에서 잡은 자세·방향 그대로 (펠리컨 쪽으로 몸을 돌리지 않음, 숨쉬기만)
                C.brainOwnsHeight = true; // 땅 높이 맞추기로 몸이 끌려 내려가지 않게 (대화 카메라 자리 판정이 어긋나지 않게)
                return;
            }
            if (Time.time - lastTick > 0.25f && st != St.Intro) Resync();
            if (idle == null) idle = GetComponentInChildren<NPCIdle>();
            if (idle != null && st != St.Windup) idle.coil = Mathf.MoveTowards(idle.coil, 0f, dt / 0.12f); // 뛰어오르는 순간 확 풀림
            lastTick = Time.time;
            var SM = StoryManager.I;

            if (st == St.LandHop)
            {
                // 땅 위로 한 번 크게 뛰었다가 내려앉음 → 다시 잠깐 파닥 → 또 뜀
                if (LeapStep(dt))
                {
                    if (Deep(transform.position, 0.3f)) { WaterFX.Big(transform.position, 1f); EnterSwim(); return; }
                    st = St.Land; landT = 0f; C.StopFlop(); wiggleT = Random.Range(0.45f, 0.7f);
                }
                return;
            }
            if (st == St.Intro || st == St.Return)
            {
                if (LeapStep(dt))
                {
                    WaterFX.Big(transform.position, st == St.Intro ? 1.3f : 1f); // 뛰어든 자리에 큰 물보라
                    if (st == St.Intro) GM.Toast("인어가 바다로 뛰어들었다!");
                    EnterSwim();
                }
                return;
            }
            if (st == St.Slam)
            {
                if (!slamHit && p != null)
                {
                    float d = Vector3.Distance(transform.position, p.transform.position + Vector3.up * (0.5f * p.size));
                    if (d < SM.mermaidSlamRadius + 0.5f * p.size) { slamHit = true; p.TakeDamage(p.MaxHp * SM.mermaidSlamPct); }
                }
                if (LeapStep(dt))
                {
                    if (Deep(transform.position, 0.3f)) { WaterFX.Big(transform.position, 1.1f); EnterSwim(); }
                    else EnterLand();
                }
                return;
            }
            if (st == St.Land)
            {
                // 땅에 떨어짐: 생선처럼 파닥이며 물로 돌아감
                landT += dt;
                Vector3 here = transform.position;
                Vector3 w = WaterNear(here, 1.0f, 3f);
                if (Deep(here, 0.7f)) { C.StopFlop(); EnterSwim(); return; }
                if (landT < wiggleT)
                {
                    // 그 자리에 누워서 꼬리만 팔딱팔딱 (이때가 물 기회)
                    C.FlopFlee(dt, here * 2f - w, false);
                    return;
                }
                // 높이 뛰어서 물 쪽으로: 가까우면 한 번에 물로, 멀면 중간에 한 번 내려앉았다가 다시
                C.StopFlop();
                float dist = Flat(here, w);
                if (dist <= 9f || hopsLeft <= 1)
                {
                    BeginLeap(here, new Vector3(w.x, Sea.Level - 0.8f, w.z), landHopHeight + dist * 0.05f, Mathf.Clamp(dist / 7f, 0.9f, 1.8f));
                    st = St.Return;
                }
                else
                {
                    Vector3 dir = w - here; dir.y = 0f; dir.Normalize();
                    Vector3 mid = here + dir * Mathf.Min(dist * 0.55f, 8f);
                    float g = Spawner.I != null ? Spawner.I.GroundY(mid) : here.y;
                    mid.y = Mathf.Max(g, Sea.Level) + (here.y - (Spawner.I != null ? Spawner.I.GroundY(here) : here.y));
                    BeginLeap(here, mid, landHopHeight, Mathf.Clamp(Flat(here, mid) / 6f, 0.8f, 1.4f));
                    st = St.LandHop;
                }
                hopsLeft--;
                return;
            }

            // ---- 물속 (헤엄 / 박치기 준비 / 노래) ----
            phaseT -= dt;
            Vector3 pos = transform.position;
            if (st == St.Windup)
            {
                // 박치기 직전: 펠리컨 쪽으로 몸을 돌리고 살짝 가라앉으며 꼬리를 감음 (용수철처럼)
                stT -= dt;
                if (idle != null) idle.coil = Mathf.MoveTowards(idle.coil, 1f, dt / 0.3f);
                pos.y = Mathf.MoveTowards(pos.y, Sea.Level - 0.9f, 3f * dt);
                transform.position = pos;
                if (p != null)
                {
                    Vector3 a = p.transform.position - pos; a.y = 0f;
                    if (a.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(a) * Quaternion.Euler(90f, 0f, 0f), 10f * dt);
                }
                if (stT <= 0f)
                {
                    if (p == null) { st = St.Swim; return; }
                    Vector3 tgt = p.transform.position;
                    bool land = !Deep(tgt, 0.3f);
                    Vector3 to = land ? new Vector3(tgt.x, tgt.y + 0.5f, tgt.z) : new Vector3(tgt.x, Sea.Level - 0.6f, tgt.z);
                    float dist = Flat(pos, to);
                    BeginLeap(pos, to, 2.2f + dist * 0.12f, Mathf.Clamp(dist / 11f, 0.8f, 1.8f));
                    slamHit = false; st = St.Slam;
                }
                return;
            }
            // 헤엄: 섬 둘레를 물가에서 shoreGap(3m) 밖으로만 빙빙 (박치기 할 때만 육지 쪽으로)
            slamT -= dt;
            float spd = SM.mermaidSwimSpeed;
            // 지금 있는 각도에서 조금 앞 (둘레를 따라) → 뒤처져서 섬을 가로지르지 않음
            float myAng = Mathf.Atan2(pos.z - home.z, pos.x - home.x);
            float R = ShoreRadius(myAng) + shoreGap;
            orbitAng = myAng + orbitDir * spd / Mathf.Max(4f, R) * dt;
            float Rn = ShoreRadius(orbitAng) + shoreGap;
            Vector3 goal = home + new Vector3(Mathf.Cos(orbitAng), 0f, Mathf.Sin(orbitAng)) * Rn;
            Vector3 dv = goal - pos; dv.y = 0f;
            Vector3 step = Vector3.ClampMagnitude(dv, spd * 1.6f * dt);
            // 꼬리를 찰 때마다 쭉 나갔다가 살짝 느려짐 (물고기처럼 꿈틀꿈틀 전진)
            swimPh += dt * 10f;
            step *= 1f + 0.35f * Mathf.Sin(swimPh - 1.2f);
            pos += step;
            float bob = 0.09f * Mathf.Sin(swimPh * 0.5f); // 몸이 살짝 오르내림
            pos.y = Mathf.MoveTowards(pos.y, Sea.Level - 0.55f + bob, (pos.y > Sea.Level ? 14f : 3f) * dt); // 공중에서 물로 들어올 땐 빨리 떨어짐
            transform.position = pos;
            if (step.sqrMagnitude > 1e-8f)
            {
                // 도는 방향으로 몸을 기울임 (뱅킹)
                Vector3 hd = step.normalized;
                float yawNow = Mathf.Atan2(hd.x, hd.z) * Mathf.Rad2Deg;
                float yawRate = Mathf.DeltaAngle(lastYaw, yawNow) / Mathf.Max(dt, 1e-4f); lastYaw = yawNow;
                bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.35f, -40f, 40f), 1f - Mathf.Exp(-4f * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(hd) * Quaternion.Euler(0f, 0f, bank) * Quaternion.Euler(90f, 0f, 0f), 6f * dt);
            }
            if (slamT <= 0f)
            {
                slamT = NextSlam();
                if (p != null && Flat(p.transform.position, pos) < 35f) { st = St.Windup; stT = 0.45f; }
            }
        }

        public override void OnKilled()
        {
            StopSong();
            C.brainOwnsHeight = false;
            var npc = GetComponent<QuestNPC>(); if (npc != null) npc.enabled = false;
            StoryManager.I.OnMermaidKilled(transform.position);
        }
    }
}
