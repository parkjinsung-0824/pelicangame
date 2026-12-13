using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 3인칭 카메라. 마우스를 움직이면 회전.
    /// 생물을 잡고 흔드는 동안은 마우스가 흔들기에 쓰이므로 회전하지 않음.
    /// 스나이퍼를 들고 우클릭하면 줌 (우클릭 다른 용도는 미정).
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 6f;
        public float focusHeight = 1.2f;
        public float sensitivity = 0.12f;
        public float minPitch = -80f, maxPitch = 85f; // 하늘(독수리)도 올려다볼 수 있게
        public float normalFov = 60f, sniperFov = 20f;
        [Tooltip("생물을 흔드는 동안 카메라 회전 잠금")] public bool lockWhileShaking = true;
        [Header("마우스 휠 확대")]
        [Tooltip("최대로 확대했을 때 거리 배율 (1 = 원래 화면)")] public float minZoom = 0.3f;
        [Tooltip("휠 한 칸당 확대 정도")] public float zoomStep = 0.1f;
        [Header("배 탈 때")]
        [Tooltip("배 탈 때 카메라 거리 배율 (1 = 평소와 같음)")] public float boatDistanceMult = 1.6f;
        [Header("큰 생물 물었을 때 카메라")]
        [Tooltip("이 길이(m, 펠리컨 크기 1 기준)보다 긴 생물을 물면 카메라가 뒤로 감")] public float bigHoldFrom = 1.5f;
        [Tooltip("이 길이(m)부터는 최대로 뒤로 감")] public float bigHoldFull = 8f;
        [Tooltip("최대로 뒤로 갈 때 카메라 거리 배율")] public float bigHoldDistanceMult = 1.7f;
        [Tooltip("카메라가 뒤로 가고 돌아오는 빠르기")] public float bigHoldBlendSpeed = 2.5f;
        float heldK = 1f;
        [Tooltip("배 탈 때 바라보는 높이 더하기 (m)")] public float boatFocusUp = 0.5f;
        [Tooltip("배 타고 내릴 때 거리가 바뀌는 빠르기")] public float boatBlendSpeed = 3f;
        float boatK; PelicanController rideCtrl;
        [Header("스나이퍼 조준 (1인칭)")]
        [Tooltip("1인칭 눈 높이 (크기 1 기준, m)")] public float scopeEyeHeight = 1.35f;
        [Tooltip("1인칭 눈을 앞으로 내미는 거리 (m)")] public float scopeEyeForward = 0.35f;
        readonly System.Collections.Generic.List<Renderer> hiddenBody = new System.Collections.Generic.List<Renderer>();
        bool bodyHidden;
        [Header("권총·샷건 조준 (눈앞의 총)")]
        [Tooltip("눈앞 총 위치 (카메라 기준: 오른쪽, 위, 앞)")] public Vector3 viewModelOffset = new Vector3(0f, -0.24f, 0.44f);
        [Tooltip("눈앞 총 회전 (총구가 앞을 보게)")] public Vector3 viewModelEuler = Vector3.zero;
        GameObject viewModel; ShopItemData viewModelData; Transform viewModelSight;
        /// 1인칭 조준 중 눈앞에 띄운 총 (없으면 null) — 총 효과(불빛·반동)를 여기에도 줌
        public static GameObject ViewModel { get; private set; }
        static float kickPending;
        /// 쏠 때 화면이 위로 살짝 튐 (도)
        public static void Kick(float deg) { kickPending += deg; }
        /// 스나이퍼 조준경 반동: 화면이 위로 올라갔다가 원래 자리로 내려옴 (deg = 올라가는 각도 정도)
        public static void Recoil(float deg) { recoilImpulse += deg; }
        static float recoilImpulse;
        float recoilOff, recoilVel;
        // ---- 화면 흔들림 (폭발 등) ----
        static float shakeAmp, shakeDur, shakeT;
        /// amount: 세기 (1 = 바로 옆 폭발), seconds: 흔들리는 시간. 여러 번 겹치면 센 쪽으로
        public static void Shake(float amount, float seconds)
        {
            float left = shakeDur > 0f ? shakeAmp * Mathf.Clamp01(1f - shakeT / shakeDur) : 0f;
            if (amount < left) return;
            shakeAmp = amount; shakeDur = Mathf.Max(0.05f, seconds); shakeT = 0f;
        }
        [Tooltip("화면 흔들림 세기 1 일 때 위치 흔들림 (m)")] public float shakeMove = 0.35f;
        [Tooltip("화면 흔들림 세기 1 일 때 각도 흔들림 (도)")] public float shakeAngle = 2.5f;
        void ApplyShake()
        {
            if (shakeDur <= 0f) return;
            shakeT += Time.deltaTime;
            float k = 1f - shakeT / shakeDur;
            if (k <= 0f) { shakeDur = 0f; return; }
            float a = shakeAmp * k * k;
            float tt = Time.time * 28f;
            Vector3 n = new Vector3(Mathf.PerlinNoise(tt, 0.1f), Mathf.PerlinNoise(0.3f, tt), Mathf.PerlinNoise(tt, 7.7f)) * 2f - Vector3.one;
            float s = stats != null ? Mathf.Sqrt(Mathf.Max(0.3f, stats.size)) : 1f;
            transform.position += transform.rotation * (n * (shakeMove * a * s));
            transform.rotation *= Quaternion.Euler(n.y * shakeAngle * a, n.x * shakeAngle * a, n.z * shakeAngle * a * 0.6f);
        }
        float normalNear = -1f;

        /// 조준할 때 카메라 바로 앞에 총 모델을 띄움 (null 이면 치움)
        void UpdateViewModel(ShopItemData d)
        {
            if (normalNear < 0f && cam != null) normalNear = cam.nearClipPlane;
            if (d == null || d.prefab == null)
            {
                if (viewModel != null) { Destroy(viewModel); viewModel = null; viewModelData = null; }
                ViewModel = null;
                return;
            }
            if (viewModel == null || viewModelData != d)
            {
                if (viewModel != null) Destroy(viewModel);
                viewModel = Instantiate(d.prefab, transform);
                viewModel.name = "눈앞 총 (조준)";
                ViewModel = viewModel;
                viewModelData = d;
                viewModelSight = null;
                // 부리에 물 때 맞춰 둔 회전·위치는 빼고 총구가 정면을 보게
                if (viewModel.transform.childCount > 0) { var g = viewModel.transform.GetChild(0); g.localRotation = Quaternion.identity; g.localPosition = Vector3.zero; }
                foreach (var c in viewModel.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in viewModel.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.forceRenderingOff = false; }
            }
            viewModel.transform.localRotation = Quaternion.Euler(viewModelEuler);
            // 총 모델에 가늠자(SightRear)가 있으면: 가늠자·가늠쇠가 화면 가운데에 일직선으로 오게 (배그처럼 총 윗면을 따라 조준)
            if (viewModelSight == null) foreach (var t in viewModel.GetComponentsInChildren<Transform>(true)) if (t.name == "SightRear") { viewModelSight = t; break; }
            if (viewModelSight != null)
            {
                float dist = d.kind == ItemKind.Pistol ? 0.42f : d.kind == ItemKind.Shotgun ? 0.5f : 0.2f; // 눈에서 가늠자까지 (권총은 팔 뻗은 만큼, 샷건은 화면 아래 인벤토리를 안 가리게 앞으로, 다른 긴 총은 개머리판을 볼에 대고)
                viewModel.transform.localPosition = Vector3.zero;
                Vector3 sl = transform.InverseTransformPoint(viewModelSight.position);
                viewModel.transform.localPosition = new Vector3(0f, -0.004f, dist) - sl;
            }
            else viewModel.transform.localPosition = viewModelOffset;
        }

        /// 내 펠리컨 몸(애니메이션 몸 + 물리 몸 + 물고 있는 총)을 화면에서 숨기거나 다시 보이게
        void SetBodyHidden(bool on)
        {
            if (on == bodyHidden) return;
            bodyHidden = on;
            if (on)
            {
                hiddenBody.Clear();
                if (target != null) hiddenBody.AddRange(target.GetComponentsInChildren<Renderer>(true));
                var rg = GameObject.Find("Pelican Ragdoll (물리)");
                if (rg != null) hiddenBody.AddRange(rg.GetComponentsInChildren<Renderer>(true));
                foreach (var r in hiddenBody) if (r != null) r.forceRenderingOff = true;
            }
            else
            {
                foreach (var r in hiddenBody) if (r != null) r.forceRenderingOff = false;
                hiddenBody.Clear();
            }
        }
        [Header("권총·샷건 조준 (확대 없음)")]
        [Tooltip("조준할 때 카메라 거리 배율 (어깨 너머로 다가감)")] public float ironDistanceMult = 0.45f;
        [Tooltip("조준할 때 오른쪽 어깨 쪽으로 옮기는 거리 (m)")] public float ironShoulder = 0.55f;
        [Tooltip("조준할 때 위로 올리는 높이 (m)")] public float ironUp = 0.25f;
        float ironK;

        float yaw, pitch = 20f;
        float wheelZoom = 1f, zoomSm = 1f; // 1 = 원래 화면(최소 확대)
        Camera cam;
        PelicanStats stats;
        PelicanInteractor inter;
        PelicanRagdoll rag;
        [Header("죽었을 때")]
        [Tooltip("죽은 몸 주위를 도는 속도 (도/초)")] public float deathOrbitSpeed = 12f;
        [Tooltip("죽은 몸을 내려다보는 각도")] public float deathPitch = 28f;
        [Tooltip("죽은 몸에서 떨어진 거리 배율 (평소 거리 기준)")] public float deathDistanceMult = 0.85f;
        Vector3 deathFocus; bool wasDead;
        [Header("NPC 대화")]
        [Tooltip("대화할 때 얼굴까지 거리 (NPC 키 배율)")] public float talkDistance = 0.36f;
        [Tooltip("카메라를 얼굴보다 얼마나 아래에 둘지 (NPC 키 배율) → 아래에서 올려다보는 각도")] public float talkLow = 0.24f;
        [Tooltip("대화 카메라로 바뀌는 시간 (초). 0 = 바로 전환")] public float talkBlendTime = 0f;
        [Tooltip("정면에서 펠리컨 쪽으로 돌아간 각도")] public float talkSideAngle = 20f;
        float talkBlend; Vector3 talkPos; Quaternion talkRot = Quaternion.identity;
        Transform talkFocus, talkHead; float talkHeight, talkFov = 60f;
        Transform talkCamSpot; // 씬에 놓아둔 대화 카메라 자리 (대화 중 매 프레임 그 자리를 그대로 따라감 → 플레이 중에 옮겨도 바로 보임)

        void Start()
        {
            cam = GetComponent<Camera>();
            if (target != null)
            {
                yaw = target.eulerAngles.y;
                stats = target.GetComponent<PelicanStats>();
                inter = target.GetComponent<PelicanInteractor>();
                rag = target.GetComponent<PelicanRagdoll>();
            }
        }

        void LateUpdate()
        {
            if (target == null) return;
            // 죽었을 때: 쓰러진 몸 주위를 천천히 돌면서 보여줌
            if (stats != null && stats.IsDead)
            {
                SetBodyHidden(false);
                UpdateViewModel(null);
                if (cam != null && normalNear > 0f) cam.nearClipPlane = normalNear;
                float sd = stats.size;
                Vector3 body = rag != null ? rag.BodyPosition : target.position;
                if (!wasDead) { deathFocus = body; wasDead = true; }
                deathFocus = Vector3.Lerp(deathFocus, body, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
                yaw += deathOrbitSpeed * Time.unscaledDeltaTime;
                pitch = Mathf.Lerp(pitch, deathPitch, 1f - Mathf.Exp(-2f * Time.unscaledDeltaTime));
                var drot = Quaternion.Euler(pitch, yaw, 0);
                Vector3 want = deathFocus + Vector3.up * (0.3f * sd) - drot * Vector3.forward * (distance * Mathf.Sqrt(sd) * deathDistanceMult);
                transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(deathFocus + Vector3.up * (0.3f * sd) - transform.position), 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
                if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, normalFov, 5f * Time.unscaledDeltaTime);
                return;
            }
            wasDead = false;
            var gm = GameManager.I;
            bool blocked = gm != null && gm.inputBlocked;
            var m = Mouse.current;
            bool shaking = lockWhileShaking && inter != null && inter.Shaking;
            if (!blocked && m != null && !shaking)
            {
                var d = m.delta.ReadValue();
                float sens = sensitivity * (cam != null ? Mathf.Clamp(cam.fieldOfView / normalFov, 0.2f, 1f) : 1f); // 조준경으로 확대하면 그만큼 천천히 돌아감
                yaw += d.x * sens;
                pitch = Mathf.Clamp(pitch - d.y * sens, minPitch, maxPitch);
            }
            // 휠: 위로 굴리면 확대, 아래로 굴리면 원래 화면까지 축소
            if (!blocked && m != null)
            {
                float wheel = m.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) wheelZoom = Mathf.Clamp(wheelZoom - Mathf.Sign(wheel) * zoomStep, minZoom, 1f);
            }
            zoomSm = Mathf.Lerp(zoomSm, wheelZoom, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            float s = stats != null ? stats.size : 1f;
            // 스나이퍼: 우클릭 조준하면 조준경으로 확대 / 권총·샷건: 확대 없이 어깨 너머로 다가가서 가늠쇠로 조준
            bool aiming = !blocked && inter != null && inter.Aiming;
            bool zoom = aiming && inter.HoldingSniper;
            ironK = 0f; // 권총·샷건은 조준해도 카메라가 다가가지 않음 (줌 없음, 가늠쇠만)
            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, zoom ? sniperFov : normalFov, 10f * Time.unscaledDeltaTime);

            // 배 타면 카메라가 천천히 뒤로 멀어짐 (내리면 다시 원래대로)
            if (rideCtrl == null) rideCtrl = target.GetComponent<PelicanController>();
            boatK = Mathf.Lerp(boatK, rideCtrl != null && rideCtrl.RidingBoat ? 1f : 0f, 1f - Mathf.Exp(-boatBlendSpeed * Time.unscaledDeltaTime));
            if (kickPending != 0f) { pitch = Mathf.Clamp(pitch - kickPending, minPitch, maxPitch); kickPending = 0f; } // 반동으로 위로 튐
            // 조준경 반동: 확 올라갔다가 스프링처럼 원래 자리로 내려옴
            if (recoilImpulse != 0f) { recoilVel += recoilImpulse * 14f; recoilImpulse = 0f; }
            float rdt = Time.deltaTime;
            recoilVel += (-recoilOff * 60f - recoilVel * 11f) * rdt;
            recoilOff += recoilVel * rdt;
            var rot = Quaternion.Euler(pitch - recoilOff, yaw, 0);
            Vector3 focus = target.position + Vector3.up * (focusHeight * s + boatFocusUp * boatK + ironUp * s * ironK) + rot * Vector3.right * (ironShoulder * s * ironK);
            // 큰 생물을 물고 있으면 한눈에 보이게 카메라를 조금 뒤로 (놓으면 다시 원래대로)
            float heldLen = 0f;
            if (inter != null)
            {
                if (inter.heldCreature != null && inter.heldCreature.grabbed) heldLen = inter.heldCreature.WorldLength;
                else if (inter.heldItem != null && inter.heldItem.creature != null) heldLen = inter.heldItem.creature.WorldLength;
            }
            float heldWant = 1f + Mathf.Clamp01((heldLen / Mathf.Max(0.3f, s) - bigHoldFrom) / Mathf.Max(0.1f, bigHoldFull - bigHoldFrom)) * (bigHoldDistanceMult - 1f);
            heldK = Mathf.Lerp(heldK, heldWant, 1f - Mathf.Exp(-bigHoldBlendSpeed * Time.unscaledDeltaTime));
            float camDist = distance * Mathf.Sqrt(s) * zoomSm * Mathf.Lerp(1f, boatDistanceMult, boatK) * Mathf.Lerp(1f, ironDistanceMult, ironK) * heldK;
            Vector3 back = -(rot * Vector3.forward);
            // 위를 올려다보면 카메라가 펠리컨 아래로 내려가는데, 땅·물 속으로 들어가지 않게 그만큼 펠리컨 쪽으로 당김
            if (back.y < -0.01f)
            {
                Vector3 c0 = focus + back * camDist;
                float gy = Spawner.I != null ? Spawner.I.GroundY(c0) : -999f;
                float minY = Mathf.Max(gy, Sea.Level) + 0.3f;
                if (c0.y < minY) camDist = Mathf.Max(0.5f * Mathf.Sqrt(s), (focus.y - minY) / -back.y);
            }
            transform.position = focus + back * camDist;
            transform.rotation = rot;
            var drunkSway = Drunk.CameraSway; // 술 취하면 화면이 어지러움
            if (drunkSway != Vector3.zero) transform.rotation = rot * Quaternion.Euler(drunkSway);
            // 조준하면 1인칭 (펠리컨 눈 위치에서 보고, 내 몸은 안 보이게)
            // 스나이퍼: 조준경 확대 / 권총·샷건: 확대 없이 눈앞에 총 윗부분이 보임 (배그 조준처럼)
            bool ads = aiming && !inter.HoldingSniper;
            bool fp = zoom || ads;
            if (fp)
                transform.position = target.position + Vector3.up * (scopeEyeHeight * s) + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (scopeEyeForward * s);
            SetBodyHidden(fp);
            UpdateViewModel(ads && inter.heldItem != null ? inter.heldItem.shopData : null);
            if (cam != null) cam.nearClipPlane = fp ? 0.01f : normalNear; // 1인칭 조준: 눈앞 총 뒷부분이 잘려 속이 뚫려 보이지 않게
            TalkShot();
            FollowShot();
            // 고정 시점 (도박기계 모니터 등): 정해둔 자리에서 그대로 봄
            if (ViewSpot != null)
            {
                transform.SetPositionAndRotation(ViewSpot.position, ViewSpot.rotation);
                var vc = ViewSpot.GetComponent<Camera>(); if (cam != null && vc != null) cam.fieldOfView = vc.fieldOfView;
            }
            ApplyShake();
        }

        /// 값이 있으면 카메라가 그 자리·방향으로 고정됨 (비우면 원래대로)
        public static Transform ViewSpot;

        // ---- 연출: 잠깐 다른 대상을 따라가며 보여줌 (인어 다이빙) ----
        static Transform followT; static float followUntil;
        float followBlend; Vector3 followLook;
        /// seconds 초 동안 t 를 화면 가운데에 두고 따라감 (펠리컨 뒤쪽에서 바라봄)
        public static void Follow(Transform t, float seconds) { followT = t; followUntil = Time.time + seconds; }
        void FollowShot()
        {
            bool on = followT != null && Time.time < followUntil;
            followBlend = Mathf.MoveTowards(followBlend, on ? 1f : 0f, Time.unscaledDeltaTime / 0.4f);
            if (followBlend <= 0f) return;
            if (followT != null) followLook = followT.position;
            float s = stats != null ? stats.size : 1f;
            Vector3 to = followLook - target.position; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) to = target.forward;
            Vector3 pos = target.position + Vector3.up * (2.2f * s) - to.normalized * (distance * Mathf.Sqrt(s));
            Quaternion rot = Quaternion.LookRotation(followLook - pos);
            float k = Mathf.SmoothStep(0f, 1f, followBlend);
            transform.position = Vector3.Lerp(transform.position, pos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, k);
            if (on) yaw = rot.eulerAngles.y; // 연출이 끝나면 그 방향 그대로 이어짐
        }

        /// NPC 와 대화 중: 말 건 순간 자리를 정해서 대화 내내 카메라 고정. 아래에서 위로 올려다보며 얼굴 클로즈업
        void TalkShot()
        {
            var dlg = DialogUI.I;
            Transform f = dlg != null && dlg.IsOpen && !dlg.BubbleNow ? dlg.focus : null; // 말풍선 대화는 카메라 그대로
            if (f != null && f != talkFocus)
            {
                talkFocus = f; talkHead = null; talkFov = normalFov; talkCamSpot = null;
                var qn = f.GetComponent<QuestNPC>();
                // 대화 카메라 자리: NPC 가 그 자리(3m 안)에 있을 때만 씀 (돌아다니는 NPC 가 다른 데서 말하면 자동)
                if (qn != null && qn.talkCamera != null && (qn.talkCamera.parent == null || (f.position - qn.talkCamera.parent.position).sqrMagnitude < 9f))
                {
                    // 씬에 직접 놓아둔 대화 카메라 자리 그대로
                    talkCamSpot = qn.talkCamera;
                    talkPos = qn.talkCamera.position; talkRot = qn.talkCamera.rotation;
                    var tcam = qn.talkCamera.GetComponent<Camera>(); if (tcam != null) talkFov = tcam.fieldOfView;
                    goto Blend;
                }
                foreach (var t in f.GetComponentsInChildren<Transform>()) if (t.name == "Head") { talkHead = t; break; }
                var rs = f.GetComponentsInChildren<Renderer>();
                talkHeight = 1.8f;
                if (rs.Length > 0) { Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); talkHeight = Mathf.Max(0.5f, b.size.y); }
                float h = talkHeight;
                Vector3 face = talkHead != null ? talkHead.position + Vector3.up * (0.12f * h) : f.position + Vector3.up * (0.85f * h);
                Vector3 fwd = f.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                float side = target != null && Vector3.Dot(target.position - f.position, f.right) < 0f ? -1f : 1f;
                Vector3 dir = Quaternion.AngleAxis(talkSideAngle * side, Vector3.up) * fwd;
                talkPos = face + dir * (talkDistance * h) - Vector3.up * (talkLow * h);
                float g = Spawner.I != null ? Spawner.I.GroundY(talkPos) : f.position.y;
                talkPos.y = Mathf.Max(talkPos.y, g + 0.3f); // 땅 속으로 안 들어가게
                talkRot = Quaternion.LookRotation(face - talkPos);
            }
            Blend:
            if (f == null) { talkFocus = null; talkCamSpot = null; }
            else if (talkCamSpot != null)
            {
                talkPos = talkCamSpot.position; talkRot = talkCamSpot.rotation;
                var tc2 = talkCamSpot.GetComponent<Camera>(); if (tc2 != null) talkFov = tc2.fieldOfView;
            }
            if (talkBlendTime <= 0f) talkBlend = f != null ? 1f : 0f;
            else talkBlend = Mathf.MoveTowards(talkBlend, f != null ? 1f : 0f, Time.unscaledDeltaTime / talkBlendTime);
            if (talkBlend <= 0f) return;
            float k = Mathf.SmoothStep(0f, 1f, talkBlend);
            transform.position = Vector3.Lerp(transform.position, talkPos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, talkRot, k);
            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, talkFov, k);
        }
    }
}
