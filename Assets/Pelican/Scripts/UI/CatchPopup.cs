using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    /// 생물 옆에 톡 튀어나오는 작은 글자 (상점의 BUY 처럼)
    /// - 새 생물: "NEW!" + 이름 + 등급(등급 색)
    /// - 크리티컬: "크리티컬!" + "x배율"
    /// 크게 튀었다가 → 출렁이며 자리 잡고 → 위로 떠오르며 사라짐. 여러 개면 아래로 쌓임
    public class CatchPopup : MonoBehaviour
    {
        [Tooltip("떠 있는 시간 (초)")] public float hold = 1.8f;
        [Tooltip("사라지는 시간 (초)")] public float fade = 0.45f;
        /// 생물 몸 오른쪽 끝에서 화면 오른쪽·위로 띄우는 거리 (1080p 기준 픽셀)
        public static Vector2 sideOffset = new Vector2(40f, 30f);

        static Canvas canvas;
        static readonly List<CatchPopup> live = new List<CatchPopup>();

        Transform follow;
        Vector3 worldPos, localCenter;
        readonly Vector3[] localCorners = new Vector3[8];
        float height; // 쌓일 때 차지하는 높이
        float age;
        RectTransform rt;
        CanvasGroup group;
        Text mainT, subT, sub2T;
        Color mainCol;
        int side;        // 0 오른쪽, 1 왼쪽, 2 위, 3 아래 (생물 몸 기준), 4 펠리컨과 인벤토리 사이 (화면 고정)
        float jitter;    // 그 변을 따라 조금 어긋나게 (-1~1)
        bool stacks;     // NEW 처럼 여러 개면 밑으로 쌓임

        /// 새 생물 잡음
        public static void Show(Creature c)
        {
            if (c == null || c.data == null) return;
            var p = Make(c, 1.8f);
            Color gc = Names.GradeColor(c.data.grade);
            p.mainCol = DamagePopup.color; // 데미지 숫자와 같은 노랑
            p.mainT = p.Label("NEW", "NEW!", 34, new Vector2(0f, 30f), p.mainCol, DmgFont());
            p.subT = p.Label("이름", c.data.displayName, 24, new Vector2(0f, 6f), Color.white, KorFont());
            p.sub2T = p.Label("등급", Names.GradeNames[(int)c.data.grade], 16, new Vector2(0f, -13f), new Color(Mathf.Lerp(gc.r, 1f, 0.35f), Mathf.Lerp(gc.g, 1f, 0.35f), Mathf.Lerp(gc.b, 1f, 0.35f), 1f), DmgFont());
            p.height = 80f; p.stacks = true;
            p.Place(); p.Animate();
        }

        /// 크리티컬: 펠리컨과 인벤토리 사이 고정 자리에 "CRITICAL!" + 들어간 데미지 + x배율
        public static void ShowCrit(Creature c, float mult, float damage) { ShowCrit(c, mult, damage, 0, 1f); }

        /// combo 2 이상이면 그 아래에 "3 COMBO +20%" 한 줄 (물기 콤보)
        public static void ShowCrit(Creature c, float mult, float damage, int combo, float comboMult) { ShowCrit(c, mult, damage, combo, comboMult, "CRITICAL!"); }

        /// 총 헤드샷: 크리티컬 칸에 "HEADSHOT!" + 들어간 데미지 + x배율
        public static void ShowHeadshot(Creature c, float mult, float damage) { ShowCrit(c, mult, damage, 0, 1f, "HEADSHOT!"); }

        static void ShowCrit(Creature c, float mult, float damage, int combo, float comboMult, string title)
        {
            if (c == null) return;
            // 크리티컬은 한 번에 하나만 (새로 터지면 이전 것은 바로 사라짐)
            for (int i = live.Count - 1; i >= 0; i--) if (live[i] != null && live[i].side == 4) Destroy(live[i].gameObject);
            var p = Make(c, 1.1f, 4);
            p.mainCol = new Color(1f, 0.3f, 0.24f, 1f); // 크리티컬 숫자보다 살짝 연한 빨강
            p.mainT = p.Label("CRITICAL", title, 28, new Vector2(0f, 14f), p.mainCol, DmgFont());
            string dmg = "<color=#" + ColorUtility.ToHtmlStringRGB(DamagePopup.critColor) + ">" + Mathf.RoundToInt(damage).ToString("N0") + "</color>";
            string x = "<size=20><color=#" + ColorUtility.ToHtmlStringRGB(DamagePopup.color) + ">  x" + mult.ToString(mult >= 10f ? "0" : "0.0") + "</color></size>";
            p.subT = p.Label("데미지", dmg + x, 30, new Vector2(0f, -12f), Color.white, DmgFont());
            p.subT.supportRichText = true;
            p.height = 70f;
            if (combo >= 2)
            {
                string pct = "<size=18><color=#" + ColorUtility.ToHtmlStringRGB(DamagePopup.color) + ">  +" + Mathf.RoundToInt((comboMult - 1f) * 100f) + "%</color></size>";
                p.sub2T = p.Label("콤보", combo + " COMBO" + pct, 26, new Vector2(0f, -42f), new Color(1f, 0.62f, 0.2f, 1f), DmgFont());
                p.sub2T.supportRichText = true;
                p.height = 100f;
            }
            p.Place(); p.Animate();
        }

        /// 안내 글자 (탄약 주움 등): 크리티컬과 같은 자리 (펠리컨과 인벤토리 사이)
        public static void ShowInfo(string main, string sub)
        {
            EnsureCanvas();
            for (int i = live.Count - 1; i >= 0; i--) if (live[i] != null && live[i].side == 4) Destroy(live[i].gameObject);
            var go = new GameObject("안내 글자", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvas.transform, false);
            var p = go.AddComponent<CatchPopup>();
            p.hold = 1.2f; p.side = 4;
            p.rt = (RectTransform)go.transform;
            p.rt.anchorMin = p.rt.anchorMax = p.rt.pivot = new Vector2(0.5f, 0.5f);
            p.rt.sizeDelta = new Vector2(400f, 120f);
            p.group = go.GetComponent<CanvasGroup>(); p.group.blocksRaycasts = false; p.group.interactable = false;
            live.Add(p);
            p.mainCol = DamagePopup.color;
            p.mainT = p.Label("안내", main, 28, new Vector2(0f, 14f), p.mainCol, DmgFont());
            if (!string.IsNullOrEmpty(sub)) p.subT = p.Label("안내2", sub, 18, new Vector2(0f, -10f), new Color(1f, 1f, 1f, 0.85f), DmgFont());
            p.height = 60f;
            p.Place(); p.Animate();
        }

        static CatchPopup Make(Creature c, float holdSec, int side = 0)
        {
            EnsureCanvas();
            var go = new GameObject("생물 옆 글자", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvas.transform, false);
            var p = go.AddComponent<CatchPopup>();
            p.hold = holdSec;
            p.follow = c.transform;
            p.worldPos = c.transform.position;
            // 몸 가운데 (모델 기준)
            var rs = c.GetComponentsInChildren<Renderer>();
            Vector3 ctr = c.transform.position; bool any = false; Bounds b = new Bounds();
            foreach (var r in rs) { if (r == null || r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null || r.name == "바탕" || r.name == "체력") continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (any) ctr = b.center; else b = new Bounds(ctr, Vector3.one * 0.5f);
            p.localCenter = c.transform.InverseTransformPoint(ctr);
            for (int i = 0; i < 8; i++)
                p.localCorners[i] = c.transform.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
            p.side = side;
            p.rt = (RectTransform)go.transform;
            p.rt.anchorMin = p.rt.anchorMax = new Vector2(0.5f, 0.5f);
            p.rt.pivot = side == 0 ? new Vector2(0f, 0.5f) : side == 1 ? new Vector2(1f, 0.5f) : side == 2 ? new Vector2(0.5f, 0f) : side == 3 ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f);
            p.rt.sizeDelta = new Vector2(400f, 120f);
            p.group = go.GetComponent<CanvasGroup>();
            p.group.blocksRaycasts = false; p.group.interactable = false;
            live.Add(p);
            return p;
        }

        static void EnsureCanvas()
        {
            if (canvas != null) return;
            var cgo = new GameObject("생물 옆 글자 화면", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35; // HUD 위, 피격 테두리·일시정지 화면 아래
            var sc = cgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 1f;
        }

        static Font dmgFont, korFont;
        /// 데미지 숫자와 같은 글꼴 (영어·숫자)
        static Font DmgFont() { if (dmgFont == null) dmgFont = Resources.Load<Font>("UI/Peralta-Damage"); return dmgFont != null ? dmgFont : UITheme.Font; }
        /// 얇은 한글 글꼴 (생물 이름)
        static Font KorFont() { if (korFont == null) korFont = Resources.Load<Font>("UI/Orbit-Regular"); return korFont != null ? korFont : UITheme.Font; }

        /// 테두리·그림자 없는 글자 (데미지 숫자처럼 담백하게)
        Text Label(string name, string s, int size, Vector2 pos, Color col, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            float ax = side == 0 ? 0f : side == 1 ? 1f : 0.5f; // 오른쪽에 뜨면 왼쪽 정렬, 왼쪽에 뜨면 오른쪽 정렬, 위·아래면 가운데
            r.anchorMin = r.anchorMax = new Vector2(ax, 0.5f);
            r.pivot = new Vector2(ax, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(600f, size * 1.5f);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.text = s; t.color = col;
            t.alignment = side == 0 ? TextAnchor.MiddleLeft : side == 1 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        void LateUpdate()
        {
            age += Time.unscaledDeltaTime;
            if (age > hold + fade) { live.Remove(this); Destroy(gameObject); return; }
            Place();
            Animate();
        }

        /// 생물 몸(화면에서 본 범위)의 오른쪽·왼쪽·위·아래 바깥에 띄움 (화면 밖·카메라 뒤면 화면 안쪽으로)
        static Transform pelican; static RectTransform invRect;
        /// 펠리컨(화면)과 인벤토리 칸 위쪽의 가운데
        Vector2 BetweenPelicanAndInventory(RectTransform crt, Vector2 half)
        {
            if (pelican == null) { var pi = FindFirstObjectByType<PelicanInteractor>(); if (pi != null) pelican = pi.transform; }
            if (invRect == null) { var g = GameObject.Find("Inventory (인벤토리)"); if (g != null) invRect = g.transform as RectTransform; }
            float invTop = -half.y + 105f / 888f * 2f * half.y; // 못 찾으면 화면 아래 12%
            if (invRect != null)
            {
                var w = new Vector3[4]; invRect.GetWorldCorners(w); // 오버레이 캔버스: 월드 = 화면 좌표
                Vector2 lp; if (RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, new Vector2(w[1].x, w[1].y), null, out lp)) invTop = lp.y;
            }
            Vector2 pel = new Vector2(0f, -half.y * 0.1f);
            var cam = Camera.main;
            if (pelican != null && cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(pelican.position);
                Vector2 lp; if (sp.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, sp, null, out lp)) pel = lp;
            }
            return new Vector2(Mathf.Clamp(pel.x, -half.x * 0.5f, half.x * 0.5f), Mathf.Lerp(invTop, Mathf.Max(pel.y, invTop + 80f), 0.5f));
        }

        void Place()
        {
            if (side == 4)
            {
                var crt4 = (RectTransform)canvas.transform;
                Vector2 h4 = crt4.rect.size * 0.5f;
                float rise4 = age > hold ? (age - hold) / fade * 30f : Mathf.Min(age, hold) * 6f;
                rt.anchoredPosition = BetweenPelicanAndInventory(crt4, h4) + new Vector2(0f, rise4);
                return;
            }
            if (follow != null) worldPos = follow.TransformPoint(localCenter);
            var cam = Camera.main;
            var crt = (RectTransform)canvas.transform;
            Vector2 half = crt.rect.size * 0.5f;
            Vector2 c = new Vector2(0f, half.y * 0.2f);
            Vector2 mn = c, mx = c;
            if (cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(worldPos);
                Vector2 lp;
                if (sp.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, sp, null, out lp))
                {
                    c = lp; mn = lp; mx = lp;
                    if (follow != null)
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 cs = cam.WorldToScreenPoint(follow.TransformPoint(localCorners[i]));
                            Vector2 cl;
                            if (cs.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, cs, null, out cl)) { mn = Vector2.Min(mn, cl); mx = Vector2.Max(mx, cl); }
                        }
                    // 아주 크게 가까이 있으면 너무 멀리 가지 않게
                    Vector2 lim = new Vector2(half.x * 0.45f, half.y * 0.45f);
                    mn = Vector2.Max(mn, c - lim); mx = Vector2.Min(mx, c + lim);
                }
            }
            const float gap = 40f;
            Vector2 hs = (mx - mn) * 0.5f;
            Vector2 local;
            switch (side)
            {
                case 1: local = new Vector2(mn.x - gap, c.y + jitter * hs.y); break;
                case 2: local = new Vector2(c.x + jitter * hs.x, mx.y + gap + 95f); break; // 위: 생물 이름표 위로
                case 3: local = new Vector2(c.x + jitter * hs.x, mn.y - gap); break;
                default: local = new Vector2(mx.x + gap, c.y + 30f + jitter * hs.y); break;
            }
            // NEW 처럼 쌓이는 글자: 먼저 뜬 글자들 밑으로
            if (stacks)
            {
                int idx = live.IndexOf(this);
                for (int i = 0; i < idx; i++) if (live[i] != null && live[i].stacks) local.y -= live[i].height;
            }
            float wHalf = 170f;
            float x0 = side == 0 ? -half.x + 20f : side == 1 ? -half.x + 340f : -half.x + wHalf;
            float x1 = side == 0 ? half.x - 340f : side == 1 ? half.x - 20f : half.x - wHalf;
            local.x = Mathf.Clamp(local.x, x0, x1);
            local.y = Mathf.Clamp(local.y, -half.y + (side == 3 ? 160f : 120f), half.y - (side == 2 ? 160f : 80f));
            float rise = age > hold ? (age - hold) / fade * 40f : Mathf.Min(age, hold) * 8f;
            rt.anchoredPosition = local + new Vector2(0f, rise);
        }

        void Animate()
        {
            // 톡: 작게 → 크게(1.35) → 출렁이며 1
            float pop = age < 0.08f ? Mathf.Lerp(0.6f, 1.12f, age / 0.08f) : 1f + 0.12f * Mathf.Exp(-(age - 0.08f) * 10f) * Mathf.Cos((age - 0.08f) * 20f); // 살짝만 톡
            float a = age < hold ? 1f : 1f - (age - hold) / fade;
            group.alpha = Mathf.Clamp01(a);
            mainT.rectTransform.localScale = Vector3.one * pop;
            mainT.color = mainCol;
            if (subT != null) subT.rectTransform.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - 0.07f) / 0.16f)), 1f);
            if (sub2T != null) sub2T.rectTransform.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - 0.14f) / 0.16f)), 1f);
        }

        void OnDestroy() { live.Remove(this); }
    }
}
