using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 펠리컨 목표 자세(애니메이션)를 코드로 만듦. 액티브 래그돌(PelicanRagdoll)이 이 자세를 물리로 따라감.
    /// - 걷기: 뒤뚱뒤뚱 (엉덩이 좌우, 다리 교차)
    /// - 수영: 몸을 낮추고 다리로 번갈아 물장구
    /// - 좌클릭: 고개를 떨어뜨려 부리를 앞쪽 아래로 뻗음 (부리에 닿아야 잡힘)
    /// - 흔들기: 마우스 움직임을 따라 고개가 좌우·위아래로 휘둘림
    /// - 먹기: 고개를 뒤로 젖히고 꿀꺽
    /// - 공중: 날개 퍼덕임 / 관성으로 목·꼬리·날개 출렁임
    [DefaultExecutionOrder(100)]
    public class PelicanWobble : MonoBehaviour
    {
        [Tooltip("FBX 모델 루트 (Visual)")] public Transform model;

        [Header("뼈 이름")]
        public string hips = "Hips", chest = "Chest", head = "Head", beak = "Beak", tail = "Tail";
        public string[] neck = { "Neck1", "Neck2", "Neck3" };
        public string thighL = "Thigh.L", thighR = "Thigh.R", footL = "Foot.L", footR = "Foot.R";
        public string[] wingL = { "Wing1.L", "Wing2.L", "Wing3.L" };
        public string[] wingR = { "Wing1.R", "Wing2.R", "Wing3.R" };

        [Header("걷기 (뒤뚱)")]
        public float stepFrequency = 2.2f;
        public float legSwing = 35f;
        public float hipRoll = 12f;
        public float bodyBob = 0.04f;
        public float leanForward = 10f;

        [Header("수영")]
        public float paddleFrequency = 1.2f;
        public float paddleFrequencyMoving = 3f;
        public float paddleAngle = 45f;
        [Tooltip("물에서 몸이 가라앉는 정도")] public float swimSink = 0.12f;
        public float swimRoll = 5f;

        [Header("출렁임 (관성 스프링)")]
        public float stiffness = 60f;
        public float damping = 7f;
        public float inertia = 2.2f;
        public float maxWobble = 40f;

        [Header("잡기 (좌클릭: 고개 떨어뜨리기)")]
        public float reachNeckAngle = 105f;
        public float reachHeadAngle = 25f;
        public float reachSpeed = 5f;
        public float beakOpen = 18f;

        [Header("흔들기 (마우스를 따라 고개)")]
        [Tooltip("마우스 속도(px/초) 1당 각도")] public float shakeFollow = 0.015f;
        public float shakeMaxAngle = 55f;
        public float shakeResponse = 18f;

        [Header("흔들 때 목 휘두르기")]
        [Tooltip("흔들 때 목 전체가 휘둘리는 배율")] public float shakeNeckSwing = 2f;
        [Tooltip("흔들 때 목이 옆으로 활처럼 휘는 정도 (뒤에서 잘 보이게)")] public float shakeNeckBend = 0.6f;

        [Header("마우스 상하좌우 → 고개 따라가기")]
        [Tooltip("카메라(마우스)가 보는 쪽으로 고개를 돌림 (0이면 끔)")] [Range(0, 1)] public float lookFollow = 1f;
        [Tooltip("고개를 돌릴 수 있는 최대 각도 (좌우)")] public float lookMaxYaw = 75f;
        public float lookSpeed = 12f;
        [Tooltip("고개를 숙이고 드는 최대 각도 (상하)")] public float lookMaxPitch = 50f;
        [Tooltip("고개 돌림 중 목이 맡는 비율 (나머지는 머리). 목 아랫부분일수록 많이 휨")] [Range(0, 1)] public float lookNeckShare = 0.85f;
        [Tooltip("고개 돌림 중 가슴(몸통 윗부분)이 같이 돌아가는 비율")] [Range(0, 0.5f)] public float lookChestShare = 0.15f;
        [Tooltip("카메라가 이 각도로 내려다볼 때 고개가 정면 (기본 카메라 각도)")] public float lookPitchNeutral = 20f;
        [Tooltip("마우스를 움직이는 즉시 고개가 먼저 돌아가는 정도 (마우스 속도 px/초 1당 각도)")] public float lookMouseLead = 0.02f;

        [Header("먹기")]
        public float eatDuration = 0.7f;
        [Tooltip("술 마실 때 목 젖히는 각도 (도)")] public float drinkNeckBack = 30f;
        [Tooltip("술 마실 때 머리 젖히는 각도 (도)")] public float drinkHeadBack = 30f;
        public float eatNeckBack = 45f;

        [Header("날개")]
        public float flapSpeed = 18f;
        public float flapAngle = 45f;

        [Header("날개 펼침 (+ 벌림 / - 모음, 각도)")]
        [Tooltip("가만히 서 있을 때 날개를 모으는 각도")] public float wingIdleFold = 10f;
        [Tooltip("걸을 때 날개를 벌리는 각도")] public float wingWalkSpread = 12f;
        [Tooltip("물에 있을 때 날개를 모으는 각도")] public float wingSwimFold = 12f;
        [Tooltip("공격당했을 때 날개를 쫙 벌리는 각도")] public float wingHitSpread = 70f;
        [Tooltip("공격당했을 때 날개를 벌리고 있는 시간(초)")] public float wingHitTime = 0.6f;
        [Tooltip("날개 각도가 바뀌는 빠르기")] public float wingSpreadSpeed = 6f;

        [Header("배 탈 때")]
        [Tooltip("배가 최고 속도일 때 날개 벌리는 각도")] public float rideWingSpread = 65f;
        [Tooltip("빠를 때 날개가 바람에 떨리는 세기 (도)")] public float rideWingFlutter = 5f;
        [Tooltip("배가 꺾이고·빨라지고·멈출 때 목이 관성으로 휘청이는 세기 (가속 1m/s² 당 도)")] public float rideNeckInertia = 2.2f;
        [Tooltip("빨리 달리는 동안 목이 계속 뒤로 젖혀져 있는 각도 (최고 속도일 때)")] public float rideNeckSpeedBack = 30f;
        [Tooltip("목 휘청임 최대 각도")] public float rideNeckMax = 45f;
        [Tooltip("목 휘청임 스프링 힘 (작을수록 크고 느리게 출렁)")] public float rideNeckStiffness = 28f;
        [Tooltip("목 휘청임 감쇠 (작을수록 오래 출렁)")] public float rideNeckDamping = 4.5f;

        public float Reach { get { return reach; } }

        Transform tHips, tChest, tHead, tBeak, tTail, tThighL, tThighR, tFootL, tFootR;
        Transform[] tNeck, tWingL, tWingR, all;
        Quaternion[] rest;
        Vector3 restHipsPos;

        Vector3 lastPos, lastVel;
        Vector2 wob, wobVel, shakeOff;
        float lookYaw, lookPitch;
        float wingSpread, wingHit, wingHitTimer, wingHitVel, wingHitLag;
        PelicanController riderCtrl;
        Vector2 rideWob, rideWobVel;
        Vector3 lastBoatVel;
        float ride01, rideSpeed01;
        bool hitSubscribed;

        void OnHit(float fraction) { wingHitTimer = wingHitTime; }
        void OnDestroy() { if (hitSubscribed && stats != null) stats.OnDamaged -= OnHit; }
        Transform camT;
        float walkPhase, swimPhase, reach, flap, idleT, eatT = 1f, swim;
        PelicanInteractor inter;
        PelicanStats stats;

        public void PlayEat() { eatT = 0f; }
        float drinkT = 1f, drinkDur = 1f;
        /// 술 마시기: 고개를 하늘로 젖히고 꿀꺽꿀꺽 (seconds 동안)
        public void PlayDrink(float seconds) { drinkT = 0f; drinkDur = Mathf.Max(0.2f, seconds); }

        /// 총 반동: 목이 뒤로 휘청했다가 돌아옴 (deg = 휘청이는 각도 정도). 총은 부리에 붙어 있어서 같이 움직임
        public void GunKick(float deg)
        {
            gunKickVel += deg * gunKickImpulse;
            gunSideVel += deg * gunKickImpulse * Random.Range(-gunKickSide, gunKickSide); // 옆으로도 마구 휘청 (매번 다른 방향)
        }
        [Tooltip("옆으로 휘청이는 정도 (뒤로 젖혀지는 것 대비 비율, 매번 랜덤 방향)")] public float gunKickSide = 0.5f;
        float gunSide, gunSideVel;
        [Header("총 반동 (목)")]
        [Tooltip("반동 각도 1당 목을 치는 속도 (클수록 크게 휘청)")] public float gunKickImpulse = 15f;
        [Tooltip("목 반동 스프링 힘 (작을수록 느리고 크게 휘청)")] public float gunKickStiffness = 70f;
        [Tooltip("목 반동 감쇠 (작을수록 여러 번 출렁)")] public float gunKickDamping = 5f;
        float gunKick, gunKickVel;

        void Start()
        {
            inter = GetComponent<PelicanInteractor>();
            stats = GetComponent<PelicanStats>();
            if (model == null) model = FindModel(transform); // 참조가 끊겨도 자동으로 찾음
            if (model == null) { Debug.LogWarning("[PelicanWobble] 모델을 찾지 못함"); enabled = false; return; }
            tHips = Find(hips); tChest = Find(chest); tHead = Find(head); tBeak = Find(beak); tTail = Find(tail);
            tThighL = Find(thighL); tThighR = Find(thighR); tFootL = Find(footL); tFootR = Find(footR);
            tNeck = FindAll(neck); tWingL = FindAll(wingL); tWingR = FindAll(wingR);
            var list = new System.Collections.Generic.List<Transform> { tHips, tChest, tHead, tBeak, tTail, tThighL, tThighR, tFootL, tFootR };
            list.AddRange(tNeck); list.AddRange(tWingL); list.AddRange(tWingR);
            list.RemoveAll(t => t == null);
            all = list.ToArray();
            rest = new Quaternion[all.Length];
            for (int i = 0; i < all.Length; i++) rest[i] = all[i].localRotation;
            if (tHips != null) restHipsPos = tHips.localPosition;
            lastPos = transform.position;
        }

        /// 플레이어 아래에서 Hips 뼈가 있는 켜진 모델을 찾음
        public static Transform FindModel(Transform root)
        {
            foreach (Transform c in root)
            {
                if (!c.gameObject.activeSelf) continue;
                foreach (var t in c.GetComponentsInChildren<Transform>(true)) if (t.name == "Hips") return c;
            }
            return null;
        }

        Transform Find(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            Debug.LogWarning("[PelicanWobble] 뼈를 찾지 못함: " + n);
            return null;
        }

        Transform[] FindAll(string[] names)
        {
            var r = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++) r[i] = Find(names[i]);
            return System.Array.FindAll(r, t => t != null);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || all == null) return;

            for (int i = 0; i < all.Length; i++) all[i].localRotation = rest[i];
            if (tHips != null) tHips.localPosition = restHipsPos;

            // ---- 움직임 측정 ----
            Vector3 vel = (transform.position - lastPos) / dt;
            Vector3 acc = (vel - lastVel) / dt;
            lastPos = transform.position; lastVel = vel;
            float scale = Mathf.Max(0.5f, transform.lossyScale.y);
            float speed = new Vector3(vel.x, 0, vel.z).magnitude / scale;
            float move = Mathf.Clamp01(speed / 4f);
            bool inWater = stats != null && stats.InWater && transform.position.y < Sea.Level + 0.3f;
            bool airborne = !inWater && Mathf.Abs(vel.y) > 0.6f;
            if (riderCtrl == null) riderCtrl = GetComponent<PelicanController>();
            if (riderCtrl != null && riderCtrl.RidingBoat) { move = 0f; airborne = false; } // 보트에 앉아 있음

            // ---- 배 탈 때: 배 가속(꺾기·출발·멈춤)에 목이 관성으로 휘청, 빠르면 날개 벌림 ----
            Boat boat = riderCtrl != null ? riderCtrl.ridingBoat : null;
            ride01 = Mathf.MoveTowards(ride01, boat != null ? 1f : 0f, dt * 4f);
            Vector2 rideForce = Vector2.zero;
            if (boat != null)
            {
                // 느끼는 힘: 앞뒤 = 속도가 빨라지고 느려지는 정도, 옆 = 꺾을 때 원심력 (속도 × 도는 빠르기)
                // (배가 옆으로 미끄러지는 방향 차이 때문에 꺾는 내내 목이 뒤로 젖혀지던 것 방지)
                Vector3 bv = boat.Velocity; bv.y = 0f;
                float spdNow = bv.magnitude;
                float along = (spdNow - lastBoatVel.x) / dt; lastBoatVel = new Vector3(spdNow, 0f, 0f);
                float lat = spdNow * boat.YawRate * Mathf.Deg2Rad;
                float sc = Mathf.Max(0.5f, transform.lossyScale.y);
                rideForce = Vector2.ClampMagnitude(new Vector2(-along, lat) / sc * rideNeckInertia, rideNeckMax * 1.5f);
                rideSpeed01 = Mathf.Lerp(rideSpeed01, boat.Speed01, 1f - Mathf.Exp(-4f * dt));
            }
            else { lastBoatVel = Vector3.zero; rideSpeed01 = Mathf.Lerp(rideSpeed01, 0f, 1f - Mathf.Exp(-4f * dt)); }
            rideForce.x -= rideNeckSpeedBack * rideSpeed01 * ride01; // 빠를수록 목을 계속 뒤로 젖히고 바람 맞음
            rideWobVel += ((rideForce - rideWob) * rideNeckStiffness - rideWobVel * rideNeckDamping) * dt;
            rideWob += rideWobVel * dt;
            rideWob = Vector2.ClampMagnitude(rideWob, rideNeckMax);
            swim = Mathf.MoveTowards(swim, inWater ? 1f : 0f, dt * 4f);

            Vector3 right = transform.right, fwd = transform.forward, up = transform.up;
            Vector3 localAcc = transform.InverseTransformDirection(acc) / scale;

            // ---- 관성 스프링 ----
            Vector2 force = new Vector2(-localAcc.z, localAcc.x) * inertia;
            wobVel += (force - wob * stiffness - wobVel * damping) * dt;
            wob += wobVel * dt;
            wob = Vector2.ClampMagnitude(wob, maxWobble);

            // ---- 흔들기: 마우스를 따라 고개 ----
            var m = Mouse.current;
            Vector2 shakeTarget = Vector2.zero;
            if (inter != null && inter.Shaking && m != null)
            {
                Vector2 d = m.delta.ReadValue() / dt;
                shakeTarget = Vector2.ClampMagnitude(d * shakeFollow, shakeMaxAngle);
            }
            shakeOff = Vector2.Lerp(shakeOff, shakeTarget, 1f - Mathf.Exp(-shakeResponse * dt));

            // ---- 마우스 상하좌우: 고개가 카메라 방향을 따라감 + 마우스를 움직이는 순간 먼저 돌아감 ----
            if (camT == null && Camera.main != null) camT = Camera.main.transform;
            float yawTarget = 0f, pitchTarget = 0f;
            if (camT != null && lookFollow > 0f)
            {
                Vector2 md = (m != null && !(GameManager.I != null && GameManager.I.inputBlocked)) ? m.delta.ReadValue() / dt : Vector2.zero;
                yawTarget = Mathf.DeltaAngle(transform.eulerAngles.y, camT.eulerAngles.y) + md.x * lookMouseLead;
                pitchTarget = Mathf.DeltaAngle(0f, camT.eulerAngles.x) - lookPitchNeutral - md.y * lookMouseLead;
                yawTarget = Mathf.Clamp(yawTarget, -lookMaxYaw, lookMaxYaw) * lookFollow;
                pitchTarget = Mathf.Clamp(pitchTarget, -lookMaxPitch, lookMaxPitch) * lookFollow;
            }
            float lk = 1f - Mathf.Exp(-lookSpeed * dt);
            lookYaw = Mathf.Lerp(lookYaw, yawTarget, lk);
            lookPitch = Mathf.Lerp(lookPitch, pitchTarget * (1f - reach), lk);

            // ---- 잡기 / 먹기 ----
            bool reaching = inter != null && inter.Reaching;
            reach = Mathf.MoveTowards(reach, reaching ? 1f : 0f, dt * reachSpeed);
            if (eatT < 1f) eatT = Mathf.Min(1f, eatT + dt / Mathf.Max(0.05f, eatDuration));
            float eat = eatT < 1f ? Mathf.Sin(eatT * Mathf.PI) : 0f;
            if (drinkT < 1f) drinkT = Mathf.Min(1f, drinkT + dt / drinkDur);
            // 마시기: 앞 20% 고개 젖힘 → 꿀꺽 → 뒤 20% 원래대로
            float drink = drinkT < 1f ? Mathf.SmoothStep(0f, 1f, Mathf.Min(drinkT / 0.2f, (1f - drinkT) / 0.2f)) : 0f;
            float gulp = drink * Mathf.Sin(drinkT * drinkDur * Mathf.PI * 2f * 3f) * 6f; // 1초에 3번 꿀꺽

            // ---- 위상 ----
            walkPhase += dt * stepFrequency * Mathf.PI * 2f * Mathf.Lerp(0.3f, 1f, move) * (move > 0.05f ? 1f : 0f);
            swimPhase += dt * Mathf.PI * 2f * Mathf.Lerp(paddleFrequency, paddleFrequencyMoving, move);
            idleT += dt;
            float ws = Mathf.Sin(walkPhase);
            float walk = 1f - swim;

            // ---- 엉덩이 ----
            if (tHips != null)
            {
                Rotate(tHips, fwd, ws * hipRoll * move * walk + Mathf.Sin(swimPhase) * swimRoll * swim + wob.y * 0.3f);
                Rotate(tHips, right, leanForward * move * walk + wob.x * 0.2f);
                Rotate(tHips, fwd, Drunk.BodyRoll + Drunk.Collapse * 82f); // 술 취하면 몸이 좌우로 헤롱헤롱, 너무 마시면 옆으로 쓰러짐
                tHips.position -= up * (Drunk.Collapse * 0.3f * scale);
                float bob = Mathf.Abs(Mathf.Cos(walkPhase)) * bodyBob * move * walk + Mathf.Sin(swimPhase * 2f) * 0.015f * swim + Mathf.Sin(idleT * 2f) * 0.004f;
                tHips.position += up * ((bob - swimSink * swim) * scale) + up * (eat * 0.02f * scale);
            }

            // ---- 다리: 걷기 / 수영(물장구) / 공중 ----
            float walkL = airborne ? 25f : ws * legSwing * move;
            float swimL = Mathf.Sin(swimPhase) * paddleAngle;
            float swimR = Mathf.Sin(swimPhase + Mathf.PI) * paddleAngle;
            float legL = Mathf.Lerp(walkL, swimL + 20f, swim);
            float legR = Mathf.Lerp(airborne ? 25f : -walkL, swimR + 20f, swim);
            if (tThighL != null) Rotate(tThighL, right, legL);
            if (tThighR != null) Rotate(tThighR, right, legR);
            float footL = Mathf.Lerp(airborne ? 20f : -Mathf.Max(0, walkL) * 0.6f, -Mathf.Cos(swimPhase) * paddleAngle * 0.8f, swim);
            float footR = Mathf.Lerp(airborne ? 20f : -Mathf.Max(0, -walkL) * 0.6f, -Mathf.Cos(swimPhase + Mathf.PI) * paddleAngle * 0.8f, swim);
            if (tFootL != null) Rotate(tFootL, right, footL);
            if (tFootR != null) Rotate(tFootR, right, footR);

            // ---- 총 반동 스프링 (뒤로 확 젖혀졌다가 살짝 넘쳐서 돌아옴) ----
            gunKickVel += (-gunKick * gunKickStiffness - gunKickVel * gunKickDamping) * dt;
            gunKick = Mathf.Clamp(gunKick + gunKickVel * dt, -35f, 70f);
            gunSideVel += (-gunSide * gunKickStiffness - gunSideVel * gunKickDamping) * dt;
            gunSide = Mathf.Clamp(gunSide + gunSideVel * dt, -45f, 45f);

            // ---- 목: 숙이기 + 흔들기 + 먹기 + 출렁임 + 총 반동 ----
            int n = Mathf.Max(1, tNeck.Length);
            for (int i = 0; i < tNeck.Length; i++)
            {
                float w = (i + 1f) / n;
                float nw = (n - i) / (n * (n + 1) * 0.5f) * (1f - lookChestShare) * lookNeckShare; // 목 아랫부분일수록 많이
                float pitch = reach * reachNeckAngle / n - eat * eatNeckBack / n - shakeOff.y * shakeNeckSwing / n + lookPitch * nw + wob.x * w * 0.6f - ws * 4f * move * walk
                              - gunKick * (0.5f + w) / n // 총 반동: 목 윗부분일수록 더 젖혀짐
                              - drink * drinkNeckBack / n; // 술 마시기: 목을 뒤로 젖힘
                Rotate(tNeck[i], right, pitch);
                Rotate(tNeck[i], up, shakeOff.x * shakeNeckSwing / n + lookYaw * nw + gunSide * (0.5f + w) / n);
                Rotate(tNeck[i], fwd, wob.y * w * 0.6f - shakeOff.x * shakeNeckBend * (1.5f - w) / n + gunSide * 0.5f * w / n); // 총 반동: 옆으로 꺾이며 휘청
                // 배 관성: 목 전체가 합쳐서 rideWob 만큼 휨 (끝으로 갈수록 많이 → 채찍처럼)
                float rw = w * 2f / (n + 1f);
                Rotate(tNeck[i], right, rideWob.x * rw);
                Rotate(tNeck[i], fwd, rideWob.y * rw);
            }
            float headShare = (1f - lookChestShare) * (1f - lookNeckShare);
            if (tChest != null) { Rotate(tChest, up, lookYaw * lookChestShare); Rotate(tChest, right, lookPitch * lookChestShare); }
            if (tHead != null) { Rotate(tHead, up, lookYaw * headShare); Rotate(tHead, right, reach * reachHeadAngle - eat * 30f + wob.x * 0.3f + lookPitch * headShare - gunKick * 0.35f - drink * drinkHeadBack + gulp); }
            if (tHead != null && ride01 > 0f) { Rotate(tHead, right, rideWob.x * 0.35f); Rotate(tHead, fwd, rideWob.y * 0.35f); } // 머리가 한 번 더 휘청
            if (tBeak != null) Rotate(tBeak, right, -(reach * beakOpen + eat * 25f));

            // ---- 꼬리 ----
            if (tTail != null)
            {
                Rotate(tTail, right, -wob.x * 0.8f - swim * 10f);
                Rotate(tTail, up, ws * 10f * move * walk + Mathf.Sin(swimPhase) * 8f * swim + wob.y * 0.8f);
            }

            // ---- 날개: 공중이면 퍼덕, 물에서는 접고 살짝 흔들 ----
            flap = Mathf.MoveTowards(flap, airborne ? 1f : 0f, dt * 5f);
            float f = Mathf.Sin(idleT * flapSpeed) * flapAngle * flap + Mathf.Sin(swimPhase) * 6f * swim;
            // 펼침: 가만히 → 살짝 모음, 걸으면 → 살짝 벌림, 물 → 살짝 모음, 맞으면 → 쫙 벌림
            if (!hitSubscribed && stats != null) { stats.OnDamaged += OnHit; hitSubscribed = true; }
            wingHitTimer -= dt;
            // 맞으면 놀라서 날개가 용수철처럼 탁 펴지며 살짝 넘쳤다 돌아오고, 끝날 땐 천천히 접힘
            float hitTgt = wingHitTimer > 0f ? 1f : 0f;
            float kH = hitTgt > 0.5f ? 220f : 45f;
            float cH = 2f * Mathf.Sqrt(kH) * (hitTgt > 0.5f ? 0.45f : 0.95f);
            wingHitVel += ((hitTgt - wingHit) * kH - wingHitVel * cH) * dt;
            wingHit = Mathf.Clamp(wingHit + wingHitVel * dt, -0.1f, 1.25f);
            // 날개 중간·끝은 어깨보다 한 박자 늦게 따라 펴짐
            wingHitLag = Mathf.Lerp(wingHitLag, wingHit, 1f - Mathf.Exp(-9f * dt));
            // 펴진 동안 놀라서 파드득 떨기
            f += Mathf.Sin(idleT * 24f) * 9f * Mathf.Clamp01(wingHit) * (wingHitTimer > 0f ? 1f : 0.3f);
            float spreadTarget = Mathf.Lerp(-wingIdleFold, wingWalkSpread, move) * walk - wingSwimFold * swim;
            // 배가 빨라질수록 날개를 쫙 벌리고, 빠르면 바람에 파르르 떨림
            spreadTarget = Mathf.Lerp(spreadTarget, Mathf.Lerp(-wingIdleFold, rideWingSpread, rideSpeed01), ride01);
            f += Mathf.Sin(idleT * 22f) * rideWingFlutter * rideSpeed01 * ride01;
            wingSpread = Mathf.Lerp(wingSpread, spreadTarget, 1f - Mathf.Exp(-wingSpreadSpeed * dt));
            float spread = Mathf.Lerp(wingSpread, wingHitSpread, wingHit);
            float spreadLag = Mathf.Lerp(wingSpread, wingHitSpread, Mathf.Max(0f, wingHitLag));
            Wing(tWingL, fwd, -1f, f, spread, spreadLag);
            Wing(tWingR, fwd, 1f, f, spread, spreadLag);
        }

        void Wing(Transform[] bones, Vector3 fwd, float side, float flapA, float spread, float spreadLag)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                float lag = 1f + i * 0.5f;
                float a = flapA / bones.Length + wob.y * 0.2f * lag - wob.x * 0.15f * lag + side * rideWob.y * 0.25f * lag * ride01; // 꺾을 때 날개도 바깥으로 쏠림
                if (i == 0) a += spread;                       // 어깨: 펼침 각도
                else if (i == 1 && spreadLag > 0f) a += spreadLag * 0.3f; // 크게 벌릴 때 날개 중간도 한 박자 늦게 펴짐
                else if (i == 2 && spreadLag > 0f) a -= spreadLag * 0.08f; // 날개 끝은 살짝 처져서 자연스럽게
                Rotate(bones[i], fwd, side * a);
            }
        }

        static void Rotate(Transform t, Vector3 worldAxis, float angle)
        {
            if (Mathf.Abs(angle) < 0.001f) return;
            t.rotation = Quaternion.AngleAxis(angle, worldAxis) * t.rotation;
        }
    }
}
