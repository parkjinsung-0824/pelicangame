using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 보트: 상점에서 사면 인벤토리에 들어옴 → 꺼내서 [E](또는 Q)로 앞쪽 물에 놓음, 빈 배 옆에서 빈 칸 [1~9]를 누르면 다시 인벤토리로.
    /// 자리는 배 프리팹 안의 BoatSeat 표시 위치 (직접 옮겨서 정함)
    /// E로 타고 내림. 처음 탄 펠리컨이 운전자(0번 자리, 앞쪽/핸들 앞)
    /// 파도 따라 출렁임 + 빨리 달리면 뱃머리가 들리고 통통 튐 + 꺾을 때 크게 기울었다가 출렁이며 돌아옴 (뒤집힐 듯 말 듯) + 꺾을 때 속도 줄어듦
    public class Boat : Interactable
    {
        public static Boat I { get; private set; }
        [Tooltip("이 배의 상점 데이터 (인벤토리로 회수할 때 씀)")] public ShopItemData data;
        [Tooltip("운전석 (보트 기준, 물 높이 = y 0)")] public Vector3 seat = new Vector3(0f, 0.25f, -0.2f);
        [Tooltip("몇 인승 (멀티 최대 4명)")] public int seatCount = 1;
        [Tooltip("모든 자리 (멀티용, 0번 = 운전석)")] public Vector3[] seatPositions;
        [Tooltip("가속 (m/s²)")] public float accel = 10f;
        [Tooltip("방향 전환 속도")] public float turnSpeed = 2.5f;
        [Tooltip("이 배의 속도 (m/s). 0이면 기본 보트 속도")] public float speed;
        [Tooltip("크게 꺾을 때 줄어드는 속도 비율 (0.5 = 90도 이상 꺾으면 절반)")] [Range(0f, 0.9f)] public float turnSlowdown = 0.5f;
        [Tooltip("화면에 뜨는 이름")] public string boatName = "배";

        [Header("출렁임 (파도)")]
        [Tooltip("위아래 들썩임 (m)")] public float waveHeave = 0.07f;
        [Tooltip("앞뒤 끄덕임 (도)")] public float wavePitch = 3f;
        [Tooltip("좌우 흔들림 (도)")] public float waveRoll = 4f;
        [Tooltip("최고 속도일 때 뱃머리 들림 (도)")] public float bowRise = 5f;
        [Tooltip("빨리 달릴 때 물결에 통통 튀는 세기")] public float chop = 1f;

        [Header("꺾을 때 기울기 (뒤집힐 듯 말 듯)")]
        [Tooltip("꺾을 때 기울어지는 최대 각도 (도)")] public float bankAngle = 30f;
        [Tooltip("기울기 세기 (회전 속도 1도/초당 몇 도)")] public float bankPerYawRate = 0.35f;
        [Tooltip("기울기 스프링 힘 (클수록 빨리 기울고 빨리 돌아옴)")] public float bankSpring = 22f;
        [Tooltip("기울기 감쇠 (작을수록 오래 출렁임)")] public float bankDamping = 3.2f;

        [Header("운전 (배그처럼: W 앞으로, S 브레이크/뒤로, A·D 방향, Shift 부스트)")]
        [Tooltip("A·D 로 도는 최대 속도 (도/초)")] public float steerRate = 65f;
        [Tooltip("멈춰 있을 때도 도는 비율 (0 = 멈추면 안 돎)")] [Range(0f, 1f)] public float steerAtStop = 0.25f;
        [Tooltip("뒤로 가는 최고 속도 비율")] [Range(0.1f, 1f)] public float reverseSpeed = 0.35f;
        [Tooltip("Shift 부스트 속도 배율")] public float boostMult = 1.3f;
        [Tooltip("옆으로 미끄러지는 정도 (작을수록 많이 미끄러짐)")] public float grip = 2.2f;
        [Tooltip("손 떼면 저절로 느려지는 정도 (최고 속도 대비 초당 비율)")] public float coastDrag = 0.25f;

        [Header("탄 펠리컨 몸 쏠림")]
        [Tooltip("배 기울기보다 몸이 더 기우는 배율")] public float riderLeanMult = 1.3f;
        [Tooltip("출발·멈출 때 몸이 앞뒤로 쏠리는 세기 (가속 1m/s² 당 도)")] public float riderLurch = 1.2f;
        [Tooltip("몸 쏠림 스프링 힘")] public float riderSpring = 35f;
        [Tooltip("몸 쏠림 감쇠 (작을수록 오래 출렁임)")] public float riderDamping = 5f;

        [Header("프로펠러")]
        [Tooltip("최고 속도일 때 프로펠러 회전 (도/초)")] public float propSpin = 2400f;
        [Tooltip("타고 있으면 멈춰 있어도 도는 속도 (도/초)")] public float propIdle = 300f;

        public PelicanController rider;
        Vector3 vel;
        float yaw, yawRate, pitchS, roll, rollVel, propAngleSpeed;
        float fwdAccel, lastFwd, rRoll, rRollVel, rPitch, rPitchVel;

        /// 탄 펠리컨 몸 방향: 배 기울기를 따라 (조금 더 크게, 한 박자 늦게 출렁이며) 기울고, 출발·멈출 때 앞뒤로 쏠림
        public Quaternion RiderRotation { get { return Quaternion.Euler(rPitch, yaw, rRoll); } }
        /// 배 속도 (월드, 수평) — 탄 펠리컨 목·날개 관성에 씀
        public Vector3 Velocity { get { return vel; } }
        /// 도는 빠르기 (도/초, + = 오른쪽)
        public float YawRate { get { return yawRate; } }
        /// 최고 속도 대비 지금 속도 (0~1)
        public float Speed01 { get { return Mathf.Clamp01(new Vector2(vel.x, vel.z).magnitude / Mathf.Max(1f, MaxSpeed)); } }
        readonly List<Transform> props = new List<Transform>();

        protected override void OnEnable() { base.OnEnable(); I = this; yaw = transform.eulerAngles.y; }

        void Start()
        {
            FindProps();
            // 달릴 때 배 뒤에 물살 (배 길이에 맞춰 뒤쪽 끝)
            var bc = GetComponent<Collider>();
            float half = 1.5f, width = 1.2f;
            if (bc != null)
            {
                var lb = transform.InverseTransformVector(bc.bounds.size);
                half = Mathf.Abs(lb.z) * 0.5f; width = Mathf.Abs(lb.x);
            }
            sweepHalfLen = half; sweepHalfWid = width * 0.5f;
            WaterFX.AttachWake(transform, new Vector3(0f, 0f, -half), Mathf.Clamp(width * 0.7f, 0.6f, 2.5f), Mathf.Max(3f, MaxSpeed * 0.4f));
        }

        void FindProps()
        {
            props.Clear();
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Propeller")) props.Add(t);
        }

        public override string Prompt { get { return rider == null ? "[E] Board" : ""; } }

        public override void Interact(PelicanInteractor who)
        {
            if (rider != null || who == null) return;
            var c = who.GetComponent<PelicanController>();
            if (c != null) c.EnterBoat(this);
        }

        public Vector3 SeatPosition { get { return transform.TransformPoint(seat); } }

        /// i번 자리 (월드). 자리가 없으면 운전석
        public Vector3 SeatAt(int i)
        {
            if (seatPositions != null && i >= 0 && i < seatPositions.Length) return transform.TransformPoint(seatPositions[i]);
            return SeatPosition;
        }

        float MaxSpeed { get { var gm = GameManager.I; return speed > 0f ? speed : (gm != null ? gm.balance.boatSpeed : 15f); } }

        /// 운전자가 매 프레임 호출 (배그 방식, 배 기준): throttle W=+1 S=-1, steer D=+1 A=-1, boost = Shift
        /// 카메라는 마우스로 자유롭게 돌려도 배 방향은 A·D 로만 바뀜
        public void DriveInput(float throttle, float steer, bool boost, float dt)
        {
            float max = MaxSpeed;
            // 뱃머리 방향으로 돌고 (빠를수록 잘 돎, 뒤로 갈 땐 반대로)
            float fwdNow = Vector3.Dot(vel, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            float steerEff = Mathf.Lerp(steerAtStop, 1f, Mathf.Clamp01(Mathf.Abs(fwdNow) / (max * 0.4f)));
            float dirSign = fwdNow < -0.3f ? -1f : 1f;
            float wantRate = steer * steerRate * steerEff * dirSign;
            yawRate = Mathf.Lerp(yawRate, wantRate, 1f - Mathf.Exp(-5f * dt));
            yaw += yawRate * dt;

            // 속도를 새 뱃머리 방향(앞)과 옆으로 나눔: 옆 속도는 서서히 사라짐 → 꺾을 때 옆으로 미끄러지며 느려짐
            Vector3 fwdDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float fwd = Vector3.Dot(vel, fwdDir);
            Vector3 side = vel - fwdDir * fwd; side.y = 0f;
            side *= Mathf.Exp(-grip * dt);

            float top = max * (boost && throttle > 0f ? boostMult : 1f);
            float turning = Mathf.Abs(steer) * Mathf.Clamp01(Mathf.Abs(fwd) / max);
            float rate;
            float target;
            if (throttle > 0.01f)
            {
                target = top * throttle * (1f - turnSlowdown * turning); // 꺾으면서 가면 덜 빨라짐
                rate = Mathf.Max(accel, top * 0.7f);
                if (fwd > target) rate = max * coastDrag + max * turnSlowdown * turning; // 꺾을 때 서서히 줄어듦
            }
            else if (throttle < -0.01f)
            {
                if (fwd > 0.5f) { target = 0f; rate = Mathf.Max(accel, max * 0.7f) * 1.5f; } // 브레이크
                else { target = -max * reverseSpeed * -throttle; rate = Mathf.Max(accel * 0.6f, max * 0.3f); } // 뒤로
            }
            else { target = 0f; rate = Mathf.Max(1.5f, max * coastDrag); } // 손 떼면 물 저항으로 서서히 멈춤
            fwd = Mathf.MoveTowards(fwd, target, rate * dt);
            vel = fwdDir * fwd + side;

            Vector3 next = transform.position + vel * dt;
            // 땅에 부딪히면 멈춤
            var sp = Spawner.I;
            Vector3 front = next + (vel.sqrMagnitude > 0.01f ? vel.normalized * 1.3f : Vector3.zero);
            if (sp != null && sp.GroundY(front) > Sea.Level - 0.3f) { vel = Vector3.zero; next = transform.position; }
            next = SweepBlock(transform.position, next); // 바위·벽에 부딪히면 그 앞에서 멈춤
            Float(next, max, dt);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            SpinProps(dt);
            if (rider != null) return;
            vel = Vector3.MoveTowards(vel, Vector3.zero, accel * dt);
            yawRate = Mathf.Lerp(yawRate, 0f, 1f - Mathf.Exp(-4f * dt));
            yaw += yawRate * dt;
            Float(SweepBlock(transform.position, transform.position + vel * dt), MaxSpeed, dt);
        }

        float sweepHalfLen = 1.5f, sweepHalfWid = 0.6f;

        /// 배가 움직이는 길에 바위·벽·건물 등이 있으면 그 앞에서 멈춤 (빠르게 달려도 뚫고 들어가지 않게)
        Vector3 SweepBlock(Vector3 from, Vector3 to)
        {
            Vector3 move = to - from; move.y = 0f;
            float dist = move.magnitude;
            if (dist < 1e-4f) return to;
            Vector3 dir = move / dist;
            Vector3 center = new Vector3(from.x, Sea.Level + 0.6f, from.z); // 물 위 배 몸통 높이 (바다 바닥·수면은 안 걸림)
            Vector3 ext = new Vector3(sweepHalfWid * 0.9f, 0.35f, sweepHalfLen * 0.9f);
            float best = float.MaxValue;
            foreach (var h in Physics.BoxCastAll(center, ext, dir, Quaternion.Euler(0f, yaw, 0f), dist + 0.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance <= 0f) continue; // 이미 겹쳐 있는 건 무시 (끼었을 때 빠져나갈 수 있게)
                if (h.collider.transform.IsChildOf(transform) || PelicanRagdoll.IsOwnPart(h.collider)) continue;
                if (h.collider.GetComponentInParent<PelicanController>() != null || h.collider.GetComponentInParent<Creature>() != null || h.collider.GetComponentInParent<WorldItem>() != null) continue;
                if (h.distance < best) best = h.distance;
            }
            if (best == float.MaxValue) return to;
            vel = Vector3.zero;
            float go = Mathf.Max(0f, best - 0.2f);
            return new Vector3(from.x + dir.x * go, to.y, from.z + dir.z * go);
        }

        void SpinProps(float dt)
        {
            if (props.Count == 0) return;
            float sp01 = Mathf.Clamp01(new Vector2(vel.x, vel.z).magnitude / Mathf.Max(1f, MaxSpeed));
            float want = rider != null ? Mathf.Lerp(propIdle, propSpin, sp01) : propSpin * sp01;
            propAngleSpeed = Mathf.Lerp(propAngleSpeed, want, 1f - Mathf.Exp(-3f * dt));
            foreach (var p in props) if (p != null) p.Rotate(transform.forward, propAngleSpeed * dt, Space.World); // 프로펠러 축 = 배 앞뒤 방향
        }

        /// 파도 위에 띄우기: 위치마다 박자가 다른 물결 + 속도에 따른 뱃머리 들림·통통 튐 + 꺾을 때 스프링처럼 크게 기울었다 돌아옴
        void Float(Vector3 p, float maxSpd, float dt)
        {
            float t = Time.time;
            float sp01 = Mathf.Clamp01(new Vector2(vel.x, vel.z).magnitude / Mathf.Max(1f, maxSpd));
            float px = p.x * 0.13f, pz = p.z * 0.13f;
            float heave = waveHeave * (Mathf.Sin(t * 1.6f + px) * 0.6f + Mathf.Sin(t * 2.4f + pz * 1.3f) * 0.4f)
                        + chop * sp01 * 0.05f * Mathf.Sin(t * 8f + px) + sp01 * 0.05f;
            float pitch = wavePitch * (Mathf.Sin(t * 1.3f + pz) * 0.7f + Mathf.Sin(t * 2.9f + px) * 0.3f)
                        - bowRise * sp01 + chop * 1.5f * sp01 * Mathf.Sin(t * 9f + pz);
            float waveR = waveRoll * (Mathf.Sin(t * 1.1f + px * 1.2f) * 0.7f + Mathf.Sin(t * 2.1f + pz) * 0.3f) * (1f - 0.5f * sp01);
            // 꺾을 때: 도는 쪽(안쪽)으로 크게 기울고 (왼쪽으로 돌면 왼쪽으로, 빠를수록 더), 스프링이라 넘칠 듯 출렁이다가 돌아옴
            // (Z 회전 + = 왼쪽으로 기움, yawRate + = 오른쪽으로 돎 → 부호 반대)
            float bankTarget = Mathf.Clamp(-yawRate * bankPerYawRate * Mathf.Lerp(0.4f, 1.2f, sp01), -bankAngle, bankAngle);
            float target = waveR + bankTarget;
            rollVel += (target - roll) * bankSpring * dt;
            rollVel -= rollVel * bankDamping * dt;
            roll += rollVel * dt;
            roll = Mathf.Clamp(roll, -bankAngle * 1.25f, bankAngle * 1.25f);
            pitchS = Mathf.Lerp(pitchS, pitch, 1f - Mathf.Exp(-4f * dt));
            p.y = Sea.Level + heave;
            transform.SetPositionAndRotation(p, Quaternion.Euler(pitchS, yaw, roll));

            // 탄 펠리컨 몸: 배가 기우는 쪽으로 더 크게 쏠리고 (한 박자 늦게 출렁), 출발하면 뒤로·멈추면 앞으로 쏠림
            float fwdSpd = Vector3.Dot(vel, transform.forward);
            float a = (fwdSpd - lastFwd) / Mathf.Max(dt, 1e-4f); lastFwd = fwdSpd;
            fwdAccel = Mathf.Lerp(fwdAccel, a, 1f - Mathf.Exp(-6f * dt));
            float rollT = roll * riderLeanMult;
            float pitchT = pitchS * riderLeanMult - Mathf.Clamp(fwdAccel * riderLurch, -12f, 12f);
            rRollVel += ((rollT - rRoll) * riderSpring - rRollVel * riderDamping) * dt; rRoll += rRollVel * dt;
            rPitchVel += ((pitchT - rPitch) * riderSpring - rPitchVel * riderDamping) * dt; rPitch += rPitchVel * dt;
            rRoll = Mathf.Clamp(rRoll, -50f, 50f); rPitch = Mathf.Clamp(rPitch, -25f, 25f);
        }

        /// 집 섬 한쪽 물가 (상인 배 반대편부터 찾음)
        public static Vector3 HomeDockPosition()
        {
            var sp = Spawner.I;
            float[] angles = { 180f, 150f, 210f, 120f, 240f, 90f, 270f, 60f, 300f };
            foreach (var a in angles)
            {
                Vector3 d = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                for (float r = 15f; r < 90f; r += 1f)
                {
                    Vector3 p = d * r;
                    if (sp == null || sp.GroundY(p) < Sea.Level - 1.2f) return d * (r + 2.5f) + Vector3.up * Sea.Level;
                }
            }
            return new Vector3(-45f, Sea.Level, 0f);
        }

        /// 집 섬 둘레 물가 아무 데나
        public static Vector3 RandomHomeShore()
        {
            var sp = Spawner.I;
            for (int k = 0; k < 24; k++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (float r = 15f; r < 90f; r += 1f)
                {
                    Vector3 p = d * r;
                    if (sp == null || sp.GroundY(p) < Sea.Level - 1.2f)
                    {
                        Vector3 q = d * (r + 3f);
                        if (sp == null || sp.GroundY(q) < Sea.Level - 1.2f) return q + Vector3.up * Sea.Level;
                        break;
                    }
                }
            }
            return HomeDockPosition();
        }

        // ---------- 인벤토리용 작은 배 ----------

        /// 인벤토리에 넣을 배 (실제 배 크기 그대로)
        public static WorldItem CreateItem(ShopItemData d, Vector3 pos)
        {
            var go = new GameObject(d.displayName);
            go.transform.position = pos;
            Vector3 size = new Vector3(1.4f, 0.5f, 3f);
            if (d.prefab != null)
            {
                var holder = new GameObject("Visual");
                holder.transform.SetParent(go.transform, false);
                holder.transform.localScale = d.modelScale; // 탈 때와 같은 크기
                var vis = Instantiate(d.prefab, holder.transform);
                Placeholder.StripColliders(vis);
                foreach (var st in vis.GetComponentsInChildren<BoatSeat>(true)) Destroy(st);
                var rs = vis.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    holder.transform.position -= bb.center - go.transform.position; // 가운데 맞춤
                    size = bb.size;
                }
            }
            else Placeholder.ItemVisual(ItemKind.Boat, go.transform);
            var w = WorldItem.Setup(go, ItemKind.Boat, size);
            w.shopData = d;
            return w;
        }

        /// 작은 배를 물 위 진짜 배로: 펠리컨 앞쪽(dir)으로 물을 찾아 놓음. 놓을 물이 없으면 null
        public static Boat PlaceFromItem(WorldItem item, Vector3 from, Vector3 dir)
        {
            if (item == null || item.shopData == null) return null;
            var sp = Spawner.I;
            dir.y = 0f; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward; dir.Normalize();
            float half = 3f;
            if (item.shopData.prefab != null) { var rs = item.shopData.prefab.GetComponentsInChildren<Renderer>(); if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); half = Mathf.Max(b.size.x, b.size.z) * Mathf.Max(item.shopData.modelScale.x, item.shopData.modelScale.z) * 0.5f; } }
            for (float r = 2f; r <= 18f; r += 0.5f)
            {
                Vector3 c = from + dir * (r + half);
                bool water = true;
                foreach (var o in new[] { Vector3.zero, dir * half, -dir * half * 0.8f })
                    if (sp != null && sp.GroundY(c + o) > Sea.Level - 0.8f) { water = false; break; }
                if (!water) continue;
                c.y = Sea.Level;
                var boat = Create(c, Quaternion.LookRotation(dir), item.shopData);
                WaterFX.Big(c, Mathf.Clamp(half * 0.35f, 0.4f, 1.2f)); // 물에 풍덩
                Destroy(item.gameObject);
                return boat;
            }
            return null;
        }

        /// 빈 배를 다시 작은 배(인벤토리용)로
        public WorldItem ToItem()
        {
            if (rider != null || data == null) return null;
            var w = CreateItem(data, transform.position + Vector3.up * 0.5f);
            Destroy(gameObject);
            return w;
        }

        /// 상점에서 산 배 만들기: 종류(나무배·제트스키·요트)에 따라 속도와 모양이 다름. prefab 이 있으면 그 모델, 없으면 임시 모델
        public static Boat Create(Vector3 pos, Quaternion rot, ShopItemData d)
        {
            if (d == null) return Create(pos, rot);
            Boat boat;
            if (d.prefab != null)
            {
                var go = new GameObject(d.displayName);
                go.transform.SetPositionAndRotation(pos, Quaternion.identity);
                // 크기 조절용 빈 오브젝트 (x 폭, y 높이, z 길이) 안에 모델을 원래 회전 그대로 넣음
                var vis = new GameObject("Visual");
                vis.transform.SetParent(go.transform, false);
                vis.transform.localScale = d.modelScale; // 배마다 크기 (요트 크게, 제트스키 짧게)
                var model = Instantiate(d.prefab, vis.transform);
                model.transform.localPosition = Vector3.zero;
                foreach (var c in vis.GetComponentsInChildren<Collider>()) c.enabled = false; // 모델 자체 충돌은 끔 (타는 펠리컨과 부딪히지 않게)
                var rs = vis.GetComponentsInChildren<Renderer>();
                var col = go.AddComponent<BoxCollider>();
                if (rs.Length > 0)
                {
                    var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    // 배 바닥이 물 아래 draft 만큼 잠기게
                    float bottom = bb.min.y - go.transform.position.y;
                    vis.transform.localPosition = Vector3.up * (-bottom - d.draft);
                    bb.center += Vector3.up * (-bottom - d.draft);
                    col.center = go.transform.InverseTransformPoint(bb.center);
                    col.size = new Vector3(bb.size.x, Mathf.Min(bb.size.y, 0.4f), bb.size.z);
                    col.center = new Vector3(col.center.x, Mathf.Max(0.05f, col.center.y - bb.size.y * 0.3f), col.center.z);
                }
                // 프리팹 안에 BoatSeat 표시가 있으면 그 위치를 자리로 씀 (번호 순서, 0 = 운전석)
                var marks = new List<BoatSeat>(vis.GetComponentsInChildren<BoatSeat>(true));
                marks.Sort((a, b) => a.index.CompareTo(b.index));
                Vector3[] markSeats = null;
                if (marks.Count > 0)
                {
                    markSeats = new Vector3[marks.Count];
                    for (int i = 0; i < marks.Count; i++) markSeats[i] = go.transform.InverseTransformPoint(marks[i].transform.position);
                }
                go.transform.rotation = rot;
                boat = go.AddComponent<Boat>();
                boat.range = Mathf.Max(3.5f, col.size.z * 0.6f);
                if (markSeats != null) { boat.seatPositions = markSeats; boat.seat = markSeats[0]; boat.seatCount = markSeats.Length; }
            }
            else if (d.boatStyle <= 0) boat = Create(pos, rot);
            else
            {
                var go = new GameObject(d.displayName);
                go.transform.SetPositionAndRotation(pos, rot);
                var t = go.transform;
                var white = new Color(0.95f, 0.95f, 0.93f); var blue = new Color(0.15f, 0.35f, 0.7f); var glass = new Color(0.55f, 0.8f, 0.95f);
                bool yacht = d.boatStyle >= 2;
                float w = yacht ? 2.2f : 1.7f, len = yacht ? 5.6f : 3.6f;
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.1f, 0f), new Vector3(w, 0.3f, len), white);
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.02f, 0f), new Vector3(w + 0.04f, 0.12f, len + 0.04f), blue);
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(w * 0.5f, 0.4f, 0f), new Vector3(0.1f, 0.4f, len), white);
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(-w * 0.5f, 0.4f, 0f), new Vector3(0.1f, 0.4f, len), white);
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.4f, -len * 0.5f), new Vector3(w, 0.4f, 0.1f), white);
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.35f, len * 0.5f + 0.25f), new Vector3(w * 0.7f, 0.5f, w * 0.7f), white, new Vector3(0f, 45f, 0f)); // 뱃머리
                Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.75f, len * 0.18f), new Vector3(w * 0.8f, 0.5f, 0.08f), glass, new Vector3(-20f, 0f, 0f)); // 앞유리
                if (yacht)
                {
                    Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.65f, len * 0.22f + 0.7f), new Vector3(w * 0.75f, 0.7f, 1.6f), white); // 선실
                    Placeholder.Part(PrimitiveType.Cylinder, t, new Vector3(0f, 2.6f, -0.3f), new Vector3(0.1f, 2.4f, 0.1f), new Color(0.75f, 0.75f, 0.78f)); // 돛대
                    Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 2.7f, -1.2f), new Vector3(0.04f, 3.6f, 1.7f), new Color(1f, 0.97f, 0.88f)); // 돛
                }
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.15f, 0f); col.size = new Vector3(w, 0.3f, len);
                boat = go.AddComponent<Boat>();
                boat.seat = new Vector3(0f, 0.3f, yacht ? -1.4f : -0.6f);
                boat.range = yacht ? 5f : 4f;
            }
            boat.data = d;
            boat.speed = d.boatSpeed; boat.boatName = d.displayName; boat.gameObject.name = d.displayName;
            bool fromMarks = boat.seatPositions != null && boat.seatPositions.Length > 0;
            if (!fromMarks) boat.seatCount = Mathf.Clamp(d.seats, 1, 4);
            if (!fromMarks && d.seatPositions != null && d.seatPositions.Length > 0)
            {
                // 자리는 크기 1 기준으로 저장돼 있음 → 모델 크기만큼 늘리고, 높이는 배 바닥 기준으로 늘림
                var k = d.prefab != null ? d.modelScale : Vector3.one;
                boat.seatPositions = new Vector3[d.seatPositions.Length];
                for (int i = 0; i < d.seatPositions.Length; i++)
                {
                    var v = d.seatPositions[i];
                    boat.seatPositions[i] = new Vector3(v.x * k.x, (v.y + d.draft) * k.y - d.draft, v.z * k.z);
                }
                boat.seat = boat.seatPositions[0]; // 0번 = 운전석
            }
            boat.bowRise = 3f + d.boatSpeed * 0.1f; // 빠른 배일수록 뱃머리가 더 들림
            boat.chop = Mathf.Clamp(d.boatSpeed / 25f, 0.5f, 1.6f);
            if (boat.range < 3.5f) boat.range = 3.5f;
            boat.yaw = boat.transform.eulerAngles.y;
            boat.FindProps();
            return boat;
        }

        /// 보트 만들기 (임시 모델 — 에셋 교체 예정)
        public static Boat Create(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("보트");
            go.transform.SetPositionAndRotation(pos, rot);
            var wood = new Color(0.55f, 0.36f, 0.2f);
            var dark = new Color(0.38f, 0.24f, 0.13f);
            var t = go.transform;
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.05f, 0f), new Vector3(1.4f, 0.15f, 2.8f), wood);
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0.7f, 0.25f, 0f), new Vector3(0.12f, 0.4f, 2.8f), dark);
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(-0.7f, 0.25f, 0f), new Vector3(0.12f, 0.4f, 2.8f), dark);
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.25f, -1.4f), new Vector3(1.5f, 0.4f, 0.12f), dark);
            Placeholder.Part(PrimitiveType.Cube, t, new Vector3(0f, 0.25f, 1.45f), new Vector3(0.9f, 0.4f, 0.4f), dark, new Vector3(0f, 45f, 0f));
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.1f, 0f);
            col.size = new Vector3(1.4f, 0.2f, 2.8f);
            var b = go.AddComponent<Boat>();
            b.range = 3.5f;
            return b;
        }
    }
}
