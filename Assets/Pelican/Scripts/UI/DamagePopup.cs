using UnityEngine;

namespace Pelican
{
    /// 생물 위에 뜨는 데미지 숫자: 팍 튀어나왔다가 탄력 있게 줄어들며 옆으로 튀어 떨어지고 사라짐.
    /// 데미지가 클수록 글자가 크고 노랑 → 주황 → 빨강으로 진해짐. 아래쪽에 옅은 그림자
    public class DamagePopup : MonoBehaviour
    {
        public static float lifetime = 0.9f;
        [Tooltip("튀어나올 때 처음 크기 배율 (1 = 원래 크기에서 바로 시작)")] public static float punchScale = 1.9f;
        [Tooltip("튀어나와서 원래 크기로 돌아오는 시간 (초)")] public static float punchTime = 0.09f;
        [Tooltip("숫자가 위로 튀는 처음 속도 (m/s)")] public static float popUpSpeed = 2.6f;
        [Tooltip("숫자가 옆으로 튀는 속도 (m/s, 왼쪽·오른쪽 무작위)")] public static float popSideSpeed = 1.1f;
        [Tooltip("숫자가 떨어지는 중력 (m/s²)")] public static float popGravity = 6.5f;
        [Tooltip("그림자 거리 (글자 크기 대비)")] public static float outlineWidth = 0.05f;
        [Tooltip("데미지 크기: 이 값(배율 곱한 데미지)일 때 기본 크기, 10배마다 이만큼 더 커짐")] public static float bigRef = 100f, bigPerDecade = 0.45f, bigMax = 2.3f;
        [Tooltip("이 데미지부터 주황, 이 데미지부터 빨강 (숫자 배율을 곱하기 전 값)")] public static float orangeFrom = 40f, redFrom = 200f;
        public static Color orangeColor = new Color(1f, 0.55f, 0.12f), hotRedColor = new Color(1f, 0.22f, 0.12f);
        public static float riseSpeed = 0.8f;
        public static float size = 0.035f;
        [Tooltip("데미지 숫자 기본 크기 (다른 글자는 size)")] public static float dmgSize = 0.045f;
        public static Color color = new Color(1f, 0.92f, 0.35f);
        /// 이 거리(m)보다 멀면 거리에 비례해 커져서 화면에서 비슷한 크기로 보임
        public static float farScaleFrom = 6f;

        TextMesh text;
        float age;
        float life = -1f;
        TextMesh shadow;
        static Material topMat, shadowMat;
        static Font font, dmgFont;
        static Material dmgMat, dmgOutlineMat;
        // 데미지 숫자 움직임
        bool juicy; Vector3 vel; float wobSeed; readonly System.Collections.Generic.List<TextMesh> outlines = new System.Collections.Generic.List<TextMesh>();

        /// 크리티컬 숫자 색
        public static Color critColor = new Color(1f, 0.15f, 0.1f);

        public static void Spawn(Vector3 pos, float amount) { Spawn(pos, amount, color, 1f); }

        /// 데미지 크기에 따른 글자 크기 배율 (기준 데미지 = 1, 10배마다 bigPerDecade 씩 커짐)
        static float BigMult(float amount)
        {
            float refV = bigRef * GameBalance.NumberScale / 10f;
            return Mathf.Clamp(1f + Mathf.Log10(Mathf.Max(1f, amount) / Mathf.Max(1f, refV)) * bigPerDecade, 0.85f, bigMax);
        }

        /// 보통 데미지 색: 작으면 노랑, 크면 주황 → 빨강
        static Color HeatColor(float amount)
        {
            float o = orangeFrom * GameBalance.NumberScale, r = redFrom * GameBalance.NumberScale;
            if (amount < o) return Color.Lerp(color, orangeColor, Mathf.Clamp01(amount / o) * 0.35f);
            if (amount < r) return Color.Lerp(orangeColor, hotRedColor, (amount - o) / Mathf.Max(1f, r - o) * 0.6f);
            return hotRedColor;
        }

        static TextMesh MakeText(Transform parent, string s, Font f, float charSize, Color c, Material m, Vector3 local)
        {
            var go = new GameObject("글자");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var t = go.AddComponent<TextMesh>();
            t.text = s; t.font = f; t.fontSize = 64; t.characterSize = charSize;
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return t;
        }

