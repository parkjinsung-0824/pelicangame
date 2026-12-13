using UnityEngine;

namespace Pelican
{
    /// 해적선(StylShip) 해골: 평소엔 갑판에 가만히 서 있다가, 펠리컨이 배 위(안)에 올라오면 깨어나 달려와 칼로 벰.
    /// 배를 벗어나지 않음(배 바닥 위만 다님). 부리로 물면 버둥거리고, 놓거나 던지면 떨어져서 넘어졌다 일어남.
    /// 죽으면 뼈가 무너지고(죽는 모션) 코인을 떨어뜨림. 피는 안 나옴. 한 번만 나옴 (다시 안 생김)
    /// 모션: Assets/Pelican/Art/NPC/Skeleton/Skeleton.controller (SazenGames Skeleton 모션)
    public class SkeletonBrain : QuestBrain
    {
        static readonly System.Collections.Generic.List<SkeletonBrain> all = new System.Collections.Generic.List<SkeletonBrain>();
        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); }

        public Transform ship;      // 해적선 (이 밑의 콜라이더만 바닥으로 봄)
        public Vector3 post;        // 처음 서 있던 자리
        public bool awake;          // 펠리컨을 보고 깨어났는지

        public override bool NoBlood { get { return true; } }
        public override bool CustomDeath { get { return true; } }

        StoryManager SM { get { return StoryManager.I; } }
        float Speed { get { return SM != null ? SM.skeletonSpeed : 5f; } }

        // ---------- 모션 ----------
        Animator anim; string cur;
        Animator Anim { get { if (anim == null) { anim = GetComponentInChildren<Animator>(); if (anim != null) anim.applyRootMotion = false; } return anim; } }
        void Play(string st, float fade = 0.15f, bool restart = false)
        {
            var a = Anim; if (a == null) return;
            if (cur == st && !restart) return;
            a.CrossFadeInFixedTime(st, fade, 0, 0f); cur = st;
        }
        const float RunClip = 0.75f, RunStride = 3.4f; // 달리기 모션 한 번에 가는 거리(m, 몸 크기 1)
        const float SlashClip = 1.13f, SlashHitAt = 0.42f;
        const float ReviveClip = 5.07f, DeathClip = 1.4f, ScreamClip = 1.13f;
        float MotionMul { get { return SM != null ? Mathf.Max(0.1f, SM.skeletonMotionSpeed) : 1.5f; } }

        void Start()
        {
            C.brainOwnsHeight = true; // 높이는 여기서 (배 바닥 기준)
            NoInterp();
            Play("Idle", 0f);
        }

        void NoInterp()
        {
            var rb = GetComponent<Rigidbody>();
            if (rb != null && rb.interpolation != RigidbodyInterpolation.None) rb.interpolation = RigidbodyInterpolation.None; // 보간이 스크립트 이동을 되돌리지 않게
        }

        // ---------- 배 바닥 ----------
        static readonly RaycastHit[] hitBuf = new RaycastHit[16];
        /// p 아래(위 1.6m 에서 내려다본) 가장 가까운 배 바닥 높이. 없으면 -100
        float ShipFloor(Vector3 p, float from = 1.6f)
        {
            if (ship == null) return -100f;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * from, Vector3.down, hitBuf, 40f, ~0, QueryTriggerInteraction.Ignore);
            float best = -100f, bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hitBuf[i];
                if (!h.collider.transform.IsChildOf(ship)) continue;
                if (h.normal.y < 0.5f) continue; // 벽·기둥 옆면은 바닥 아님
                if (h.distance < bestD) { bestD = h.distance; best = h.point.y; }
            }
            return best;
        }

        /// 펠리컨이 배 위(안)에 있는지: 바로 밑(10m 안)이 배
        public static bool OnShip(Transform ship, Vector3 p)
        {
            if (ship == null) return false;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.5f, Vector3.down, hitBuf, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hitBuf[i].collider.transform.IsChildOf(ship)) return true;
            return false;
        }

        // ---------- 발 높이 ----------
        float foot = -1f; int refit;
        void FitFeet()
        {
            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>();
            float mn = float.MaxValue;
            foreach (var smr in smrs)
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                var V = m.vertices; var M = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                for (int i = 0; i < V.Length; i += 3) mn = Mathf.Min(mn, M.MultiplyPoint3x4(V[i]).y);
                Destroy(m);
            }
            if (mn < float.MaxValue) { foot = Mathf.Max(0.02f, transform.position.y - mn); C.SetFootOffset(foot); }
        }
        float Foot { get { return foot > 0f ? foot : 0.05f; } }

        // ---------- 상태 ----------
        bool wasHeld, falling, sinking; float fallV, getUpT, attackT = -1f, atkCd, screamT, dieT = -1f;
        bool hitDone; Vector3 prevPos; float moveSpeed;

        public override void Tick(float dt)
        {
            if (dieT >= 0f) return;
            var p = Player; if (p == null) return;
            if (Anim != null) Anim.speed = MotionMul;
            NoInterp();
            Vector3 d0 = transform.position - prevPos; d0.y = 0f; if (dt > 0f) moveSpeed = Mathf.Lerp(moveSpeed, d0.magnitude / dt, 1f - Mathf.Exp(-10f * dt)); prevPos = transform.position;

            if (wasHeld) { wasHeld = false; falling = true; fallV = 0f; transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); }
            if (falling) { TickFall(dt); return; }
            if (getUpT > 0f) { getUpT -= dt; return; }

            bool playerOn = OnShip(ship, p.transform.position);
            if (!awake && playerOn) WakeAll();
            if (!awake) { Play("Idle", 0.3f); return; }
            if (screamT > 0f) { screamT -= dt; C.FaceTo(p.transform.position, dt); return; } // 깨어나며 소리침
            KeepApart(dt);

            if (attackT >= 0f)
            {
                attackT += dt;
                C.FaceTo(p.transform.position, dt);
                float len = SlashClip / MotionMul;
                if (!hitDone && attackT >= len * SlashHitAt)
                {
                    hitDone = true;
                    if (Flat(p.transform.position, transform.position) <= Reach + 0.5f * p.size + 0.5f && Mathf.Abs(p.transform.position.y - transform.position.y) < 2.5f)
                        p.TakeDamage(p.MaxHp * SM.skeletonHitPct);
                }
                if (attackT >= len) attackT = -1f;
                return;
            }
            atkCd -= dt;
            float dist = Flat(p.transform.position, transform.position);
            Vector3 target = playerOn ? p.transform.position : post; // 펠리컨이 배를 떠나면 제자리로
            if (!playerOn && Flat(post, transform.position) < 0.6f) { C.FaceTo(p.transform.position, dt); Play("Idle", 0.25f); return; }
            if (playerOn && dist <= Reach + 0.5f * p.size)
            {
                C.FaceTo(p.transform.position, dt);
                Play("Idle", 0.2f);
                if (atkCd <= 0f)
                {
                    atkCd = Mathf.Max(SlashClip / MotionMul, SM.skeletonAttackCooldown);
                    attackT = 0f; hitDone = false;
                    Play(Random.value < 0.5f ? "Slash" : "Slash2", 0.1f, true);
                }
                return;
            }
            WalkOnShip(target, Speed, dt);
            Play("Run");
            if (Anim != null) Anim.speed = Mathf.Clamp(moveSpeed / (RunStride * Scale / RunClip), 0.6f, 2.6f);
        }

        float Scale { get { var a = Anim; return a != null ? a.transform.lossyScale.x : 1f; } }
        float Reach { get { return 1.5f * Mathf.Max(0.6f, Scale); } }

        /// 배 바닥이 있는 곳으로만 걸음 (바닥 끝·구멍 앞에서 멈춤)
        void WalkOnShip(Vector3 target, float speed, float dt)
        {
            Vector3 before = transform.position;
            C.Walk(target, speed, dt);
            Vector3 after = transform.position;
            float g = ShipFloor(after);
            if (g < -50f || g < before.y - Foot - 5f) // 배 밖(물)이나 5m 넘는 낭떠러지로는 안 감 (뒤 갑판 → 가운데 갑판 4.5m 는 뛰어내림)
            {
                after.x = before.x; after.z = before.z; transform.position = after;
            }
        }

        void WakeAll()
        {
            foreach (var s in all) if (s != null && s.C != null && !s.C.dead && !s.awake && s.ship == ship) s.Wake();
        }
        void Wake()
        {
            awake = true;
            screamT = ScreamClip / MotionMul;
            Play("Scream", 0.1f, true);
        }

        /// 해골끼리 겹치지 않게
        void KeepApart(float dt)
        {
            Vector3 push = Vector3.zero;
            foreach (var o in all)
            {
                if (o == null || o == this || o.C == null || o.C.dead || o.C.grabbed) continue;
                Vector3 d = transform.position - o.transform.position; d.y = 0f;
                float dist = d.magnitude, minD = 1.1f * Mathf.Max(0.6f, Scale);
                if (dist >= minD) continue;
                if (dist < 1e-3f) { d = Quaternion.Euler(0f, GetInstanceID() % 360, 0f) * Vector3.forward; dist = 0f; } else d /= dist;
                push += d * (minD - dist) * 0.5f;
            }
            if (push.sqrMagnitude < 1e-8f) return;
            Vector3 np = transform.position + Vector3.ClampMagnitude(push, Speed * 1.5f * dt);
            if (ShipFloor(np) > -50f) transform.position = np;
        }

        /// 놓이거나 던져져서 떨어짐 → 배 바닥에 떨어지면 넘어졌다 일어남, 물에 빠지면 가라앉으며 부서짐
        void TickFall(float dt)
        {
            Play("Fall", 0.1f);
            float g = ShipFloor(transform.position, 0.2f);
            float floor = g > -50f ? g + Foot : -100f;
            fallV += 9.81f * 2f * dt;
            var pos = transform.position;
            if (floor > -50f && pos.y - fallV * dt <= floor)
            {
                pos.y = floor; transform.position = pos;
                falling = false; fallV = 0f;
                awake = true;
                getUpT = ReviveClip / (MotionMul * 1.6f);
                Play("Revive", 0.08f, true);
                if (Anim != null) Anim.speed = MotionMul * 1.6f;
                return;
            }
            pos.y -= fallV * dt; transform.position = pos;
            if (pos.y < Sea.Level - 0.3f && g < -50f)
            {
                // 바다에 빠짐 → 가라앉으며 부서짐 (돈은 바다로 가라앉아 못 줌)
                falling = false; sinking = true;
                WaterFX.Small(new Vector3(pos.x, Sea.Level, pos.z), 1.2f);
                C.Damage(C.hp + 1f, false);
            }
        }

        void Update()
        {
            if (C == null || C.dead) return;
            if (C.grabbed)
            {
                wasHeld = true; falling = false; getUpT = 0f; attackT = -1f; screamT = 0f;
                if (Anim != null) Anim.speed = MotionMul;
                Play("Fall", 0.1f); // 물려서 버둥거림
            }
        }

        void LateUpdate()
        {
            if (C == null) return;
            if (dieT >= 0f) { TickDeath(Time.deltaTime); return; }
            if (C.dead) return;
            if (refit < 3) { refit++; if (refit == 3) FitFeet(); }
            if (C.grabbed || falling) return;
            float g = ShipFloor(transform.position);
            if (g < -50f) return;
            float want = g + Foot;
            var pos = transform.position;
            pos.y = pos.y < want ? Mathf.MoveTowards(pos.y, want, 8f * Time.deltaTime + Mathf.Max(0f, want - pos.y - 0.6f)) : Mathf.MoveTowards(pos.y, want, 12f * Time.deltaTime);
            if (want - pos.y > 1.2f) pos.y = want; // 계단처럼 큰 턱은 바로
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // 몸은 세움
        }

        // ---------- 죽음: 뼈가 무너지고 코인 ----------
        public override void OnKilled()
        {
            var p = Player;
            if (C.grabbed && p != null) { var it = p.GetComponent<PelicanInteractor>(); if (it != null) it.LetGoCreature(C); }
            dieT = 0f;
            if (Anim != null) Anim.speed = 1.2f;
            Play("Death", 0.08f, true);
            var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
            if (!sinking && SM != null && GameManager.I != null)
            {
                var w = GameManager.I.SpawnCoins(transform.position + Vector3.up * 1f, SM.skeletonCoins);
                if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 3.5f + Random.insideUnitSphere;
            }
        }

        void TickDeath(float dt)
        {
            dieT += dt;
            if (sinking) { transform.position += Vector3.down * 1.5f * dt; }
            float hold = DeathClip / 1.2f + 1.5f; // 무너진 채로 잠깐 있다가
            if (dieT > hold)
            {
                // 땅속으로 스르르 꺼지며 사라짐
                transform.position += Vector3.down * 0.8f * dt;
                if (dieT > hold + 2f) Destroy(gameObject);
            }
        }
    }
}
