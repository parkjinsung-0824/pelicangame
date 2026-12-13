using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Pelican
{
    /// Tab 을 누르고 있는 동안 "내 뱃속" 화면 (게임은 안 멈춤)
    /// 왼쪽: 펠리컨 정면 실루엣(늘 같은 모양, Resources/UI/belly_pelican) 안에 먹은 생물들이 둥둥 떠 있음
    /// 오른쪽: 먹은 생물 목록 (최근에 먹은 게 맨 앞 = 다음에 G 로 토하는 것)
    public class BellyUI : MonoBehaviour
    {
        [Tooltip("배경 어둡기")] public float backdropAlpha = 0.72f;
        [Tooltip("실루엣 안에 보여줄 최대 생물 수")] public int maxFishInside = 40;
        [Tooltip("오른쪽 목록에 보여줄 최대 칸 수 (넘으면 +N)")] public int maxCards = 16;
        [Tooltip("열리고 닫히는 시간 (초)")] public float fadeTime = 0.12f;

        // 색 (한 곳에서 관리)
        static readonly Color cText = new Color(0.94f, 0.96f, 0.98f, 1f);
        static readonly Color cSub = new Color(0.94f, 0.96f, 0.98f, 0.55f);
        static readonly Color cLine = new Color(1f, 1f, 1f, 0.10f);
        static readonly Color cPanel = new Color(0.07f, 0.09f, 0.12f, 0.88f);
        static readonly Color cCard = new Color(1f, 1f, 1f, 0.05f);
        static readonly Color cSil = new Color(0.43f, 0.53f, 0.66f, 0.55f);
        static readonly Color cAccent = new Color(1f, 0.80f, 0.30f, 1f);
        static readonly Color cBar = new Color(0.36f, 0.80f, 0.72f, 1f);

        /// 테스트용: 켜면 Tab 없이도 열림
        public static bool debugOpen;
        const int CaptureLayer = 30; // (예비) 펠리컨 찍을 때만 잠깐 쓰는 빈 레이어
        static BellyUI inst;

        Canvas canvas; CanvasGroup group;
        RectTransform leftPanel, rightPanel, fishLayer, cardGrid, fullBar;
        Image silhouette; Text countNum, fullNum, moreT, emptyT;
        Texture2D silTex; Sprite silSprite;
        readonly List<Vector2> bellyPoints = new List<Vector2>(); // 실루엣 안 (몸통 쪽) 점들, 0~1
        readonly List<RectTransform> fishImgs = new List<RectTransform>();
        readonly List<Vector2> fishBase = new List<Vector2>();
        readonly List<float> fishPhase = new List<float>();
        float alpha; bool showing; int builtCount = -1, builtSig; float builtFull = -1f;
        Font kor;
        Sprite sRound, sRoundSmall, sPill, sFrame, sKey;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            debugOpen = false;
            if (inst != null) return;
            var go = new GameObject("뱃속 화면 (Tab)");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<BellyUI>();
        }

        void Update()
        {
            var gm = GameManager.I;
            var k = Keyboard.current;
            bool want = ((k != null && k.tabKey.isPressed) || debugOpen) && gm != null && gm.player != null && !gm.inputBlocked;
            if (want && canvas == null) Build();
            if (want && !showing) { showing = true; Refresh(true); }
            if (!want && showing) showing = false;
            if (canvas == null) return;
            alpha = Mathf.MoveTowards(alpha, showing ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
            group.alpha = alpha;
            canvas.enabled = alpha > 0.001f;
            if (!canvas.enabled) return;
            if (showing) Refresh(false);
            float s = Mathf.Lerp(0.97f, 1f, alpha); // 살짝 커지며 등장
            leftPanel.localScale = rightPanel.localScale = new Vector3(s, s, 1f);
            float t = Time.unscaledTime; // 뱃속 생물들 둥둥
            for (int i = 0; i < fishImgs.Count; i++)
            {
                if (fishImgs[i] == null) continue;
                float ph = fishPhase[i];
                fishImgs[i].anchoredPosition = fishBase[i] + new Vector2(Mathf.Sin(t * 0.9f + ph) * 3f, Mathf.Sin(t * 1.3f + ph * 1.7f) * 4f);
                fishImgs[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.7f + ph) * 7f);
            }
        }

        // ---------- 화면 만들기 ----------
        void Build()
        {
            kor = Resources.Load<Font>("UI/HEEJOY-Bold"); if (kor == null) kor = UITheme.Font;
            sRound = Resources.Load<Sprite>("UI/ui_round"); sRoundSmall = Resources.Load<Sprite>("UI/ui_round_small");
            sPill = Resources.Load<Sprite>("UI/ui_pill"); sFrame = Resources.Load<Sprite>("UI/ui_frame_thin"); sKey = Resources.Load<Sprite>("UI/key_cap");

            var cgo = new GameObject("뱃속 화면", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 34; canvas.enabled = false;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
            group = cgo.GetComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            var root = cgo.transform;

            var bg = NewImage("어두운 배경", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.color = new Color(0.02f, 0.03f, 0.05f, backdropAlpha);

            // ── 머리말: 왼쪽 제목, 오른쪽 숫자 두 개, 아래 얇은 선 ──
            var eyebrow = NewText("작은 제목", root, "STOMACH", kor, 18, new Vector2(0f, 1f), new Vector2(120f, -100f), new Vector2(400f, 24f), TextAnchor.MiddleLeft, cSub);
            eyebrow.rectTransform.pivot = new Vector2(0f, 0.5f);
            var title = NewText("제목", root, "내 뱃속", kor, 52, new Vector2(0f, 1f), new Vector2(120f, -140f), new Vector2(600f, 64f), TextAnchor.MiddleLeft, cText);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);

            countNum = Stat(root, "먹은 생물", new Vector2(-420f, -128f));
            fullNum = Stat(root, "배부름", new Vector2(-120f, -128f));
            var barBg = NewImage("배부름 바탕", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-120f, -172f), new Vector2(220f, 6f));
            barBg.rectTransform.pivot = new Vector2(1f, 0.5f); barBg.color = new Color(1f, 1f, 1f, 0.12f); Round(barBg, sPill);
            var bar = NewImage("배부름 막대", barBg.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 0f));
            bar.rectTransform.pivot = new Vector2(0f, 0.5f); bar.color = cBar; Round(bar, sPill);
            fullBar = bar.rectTransform;

            var line = NewImage("구분선", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -198f), new Vector2(-240f, 2f));
            line.color = cLine;

            // ── 왼쪽: 펠리컨 실루엣 + 뱃속 생물 ──
            leftPanel = NewRect("왼쪽 (펠리컨)", root, new Vector2(0.27f, 0.5f), new Vector2(0f, -80f), new Vector2(700f, 700f));
            var lp = NewImage("왼쪽 바탕", leftPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lp.color = cPanel; Round(lp, sRound);
            var ll = NewText("왼쪽 제목", leftPanel, "몸 속", kor, 24, new Vector2(0f, 1f), new Vector2(32f, -34f), new Vector2(300f, 32f), TextAnchor.MiddleLeft, cSub);
            ll.rectTransform.pivot = new Vector2(0f, 0.5f);
            var silRect = NewRect("실루엣 자리", leftPanel, new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(620f, 620f));
            silhouette = NewImage("펠리컨 실루엣", silRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            silhouette.preserveAspect = true; silhouette.color = Color.clear; // 실루엣 준비 전엔 안 보이게
            var mask = silhouette.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = true;
            fishLayer = NewRect("뱃속 생물", silhouette.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 620f));

            // ── 오른쪽: 먹은 생물 목록 ──
            rightPanel = NewRect("오른쪽 (먹은 것)", root, new Vector2(0.715f, 0.5f), new Vector2(0f, -80f), new Vector2(900f, 700f));
            var rp = NewImage("목록 바탕", rightPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rp.color = cPanel; Round(rp, sRound);
            var rl = NewText("목록 제목", rightPanel, "먹은 순서", kor, 24, new Vector2(0f, 1f), new Vector2(32f, -34f), new Vector2(300f, 32f), TextAnchor.MiddleLeft, cSub);
            rl.rectTransform.pivot = new Vector2(0f, 0.5f);
            var rh = NewText("순서 안내", rightPanel, "최근  →  오래된", kor, 18, new Vector2(1f, 1f), new Vector2(-32f, -34f), new Vector2(300f, 28f), TextAnchor.MiddleRight, new Color(cSub.r, cSub.g, cSub.b, 0.4f));
            rh.rectTransform.pivot = new Vector2(1f, 0.5f);
            cardGrid = NewRect("칸들", rightPanel, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(836f, 590f));
            cardGrid.pivot = new Vector2(0.5f, 1f);
            var gl = cardGrid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(200f, 140f); gl.spacing = new Vector2(12f, 10f); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4; gl.childAlignment = TextAnchor.UpperLeft;
            moreT = NewText("더 있음", rightPanel, "", kor, 20, new Vector2(1f, 0f), new Vector2(-32f, 28f), new Vector2(300f, 30f), TextAnchor.MiddleRight, cSub);
            moreT.rectTransform.pivot = new Vector2(1f, 0.5f);
            emptyT = NewText("비었음", rightPanel, "아직 아무것도 안 먹었어요", kor, 30, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 50f), TextAnchor.MiddleCenter, cSub);

            // ── 목록 아래: 키 안내 (핫바와 안 겹치게 패널 안에) ──
            var foot = NewRect("아래 안내", rightPanel, new Vector2(0f, 0f), new Vector2(32f, 28f), new Vector2(10f, 10f));
            var key = NewImage("G 키", foot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(32f, 35f));
            if (sKey != null) { key.sprite = sKey; key.color = new Color(1f, 1f, 1f, 0.9f); } else { key.color = new Color(1f, 1f, 1f, 0.2f); Round(key, sRoundSmall); }
            NewText("G", key.transform, "G", kor, 19, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(32f, 32f), TextAnchor.MiddleCenter, new Color(0.1f, 0.12f, 0.15f, 1f));
            var ft = NewText("안내 글", foot, "마지막에 먹은 것부터 토하기", kor, 20, new Vector2(0.5f, 0.5f), new Vector2(42f, 0f), new Vector2(460f, 32f), TextAnchor.MiddleLeft, cSub);
            ft.rectTransform.pivot = new Vector2(0f, 0.5f);
        }

        /// 큰 숫자 + 작은 이름표 (오른쪽 정렬)
        Text Stat(Transform root, string label, Vector2 pos)
        {
            var num = NewText(label + " 숫자", root, "0", kor, 40, new Vector2(1f, 1f), pos + new Vector2(0f, 4f), new Vector2(280f, 48f), TextAnchor.MiddleRight, cText);
            num.rectTransform.pivot = new Vector2(1f, 0.5f);
            var lab = NewText(label + " 이름", root, label, kor, 18, new Vector2(1f, 1f), pos + new Vector2(0f, -30f), new Vector2(280f, 24f), TextAnchor.MiddleRight, cSub);
            lab.rectTransform.pivot = new Vector2(1f, 0.5f);
            return num;
        }

        static void Round(Image im, Sprite sp) { if (sp == null) return; im.sprite = sp; im.type = Image.Type.Sliced; }

        // ---------- 내용 갱신 (먹은 게 바뀌었을 때만 다시 만듦) ----------
        void Refresh(bool opening)
        {
            var gm = GameManager.I; if (gm == null || gm.player == null) return;
            var inter = gm.player.GetComponent<PelicanInteractor>(); if (inter == null) return;
            var eaten = inter.eaten;
            int sig = 17; foreach (var r in eaten) sig = sig * 31 + (r.data != null ? r.data.GetInstanceID() : 0) + (int)r.tier * 7 + (r.cooked ? 3 : 0);
            if (silTex == null) LoadSilhouette(gm.player);
            var st = gm.player;
            float full = st.MaxHunger > 0f ? Mathf.Clamp01(st.hunger / st.MaxHunger) : 0f;
            if (Mathf.Abs(full - builtFull) > 0.001f)
            {
                builtFull = full;
                fullNum.text = Mathf.RoundToInt(full * 100f) + "%";
                fullBar.sizeDelta = new Vector2(220f * full, 0f);
            }
            if (!opening && eaten.Count == builtCount && sig == builtSig) return;
            builtCount = eaten.Count; builtSig = sig;

            countNum.text = eaten.Count.ToString();
            emptyT.gameObject.SetActive(eaten.Count == 0);

            // 오른쪽 칸 (최근 것부터)
            for (int i = cardGrid.childCount - 1; i >= 0; i--) Destroy(cardGrid.GetChild(i).gameObject);
            int shown = 0;
            for (int i = eaten.Count - 1; i >= 0 && shown < maxCards; i--, shown++) MakeCard(eaten[i], i == eaten.Count - 1);
            moreT.text = eaten.Count > maxCards ? "+ " + (eaten.Count - maxCards) + "마리 더" : "";

            // 왼쪽 뱃속 생물
            foreach (var f in fishImgs) if (f != null) Destroy(f.gameObject);
            fishImgs.Clear(); fishBase.Clear(); fishPhase.Clear();
            if (bellyPoints.Count == 0) return;
            var rnd = new System.Random(sig);
            var used = new List<Vector2>();
            Vector2 area = fishLayer.sizeDelta;
            int n = Mathf.Min(eaten.Count, maxFishInside);
            for (int i = 0; i < n; i++)
            {
                var r = eaten[eaten.Count - 1 - i];
                if (r.data == null) continue;
                Vector2 best = bellyPoints[rnd.Next(bellyPoints.Count)]; float bestD = -1f; // 겹치지 않게 가장 먼 자리
                for (int k = 0; k < 12; k++)
                {
                    var p = bellyPoints[rnd.Next(bellyPoints.Count)]; float md = 9f;
                    foreach (var u in used) md = Mathf.Min(md, (u - p).sqrMagnitude);
                    if (md > bestD) { bestD = md; best = p; }
                }
                used.Add(best);
                var go = new GameObject(r.data.displayName, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(fishLayer, false);
                var rt = (RectTransform)go.transform;
                float sz = Mathf.Clamp(118f * Mathf.Sqrt(Mathf.Max(0.3f, r.data.visualLength)) * Mathf.Lerp(0.85f, 1.15f, Mathf.InverseLerp(0.5f, 2f, r.size)), 80f, 200f);
                rt.sizeDelta = new Vector2(sz, sz);
                var im = go.GetComponent<Image>(); im.raycastTarget = false; im.preserveAspect = true;
                if (r.data.icon != null) im.sprite = r.data.icon; else im.color = Names.GradeColor(r.data.grade);
                if (r.cooked) im.color = new Color(0.8f, 0.6f, 0.45f, 1f); // 구운 건 갈색빛
                var pos = new Vector2((best.x - 0.5f) * area.x, (best.y - 0.5f) * area.y);
                rt.anchoredPosition = pos;
                rt.localScale = new Vector3(rnd.Next(2) == 0 ? 1f : -1f, 1f, 1f); // 방향 섞기
                fishImgs.Add(rt); fishBase.Add(pos); fishPhase.Add((float)rnd.NextDouble() * 10f);
            }
        }

        void MakeCard(EatenRecord r, bool next)
        {
            Color gc = r.data != null ? Names.GradeColor(r.data.grade) : Color.gray;
            var card = new GameObject(r.data != null ? r.data.displayName : "?", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(cardGrid, false);
            var bg = card.GetComponent<Image>(); bg.color = next ? new Color(1f, 1f, 1f, 0.10f) : cCard; bg.raycastTarget = false; Round(bg, sRoundSmall);
            // 왼쪽 등급 색 띠
            var strip = NewImage("등급 띠", card.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(6f, 0f), new Vector2(4f, -24f));
            strip.rectTransform.pivot = new Vector2(0f, 0.5f); strip.color = gc; Round(strip, sPill);
            // 특별 크기(보라·금·네온) 테두리 / 다음에 토할 것 테두리
            if (r.tier != SizeTier.Normal || next)
            {
                var fr = NewImage("테두리", card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                fr.color = next ? new Color(cAccent.r, cAccent.g, cAccent.b, 0.9f) : Names.TierColor(r.tier); Round(fr, sFrame);
            }
            var ic = NewImage("아이콘", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(92f, 62f));
            ic.rectTransform.pivot = new Vector2(0.5f, 1f); ic.preserveAspect = true;
            if (r.data != null && r.data.icon != null) { ic.sprite = r.data.icon; ic.color = r.cooked ? new Color(0.8f, 0.6f, 0.45f, 1f) : Color.white; }
            else ic.color = gc;
            string name = r.data != null ? r.data.displayName : "?";
            NewText("이름", card.transform, name, kor, 24, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(190f, 30f), TextAnchor.MiddleCenter, cText);
            string sub = (r.data != null ? Names.GradeNames[(int)r.data.grade] : "") + "  ·  ×" + r.size.ToString("0.00") + (r.cooked ? "  ·  구움" : "");
            NewText("정보", card.transform, sub, kor, 15, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(190f, 22f), TextAnchor.MiddleCenter, new Color(Mathf.Lerp(gc.r, 1f, 0.35f), Mathf.Lerp(gc.g, 1f, 0.35f), Mathf.Lerp(gc.b, 1f, 0.35f), 0.9f));
            if (next)
            {
                var badge = NewImage("다음 표시", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(72f, 24f));
                badge.rectTransform.pivot = new Vector2(1f, 1f); badge.color = cAccent; Round(badge, sPill);
                NewText("다음 글", badge.transform, "다음", kor, 15, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(72f, 24f), TextAnchor.MiddleCenter, new Color(0.12f, 0.1f, 0.05f, 1f));
            }
        }

        // ---------- 펠리컨 실루엣 (늘 같은 모양) ----------
        void LoadSilhouette(PelicanStats pl)
        {
            // 미리 만들어 둔 정면 기본자세 실루엣 (흰색, 알파만 모양). 없으면 지금 펠리컨을 찍음
            var src = Resources.Load<Texture2D>("UI/belly_pelican");
            if (src != null && src.isReadable)
            {
                silTex = src;
                silSprite = Sprite.Create(silTex, new Rect(0, 0, silTex.width, silTex.height), new Vector2(0.5f, 0.5f), 100f);
                silhouette.sprite = silSprite; silhouette.color = cSil;
                CollectBellyPoints(silTex.GetPixels32(), silTex.width, silTex.height);
                return;
            }
            CapturePelican(pl);
        }

        /// 몸통: 아래쪽 절반에서 주변이 꽉 찬 점만 (목·머리·다리·날개 끝 빼고)
        void CollectBellyPoints(Color32[] px, int W, int H)
        {
            int minX = W, maxX = 0, minY = H, maxY = 0;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (px[y * W + x].a > 0) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
            bellyPoints.Clear();
            if (maxX < minX) return;
            int step = Mathf.Max(2, W / 85), pad = Mathf.Max(4, W * 22 / 512);
            int bellyTop = minY + Mathf.RoundToInt((maxY - minY) * 0.5f);
            for (int y = minY; y <= bellyTop; y += step)
                for (int x = minX; x <= maxX; x += step)
                {
                    if (px[y * W + x].a == 0) continue;
                    bool solid = true;
                    for (int k = 0; k < 8 && solid; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        int xx = x + Mathf.RoundToInt(Mathf.Cos(a) * pad), yy = y + Mathf.RoundToInt(Mathf.Sin(a) * pad);
                        if (xx < 0 || yy < 0 || xx >= W || yy >= H || px[yy * W + xx].a == 0) solid = false;
                    }
                    if (solid) bellyPoints.Add(new Vector2((x + 0.5f) / W, (y + 0.5f) / H));
                }
        }

        /// (예비) 실루엣 그림이 없을 때만: 지금 펠리컨을 정면에서 찍어서 실루엣으로
        void CapturePelican(PelicanStats pl)
        {
            var rends = new List<Renderer>();
            foreach (var r in pl.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.GetComponentInParent<Creature>() != null || r.GetComponentInParent<WorldItem>() != null) continue;
                rends.Add(r);
            }
            if (rends.Count == 0) return;
            var layers = new int[rends.Count]; var wasOn = new bool[rends.Count];
            for (int i = 0; i < rends.Count; i++) { layers[i] = rends[i].gameObject.layer; rends[i].gameObject.layer = CaptureLayer; wasOn[i] = rends[i].enabled; rends[i].enabled = true; }
            Bounds b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
            const int S = 512;
            var rt = RenderTexture.GetTemporary(S, S, 24, RenderTextureFormat.ARGB32);
            var cgo = new GameObject("펠리컨 찍는 카메라 (임시)");
            try
            {
                var cam = cgo.AddComponent<Camera>();
                cam.enabled = false; cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = 1 << CaptureLayer;
                float half = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z)) * 1.02f;
                cam.orthographicSize = half;
                Vector3 side = pl.transform.forward;
                cam.transform.position = b.center + side * (half * 4f);
                cam.transform.rotation = Quaternion.LookRotation(-side, Vector3.up);
                cam.nearClipPlane = 0.01f; cam.farClipPlane = half * 8f;
                var ad = cgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                ad.renderPostProcessing = false; ad.renderShadows = false;
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                silTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "펠리컨 실루엣", wrapMode = TextureWrapMode.Clamp };
                silTex.ReadPixels(new Rect(0, 0, S, S), 0, 0);
                RenderTexture.active = prev;
                cam.targetTexture = null;
            }
            finally
            {
                for (int i = 0; i < rends.Count; i++) if (rends[i] != null) { rends[i].gameObject.layer = layers[i]; rends[i].enabled = wasOn[i]; }
                Destroy(cgo);
                RenderTexture.ReleaseTemporary(rt);
            }
            var px = silTex.GetPixels32();
            for (int i = 0; i < px.Length; i++) { var c = px[i]; bool on = c.a > 40 || (c.r + c.g + c.b) > 30; px[i] = on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0); }
            silTex.SetPixels32(px); silTex.Apply();
            silSprite = Sprite.Create(silTex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            silhouette.sprite = silSprite; silhouette.color = cSil;
            CollectBellyPoints(px, S, S);
        }

        // ---------- UI 도우미 ----------
        static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static Image NewImage(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var im = go.GetComponent<Image>(); im.raycastTarget = false;
            return im;
        }

        static Text NewText(string name, Transform parent, string s, Font f, int size, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.text = s; t.font = f; t.fontSize = size; t.color = col; t.alignment = align; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