        public static void Spawn(Vector3 pos, float amount, Color col, float sizeMult)
        {
            if (amount < 0.5f) return;
            // 생물 데미지 숫자만 원래 페랄타 숫자 (다른 숫자는 모두 정적인 숫자)
            if (dmgFont == null) dmgFont = Resources.Load<Font>("UI/Peralta-Damage");
            var font = dmgFont != null ? dmgFont : UITheme.Font;
            string s = Mathf.RoundToInt(amount).ToString("N0");
            var go = new GameObject("데미지 " + s);
            // 물속 생물이면 숫자는 수면 위에 (물에 가려 안 보이는 것 방지)
            if (pos.y < Sea.Level + 0.3f && Spawner.I != null && Spawner.I.GroundY(pos) < Sea.Level) pos.y = Sea.Level + 0.3f;
            go.transform.position = pos + Random.insideUnitSphere * 0.1f;
            if (col == color) col = HeatColor(amount); // 보통 데미지: 클수록 주황·빨강 (크리티컬 등 따로 정한 색은 그대로)
            float cs = dmgSize * sizeMult * BigMult(amount); // 큰 한 방일수록 크게
            // 물(반투명)보다 나중에 그려서 안 가려지게. 테두리를 먼저, 글자를 그 위에
            if (dmgMat == null || dmgMat.mainTexture != font.material.mainTexture)
            {
                dmgMat = new Material(font.material); dmgMat.renderQueue = 3502;
                dmgOutlineMat = new Material(font.material); dmgOutlineMat.renderQueue = 3501;
            }
            var pop = go.AddComponent<DamagePopup>();
            // 아래쪽 그림자 (테두리는 없음)
            float ow = cs * 64f * 0.1f * outlineWidth; // 글자 크기에 비례한 거리 (m)
            pop.outlines.Add(MakeText(go.transform, s, font, cs, new Color(0f, 0f, 0f, 0.6f), dmgOutlineMat, new Vector3(ow * 0.8f, -ow * 2.2f, 0.006f)));
            pop.text = MakeText(go.transform, s, font, cs, col, dmgMat, Vector3.zero);
            pop.juicy = true;
            pop.wobSeed = Random.value * 10f;
            // 위로 튀면서 왼쪽 또는 오른쪽으로 (카메라 기준)
            var cam = Camera.main;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right; right.y = 0f; right.Normalize();
            pop.vel = Vector3.up * popUpSpeed * Random.Range(0.85f, 1.15f) + right * popSideSpeed * (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.5f, 1f);
            pop.ApplyJuice(0f);
        }

        /// 데미지 숫자 크기·흔들림 (age 초 지났을 때)
        void ApplyJuice(float a)
        {
            float s;
            if (a < punchTime) s = Mathf.Lerp(punchScale, 1f, Mathf.SmoothStep(0f, 1f, a / Mathf.Max(0.001f, punchTime))) * (a < punchTime * 0.35f ? Mathf.Lerp(0.6f, 1f, a / (punchTime * 0.35f)) : 1f);
            else { float u = a - punchTime; s = 1f + 0.22f * Mathf.Exp(-u * 12f) * Mathf.Cos(u * 38f); } // 탄력 있게 출렁이다 멈춤
            float lt = life > 0f ? life : lifetime;
            if (a > lt * 0.7f) s *= Mathf.Lerp(1f, 0.75f, (a - lt * 0.7f) / (lt * 0.3f)); // 사라질 때 살짝 작아짐
            transform.localScale = Vector3.one * s;
        }

        /// 글자 띄우기 (연못 돈·도박 결과 등). 물보다 앞에 그려짐
        public static void SpawnText(Vector3 pos, string s, Color col, float sizeMult, float lifeSec)
        {
            if (font == null) font = UITheme.Font;
            if (topMat == null) { topMat = new Material(font.material); topMat.renderQueue = 3501; } // 글자가 그림자보다 나중에(위에) 그려지게
            if (shadowMat == null) { shadowMat = new Material(font.material); shadowMat.renderQueue = 3500; }
            var go = new GameObject("글자 " + s);
            go.transform.position = pos;
            var t = go.AddComponent<TextMesh>();
            t.text = s;
            t.font = font;
            t.fontSize = 64;
            t.characterSize = size * sizeMult;
            t.anchor = TextAnchor.MiddleCenter;
            t.alignment = TextAlignment.Center;
            t.color = col;
            go.GetComponent<MeshRenderer>().sharedMaterial = topMat;
            // 읽기 쉽게 뒤에 어두운 그림자 글자
            var sg = new GameObject("그림자");
            sg.transform.SetParent(go.transform, false);
            sg.transform.localPosition = new Vector3(0.025f * sizeMult, -0.025f * sizeMult, 0.01f);
            var st = sg.AddComponent<TextMesh>();
            st.text = s; st.font = font; st.fontSize = 64; st.characterSize = size * sizeMult;
            st.anchor = TextAnchor.MiddleCenter; st.alignment = TextAlignment.Center;
            st.color = new Color(0f, 0f, 0f, 0.75f);
            sg.GetComponent<MeshRenderer>().sharedMaterial = shadowMat;
            var p = go.AddComponent<DamagePopup>();
            p.text = t;
            p.shadow = st;
            p.life = lifeSec;
        }

        void LateUpdate()
        {
            float lt = life > 0f ? life : lifetime;
            age += Time.deltaTime;
            if (juicy)
            {
                // 팍 튀어서 포물선으로 떨어짐
                vel += Vector3.down * popGravity * Time.deltaTime;
                transform.position += vel * Time.deltaTime;
                ApplyJuice(age);
            }
            else transform.position += Vector3.up * riseSpeed * Time.deltaTime;
            var cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
                if (juicy) transform.rotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(age * 46f + wobSeed) * 9f * Mathf.Exp(-age * 7f)); // 튀어나올 때 살짝 흔들림
            }
            var c = text.color;
            c.a = juicy ? Mathf.Clamp01(1f - (age / lt - 0.65f) / 0.35f) : Mathf.Clamp01(1f - (age / lt - 0.5f) * 2f);
            text.color = c;
            for (int i = 0; i < outlines.Count; i++) { var oc = outlines[i].color; oc.a = c.a * 0.6f; outlines[i].color = oc; }
            if (shadow != null) { var sc = shadow.color; sc.a = c.a * 0.75f; shadow.color = sc; }
            if (age >= lt) Destroy(gameObject);
        }
    }
}
