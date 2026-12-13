using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 총 쏠 때·장전할 때 효과
    /// - 총구 불빛 (번쩍이는 별 모양 + 짧은 빛)
    /// - 반동 (총이 뒤로 튀었다 돌아옴)
    /// - 철컥: 권총 슬라이드가 뒤로 밀렸다 돌아옴, 샷건 펌프 당겼다 밀기, 스나이퍼 노리쇠 당겼다 밀기
    /// - 탄피가 옆으로 튀어나옴
    /// - 장전: 탄창이 빠졌다 다시 끼워짐
    /// 부리에 문 총과 1인칭 조준 때 눈앞의 총 둘 다 같은 움직임
    public static class GunFX
    {
        static Material flashMat;
        static Mesh quad;

        /// 한 발 쏨
        public static void Fire(WorldItem gun, ItemKind kind)
        {
            if (gun == null) return;
            var vm = ThirdPersonCamera.ViewModel; // 1인칭 조준 중이면 눈앞의 총
            var a = Anim(gun.gameObject);
            if (a != null) a.Fire(kind);
            GunAnimator va = vm != null ? Anim(vm) : null;
            if (va != null) va.Fire(kind);
            // 불빛·탄피는 지금 보이는 총에서 (1인칭이면 눈앞의 총)
            var show = va != null ? va : a;
            if (show != null)
            {
                Flash(show.Muzzle, kind, va != null);
                Casing(show.Ejection, kind, va != null);
            }
            // 화면 반동은 여기서 안 함: 그냥 쏘면 펠리컨 목만 휘청 (PelicanWobble.GunKick), 스나이퍼 조준경은 화면이 올라갔다 내려옴 (ThirdPersonCamera.Recoil)
        }

        /// 장전 시작 (seconds 동안)
        public static void Reload(WorldItem gun, float seconds)
        {
            if (gun == null) return;
            var a = Anim(gun.gameObject); if (a != null) a.Reload(seconds);
            var vm = ThirdPersonCamera.ViewModel; if (vm != null) { var va = Anim(vm); if (va != null) va.Reload(seconds); }
        }

        static GunAnimator Anim(GameObject go)
        {
            if (go == null) return null;
            var a = go.GetComponent<GunAnimator>();
            if (a == null) a = go.AddComponent<GunAnimator>();
            return a;
        }

        // ---------- 총구 불빛 ----------
        static GameObject flashPrefab;
        static bool flashLoaded;
        public static float flashScale = 1f; // M4 총구 화염 크기 배율

        /// 다른 캐릭터(해적 선원 권총 등) 총구 화염: 펠리컨 권총과 같은 효과, scale 배 크기
        public static void MuzzleFlash(Transform muzzle, float scale)
        {
            float keep = flashScale; flashScale = keep * scale;
            Flash(muzzle, default(ItemKind), false);
            flashScale = keep;
        }

        static void Flash(Transform muzzle, ItemKind kind, bool firstPerson)
        {
            if (muzzle == null) return;
            // Stylized M4 총구 화염 (불꽃·스파크·연기). 이 효과는 +X 방향으로 뿜으므로 총구 앞(+Z)으로 돌려서 붙임
            if (!flashLoaded) { flashPrefab = Resources.Load<GameObject>("FX/MuzzleFlash_M4"); flashLoaded = true; }
            if (flashPrefab != null)
            {
                float body = GameManager.I != null && GameManager.I.player != null ? Mathf.Max(0.5f, GameManager.I.player.transform.lossyScale.y) : 1f; // 펠리컨이 클수록 같이 커짐
                float k = (kind == ItemKind.Sniper ? 0.3f : kind == ItemKind.Shotgun ? 0.3f : kind == ItemKind.Rifle ? 0.24f : 0.18f)
                          * flashScale * body * (firstPerson ? 0.6f : 1f);
                // 총구에 붙여서 만듦 → 배를 타고 빨리 달려도 화염이 총구에 붙어 있음 (뒤에 남지 않음)
                var fx = Object.Instantiate(flashPrefab, muzzle.position, muzzle.rotation * Quaternion.Euler(0f, -90f, 0f), muzzle);
                fx.name = "총구 화염";
                fx.transform.localScale = Vector3.one * (k / Mathf.Max(1e-4f, muzzle.lossyScale.x));
                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.name == "Smoke") { var mm = ps.main; mm.simulationSpace = ParticleSystemSimulationSpace.World; } // 연기만 공기 중에 남아 뒤로 흘러감
                Object.Destroy(fx, 2.5f); // 연기까지 사라지면 지움
                // 짧은 불빛 (주변이 번쩍)
                var lgo = new GameObject("총구 불빛");
                lgo.transform.SetParent(muzzle, false);
                lgo.transform.position = muzzle.position + muzzle.forward * 0.1f;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.35f); l.range = firstPerson ? 3f : 5f; l.intensity = 4f; l.shadows = LightShadows.None;
                lgo.AddComponent<FlashLife>().life = kind == ItemKind.Rifle ? 0.05f : 0.07f;
                return;
            }
            if (flashMat == null)
            {
                flashMat = new Material(Shader.Find("Sprites/Default")) { name = "MuzzleFlash" };
                flashMat.mainTexture = MakeFlashTex();
                flashMat.renderQueue = 3600;
            }
            if (quad == null)
            {
                quad = new Mesh { name = "FlashQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                quad.RecalculateBounds();
            }
            float size = (kind == ItemKind.Shotgun ? 0.55f : kind == ItemKind.Sniper ? 0.6f : kind == ItemKind.Rifle ? 0.4f : 0.32f)
                         * (firstPerson ? 0.6f : 1f) * Mathf.Max(0.6f, muzzle.lossyScale.x);
            var root = new GameObject("총구 불빛");
            root.transform.SetPositionAndRotation(muzzle.position, muzzle.rotation);
            // 정면에서 보이는 별 (총구 방향을 향해) + 옆에서 보이는 길쭉한 불꽃 두 장
            Part(root.transform, Vector3.forward * size * 0.15f, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), new Vector3(size, size, 1f));
            Part(root.transform, Vector3.forward * size * 0.5f, Quaternion.Euler(0f, 90f, 0f), new Vector3(size * 1.6f, size * 0.7f, 1f));
            Part(root.transform, Vector3.forward * size * 0.5f, Quaternion.Euler(0f, 90f, 90f), new Vector3(size * 1.6f, size * 0.7f, 1f));
            var lg = root.AddComponent<Light>();
            lg.type = LightType.Point; lg.color = new Color(1f, 0.75f, 0.35f); lg.range = firstPerson ? 3f : 5f; lg.intensity = 4f; lg.shadows = LightShadows.None;
            root.AddComponent<FlashLife>().life = kind == ItemKind.Rifle ? 0.04f : 0.06f;
        }

        static void Part(Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var g = new GameObject("불꽃", typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = scale;
            g.GetComponent<MeshFilter>().sharedMesh = quad;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = flashMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// 가운데가 하얗고 바깥이 주황인 뾰족한 별
        static Texture2D MakeFlashTex()
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "MuzzleFlash" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v), th = Mathf.Atan2(v, u);
                    float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(th * 3.5f)), 6f) * 0.55f + Mathf.Pow(Mathf.Abs(Mathf.Cos(th * 2f + 0.6f)), 10f) * 0.3f;
                    float reach = 0.32f + spikes;
                    float a = Mathf.Clamp01(1f - r / reach);
                    a = a * a;
                    float core = Mathf.Clamp01(1f - r / 0.28f);
                    Color c = Color.Lerp(new Color(1f, 0.55f, 0.12f), new Color(1f, 0.95f, 0.7f), core);
                    px[y * N + x] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(Mathf.Clamp01(a * 1.6f) * 255));
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        // ---------- 탄피 ----------
        static GameObject pistolCasing, rifleCasing;
        static readonly Queue<GameObject> casings = new Queue<GameObject>();

        static void Casing(Transform ej, ItemKind kind, bool firstPerson)
        {
            if (ej == null) return;
            if (pistolCasing == null) pistolCasing = Resources.Load<GameObject>("FX/PistolCasing");
            if (rifleCasing == null) rifleCasing = Resources.Load<GameObject>("FX/RifleCasing");
            var src = kind == ItemKind.Pistol ? pistolCasing : rifleCasing;
            if (src == null) return;
            var c = Object.Instantiate(src, ej.position, ej.rotation * Quaternion.Euler(0f, 90f, 0f));
            float s = Mathf.Max(0.5f, ej.lossyScale.x) * (kind == ItemKind.Shotgun ? 1.6f : 1f);
            c.transform.localScale = Vector3.one * s;
            foreach (var col in c.GetComponentsInChildren<Collider>())
            {
                col.enabled = !firstPerson; // 1인칭(눈앞 총)은 충돌 없이
                // 탄피가 펠리컨 몸(물리 래그돌)과 부딪히면 몸을 밀어서 날아가 버림 → 펠리컨과는 절대 안 부딪히게
                if (col.enabled) foreach (var own in PelicanRagdoll.OwnColliders) if (own != null) Physics.IgnoreCollision(col, own, true);
                if (col.enabled && GameManager.I != null && GameManager.I.player != null)
                    foreach (var pc in GameManager.I.player.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, pc, true);
            }
            var rb = c.GetComponent<Rigidbody>(); if (rb == null) rb = c.AddComponent<Rigidbody>();
            rb.mass = 0.02f;
            rb.maxDepenetrationVelocity = 1f;
            Vector3 side = ej.right; // 총 오른쪽으로 튀어나옴
            rb.linearVelocity = side * Random.Range(1.6f, 2.6f) + Vector3.up * Random.Range(1.2f, 2f) - ej.forward * 0.3f;
            rb.angularVelocity = Random.insideUnitSphere * 25f;
            Object.Destroy(c, firstPerson ? 0.6f : 3f);
            casings.Enqueue(c);
            while (casings.Count > 30) { var o = casings.Dequeue(); if (o != null) Object.Destroy(o); }
        }
    }

    /// 총구 불빛 수명 (아주 짧게 번쩍)
    public class FlashLife : MonoBehaviour
    {
        public float life = 0.06f;
        float t;
        Light lg;
        void Awake() { lg = GetComponent<Light>(); }
        void Update()
        {
            t += Time.deltaTime;
            float k = 1f - t / Mathf.Max(0.01f, life);
            if (lg != null) lg.intensity = 4f * Mathf.Max(0f, k);
            transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.1f, k);
            if (t >= life) Destroy(gameObject);
        }
    }

    /// 총 부품 움직임 (반동, 슬라이드·펌프·노리쇠, 탄창). 총 모델 부품 이름으로 찾음
    public class GunAnimator : MonoBehaviour
    {
        Transform gun, slide, pump, bolt, mag, hammer;
        Vector3 gunPos, slidePos, pumpPos, boltPos, magPos;
        Quaternion gunRot, boltRot, hammerRot;
        public Transform Muzzle { get; private set; }
        public Transform Ejection { get; private set; }
        float kick, kickVel;         // 반동 (0 = 제자리)
        float actionT = -1f;         // 슬라이드·펌프·노리쇠 진행 (0~1)
        float actionDur = 0.1f, actionDelay;
        ItemKind actionKind;
        float reloadT = -1f, reloadDur = 1f;
        bool ready;

        void Init()
        {
            if (ready) return;
            ready = true;
            gun = transform.childCount > 0 ? transform.GetChild(0) : transform;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Slide": slide = t; break;
                    case "Pump": pump = t; break;
                    case "ChargingHandle": bolt = t; break;
                    case "Magazine": mag = t; break;
                    case "Hammer": hammer = t; break;
                    case "Muzzle": Muzzle = t; break;
                    case "Ejection": Ejection = t; break;
                }
            }
            gunPos = gun.localPosition; gunRot = gun.localRotation;
            if (slide) slidePos = slide.localPosition;
            if (pump) pumpPos = pump.localPosition;
            if (bolt) { boltPos = bolt.localPosition; boltRot = bolt.localRotation; }
            if (mag) magPos = mag.localPosition;
            if (hammer) hammerRot = hammer.localRotation;
        }

        void Awake() { Init(); }

        public void Fire(ItemKind kind)
        {
            Init();
            float k = kind == ItemKind.Shotgun ? 1.6f : kind == ItemKind.Sniper ? 1.8f : kind == ItemKind.Rifle ? 0.55f : 1f;
            kickVel += 9f * k; // 뒤로 확 튐
            // 슬라이드·펌프·노리쇠 철컥 동작은 뺌 (총 반동만)
            switch (kind)
            {
                case ItemKind.Pistol: actionDur = 0.09f; actionDelay = 0f; break;    // 슬라이드가 바로 뒤로 갔다 옴
                case ItemKind.Rifle: actionDur = 0.06f; actionDelay = 0f; break;
                case ItemKind.Shotgun: actionDur = 0.38f; actionDelay = 0.22f; break; // 쏘고 잠깐 뒤 펌프 철컥
                default: actionDur = 0.75f; actionDelay = 0.3f; break;                 // 스나이퍼 노리쇠 철컥
            }
        }

        public void Reload(float seconds) { Init(); reloadT = 0f; reloadDur = Mathf.Max(0.3f, seconds); }

        void LateUpdate()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            // 반동 스프링
            kickVel += (-kick * 260f - kickVel * 22f) * dt;
            kick = Mathf.Clamp(kick + kickVel * dt, -0.3f, 1.4f);
            gun.localPosition = gunPos + gunRot * new Vector3(0f, kick * 0.006f, -kick * 0.035f) * (gun.localScale.z);
            gun.localRotation = gunRot * Quaternion.Euler(-kick * 5f, 0f, 0f);

            // 슬라이드·펌프·노리쇠
            if (actionT >= 0f)
            {
                actionT += dt;
                float p = Mathf.Clamp01((actionT - actionDelay) / actionDur);
                float back = actionT < actionDelay ? 0f : Mathf.Sin(p * Mathf.PI); // 뒤로 갔다가 돌아옴
                switch (actionKind)
                {
                    case ItemKind.Pistol:
                        if (slide) slide.localPosition = slidePos + Vector3.back * (0.028f * back);
                        break;
                    case ItemKind.Shotgun:
                        if (pump) pump.localPosition = pumpPos + Vector3.back * (0.09f * back);
                        break;
                    default:
                        if (bolt)
                        {
                            // 손잡이를 위로 돌리고 → 뒤로 당겼다 → 앞으로 밀고 → 내림
                            float up = Mathf.Clamp01(p / 0.2f) * (1f - Mathf.Clamp01((p - 0.8f) / 0.2f));
                            float pull = Mathf.Sin(Mathf.Clamp01((p - 0.2f) / 0.6f) * Mathf.PI);
                            bolt.localRotation = boltRot * Quaternion.Euler(0f, 0f, 60f * up);
                            bolt.localPosition = boltPos + Vector3.back * (0.07f * pull);
                        }
                        break;
                }
                if (actionT >= actionDelay + actionDur) actionT = -1f;
            }

            // 장전: 탄창이 아래로 빠졌다가 다시 들어감
            if (reloadT >= 0f && mag != null)
            {
                reloadT += dt;
                float p = Mathf.Clamp01(reloadT / reloadDur);
                float down = p < 0.35f ? p / 0.35f : p > 0.7f ? 1f - (p - 0.7f) / 0.3f : 1f;
                mag.localPosition = magPos + Vector3.down * (0.12f * Mathf.SmoothStep(0f, 1f, down));
                if (p >= 1f) { reloadT = -1f; mag.localPosition = magPos; }
            }
        }
    }
}
