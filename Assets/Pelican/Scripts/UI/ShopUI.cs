using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    /// 집 섬 상점: 화면 아래 진열대 (가운데 물건을 크게, 좌우로 넘기기). 창 바탕 없이 아래쪽만 어둡게.
    /// 위: Shop 제목 · 종류 탭 (All / Supplies / Drink / Guns / Ammo / Boats) · 오른쪽 위 돈
    /// 가운데: 고른 물건 이름 · 설명 한 줄 · 가격
    /// 조작: A/D(←/→)·마우스 휠·옆 물건 클릭 = 넘기기, Q/R·탭 클릭 = 종류, E·가운데 물건 클릭·[E] Buy 클릭 = 사기, ESC·[ESC] Close 클릭 = 닫기
    /// 화면은 실행할 때 코드로 만듦 (예전 카드 창 Panel 은 숨기기만 함)
    public class ShopUI : MonoBehaviour
    {
        public static ShopUI I { get; private set; }

        public GameObject root;
        [Header("예전 카드 창 (안 씀, 숨김)")]
        public RectTransform grid;
        public GameObject slotTemplate;
        public Text coinText;
        public Button closeButton;
        public Button buyButton;

        [Header("진열대")]
        [Tooltip("물건 사이 간격 (px, 1920x1080 기준)")] public float spacing = 250f;
        [Tooltip("가운데(고른) 물건 그림 크기")] public float bigSize = 300f;
        [Tooltip("옆 물건 그림 크기")] public float smallSize = 170f;
        [Tooltip("넘길 때 미끄러지는 빠르기")] public float slideSpeed = 12f;
        [Tooltip("옆 물건 진하기")] [Range(0f, 1f)] public float sideAlpha = 0.55f;
        [Tooltip("양옆으로 보이는 물건 수")] public int visibleSide = 4;

        // 하위 호환용 (예전 설정값)
        [HideInInspector] public float wheelStep = 120f;
        [HideInInspector] public float scrollSmooth = 14f;

        static readonly string[] CatNames = { "All", "Supplies", "Drink", "Guns", "Ammo", "Boats" };

        class Slot
        {
            public RectTransform rt, iconRt;
            public Image icon;
            public CanvasGroup group;
            public Text price, nameOnly;
            public ShopItemData data;
        }

        RectTransform ui;
        Font peralta, bitter;
        Sprite coinSprite;
        Text coinsT, nameT, descT, priceT, buyT, closeT, hintT;
        Image priceCoin;
        RectTransform priceRow, carousel, tabLine;
        readonly List<Text> tabs = new List<Text>();
        readonly List<Slot> slots = new List<Slot>();
        readonly List<ShopItemData> list = new List<ShopItemData>();
        int cat, sel;
        float pos;        // 진열대가 지금 보여주는 자리 (부드럽게 sel 을 따라감)
        float wheelAcc;
        int openFrame;
        float punch, shake; // 샀을 때 그림 통 튀기 / 돈 모자랄 때 가격 흔들기
        // 샀을 때 표시: 가운데 물건 오른쪽 위에 "BUY" (같은 물건을 연달아 사면 "BUY x2", "BUY x3"…)
        Text boughtT;
        float boughtAge = 99f, lastBuyTime = -99f;
        int buyCombo;
        ShopItemData lastBought;

        public bool IsOpen { get { return root.activeSelf; } }

        void Awake() { I = this; }

        void Start()
        {
            root.SetActive(false);
            Build();
        }

        // ---------------- 화면 만들기 ----------------
        void Build()
        {
            if (ui != null) return;
            peralta = UITheme.Font;
            bitter = Resources.Load<Font>("UI/Bitter-Medium");
            if (bitter == null) bitter = peralta;
            // 예전 카드 창 숨기기 (지우지 않음)
            var oldPanel = root.transform.Find("Panel");
            if (oldPanel != null) oldPanel.gameObject.SetActive(false);
            if (coinText != null)
            {
                var ci = coinText.transform.parent != null ? coinText.transform.parent.Find("CoinIcon") : null;
                if (ci != null) coinSprite = ci.GetComponent<Image>().sprite;
            }
            var dim = root.GetComponent<Image>();
            if (dim != null) { dim.color = new Color(0f, 0f, 0f, 0.001f); dim.raycastTarget = true; } // 뒤 화면 클릭 막기만

            var go = new GameObject("Shop B (진열대)", typeof(RectTransform));
            ui = (RectTransform)go.transform;
            ui.SetParent(root.transform, false);
            Stretch(ui);

            // 아래쪽 어둡게 (진열대 뒤) + 위쪽 살짝 (제목 읽히게)
            MakeGradient(ui, "Bottom Shade", 0.8f, 0.2f, 1f, true);
            MakeGradient(ui, "Top Shade", 0.78f, 1f, 0.35f, false);

            Label(ui, "Title", peralta, 90, new Vector2(0f, 1f), new Vector2(110f, -70f), TextAnchor.UpperLeft, "Shop");

            // 오른쪽 위 돈
            var coinRow = Rect(ui, "Coins", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-110f, -92f), new Vector2(320f, 46f));
            coinsT = Label(coinRow, "Text", peralta, 36, new Vector2(1f, 0.5f), Vector2.zero, TextAnchor.MiddleRight, "0");
            var cimg = Icon(coinRow, "Coin", new Vector2(1f, 0.5f), new Vector2(-150f, 0f), 36f);
            coinsT.rectTransform.sizeDelta = new Vector2(240f, 46f);
            cimg.rectTransform.anchoredPosition = new Vector2(-260f, 0f);
            coinIconFollow = cimg;

            // 종류 탭
            float x = 114f;
            for (int i = 0; i < CatNames.Length; i++)
            {
                var t = Label(ui, "Tab " + CatNames[i], bitter, 30, new Vector2(0f, 1f), new Vector2(x, -190f), TextAnchor.UpperLeft, CatNames[i]);
                t.rectTransform.sizeDelta = new Vector2(t.preferredWidth + 4f, 44f);
                int idx = i;
                AddClick(t.gameObject, () => SetCat(idx));
                tabs.Add(t);
                x += t.preferredWidth + 40f;
            }
            var lineGo = new GameObject("Tab Underline", typeof(RectTransform), typeof(Image));
            tabLine = (RectTransform)lineGo.transform; tabLine.SetParent(ui, false);
            tabLine.anchorMin = tabLine.anchorMax = new Vector2(0f, 1f); tabLine.pivot = new Vector2(0f, 0.5f);
            var li = lineGo.GetComponent<Image>(); li.color = Color.white; li.raycastTarget = false;

            // 가운데 이름·설명
            nameT = Label(ui, "Item Name", peralta, 66, new Vector2(0.5f, 1f), new Vector2(0f, -400f), TextAnchor.UpperCenter, "");
            nameT.rectTransform.sizeDelta = new Vector2(1400f, 90f);
            descT = Label(ui, "Item Desc", bitter, 32, new Vector2(0.5f, 1f), new Vector2(0f, -488f), TextAnchor.UpperCenter, "");
            descT.rectTransform.sizeDelta = new Vector2(1400f, 50f);
            descT.color = new Color(1f, 1f, 1f, 0.82f);

            // 진열대
            carousel = Rect(ui, "Carousel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // 가운데 가격
            priceRow = Rect(ui, "Price", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 178f), new Vector2(400f, 50f));
            priceT = Label(priceRow, "Text", peralta, 42, new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleLeft, "");
            priceT.rectTransform.sizeDelta = new Vector2(300f, 50f);
            priceCoin = Icon(priceRow, "Coin", new Vector2(0.5f, 0.5f), Vector2.zero, 36f);

            // 아래 안내 (글씨 버튼)
            hintT = Label(ui, "Hint Browse", bitter, 30, new Vector2(0f, 0f), new Vector2(110f, 64f), TextAnchor.LowerLeft, "[A/D] Browse    [Q/R] Category");
            hintT.rectTransform.pivot = new Vector2(0f, 0f); hintT.rectTransform.sizeDelta = new Vector2(700f, 44f);
            hintT.color = new Color(1f, 1f, 1f, 0.7f);
            buyT = Label(ui, "Buy", peralta, 42, new Vector2(0.5f, 0f), new Vector2(0f, 60f), TextAnchor.LowerCenter, "[E] Buy");
            buyT.rectTransform.pivot = new Vector2(0.5f, 0f); buyT.rectTransform.sizeDelta = new Vector2(320f, 56f);
            AddClick(buyT.gameObject, Buy);
            AddUnderline(buyT);
            closeT = Label(ui, "Close", bitter, 30, new Vector2(1f, 0f), new Vector2(-110f, 64f), TextAnchor.LowerRight, "[ESC] Close");
            closeT.rectTransform.pivot = new Vector2(1f, 0f); closeT.rectTransform.sizeDelta = new Vector2(260f, 44f);
            AddClick(closeT.gameObject, Close);
            AddUnderline(closeT);

            // 샀을 때 표시 (가운데 물건 오른쪽 위, 살짝 기울임)
            boughtT = Label(carousel, "Bought", peralta, 48, new Vector2(0.5f, 0f), new Vector2(bigSize * 0.5f + 20f, 510f), TextAnchor.MiddleLeft, "");
            boughtT.rectTransform.sizeDelta = new Vector2(400f, 70f);
            boughtT.rectTransform.localEulerAngles = new Vector3(0f, 0f, 8f);
            var bsh = boughtT.GetComponent<Shadow>(); bsh.effectDistance = new Vector2(3f, -4f); bsh.effectColor = new Color(0.03f, 0.07f, 0.12f, 0.75f);
            boughtT.gameObject.SetActive(false);
        }

        Image coinIconFollow;

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        Text Label(Transform parent, string name, Font f, int size, Vector2 anchor, Vector2 pos, TextAnchor align, string text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            var t = go.GetComponent<Text>();
            var r = t.rectTransform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(align == TextAnchor.UpperLeft || align == TextAnchor.MiddleLeft || align == TextAnchor.LowerLeft ? 0f : align == TextAnchor.UpperRight || align == TextAnchor.MiddleRight || align == TextAnchor.LowerRight ? 1f : 0.5f,
                                  align == TextAnchor.UpperLeft || align == TextAnchor.UpperCenter || align == TextAnchor.UpperRight ? 1f : align == TextAnchor.LowerLeft || align == TextAnchor.LowerCenter || align == TextAnchor.LowerRight ? 0f : 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = new Vector2(900f, size * 1.4f);
            t.font = f; t.fontSize = size; t.alignment = align; t.text = text; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = go.GetComponent<Shadow>(); sh.effectColor = new Color(0.03f, 0.07f, 0.12f, 0.6f); sh.effectDistance = new Vector2(2f, -3f);
            return t;
        }

        Image Icon(Transform parent, string name, Vector2 anchor, Vector2 pos, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var im = go.GetComponent<Image>(); var r = im.rectTransform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = new Vector2(size, size);
            im.sprite = coinSprite; im.preserveAspect = true; im.raycastTarget = false;
            if (coinSprite == null) im.color = UITheme.Sunshine;
            return im;
        }

        static void MakeGradient(RectTransform parent, string name, float from, float to, float maxAlpha, bool bottom)
        {
            const int n = 128;
            var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            {
                float v = y / (n - 1f); // 0 = 아래, 1 = 위
                float t = bottom ? Mathf.InverseLerp(from, to, v) : Mathf.InverseLerp(from, to, v);
                t = Mathf.Pow(Mathf.SmoothStep(0f, 1f, t), 0.6f); // 빨리 어두워지게 (밝은 모래 위에서도 글씨가 읽히게)
                tex.SetPixel(0, y, new Color(0.02f, 0.04f, 0.07f, maxAlpha * t));
            }
            tex.Apply();
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var r = (RectTransform)go.transform; r.SetParent(parent, false); Stretch(r);
            var ri = go.GetComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false;
        }

        static void AddClick(GameObject go, UnityEngine.Events.UnityAction a)
        {
            var t = go.GetComponent<Text>(); if (t != null) t.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            b.onClick.AddListener(a);
        }

        static void AddUnderline(Text t)
        {
            var lineGo = new GameObject("Underline", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)lineGo.transform; r.SetParent(t.transform, false);
            float w = t.preferredWidth;
            float ax = t.rectTransform.pivot.x;
            r.anchorMin = r.anchorMax = new Vector2(ax, 0f); r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(-w * ax, -2f); r.sizeDelta = new Vector2(w, 3f);
            var im = lineGo.GetComponent<Image>(); im.color = Color.white; im.raycastTarget = false;
            var uh = t.gameObject.AddComponent<UnderlineHover>(); uh.line = r; uh.label = t; uh.idleAlpha = 0.85f;
        }

        // ---------------- 목록 ----------------
        static int CatOf(ShopItemData d)
        {
            if (d.kind == ItemKind.Boat) return 5;
            if (d.kind == ItemKind.Ammo) return 4;
            if (Names.IsGun(d.kind)) return 3;
            if (d.kind == ItemKind.Soju || d.kind == ItemKind.Beer) return 2; // 술
            return 1;
        }

        void SetCat(int c)
        {
            c = (c % CatNames.Length + CatNames.Length) % CatNames.Length;
            var keep = sel >= 0 && sel < list.Count ? list[sel] : null;
            cat = c;
            Rebuild();
            int k = keep != null ? list.IndexOf(keep) : -1;
            sel = k >= 0 ? k : 0;
            pos = sel;
        }

        void Rebuild()
        {
            var shop = HomeShop.I;
            if (shop == null) return;
            shop.Refresh();
            list.Clear();
            foreach (var d in shop.stock) if (d != null && (cat == 0 || CatOf(d) == cat)) list.Add(d);
            foreach (var s in slots) if (s.rt != null) Destroy(s.rt.gameObject);
            slots.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                var s = new Slot { data = d };
                s.rt = Rect(carousel, "Item " + d.displayName, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(spacing - 20f, bigSize));
                s.group = s.rt.gameObject.AddComponent<CanvasGroup>();
                var hit = s.rt.gameObject.AddComponent<Image>(); hit.color = new Color(1f, 1f, 1f, 0f); // 클릭 영역
                int idx = i;
                var b = s.rt.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
                var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
                b.onClick.AddListener(() => { if (idx == sel) Buy(); else sel = idx; });
                var ig = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                s.icon = ig.GetComponent<Image>(); s.iconRt = (RectTransform)ig.transform; s.iconRt.SetParent(s.rt, false);
                s.icon.preserveAspect = true; s.icon.raycastTarget = false;
                if (d.icon != null) s.icon.sprite = d.icon; else s.icon.enabled = false;
                if (d.icon == null) // 그림 없는 물건은 이름 글씨로
                {
                    s.nameOnly = Label(s.rt, "Name", bitter, 30, new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, d.displayName);
                }
                s.price = Label(s.rt, "Price", bitter, 28, new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, shop.PriceOf(d).ToString("N0"));
                slots.Add(s);
            }
            sel = Mathf.Clamp(sel, 0, Mathf.Max(0, list.Count - 1));
        }

        // ---------------- 열기·닫기·사기 ----------------
        CanvasGroup hudGroup;

        /// 상점을 보는 동안 화면 위 HUD(돈·인벤토리·체력 등)를 잠깐 숨김 (상점 화면과 겹치지 않게). 닫으면 그대로 돌아옴
        void HideHud(bool hide)
        {
            if (hudGroup == null)
            {
                var hud = FindFirstObjectByType<HUD>();
                if (hud == null) return;
                hudGroup = hud.GetComponent<CanvasGroup>();
                if (hudGroup == null) hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
            }
            hudGroup.alpha = hide ? 0f : 1f;
        }

        public void Open()
        {
            if (HomeShop.I == null) return;
            Build();
            root.SetActive(true);
            HideHud(true);
            GameManager.I.SetUI(true, false);
            openFrame = Time.frameCount;
            Rebuild();
            sel = Mathf.Clamp(sel, 0, Mathf.Max(0, list.Count - 1));
            pos = sel;
            wheelAcc = 0f; punch = shake = 0f;
            Refresh();
            Layout(true);
        }

        public void Close()
        {
            if (boughtT != null) boughtT.gameObject.SetActive(false);
            buyCombo = 0; lastBought = null;
            root.SetActive(false);
            HideHud(false);
            GameManager.I.SetUI(false, false);
        }

        ShopItemData Current { get { return sel >= 0 && sel < list.Count ? list[sel] : null; } }

        void Buy()
        {
            var d = Current; var shop = HomeShop.I;
            if (d == null || shop == null) return;
            if (shop.PriceOf(d) > GameManager.I.coins) { shake = 1f; return; } // 돈이 모자라면 가격이 흔들림
            shop.Buy(d);
            punch = 1f;
            // 같은 물건을 2초 안에 또 사면 개수가 올라감
            if (d == lastBought && Time.unscaledTime - lastBuyTime < 2f) buyCombo++; else buyCombo = 1;
            lastBought = d; lastBuyTime = Time.unscaledTime;
            boughtAge = 0f;
            if (boughtT != null) { boughtT.text = buyCombo > 1 ? "BUY <size=40>x" + buyCombo + "</size>" : "BUY"; boughtT.gameObject.SetActive(true); }
            Refresh();
        }

        // ---------------- 매 프레임 ----------------
        void Update()
        {
            if (!IsOpen || ui == null) return;
            var k = UnityEngine.InputSystem.Keyboard.current;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (k != null)
            {
                if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) Step(-1);
                if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) Step(1);
                if (k.qKey.wasPressedThisFrame) SetCat(cat - 1);
                if (k.rKey.wasPressedThisFrame) SetCat(cat + 1);
                if (k.eKey.wasPressedThisFrame && Time.frameCount > openFrame + 1) Buy(); // 상점을 연 E 로 바로 사지 않게
            }
            if (m != null)
            {
                float w = m.scroll.ReadValue().y;
                if (Mathf.Abs(w) > 0.01f) wheelAcc += Mathf.Sign(w);
                if (wheelAcc >= 1f) { Step(-1); wheelAcc = 0f; }
                else if (wheelAcc <= -1f) { Step(1); wheelAcc = 0f; }
            }
            float dt = Time.unscaledDeltaTime;
            pos = Mathf.Lerp(pos, sel, 1f - Mathf.Exp(-slideSpeed * dt));
            if (Mathf.Abs(pos - sel) < 0.001f) pos = sel;
            punch = Mathf.MoveTowards(punch, 0f, dt * 4f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 3f);
            AnimateBought(dt);
            Refresh();
            Layout(false);
        }

        /// "BUY" 표시: 톡 튀어나왔다가(크게→원래 크기) 살짝 떠오르며 사라짐. 다른 물건으로 넘기면 바로 사라짐
        void AnimateBought(float dt)
        {
            if (boughtT == null || !boughtT.gameObject.activeSelf) return;
            boughtAge += dt;
            if (Current != lastBought) boughtAge = Mathf.Max(boughtAge, 1.2f);
            const float hold = 1.1f, fade = 0.35f;
            float a = boughtAge < hold ? 1f : 1f - (boughtAge - hold) / fade;
            if (a <= 0f) { boughtT.gameObject.SetActive(false); return; }
            float pop = 1f + 0.45f * Mathf.Exp(-boughtAge * 12f); // 처음에 크게 튀었다가 줄어듦
            boughtT.rectTransform.localScale = Vector3.one * pop;
            boughtT.rectTransform.anchoredPosition = new Vector2(bigSize * 0.5f + 20f, 510f + Mathf.Min(boughtAge, hold) * 14f);
            boughtT.color = new Color(1f, 1f, 1f, a);
        }

        void Step(int d)
        {
            if (list.Count == 0) return;
            sel = Mathf.Clamp(sel + d, 0, list.Count - 1);
        }

        void Refresh()
        {
            var gm = GameManager.I; var shop = HomeShop.I;
            coinsT.text = gm.coins.ToString("N0");
            if (coinIconFollow != null) coinIconFollow.rectTransform.anchoredPosition = new Vector2(-coinsT.preferredWidth - 30f, 0f);
            for (int i = 0; i < tabs.Count; i++) tabs[i].color = new Color(1f, 1f, 1f, i == cat ? 1f : 0.55f);
            if (tabLine != null && cat < tabs.Count)
            {
                var tr = tabs[cat].rectTransform;
                tabLine.anchoredPosition = new Vector2(tr.anchoredPosition.x, tr.anchoredPosition.y - 46f);
                tabLine.sizeDelta = new Vector2(tabs[cat].preferredWidth, 3f);
            }
            var d = Current;
            bool has = d != null && shop != null;
            nameT.text = has ? d.displayName : "Nothing here";
            descT.text = has ? (d.description ?? "") : "";
            int price = has ? shop.PriceOf(d) : 0;
            bool poor = has && price > gm.coins;
            priceRow.gameObject.SetActive(has);
            if (has)
            {
                priceT.text = price.ToString("N0");
                priceT.color = new Color(1f, 1f, 1f, poor ? 0.45f : 1f);
                float pw = priceT.preferredWidth, total = 36f + 12f + pw;
                float sx = Mathf.Sin(shake * 40f) * 10f * shake; // 돈이 모자라면 좌우로 흔들림
                priceCoin.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 18f + sx, 0f);
                priceT.rectTransform.pivot = new Vector2(0f, 0.5f);
                priceT.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 48f + sx, 0f);
            }
            var uh = buyT.GetComponent<UnderlineHover>();
            if (uh != null) uh.enabled = has && !poor;
            if (!has || poor) buyT.color = new Color(1f, 1f, 1f, 0.35f); // 못 사면 흐리게
            else if (buyT.color.a < 0.5f) buyT.color = new Color(1f, 1f, 1f, 0.85f);
        }

        void Layout(bool snap)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                float off = i - pos;
                float t = Mathf.Clamp01(1f - Mathf.Abs(off)); // 1 = 가운데
                float size = Mathf.Lerp(smallSize, bigSize, t) * (i == sel ? 1f + punch * 0.12f : 1f);
                float y = Mathf.Lerp(320f, 380f, t);
                float push = Mathf.Sign(off) * (bigSize - smallSize) * 0.35f * Mathf.Clamp01(Mathf.Abs(off)); // 가운데 큰 물건 옆은 조금 더 벌림
                s.rt.anchoredPosition = new Vector2(off * spacing + push, y);
                s.iconRt.sizeDelta = new Vector2(size, size);
                float edge = Mathf.Clamp01(visibleSide + 0.5f - Mathf.Abs(off)); // 멀리 있는 건 사라짐
                s.group.alpha = Mathf.Lerp(sideAlpha, 1f, t) * edge;
                s.group.blocksRaycasts = edge > 0.2f;
                s.price.rectTransform.anchoredPosition = new Vector2(0f, -smallSize * 0.5f - 52f);
                s.price.color = new Color(1f, 1f, 1f, (1f - t) * 0.75f);
            }
        }
    }
}
