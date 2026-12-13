using UnityEngine;

namespace Pelican
{
    /// 해적 선원: 평소엔 앉아서 쉬다가 싸움이 시작되면 뛰어와서 발로 참.
    /// 펠리컨이 물로 들어가면 물에는 안 들어오고, 육지 끝에서 권총을 꺼내 펠리컨을 향해 계속 쏨.
    /// 부리에 물려 있으면 축 늘어지고, 놓거나 던져서 땅에 떨어지면 넘어졌다가 일어남.
    /// 몸 동작은 믹사모 모션 (Assets/Pelican/Art/NPC/NPC_Pirate/Anim/Crew.controller)
    public class CrewBrain : QuestBrain
    {
        static readonly System.Collections.Generic.List<CrewBrain> all = new System.Collections.Generic.List<CrewBrain>();
        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); }

        /// 싸우는 중 선원끼리 겹치지 않게 서로 살짝 밀어냄 (한 명으로 합쳐져 보이지 않게)
        void KeepApart(float dt)
        {
            float me = BodyRadius();
            Vector3 push = Vector3.zero;
            foreach (var o in all)
            {
                if (o == null || o == this || o.C == null || o.C.dead || o.C.grabbed) continue;
                Vector3 d = transform.position - o.transform.position; d.y = 0f;
                float minD = me + o.BodyRadius();
                float dist = d.magnitude;
                if (dist >= minD) continue;
                if (dist < 1e-3f) { d = Quaternion.Euler(0f, (GetInstanceID() % 360), 0f) * Vector3.forward; dist = 0f; } else d /= dist;
                push += d * (minD - dist) * 0.5f;
            }
            if (push.sqrMagnitude < 1e-8f) return;
            Vector3 step = Vector3.ClampMagnitude(push, MoveSpeed * 1.5f * dt);
            Vector3 np = transform.position + step;
            var s = Spawner.I;
            if (s != null && s.GroundY(np) < Sea.Level + 0.2f) return; // 물로 밀려나지 않게
            transform.position = np;
        }
        float bodyR = -1f;
        float BodyRadius()
        {
            if (bodyR < 0f)
            {
                var box = GetComponent<BoxCollider>();
                bodyR = box != null ? 0.45f * Mathf.Max(box.size.x * transform.lossyScale.x, box.size.z * transform.lossyScale.z) : 0.6f;
            }
            return bodyR;
        }

        public Vector3 home;
        public bool fighting;

        public void StartFight()
        {
            fighting = true;
            var p = Player;
            float hp = Mathf.Max(120f * GameBalance.NumberScale, StoryManager.I.IslandDps(2) * StoryManager.I.crewHpShakeSeconds) * StoryManager.I.crewHpMult; // 해적섬 난이도로 고정
            C.maxHp = hp; C.hp = hp;
        }

        // ---------- 모션 ----------
        Animator anim; string curState;
        const float RunClipSpeed = 3.9f;   // 달리기 모션 한 번에 실제로 가는 빠르기 (m/s, 몸 크기 1 기준)
        // 모션 원래 길이(초). 실제 재생은 StoryManager.crewMotionSpeed 배 빠르게
        const float AttackClip = 1.5f, AttackHitAt = 0.43f; // 발차기, 발이 닿는 순간 (모션 비율)
        const float GetUpClip = 11.4f; // 넘어졌다가 일어서기 (받은 그대로)
        const float DrawClip = 1.53f, GunShowAt = 0.6f; // 권총 꺼내기, 손에 권총이 보이기 시작하는 순간 (모션 비율)
        static float AnimMul { get { return StoryManager.I != null ? Mathf.Max(0.1f, StoryManager.I.crewMotionSpeed) : 1f; } }
        float AttackLen { get { return AttackClip / AnimMul; } }
        float GetUpLen { get { return GetUpClip / AnimMul; } }
        float DrawLen { get { return DrawClip / AnimMul; } }
        float MoveSpeed { get { return StoryManager.I.crewSpeed * StoryManager.I.crewMoveSpeedMult; } }
        const float ShotAt = 0.35f; // 쏘는 동작 한 번 중 방아쇠를 당기는 순간 (반동 시작)

        Animator Anim { get { if (anim == null) { anim = GetComponentInChildren<Animator>(); if (anim != null) anim.applyRootMotion = false; } return anim; } }

        void Play(string state, float fade = 0.15f, bool restart = false)
        {
            var a = Anim; if (a == null) return;
            if (curState == state && !restart) return;
            a.CrossFadeInFixedTime(state, fade, 0, 0f);
            curState = state;
        }

        float BodyScale { get { var a = Anim; return Mathf.Max(0.01f, a != null ? a.transform.lossyScale.x : transform.lossyScale.x); } } // 모델 크기 (선원 모델은 2배)

        // 실제로 움직인 빠르기 (달리기 모션 빠르기를 여기에 맞춤 → 발이 미끄러지지 않음)
        Vector3 prevPos; bool prevOk; float moveSpeed;
        void MeasureSpeed(float dt)
        {
            Vector3 p = transform.position;
            if (prevOk && dt > 0f) { Vector3 d = p - prevPos; d.y = 0f; moveSpeed = Mathf.Lerp(moveSpeed, d.magnitude / dt, 1f - Mathf.Exp(-10f * dt)); }
            prevPos = p; prevOk = true;
        }
        void RunAnim() { Play("Run"); if (Anim != null) Anim.speed = Mathf.Clamp(moveSpeed / (RunClipSpeed * BodyScale) * 1.4f, 0.9f, 2.6f); } // 보폭보다 조금 빠르게 → 슬로모션처럼 안 보임

        // ---------- 상태 ----------
        bool wasHeld, downPending; float fallV;
        float getUpT, attackT = -1f, attackCd, drawT = -1f, lastShotCycle = -1f;
        bool attackHitDone, shooting;

        public override void Tick(float dt)
        {
            var p = Player;
            if (p == null) return;
            if (Anim != null) Anim.speed = AnimMul;
            NoInterpolation();
            MeasureSpeed(dt);
            if (fighting) KeepApart(dt);

            // 놓거나 던짐 → 땅에 떨어지면 넘어졌다가 일어남 (Update 보다 먼저 불려도 바로 넘어지게)
            if (wasHeld)
            {
                wasHeld = false; downPending = true; fallV = 0f;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
            if (downPending)
            {
                float h = ownFoot > 0f ? HeightAboveCenterGround() : C.HeightAboveGround();
                if (h > 0.05f)
                {
                    // 떨어지는 중 (중력)
                    fallV += 9.81f * 2f * dt;
                    var pos = transform.position; pos.y -= Mathf.Min(h, fallV * dt); transform.position = pos;
                    if (h - fallV * dt > 0.05f) return;
                }
                downPending = false; fallV = 0f;
                getUpT = GetUpLen;
                Play("GetUp", 0.08f, true);
            }
            if (getUpT > 0f) { getUpT -= dt; return; }

            if (!fighting) { Play("Sit", 0.3f); return; } // 싸우기 전: 펠리컨 쪽으로 몸을 돌리지 않고 앉은 자리 그대로

            // 펠리컨이 물 위(헤엄·배·물 위를 날기)에 있으면: 물에는 안 들어가고 육지에서 권총
            if (PlayerOverWater(p))
            {
                attackT = -1f;
                TickShoot(p, dt);
                return;
            }
            StopShooting();
            TickMelee(p, dt);
        }

        bool PlayerOverWater(PelicanStats p)
        {
            var s = Spawner.I;
            if (s == null) return false;
            return s.GroundY(p.transform.position) < Sea.Level - 0.1f;
        }

        // ---------- 발차기 ----------
        void TickMelee(PelicanStats p, float dt)
        {
            float reach = 1.4f;
            attackCd -= dt;
            float d = Flat(p.transform.position, transform.position);
            if (attackT >= 0f)
            {
                // 차는 중: 제자리에서 펠리컨 쪽을 보며, 발이 닿는 순간 아직 가까이 있으면 데미지
                attackT += dt;
                C.FaceTo(p.transform.position, dt);
                if (!attackHitDone && attackT >= AttackLen * AttackHitAt)
                {
                    attackHitDone = true;
                    if (d <= reach + 0.5f * p.size + 0.4f) p.TakeDamage(p.MaxHp * StoryManager.I.crewHitPct);
                }
                if (attackT >= AttackLen) attackT = -1f;
                return;
            }
            if (d > 1.2f)
            {
                C.Walk(KeepOnIsland(p.transform.position, home), MoveSpeed, dt);
                RunAnim();
            }
            else
            {
                C.FaceTo(p.transform.position, dt);
                Play("Stand", 0.2f);
            }
            if (attackCd <= 0f && d <= reach + 0.5f * p.size)
            {
                attackCd = Mathf.Max(1.2f / AnimMul, AttackLen); // 한 번 차는 모션이 끝나야 다음
                attackT = 0f; attackHitDone = false;
                Play("Attack", 0.1f, true);
            }
        }

        // ---------- 권총 ----------
        Transform pistol, muzzle, lowerArm, hand;
        void FindGun()
        {
            if (pistol != null) return;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Pistol") pistol = t;
                else if (t.name == "Muzzle") { muzzle = t; muzzle.localRotation = Quaternion.Euler(0f, 90f, 0f); } // 총구 앞(+Z) = 총신 방향(+X)
                else if (t.name == "LeftLowerArm" || t.name == "mixamorig:LeftForeArm") lowerArm = t;
                else if (t.name == "LeftHand" || t.name == "mixamorig:LeftHand") hand = t;
            }
        }

        void ShowGun(bool on) { FindGun(); if (pistol != null && pistol.gameObject.activeSelf != on) pistol.gameObject.SetActive(on); }

        void StopShooting()
        {
            if (!shooting) { ShowGun(false); return; }
            shooting = false; drawT = -1f; lastShotCycle = -1f;
            ShowGun(false); // 다시 집어넣는 동작 없이 바로 넣음
        }

        void TickShoot(PelicanStats p, float dt)
        {
            float range = StoryManager.I.crewShootRange;
            float d = Flat(p.transform.position, transform.position);
            Vector3 shore = KeepOnIsland(p.transform.position, home); // 펠리컨 쪽 육지 끝
            if (!shooting && d > range && Flat(shore, transform.position) > 0.8f)
            {
                // 너무 멀면 물가까지 뛰어감
                C.Walk(shore, MoveSpeed, dt);
                RunAnim();
                return;
            }
            if (!shooting)
            {
                shooting = true; drawT = 0f; lastShotCycle = -1f;
                C.FaceTo(p.transform.position, dt);
                Play("ShootDraw", 0.15f, true);
            }
            if (drawT >= 0f)
            {
                drawT += dt;
                if (drawT >= DrawLen * GunShowAt) ShowGun(true);
                if (drawT >= DrawLen) { drawT = -1f; shotT = ShotInterval * (1f - ShotAt); HoldAimPose(); }
                return;
            }
            ShowGun(true);
            // 꺼낸 뒤엔 조준 자세 그대로 멈춰 있고 (반동 모션 없음), 몸만 돌려 총구를 펠리컨에 맞춤. 일정 간격으로 한 발씩
            HoldAimPose();
            shotT -= dt;
            if (shotT <= 0f) { shotT += ShotInterval; Fire(p); }
        }

        const float ShootLoopClip = 0.8f; // 원래 쏘는 동작 한 번 길이 (초) → 이 간격(모션 배율 적용)으로 쏨
        float ShotInterval { get { return ShootLoopClip / AnimMul; } }
        float shotT;
        /// 권총을 꺼낸 마지막 자세(팔을 뻗어 조준) = 쏘기 모션의 첫 프레임에서 멈춤
        void HoldAimPose()
        {
            var a = Anim; if (a == null) return;
            if (curState != "ShootLoop") { a.Play("ShootLoop", 0, 0f); curState = "ShootLoop"; }
            a.speed = 0f;
        }

        /// 부리에 물려 있는 동안엔 Tick 이 안 불리므로 여기서: 서 있는 자세 위에 축 늘어짐 (NPCIdle), 놓이면 떨어져서 넘어졌다 일어남
        void Update()
        {
            if (C == null || C.dead) return;
            if (C.grabbed)
            {
                wasHeld = true; downPending = false; getUpT = 0f; attackT = -1f;
                StopShooting();
                if (Anim != null) Anim.speed = AnimMul;
                Play("Stand", 0.1f);
                return;
            }
            if (wasHeld)
            {
                wasHeld = false; downPending = true; fallV = 0f;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // 매달려 기울었던 몸을 세움 (넘어진 모션이 몸 기준으로 눕힘)
            }
        }

        /// 애니메이션이 자세를 정한 뒤: 권총 든 팔이 펠리컨을 향하도록 몸을 돌리고, 권총을 손에 쥐어 줌
        int refitFrames;
        /// 실제 몸 모양(지금 자세)의 가장 낮은 점 = 발바닥 높이로 맞춤
        void FitFeet()
        {
            C.RefitBody();
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) return;
            var m = new Mesh();
            smr.BakeMesh(m, true);
            var V = m.vertices; var M = smr.transform.localToWorldMatrix;
            float mn = float.MaxValue;
            for (int i = 0; i < V.Length; i += 3) mn = Mathf.Min(mn, M.MultiplyPoint3x4(V[i]).y);
            Destroy(m);
            if (mn < float.MaxValue)
            {
                ownFoot = Mathf.Max(0.02f, transform.position.y - mn);
                C.SetFootOffset(ownFoot);
                C.brainOwnsHeight = true; // 이제부터 높이는 여기서 (몸 가운데 땅 기준, 몸은 세운 채로)
            }
        }

        // ---------- 땅 높이 · 발 붙이기 ----------
        // 몸통 상자가 커서(약 3m) 상자 기준으로 땅을 재면 오르막·턱 앞에서 몸이 먼저 떠올라 미끄러지듯 올라감
        // → 몸 가운데 땅에 서고, 몸은 기울이지 않고 세운 채, 두 발은 각자 발밑 땅에 붙임 (다리 IK)
        float ownFoot = -1f;
        Rigidbody rbody;
        void NoInterpolation()
        {
            // 물리 보간이 켜져 있으면 스크립트로 옮긴 위치를 매 프레임 되돌려서 3프레임에 한 번씩만 움직임 (뚝뚝 끊기며 미끄러짐)
            if (rbody == null) rbody = GetComponent<Rigidbody>();
            if (rbody != null && rbody.interpolation != RigidbodyInterpolation.None) rbody.interpolation = RigidbodyInterpolation.None;
        }
        float CenterGround(Vector3 p) { var s = Spawner.I; return s != null ? s.GroundY(p) : -100f; }
        float HeightAboveCenterGround()
        {
            float g = CenterGround(transform.position);
            return g < -50f ? 0f : transform.position.y - (g + ownFoot);
        }
        void KeepOnGround(float dt)
        {
            if (ownFoot <= 0f || downPending || C.grabbed || C.dead) return;
            float g = CenterGround(transform.position);
            if (g < -50f) return;
            float want = g + ownFoot;
            var pos = transform.position;
            // 오르막은 빠르게(턱에서 순간이동처럼 튀지 않게, 너무 묻히지도 않게), 내리막은 더 빠르게 따라감
            pos.y = pos.y < want ? Mathf.Max(want - 0.3f * BodyScale, Mathf.MoveTowards(pos.y, want, 8f * dt)) : Mathf.MoveTowards(pos.y, want, 12f * dt);
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // 사람은 경사에서도 몸을 세움
        }

        class Leg { public Transform up, knee, foot, toe; }
        Leg legL, legR; Transform hips; bool legsSearched; float ikW;
        void FindLegs()
        {
            if (legsSearched) return;
            legsSearched = true;
            legL = new Leg(); legR = new Leg();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "mixamorig:Hips": hips = t; break;
                    case "mixamorig:LeftUpLeg": legL.up = t; break;
                    case "mixamorig:LeftLeg": legL.knee = t; break;
                    case "mixamorig:LeftFoot": legL.foot = t; break;
                    case "mixamorig:LeftToeBase": legL.toe = t; break;
                    case "mixamorig:RightUpLeg": legR.up = t; break;
                    case "mixamorig:RightLeg": legR.knee = t; break;
                    case "mixamorig:RightFoot": legR.foot = t; break;
                    case "mixamorig:RightToeBase": legR.toe = t; break;
                }
            }
            if (legL.up == null || legL.knee == null || legL.foot == null || legR.up == null || legR.knee == null || legR.foot == null) { legL = null; legR = null; }
        }

        /// 이 발이 자기 발밑 땅까지 올라가야(+)/내려가야(-) 하는 높이, 발밑 땅 기울기
        float FootShift(Leg L, float bodyGround, out Vector3 n)
        {
            n = Vector3.up;
            var s = Spawner.I; if (s == null) return 0f;
            Vector3 fp = L.toe != null ? Vector3.Lerp(L.foot.position, L.toe.position, 0.5f) : L.foot.position;
            float g = s.GroundY(fp, out n);
            if (g < -50f || g < Sea.Level - 0.2f) { n = Vector3.up; return 0f; }
            if (Vector3.Angle(n, Vector3.up) > 50f) n = Vector3.up; // 절벽 면은 발을 안 꺾음
            float lim = 0.35f * BodyScale;
            return Mathf.Clamp(g - bodyGround, -lim, lim);
        }

        void FootIK(float dt)
        {
            FindLegs();
            if (legL == null || hips == null) return;
            bool upright = !downPending && getUpT <= 0f && !C.grabbed && !C.dead && ownFoot > 0f && curState != "Sit" && curState != "GetUp";
            ikW = Mathf.MoveTowards(ikW, upright ? 1f : 0f, 6f * dt);
            if (ikW <= 0.001f) return;
            float bodyGround = transform.position.y - ownFoot;
            Vector3 nL, nR;
            float dL = FootShift(legL, bodyGround, out nL) * ikW;
            float dR = FootShift(legR, bodyGround, out nR) * ikW;
            // 애니메이션이 정한 발 위치·회전 (골반을 내리기 전)
            Vector3 tL = legL.foot.position + Vector3.up * dL, tR = legR.foot.position + Vector3.up * dR;
            Quaternion rL = legL.foot.rotation, rR = legR.foot.rotation;
            float hL = legL.foot.position.y - bodyGround, hR = legR.foot.position.y - bodyGround;
            // 낮은 쪽 발이 닿도록 골반을 내림 (높은 쪽 다리는 무릎을 더 굽힘)
            float drop = Mathf.Max(0f, -Mathf.Min(dL, dR));
            if (drop > 0f) hips.position -= Vector3.up * drop;
            SolveLeg(legL, tL); SolveLeg(legR, tR);
            // 발바닥을 땅 기울기에 맞춤 (땅에 닿아 있을 때만)
            float near = 0.2f * BodyScale;
            legL.foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, nL), ikW * Mathf.Clamp01(1f - hL / near)) * rL;
            legR.foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, nR), ikW * Mathf.Clamp01(1f - hR / near)) * rR;
        }

        // ---------- 총 맞는 범위 (몸통) ----------
        // 몸 판정 상자는 앉은 자세로 맞춰져 있어서 일어서면 가슴·어깨가 상자 위로 나와 총알이 그냥 지나갔음
        // → 골반~머리 꼭대기를 감싸는 캡슐(총알만 맞는 트리거)을 지금 자세에 맞춰 매 프레임 옮김
        CapsuleCollider gunHit; Transform headTop, headBone;
        void FitGunHitbox()
        {
            FindLegs();
            if (hips == null) return;
            if (headTop == null || headBone == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "mixamorig:HeadTop_End") headTop = t;
                    else if (t.name == "mixamorig:Head") headBone = t;
                }
            if (headTop == null) return;
            if (gunHit == null)
            {
                var go = new GameObject("GunHitbox");
                go.layer = gameObject.layer;
                go.transform.SetParent(transform, false);
                gunHit = go.AddComponent<CapsuleCollider>();
                gunHit.isTrigger = true; gunHit.direction = 1; // Y 축
            }
            float s = BodyScale;
            Vector3 a = hips.position, b = headTop.position;
            Vector3 axis = b - a; float len = axis.magnitude;
            if (len < 1e-4f) return;
            float r = 0.22f * s; // 몸통(배) 반지름
            var tr = gunHit.transform;
            tr.position = (a + b) * 0.5f;
            tr.rotation = Quaternion.FromToRotation(Vector3.up, axis / len);
            float k = 1f / Mathf.Max(1e-4f, tr.lossyScale.x);
            gunHit.radius = r * k;
            gunHit.height = (len + r) * k; // 아래로 골반 둘레, 위로 머리 꼭대기까지
            gunHit.center = Vector3.down * (r * 0.5f * k);
        }

        /// 두 마디 다리 IK: 발목이 target 에 오게 허벅지·종아리를 돌림 (무릎은 원래 굽던 방향 그대로)
        void SolveLeg(Leg L, Vector3 target)
        {
            Vector3 a = L.up.position, b = L.knee.position, c = L.foot.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude;
            if (la < 1e-5f || lb < 1e-5f) return;
            float dt = Mathf.Clamp((target - a).magnitude, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f);
            Vector3 ab = b - a, bc = c - b;
            Vector3 axis = Vector3.Cross(ab, bc);
            if (axis.sqrMagnitude < 1e-10f) axis = Vector3.Cross(ab, -transform.forward); // 다리가 쭉 펴져 있으면 무릎이 앞으로 굽게
            axis.Normalize();
            float kneeCur = Vector3.Angle(a - b, c - b);
            float kneeWant = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - dt * dt) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            L.knee.rotation = Quaternion.AngleAxis(kneeCur - kneeWant, axis) * L.knee.rotation;
            c = L.foot.position;
            L.up.rotation = Quaternion.FromToRotation(c - a, target - a) * L.up.rotation;
        }

        void LateUpdate()
        {
            // 처음 몇 프레임 뒤 (모션이 실제로 입혀진 자세로) 발 높이를 다시 잼 → 땅 위에 떠 있지 않게
            if (refitFrames < 3 && C != null && !C.dead) { refitFrames++; if (refitFrames == 3) FitFeet(); }
            if (C == null || C.dead) return;
            float dt = Time.deltaTime;
            KeepOnGround(dt);
            var p = Player;
            bool aim = shooting && !C.grabbed && p != null;
            if (aim)
            {
                FindGun();
                if (lowerArm != null && hand != null && drawT < 0f) // 쏘는 중에만 (꺼내는 동안은 손이 허리에 있음)
                {
                    Vector3 arm = hand.position - lowerArm.position; arm.y = 0f;
                    Vector3 to = p.transform.position - hand.position; to.y = 0f;
                    if (arm.sqrMagnitude > 1e-6f && to.sqrMagnitude > 1e-6f)
                    {
                        float ang = Vector3.SignedAngle(arm, to, Vector3.up);
                        transform.rotation = Quaternion.AngleAxis(ang * (1f - Mathf.Exp(-10f * dt)), Vector3.up) * transform.rotation;
                    }
                }
            }
            FootIK(dt);
            FitGunHitbox();
            if (aim && lowerArm != null && hand != null) HoldGun();
        }

        // 권총 모델: 총구 쪽 = +X, 손잡이 쪽(아래) = +Z, 손잡이 가운데 = (-1.3, 0, 0.25) (모델 단위)
        static Vector3 PlayerChest(PelicanStats p) { return p.transform.position + Vector3.up * (0.6f * Mathf.Max(0.5f, p.size)); }
        static readonly Vector3 GunGrip = new Vector3(-1.3f, 0.03f, 0.25f);
        const float GunSize = 0.22f; // 몸 크기 1 기준 권총 크기 배율 (선원 주먹이 커서 이만해야 보임)
        /// 권총을 왼손에 쥠: 총신은 팔뚝 방향, 손잡이는 아래로
        void HoldGun()
        {
            if (pistol == null || !pistol.gameObject.activeSelf || hand == null || lowerArm == null) return;
            Transform end = null; foreach (Transform ch in hand) if (ch.name.Contains("Index1") || ch.name.EndsWith("_end")) end = ch; // 손가락 시작 (손바닥 쪽)
            Vector3 palm = end != null ? Vector3.Lerp(hand.position, end.position, 0.9f) : hand.position; // 주먹 가운데
            Vector3 f = hand.position - lowerArm.position;
            var pl = Player;
            if (drawT < 0f && pl != null) f = PlayerChest(pl) - palm; // 쏘는 중: 총구가 펠리컨을 정확히 향함
            if (f.sqrMagnitude < 1e-8f) return;
            f.Normalize();
            Vector3 down = Vector3.down - f * Vector3.Dot(Vector3.down, f);
            if (down.sqrMagnitude < 1e-4f) down = Vector3.Cross(f, transform.right);
            down.Normalize();
            Quaternion rot = Quaternion.LookRotation(down, Vector3.Cross(down, f)); // +X = f, +Z = down
            float s = GunSize * BodyScale;
            pistol.rotation = rot;
            pistol.localScale = Vector3.one * s / Mathf.Max(1e-6f, pistol.parent != null ? pistol.parent.lossyScale.x : 1f);
            pistol.position = palm - rot * (GunGrip * s);
        }

        /// 한 발: 총알이 날아가지 않고 펠리컨이 바로 맞음 (물에 들어간 벌). 총구 화염
        void Fire(PelicanStats p)
        {
            FindGun();
            if (muzzle != null) GunFX.MuzzleFlash(muzzle, BodyScale * 1.4f);
            p.TakeDamage(p.MaxHp * StoryManager.I.crewGunHitPct);
            BloodDecal.Squirt(PlayerChest(p), 4f);
        }

        /// 대화 카메라: 선원 얼굴 앞에서 얼굴을 바라봄 (자동 카메라는 믹사모 머리뼈를 못 찾아 하늘을 봤음)
        Transform talkCam;
        public void PlaceTalkCamera()
        {
            Transform head = null;
            foreach (var t in GetComponentsInChildren<Transform>()) if (t.name == "mixamorig:Head") { head = t; break; }
            if (head == null) return;
            var qn = GetComponent<QuestNPC>(); if (qn == null) return;
            if (talkCam == null) { talkCam = new GameObject("TalkCam").transform; talkCam.SetParent(transform, false); }
            float s = BodyScale;
            Vector3 face = head.position + Vector3.up * (0.08f * s);
            Vector3 fwd = transform.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            var pl = Player;
            float side = pl != null && Vector3.Dot(pl.transform.position - transform.position, transform.right) < 0f ? -1f : 1f;
            Vector3 dir = Quaternion.AngleAxis(TalkCamSide * side, Vector3.up) * fwd;
            Vector3 pos = face + dir * (TalkCamDist * s) - Vector3.up * (TalkCamLow * s);
            var sp = Spawner.I; if (sp != null) pos.y = Mathf.Max(pos.y, sp.GroundY(pos) + 0.3f);
            talkCam.position = pos;
            talkCam.rotation = Quaternion.LookRotation(face - pos);
            qn.talkCamera = talkCam;
        }
        const float TalkCamDist = 1.1f, TalkCamSide = 25f, TalkCamLow = 0.15f; // 몸 크기 1 기준 (선원은 2배)

        public override void OnDamaged(float amount)
        {
            if (!fighting) StoryManager.I.StartPirateFight(); // 먼저 물어도 싸움 시작
        }

        public override bool BossFighting { get { return fighting; } }
        public override bool ExplodeOnDeath { get { return true; } } // 보스: 죽으면 몸이 터짐

        /// 말 걸기 전엔 무적 (싸움이 시작되면 맞음)
        public override bool Invulnerable { get { return !talked && !fighting; } }

        public override void OnKilled()
        {
            var npc = GetComponent<QuestNPC>(); if (npc != null) npc.enabled = false;
            StoryManager.I.OnCrewKilled();
        }
    }
}
