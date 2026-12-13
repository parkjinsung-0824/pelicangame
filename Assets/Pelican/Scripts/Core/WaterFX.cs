using UnityEngine;

namespace Pelican
{
    /// 물 효과 모음 (받은 VFX 를 이 게임 바다색·크기에 맞춘 복사본, Resources/FX)
    /// - Small : 작은 물보라 (Farming FX 의 FX_WaterSplash2) — 총알, 던진 물건, 물에서 끌려 나온 생물 등
    /// - Big   : 큰 물보라 (Unity Particle Pack 의 BigSplash) — 펠리컨·인어가 뛰어들 때, 배를 띄울 때
    /// - Wake  : 물살 (BigSplash 의 물결·물방울을 계속 나오게 한 것) — 달리는 배 뒤, 헤엄치는 펠리컨 뒤
    public static class WaterFX
    {
        static GameObject smallPf, bigPf, wakePf;
        static bool loaded;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            smallPf = Resources.Load<GameObject>("FX/WaterSplash_Bullet");
            bigPf = Resources.Load<GameObject>("FX/WaterSplash_Big");
            wakePf = Resources.Load<GameObject>("FX/Water_Wake");
        }

        /// 작은 물보라 (scale 1 = 펠리컨 크기 1 기준 총알 물보라 정도)
        public static void Small(Vector3 p, float scale) { Small(p, scale, false); }
        /// noRing = true: 물 위에 퍼지는 동그라미(물결 원) 없이 물보라만
        public static void Small(Vector3 p, float scale, bool noRing)
        {
            Load();
            if (smallPf == null) return;
            p.y = Sea.Level + 0.02f;
            var fx = Object.Instantiate(smallPf, p, Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up)); // 위로 뿜는 방향은 효과 안에 들어 있음
            fx.name = "물보라 (작은)";
            fx.transform.localScale = Vector3.one * Mathf.Max(0.2f, scale);
            if (noRing) { HideRings(fx, "FX_Circle", "FX_WaterGround"); fx.name += " 동그라미 없음"; }
            Object.Destroy(fx, 2f);
        }

        /// 큰 물보라 (scale 1 = 지름 약 3m 물기둥)
        public static void Big(Vector3 p, float scale) { Big(p, scale, false); }
        public static void Big(Vector3 p, float scale, bool noRing)
        {
            Load();
            if (bigPf == null) { Small(p, scale * 2f, noRing); return; }
            p.y = Sea.Level + 0.02f;
            var fx = Object.Instantiate(bigPf, p, Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * bigPf.transform.rotation);
            fx.name = "물보라 (큰)";
            fx.transform.localScale = Vector3.one * Mathf.Max(0.2f, scale);
            if (noRing) { HideRings(fx, "Ripple"); fx.name += " 동그라미 없음"; }
            Object.Destroy(fx, 3.5f);
        }

        static void HideRings(GameObject fx, params string[] names)
        {
            foreach (var t in fx.GetComponentsInChildren<Transform>(true))
                foreach (var n in names)
                    if (t.name == n) t.gameObject.SetActive(false);
        }

        /// 물살을 target 에 붙임 (localPos = target 기준 위치, 높이는 늘 수면에 맞춤). 속도에 따라 양이 늘었다 줄었다 함
        public static WaterWake AttachWake(Transform target, Vector3 localPos, float scale, float fullSpeed)
        {
            Load();
            if (wakePf == null || target == null) return null;
            var go = Object.Instantiate(wakePf, target);
            go.name = "물살";
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            var w = go.AddComponent<WaterWake>();
            w.scale = scale; w.fullSpeed = fullSpeed;
            return w;
        }
    }

    /// 물살: 움직이는 만큼 물결·물방울이 나옴 (멈추면 안 나옴). 늘 수면 높이에 붙어 있음
    public class WaterWake : MonoBehaviour
    {
        public float scale = 1f;
        [Tooltip("이 속도(m/s)일 때 물살이 가장 많음")] public float fullSpeed = 8f;
        [Tooltip("이 속도보다 느리면 물살 없음")] public float minSpeed = 0.6f;
        [Tooltip("꺼 두면 안 나옴 (헤엄칠 때만 켜는 등)")] public bool active = true;
        [Tooltip("물살 양 배율 (1 = 원래 양)")] public float amount = 1f;

        ParticleSystem[] systems;
        float[] baseRates;
        Vector3 lastPos;
        float speedSm;

        void Awake()
        {
            systems = GetComponentsInChildren<ParticleSystem>(true);
            baseRates = new float[systems.Length];
            for (int i = 0; i < systems.Length; i++)
            {
                baseRates[i] = systems[i].emission.rateOverTimeMultiplier;
                var e = systems[i].emission; e.rateOverTimeMultiplier = 0f; // 붙자마자 한 번 뿜는 것 방지
            }
            lastPos = transform.position;
        }
        bool started;

        void LateUpdate()
        {
            // 높이는 늘 수면, 크기는 부모 크기와 상관없이 scale 그대로
            Vector3 p = transform.position;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 d = p - lastPos; d.y = 0f;
            lastPos = p;
            if (!started || d.magnitude > 3f) { d = Vector3.zero; speedSm = 0f; started = true; } // 처음 붙었을 때·순간이동(스폰·부활)은 움직임으로 안 침
            speedSm = Mathf.Lerp(speedSm, d.magnitude / dt, 1f - Mathf.Exp(-6f * dt));
            p.y = Sea.Level + 0.03f;
            transform.position = p;
            var ps = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(scale / Mathf.Max(0.01f, ps.x), scale / Mathf.Max(0.01f, ps.y), scale / Mathf.Max(0.01f, ps.z));
            float k = active ? Mathf.Sqrt(Mathf.Clamp01((speedSm - minSpeed) / Mathf.Max(0.1f, fullSpeed - minSpeed))) : 0f; // 천천히 가도 물살이 보이게
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null) continue;
                var e = systems[i].emission;
                e.rateOverTimeMultiplier = baseRates[i] * k * amount;
            }
        }
    }
}
