using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// WASD 이동 (카메라 기준). 섬 밖에서는 수면(y=0)에 떠 있고, 날 수 없음. 보이지 않는 벽으로 이동 제한.
    [RequireComponent(typeof(CharacterController))]
    public class PelicanController : MonoBehaviour
    {
        PelicanInteractor holdInter;
        /// 생물(산 것·시체)을 물고 있으면: 물고 있는 몸이 벽에 박히지 않게, 몸 크기만큼 벽 앞에서 더 못 다가감 (벽을 따라 옆으로는 감)
        Vector3 HoldWallStop(Vector3 move)
        {
            if (holdInter == null) holdInter = GetComponent<PelicanInteractor>();
            if (holdInter == null || holdInter.beak == null) return move;
            Creature held = holdInter.heldCreature;
            if (held == null && holdInter.heldItem != null && !holdInter.heldItem.customHold) held = holdInter.heldItem.creature;
            if (held == null) return move;
            Vector3 h = new Vector3(move.x, 0f, move.z);
            float dist = h.magnitude * Time.deltaTime;
            if (dist < 1e-5f) return move;
            var box = held.GetComponent<BoxCollider>();
            float len = box != null ? Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)) * held.transform.lossyScale.x : 0.5f;
            float rad = Mathf.Clamp(len * 0.35f, 0.2f, 1f);
            Vector3 o = holdInter.beak.position;
            var sp = Spawner.I;
            if (sp != null) { float g = sp.GroundBelow(o, o.y + 0.3f); if (g > -50f) rad = Mathf.Min(rad, o.y - g - 0.05f); } // 바닥에 닿을 만큼 크면 바닥을 벽으로 착각하므로 줄임
            if (rad < 0.1f) return move;
            Vector3 d = h / h.magnitude;
            var hits = Physics.SphereCastAll(o, rad, d, dist + 0.05f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                var c = hit.collider;
                if (c == null || hit.distance <= 0f) continue; // 이미 겹쳐 있던 것은 무시
                if (PelicanRagdoll.IsOwnPart(c) || c is CharacterController) continue;
                if (c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<WorldItem>() != null) continue;
                var rb = c.attachedRigidbody; if (rb != null && !rb.isKinematic) continue;
                if (hit.normal.y > 0.6f) continue; // 완만한 바닥·비탈은 벽이 아님
                Vector3 n = hit.normal; n.y = 0f;
                if (n.sqrMagnitude < 1e-4f) continue;
                n.Normalize();
                float into = Vector3.Dot(h, -n);
                if (into > 0f) h += n * into; // 벽 쪽으로 가는 만큼만 없앰
            }
            move.x = h.x; move.z = h.z;
            return move;
        }

        public Transform cam;
        public float moveSpeed = 5f;
        [Range(0.1f, 2f)] public float landSpeedMult = 0.8f;
        public float turnSpeed = 10f;
        [Tooltip("Shift 누르고 있으면 이동 속도 배율 (땅 위에서만)")] public float runSpeedMult = 1.6f;

        /// 지금 달리는 중인지 (Shift + 이동 + 땅 위)
        public bool Running { get; private set; }
        [Tooltip("스페이스바 점프 힘 (크기에 따라 조금 커짐)")] public float jumpSpeed = 5f;
        [Tooltip("물에 떠 있을 때 발 기준으로 몸이 수면 아래로 잠기는 깊이 (크기 1 기준). 클수록 깊이 잠김")] public float swimDepth = 0.35f;

        /// 물에 떠 있을 때 이 오브젝트(발 위치)의 높이
        public float FloatY { get { return Sea.Level - swimDepth * (stats != null ? stats.size : 1f); } }

        // ---------- 보트 ----------
        /// 지금 타고 있는 보트 (없으면 null)
        public Boat ridingBoat;
        public bool RidingBoat { get { return ridingBoat != null; } }
        public bool Boating { get { return RidingBoat; } }

        public void EnterBoat(Boat b)
        {
            if (b == null) return;
            ridingBoat = b;
            b.rider = this;
            Teleport(b.SeatPosition, true);
            cc.enabled = false; // 타는 동안은 충돌 끔 (내릴 때 Teleport 가 다시 켬)
            transform.rotation = Quaternion.Euler(0f, b.transform.eulerAngles.y, 0f);
            if (GameManager.I != null) GameManager.I.Toast("배를 탔다!  [스페이스] 내리기");
        }

        /// 배에서 그냥 떨어져 나옴 (죽었을 때: 자리 이동 없이 배만 놓음 → 부활하면 섬에서 다시 시작)
        public void DropFromBoat()
        {
            if (ridingBoat == null) return;
            ridingBoat.rider = null; ridingBoat = null;
            if (cc != null) cc.enabled = true;
        }

        /// 보트에서 내림: 가까운 땅이 있으면 땅으로, 없으면 보트 옆 물로
        public void ExitBoat()
        {
            var b = ridingBoat;
            if (b == null) return;
            ridingBoat = null;
            b.rider = null;
            var sp = Spawner.I;
            Vector3 c = b.transform.position;
            Vector3 best = c + b.transform.right * 1.8f;
            bool land = false;
            float bestD = float.MaxValue;
            for (int i = 0; i < 16 && sp != null; i++)
            {
                float a = i * Mathf.PI / 8f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (float r = 1.5f; r <= 8f; r += 0.5f)
                {
                    Vector3 q = c + d * r;
                    float g = sp.GroundY(q);
                    if (g > Sea.Level + 0.2f) { if (r < bestD) { bestD = r; best = new Vector3(q.x, g + 0.3f, q.z); land = true; } break; }
                }
            }
            if (!land) best.y = Sea.Level;
            Teleport(best, true);
            if (GameManager.I != null) GameManager.I.Toast(land ? "보트에서 내렸다" : "보트에서 뛰어내렸다 (헤엄)");
        }

        public bool InWater { get; private set; }

        /// 그물을 타고 오르는 중 (해적선 PirateShip 이 몸을 직접 옮김 → 여기선 아무것도 안 함)
        [System.NonSerialized] public bool climbing;

        // ---------- 날기 모드 (테스트용, F3) ----------
        [Header("날기 모드 (F3)")]
        [Tooltip("켜면 중력 없이 자유롭게 날아다님: WASD 이동, 스페이스 위, 왼쪽 Ctrl 아래, Shift 빠르게")] public bool flyMode;
        public float flySpeed = 25f;
        [Tooltip("Shift 누르면 속도 배율")] public float flyBoost = 3f;

        CharacterController cc;
        PelicanStats stats;
        float vy;
        float lastVy, lastSplashT = -10f; // 물에 떨어질 때 속도 (물보라 크기)
        float noSplashUntil = 1f; // 시작·스폰·순간이동 직후엔 물보라 안 냄
        WaterWake swimWake;
        bool onWater;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            stats = GetComponent<PelicanStats>();
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
        }

        void Update()
        {
            var sp = Spawner.I;
            float islandR = sp != null ? sp.islandRadius : 12f;
            float boundary = sp != null ? sp.boundaryRadius : 45f;
            Vector3 pos = transform.position;
            bool wasInWater = InWater;
            InWater = pos.y < FloatY + 0.08f; // 해수면(y=0) 근처에 떠 있으면 물
            // 물에 들어가는 순간 물보라 (높은 데서 떨어질수록 크게) + 헤엄칠 때 뒤에 물살
            float bodyS = stats != null ? stats.size : 1f;
            // 떨어지는 중이면 물에 닿기 직전에 미리 터뜨림 (닿고 나서 터지면 물기둥이 한 박자 늦게 솟아 보임)
            if (!InWater && ridingBoat == null && !flyMode && vy < -4f && pos.y + vy * 0.1f < FloatY && Time.time - lastSplashT > 0.5f && Time.time > noSplashUntil
                && (Spawner.I == null || Spawner.I.GroundY(pos) < Sea.Level - 0.3f))
            {
                lastSplashT = Time.time;
                WaterFX.Big(pos, Mathf.Clamp(-vy / 14f, 0.45f, 1.3f) * Mathf.Sqrt(bodyS));
            }
            if (InWater && !wasInWater && ridingBoat == null && !flyMode && Time.time - lastSplashT > 0.5f && Time.time > noSplashUntil)
            {
                lastSplashT = Time.time;
                float fall = Mathf.Max(0f, -lastVy);
                if (fall > 4f) WaterFX.Big(pos, Mathf.Clamp(fall / 14f, 0.45f, 1.3f) * Mathf.Sqrt(bodyS));
                else WaterFX.Small(pos, 1.6f * Mathf.Sqrt(bodyS));
            }
            if (swimWake == null && Time.time > 0.5f) { swimWake = WaterFX.AttachWake(transform, Vector3.back * 0.5f, 0.35f * Mathf.Sqrt(bodyS), 5f); if (swimWake != null) { swimWake.amount = 0.2f; var rp = swimWake.transform.Find("Ripple"); if (rp != null) rp.gameObject.SetActive(false); } } // 헤엄 물살: 동그란 물결 없이 물 튀는 것만, 배보다 훨씬 약하게
            if (swimWake != null) { swimWake.active = InWater && ridingBoat == null && !flyMode; swimWake.scale = 0.55f * Mathf.Sqrt(bodyS); }

            Vector2 input = Vector2.zero;
            bool jump = false;
            bool run = false;
            var gm = GameManager.I;
            var k = Keyboard.current;
            var rag = GetComponent<PelicanRagdoll>();
            bool down = (rag != null && rag.IsDown) || Drunk.PassedOut; // 술에 취해 쓰러져 있어도 못 움직임
            if (k != null && (gm == null || !gm.inputBlocked) && !down)
            {
                if (k.wKey.isPressed) input.y += 1;
                if (k.sKey.isPressed) input.y -= 1;
                if (k.dKey.isPressed) input.x += 1;
                if (k.aKey.isPressed) input.x -= 1;
                if (k.spaceKey.wasPressedThisFrame) jump = true;
                if (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed) run = true;
            }

            Vector3 f = cam != null ? cam.forward : Vector3.forward; f.y = 0; f.Normalize();
            Vector3 r = cam != null ? cam.right : Vector3.right; r.y = 0; r.Normalize();
            Vector3 dir = f * input.y + r * input.x;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            dir = Drunk.Steer(dir); // 술 취하면 걷는 방향이 휘청

            // 보트 타는 중: 보트만 움직이고 펠리컨은 자리에 앉아 있음
            if (ridingBoat != null)
            {
                ridingBoat.DriveInput(input.y, input.x, run, Time.deltaTime); // 배그처럼: W·S 앞뒤, A·D 방향, Shift 부스트 (카메라와 상관없이 배 기준)
                InWater = false; Running = false; vy = 0f; onWater = false;
                // 배 위에선 충돌을 끄고 자리에 딱 고정 (배 충돌체에 밀려 튕기지 않게), 배가 보는 방향 그대로
                if (cc.enabled) cc.enabled = false;
                transform.SetPositionAndRotation(ridingBoat.SeatPosition, ridingBoat.RiderRotation); // 몸은 배 기울기를 따라 쏠림
                return;
            }

            // 그물 타는 중: 해적선이 몸을 옮김
            if (climbing) { InWater = false; Running = false; vy = 0f; onWater = false; if (swimWake != null) swimWake.active = false; return; }

            // 날기 모드: 중력·수면·보이지 않는 벽 없이 자유 비행
            if (flyMode)
            {
                InWater = false; Running = false; vy = 0f; onWater = false;
                bool blockedIn = gm != null && gm.inputBlocked;
                Vector3 fv = dir;
                if (k != null && !blockedIn)
                {
                    if (k.spaceKey.isPressed) fv.y += 1f;
                    if (k.leftCtrlKey.isPressed) fv.y -= 1f;
                }
                float fs = flySpeed * (run ? flyBoost : 1f);
                cc.Move(fv * fs * Time.deltaTime);
                if (dir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
                return;
            }

            float size = stats != null ? stats.size : 1f;
            Running = run && !InWater && dir.sqrMagnitude > 0.01f;
            float speed = moveSpeed * Mathf.Sqrt(size) * (InWater ? 1f : landSpeedMult) * (Running ? runSpeedMult : 1f);

            if (cc.isGrounded && vy < 0) vy = -1f;
            vy += Physics.gravity.y * Time.deltaTime;
            if (jump && (cc.isGrounded || onWater)) vy = jumpSpeed * Mathf.Sqrt(size);
            Vector3 move = dir * speed;
            move.y = vy;
            move = HoldWallStop(move); // 생물을 물고 있으면 그 크기만큼 벽 앞에서 멈춤
            cc.Move(move * Time.deltaTime);

            // 수면 & 보이지 않는 벽
            Vector3 p = transform.position;
            bool changed = false;
            onWater = false;
            lastVy = vy;
            if (p.y < FloatY) { p.y = FloatY; vy = 0f; changed = true; onWater = true; }
            var h = new Vector2(p.x, p.z);
            if (h.magnitude > boundary) { h = h.normalized * boundary; p.x = h.x; p.z = h.y; changed = true; }
            if (changed) Teleport(p, false);

            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
        }

        public void Teleport(Vector3 p, bool resetVelocity = true)
        {
            if (resetVelocity) noSplashUntil = Time.time + 0.5f; // 스폰·부활·순간이동으로 물에 들어간 건 물보라 없음
            cc.enabled = false;
            transform.position = p;
            cc.enabled = true;
            if (resetVelocity) vy = 0f;
        }
    }
}
