using UnityEngine;

namespace Pelican
{
    /// 해적선(StylShip) 선원: 평소엔 갑판에 서서 기다리다가, 펠리컨이 배 위(안)에 올라오면 달려와 발로 참.
    /// 배를 벗어나지 않음(배 바닥 위만 다님). 부리로 물면 축 늘어지고, 놓거나 던지면 떨어져서 넘어졌다 일어남.
    /// 죽으면 해적섬 선원처럼 몸이 터지고 돈은 바로 지갑으로. 한 번만 나옴 (다시 안 생김)
    /// 모델·모션은 해적섬 선원과 같음 (Resources/NPC/NPC_PirateCrew, Crew.controller)
    public class ShipCrewBrain : QuestBrain
    {
        static readonly System.Collections.Generic.List<ShipCrewBrain> all = new System.Collections.Generic.List<ShipCrewBrain>();
        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); }

        public Transform ship;      // 해적선 (이 밑의 콜라이더만 바닥으로 봄)
        public Vector3 post;        // 처음 서 있던 자리
        public bool awake;          // 펠리컨을 보고 덤비기 시작했는지

        public override bool ExplodeOnDeath { get { return true; } } // 해적섬 선원처럼 몸이 터짐
        public override bool IsBoss { get { return false; } }        // 보스 아님: 총 데미지 그대로

        StoryManager SM { get { return StoryManager.I; } }
        float Speed { get { return SM != null ? SM.shipCrewSpeed : 6f; } }
        float MotionMul { get { return SM != null ? Mathf.Max(0.1f, SM.crewMotionSpeed) : 2.2f; } }

        // ---------- 모션 (Crew.controller: Sit, Stand, Run, Attack, GetUp) ----------
        Animator anim; string cur;
        Animator Anim { get { if (anim == null) { anim = GetComponentInChildren<Animator>(); if (anim != null) anim.applyRootMotion = false; } return anim; } }
        void Play(string st, float fade = 0.15f, bool restart = false)
        {
            var a = Anim; if (a == null) return;
            if (cur == st && !restart) return;
            a.CrossFadeInFixedTime(st, fade, 0, 0f); cur = st;
        }
        const float RunClipSpeed = 3.9f;                     // 달리기 모션 한 번에 가는 빠르기 (m/s, 몸 크기 1)
        const float AttackClip = 1.5f, AttackHitAt = 0.43f;  // 발차기, 발이 닿는 순간
        const float GetUpClip = 11.4f;                       // 넘어졌다 일어서기

        float Scale { get { var a = Anim; return a != null ? Mathf.Max(0.01f, a.transform.lossyScale.x) : 1f; } }
        float Reach { get { return 1.4f; } }

        void Start()
        {
            C.brainOwnsHeight = true; // 높이는 여기서 (배 바닥 기준)
            NoInterp();
            Play("Stand", 0f);
        }

        void NoInterp()
        {
            var rb = GetComponent<Rigidbody>();
            if (rb != null && rb.interpolation != RigidbodyInterpolation.None) rb.interpolation = RigidbodyInterpolation.None; // 보간이 스크립트 이동을 되돌리지 않게
        }

        // ---------- 배 바닥 ----------
        static readonly RaycastHit[] hitBuf = new RaycastHit[16];
        /// p 위(from m)에서 내려다본 가장 가까운 배 바닥 높이. 없으면 -100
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

        // ---------- 발 높이 (실제 몸 모양의 가장 낮은 점) ----------
        float foot = -1f; int refit;
        void FitFeet()
        {
            C.RefitBody();
            float mn = float.MaxValue;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                var V = m.vertices; var M = smr.transform.localToWorldMatrix;
                for (int i = 0; i < V.Length; i += 3) mn = Mathf.Min(mn, M.MultiplyPoint3x4(V[i]).y);
                Destroy(m);
            }
            if (mn < float.MaxValue) { foot = Mathf.Max(0.02f, transform.position.y - mn); C.SetFootOffset(foot); }
            // 몸 판정 상자가 발 밑(배 바닥 속)까지 내려가 있으면 매 프레임 바닥에 밀려 떠오름 → 상자 바닥을 발 바로 위로
            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                float sy = Mathf.Max(1e-4f, transform.lossyScale.y);
                float top = box.center.y + box.size.y * 0.5f, bottom = box.center.y - box.size.y * 0.5f;
                float want = (0.1f - Foot) / sy; // 발바닥보다 0.1m 위 (몸 기준점은 발바닥보다 foot 만큼 위)
                if (bottom < want && top > want + 0.5f) { box.size = new Vector3(box.size.x, top - want, box.size.z); box.center = new Vector3(box.center.x, (top + want) * 0.5f, box.center.z); }
            }
        }
        float Foot { get { return foot > 0f ? foot : 0.05f; } }

        // ---------- 상태 ----------
        bool wasHeld, falling; float fallV, getUpT, attackT = -1f, atkCd;
        bool hitDone; Vector3 prevPos; float moveSpeed;

        public override void Tick(float dt)
        {
            var p = Player; if (p == null) return;
            if (Anim != null) Anim.speed = MotionMul;
            NoInterp();
            Vector3 d0 = transform.position - prevPos; d0.y = 0f; if (dt > 0f) moveSpeed = Mathf.Lerp(moveSpeed, d0.magnitude / dt, 1f - Mathf.Exp(-10f * dt)); prevPos = transform.position;

            if (wasHeld) { wasHeld = false; falling = true; fallV = 0f; transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); }
            if (falling) { TickFall(dt); return; }
            if (getUpT > 0f) { getUpT -= dt; return; }

            bool playerOn = OnShip(ship, p.transform.position);
            if (!awake && playerOn) { foreach (var s in all) if (s != null && s.C != null && !s.C.dead && s.ship == ship) s.awake = true; }
            if (!awake) { Play("Stand", 0.3f); return; }
            KeepApart(dt);

            if (attackT >= 0f)
            {
                attackT += dt;
                C.FaceTo(p.transform.position, dt);
                float len = AttackClip / MotionMul;
                if (!hitDone && attackT >= len * AttackHitAt)
                {
                    hitDone = true;
                    if (Flat(p.transform.position, transform.position) <= Reach + 0.5f * p.size + 0.9f && Mathf.Abs(p.transform.position.y - transform.position.y) < 2.5f)
                        p.TakeDamage(p.MaxHp * SM.shipCrewHitPct);
                }
                if (attackT >= len) attackT = -1f;
                return;
            }
            atkCd -= dt;
            float dist = Flat(p.transform.position, transform.position);
            if (!playerOn)
            {
                // 펠리컨이 배를 떠나면 제자리로 돌아가서 기다림
                if (Flat(post, transform.position) < 0.6f) { Play("Stand", 0.25f); return; }
                WalkOnShip(post, Speed, dt); RunAnim(); return;
            }
            if (dist <= Reach + 0.5f * p.size + 0.5f)
            {
                C.FaceTo(p.transform.position, dt);
                Play("Stand", 0.2f);
                if (atkCd <= 0f)
                {
                    atkCd = Mathf.Max(AttackLenCd, SM.shipCrewAttackCooldown);
                    attackT = 0f; hitDone = false;
                    Play("Attack", 0.1f, true);
                }
                return;
            }
            WalkOnShip(p.transform.position, Speed, dt);
            RunAnim();
        }
        float AttackLenCd { get { return AttackClip / MotionMul; } }

        void RunAnim() { Play("Run"); if (Anim != null) Anim.speed = Mathf.Clamp(moveSpeed / (RunClipSpeed * Scale), 0.5f, 3f); } // 발이 미끄러지지 않게 걸음에 맞춤

        /// 배 바닥이 있는 곳으로만 걸음 (배 밖·5m 넘는 낭떠러지 앞에서 멈춤)
        void WalkOnShip(Vector3 target, float speed, float dt)
        {
            Vector3 before = transform.position;
            C.Walk(target, speed, dt);
            Vector3 after = transform.position;
            float g = ShipFloor(after);
            if (g < -50f || g < before.y - Foot - 5f) { after.x = before.x; after.z = before.z; transform.position = after; }
        }

        /// 선원끼리 겹치지 않게
        void KeepApart(float dt)
        {
            Vector3 push = Vector3.zero;
            float me = 0.55f * Mathf.Max(0.5f, Scale); // 둘 사이 최소 약 2.2m (선원 모델 2배)
            foreach (var o in all)
            {
                if (o == null || o == this || o.C == null || o.C.dead || o.C.grabbed) continue;
                Vector3 d = transform.position - o.transform.position; d.y = 0f;
                float dist = d.magnitude, minD = me * 2f;
                if (dist >= minD) continue;
                if (dist < 1e-3f) { d = Quaternion.Euler(0f, GetInstanceID() % 360, 0f) * Vector3.forward; dist = 0f; } else d /= dist;
                push += d * (minD - dist) * 0.5f;
            }
            if (push.sqrMagnitude < 1e-8f) return;
            Vector3 np = transform.position + Vector3.ClampMagnitude(push, Speed * 1.5f * dt);
            if (ShipFloor(np) > -50f) transform.position = np;
        }

        /// 놓이거나 던져져서 떨어짐 → 배 바닥에 떨어지면 넘어졌다 일어남, 바다에 빠지면 죽음 (몸이 터짐)
        void TickFall(float dt)
        {
            float g = ShipFloor(transform.position, 0.2f);
            float floor = g > -50f ? g + Foot : -100f;
            fallV += 9.81f * 2f * dt;
            var pos = transform.position;
            if (floor > -50f && pos.y - fallV * dt <= floor)
            {
                pos.y = floor; transform.position = pos;
                falling = false; fallV = 0f; awake = true;
                getUpT = GetUpClip / MotionMul;
                Play("GetUp", 0.08f, true);
                return;
            }
            pos.y -= fallV * dt; transform.position = pos;
            if (pos.y < Sea.Level - 0.3f && g < -50f)
            {
                falling = false;
                WaterFX.Small(new Vector3(pos.x, Sea.Level, pos.z), 1.5f);
                C.Damage(C.hp + 1f, false); // 바다에 빠지면 죽음
            }
        }

        void Update()
        {
            if (C == null || C.dead) return;
            if (C.grabbed)
            {
                wasHeld = true; falling = false; getUpT = 0f; attackT = -1f;
                if (Anim != null) Anim.speed = MotionMul;
                Play("Stand", 0.1f); // 서 있는 자세 위에 축 늘어짐 (NPCIdle)
            }
        }

        void LateUpdate()
        {
            if (C == null || C.dead) return;
            if (refit < 3) { refit++; if (refit == 3) FitFeet(); }
            if (C.grabbed || falling) return;
            float g = ShipFloor(transform.position);
            if (g < -50f) return;
            float want = g + Foot;
            var pos = transform.position;
            if (want - pos.y > 1.2f) pos.y = want; // 계단 같은 턱은 바로 올라감
            else pos.y = Mathf.MoveTowards(pos.y, want, (pos.y > want ? 15f : 10f) * Time.deltaTime); // 내려갈 땐 뛰어내리듯 빠르게
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // 몸은 세움
        }
    }
}
