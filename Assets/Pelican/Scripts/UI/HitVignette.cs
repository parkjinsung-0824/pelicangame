using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    /// 맞았을 때 화면 가장자리가 빨갛게 번쩍 (세게 맞을수록 진하게), 금방 사라짐.
    /// 배고픔처럼 조금씩 계속 깎여도 번쩍이고, 체력이 낮을수록 더 진하고 오래 남음
    public class HitVignette : MonoBehaviour
    {
        [Tooltip("살짝 맞았을 때 진하기 (0~1)")] public float minStrength = 0.45f;
        [Tooltip("최대 체력 대비 맞은 양에 곱해서 더하는 진하기")] public float perDamage = 4f;
        [Tooltip("사라지는 시간 (초)")] public float fadeTime = 0.7f;
        [Tooltip("빨간 테두리 색")] public Color color = new Color(0.85f, 0.02f, 0.02f, 1f);
        [Tooltip("배고픔 등 조금씩 깎일 때 진하기 (0~1)")] public float smallStrength = 0.35f;
        [Tooltip("체력이 이 비율 아래로 내려가면 경고가 세지기 시작")] public float lowFrom = 0.6f;
        [Tooltip("체력이 이 비율일 때 가장 셈")] public float lowFull = 0.1f;
        [Tooltip("체력이 가장 낮을 때 진하기 배율")] public float lowMult = 2.2f;

        Image img, deep; // deep: 체력이 낮을 때 화면 안쪽까지 번지는 두꺼운 테두리
        float strength, target;
        PelicanStats subscribed;

        void Start()
        {
            var cgo = new GameObject("피격 빨간 테두리", typeof(RectTransform), typeof(Canvas));
            cgo.transform.SetParent(transform, false);
            var cv = cgo.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 40; // HUD 위, 일시정지·사망 화면 아래
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(cgo.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img = go.GetComponent<Image>();
            img.sprite = MakeSprite();
            img.raycastTarget = false;
            img.color = new Color(color.r, color.g, color.b, 0f);
            var go2 = new GameObject("Vignette (체력 낮음)", typeof(RectTransform), typeof(Image));
            go2.transform.SetParent(cgo.transform, false);
            var rt2 = (RectTransform)go2.transform;
            rt2.anchorMin = Vector2.zero; rt2.anchorMax = Vector2.one; rt2.offsetMin = rt2.offsetMax = Vector2.zero;
            deep = go2.GetComponent<Image>();
            deep.sprite = MakeSprite(0.25f, 1.1f);
            deep.raycastTarget = false;
            deep.color = new Color(color.r, color.g, color.b, 0f);
            deep.enabled = false;
        }

        static Sprite MakeSprite() { return MakeSprite(0.62f, 1.05f); }

        /// inner: 안쪽 어디서부터 빨개지기 시작하는지, outer: 가장 진해지는 곳 (화면 가장자리 = 1)
        static Sprite MakeSprite(float inner, float outer)
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    // 네모난 화면 가장자리를 따라 둥글게 (모서리가 더 진함)
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        /// 체력이 낮은 정도 (0 = 충분, 1 = 거의 없음)
        float Lowness()
        {
            var p = subscribed;
            if (p == null || p.MaxHp <= 0f) return 0f;
            return Mathf.Clamp01(Mathf.InverseLerp(lowFrom, lowFull, p.hp / p.MaxHp));
        }

        void OnHit(float frac)
        {
            float k = Mathf.Lerp(1f, lowMult, Lowness());
            target = Mathf.Max(target, Mathf.Clamp01((minStrength + frac * perDamage) * k));
        }

        void OnSmall(float frac)
        {
            float k = Mathf.Lerp(1f, lowMult, Lowness());
            target = Mathf.Max(target, Mathf.Clamp01((smallStrength + frac * perDamage) * k));
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = gm != null ? gm.player : null;
            if (p != subscribed)
            {
                if (subscribed != null) { subscribed.OnDamaged -= OnHit; subscribed.OnSmallDamage -= OnSmall; }
                subscribed = p;
                if (p != null) { p.OnDamaged += OnHit; p.OnSmallDamage += OnSmall; }
            }
            if (img == null) return;
            float dt = Time.unscaledDeltaTime;
            if (target > strength) strength = Mathf.MoveTowards(strength, target, dt / 0.06f); // 확 들어옴
            else { strength = Mathf.MoveTowards(strength, 0f, dt / Mathf.Max(0.05f, fadeTime * (1f + Lowness()))); } // 체력이 낮으면 더 오래 남음
            if (strength >= target) target = 0f;
            if (DeathScreen.Showing) strength = 0f;
            img.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(strength * Mathf.Lerp(0.85f, 1f, Lowness())));
            img.enabled = strength > 0.003f;
            if (deep != null)
            {
                // 체력이 낮을수록 경고가 화면 안쪽까지 두껍게 번짐
                float da = strength * Lowness() * 0.6f;
                deep.color = new Color(color.r * 0.8f, color.g, color.b, da);
                deep.enabled = da > 0.003f;
            }
        }

        void OnDestroy() { if (subscribed != null) { subscribed.OnDamaged -= OnHit; subscribed.OnSmallDamage -= OnSmall; } }
    }
}
