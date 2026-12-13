using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    public class HUD : MonoBehaviour
    {
        [Header("상태 (왼쪽 아래)")]
        public RectTransform hpFill;
        public RectTransform hungerFill;
        [Tooltip("체력·배고픔 숫자")] public Text hpText, hungerText;
        public Text sizeText;
        [Tooltip("최대치 100일 때 게이지바 길이. 최대치가 늘면 그만큼 길어짐")] public float barWidthPer100 = 150f;
        [Tooltip("게이지바 최대 길이")] public float barMaxWidth = 560f;

        [Header("정보")]
        public Text coinText, levelText, collectionText;

        [Header("가운데")]
        [Tooltip("총을 꺼내 들었을 때만 표시")] public GameObject crosshair;
        public GameObject grabRoot;
        public RectTransform grabFill;
        public GameObject promptRoot;
        public Text promptText;
        [Tooltip("상호작용 안내의 키 상자 (E 등)")] public GameObject promptKeyRoot;
        public Text promptKeyText;
        [Tooltip("키보드 키 글씨 \"[E]\" (굵은 Peralta). 뒤 행동 글씨(promptText)는 얇은 글꼴")] public Text promptKeyLabel;
        public GameObject toastRoot;
        public Text toastText;

        [Header("인벤토리 (아래 가운데)")]
        public GameObject[] slotRoots;
        public Text[] slotItemTexts;
        Image[] slotIcons; // 칸마다 아이템 사진 (없으면 글자)
        Text[] slotCounts; // 칸마다 쌓인 개수 (2개 이상일 때만)
        Text ammoText;

        /// 총 탄약 글자 (처음 쓸 때 만듦, 화면 오른쪽 아래)
        Text AmmoText()
        {
            if (ammoText != null) return ammoText;
            if (slotRoots == null || slotRoots.Length == 0 || slotRoots[0] == null) return null;
            var canvas = slotRoots[0].GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            var go = new GameObject("Ammo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.rootCanvas.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(1f, 0f); // 오른쪽 아래
            rt.anchoredPosition = new Vector2(-48f, 36f); rt.sizeDelta = new Vector2(420f, 70f);
            var t = go.GetComponent<Text>();
            t.font = slotItemTexts != null && slotItemTexts.Length > 0 && slotItemTexts[0] != null ? slotItemTexts[0].font : UITheme.Font;
            t.fontSize = 34; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.LowerRight; t.color = Color.white; t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; // 큰 숫자가 칸 높이를 넘어도 잘리지 않게
            var ol = go.GetComponent<Outline>(); ol.effectColor = new Color(0.25f, 0.12f, 0.04f, 0.85f); ol.effectDistance = new Vector2(2f, -2f);
            go.SetActive(false);
            ammoText = t;
            return t;
        }
        // ---------- 물고 있는 물건 이름: 인벤토리 칸 위에 잠깐 떴다가 사라짐 (마인크래프트처럼) ----------
        [Tooltip("물건 이름이 또렷하게 보이는 시간 (초)")] public float heldNameShow = 1.6f;
        [Tooltip("물건 이름이 사라지는 데 걸리는 시간 (초)")] public float heldNameFade = 0.6f;
        Text heldNameText; Outline heldNameOutline; WorldItem lastHeld; float heldNameT;

        Text HeldNameText()
        {
            if (heldNameText != null) return heldNameText;
            if (slotRoots == null || slotRoots.Length == 0 || slotRoots[0] == null) return null;
            var bar = slotRoots[0].transform.parent as RectTransform; // 인벤토리 칸 묶음
            if (bar == null) return null;
            var go = new GameObject("HeldItemName", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline), typeof(LayoutElement));
            go.GetComponent<LayoutElement>().ignoreLayout = true; // 칸 줄 맞추기에 끼지 않게
            var rt = (RectTransform)go.transform;
            rt.SetParent(bar, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0f); // 칸 묶음 바로 위 가운데
            rt.anchoredPosition = new Vector2(0f, 10f); rt.sizeDelta = new Vector2(700f, 44f);
            var t = go.GetComponent<Text>();
            t.font = slotItemTexts != null && slotItemTexts.Length > 0 && slotItemTexts[0] != null ? slotItemTexts[0].font : UITheme.Font;
            t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.LowerCenter; t.color = Color.white; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            heldNameOutline = go.GetComponent<Outline>(); heldNameOutline.effectColor = new Color(0.25f, 0.12f, 0.04f, 0.85f); heldNameOutline.effectDistance = new Vector2(2f, -2f);
            go.SetActive(false);
            heldNameText = t;
            return t;
        }

        void UpdateHeldName()
        {
            var t = HeldNameText();
            if (t == null) return;
            var w = inter != null ? inter.heldItem : null;
            if (w != lastHeld)
            {
                lastHeld = w;
                string n = PelicanInteractor.ItemNameEn(w);
                if (n.Length > 0) { t.text = n; heldNameT = heldNameShow + heldNameFade; } // 바꿔 물 때마다 다시 뜸
                else heldNameT = 0f;
            }
            heldNameT -= Time.unscaledDeltaTime;
            bool on = heldNameT > 0f && !(GameManager.I != null && GameManager.I.inputBlocked);
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) return;
            float a = Mathf.Clamp01(heldNameT / Mathf.Max(0.01f, heldNameFade));
            var c = t.color; c.a = a; t.color = c;
            var oc = heldNameOutline.effectColor; oc.a = 0.85f * a; heldNameOutline.effectColor = oc;
        }

        static readonly Color cookedIconTint = new Color(0.62f, 0.44f, 0.3f, 1f); // 구운 것 사진 색 (갈색으로 어둡게)

        PelicanStats p;
        PelicanInteractor inter;
        PelicanInventory inv;
        float toastTimer;

        void Start()
        {
            p = FindFirstObjectByType<PelicanStats>();
            if (p != null) { inter = p.GetComponent<PelicanInteractor>(); inv = p.GetComponent<PelicanInventory>(); }
            if (GameManager.I != null) { GameManager.I.OnToast += ShowToast; GameManager.I.OnCoinsGained += OnCoinsGained; }
            if (toastRoot != null) toastRoot.SetActive(false);
            SetMoneyIcon();
        }

        /// 왼쪽 위 돈 아이콘: 씬에 넣어둔 달러($) 그림(ic_coin) 그대로 씀 → 아무것도 안 바꿈
        void SetMoneyIcon() { }

        void OnDestroy() { if (GameManager.I != null) { GameManager.I.OnToast -= ShowToast; GameManager.I.OnCoinsGained -= OnCoinsGained; } }

        // ---------- 체력·배고픔이 늘면 왼쪽 아래 그 줄이 통통 흔들림 ----------
        [Header("체력·배고픔 늘 때 흔들림")]
        [Tooltip("한 번에 최대치의 이 비율(%)보다 많이 늘면 흔들림 (천천히 차오르는 자연 회복은 안 흔들림)")] public float barShakeMinPct = 1f;
        [Tooltip("흔들리는 시간 (초)")] public float barShakeTime = 0.4f;
        [Tooltip("좌우로 흔들리는 폭 (픽셀)")] public float barShakeAmp = 7f;
        class BarShakeState { public RectTransform pill; public Vector2 rest; public float t; }
        BarShakeState hpShake, huShake;
        float lastHp = -1f, lastHunger = -1f;

        void BarShake(ref BarShakeState st, RectTransform fill, float v, float max, ref float last)
        {
            if (fill == null || fill.parent == null) return;
            if (st == null)
            {
                var pill = fill.parent.parent as RectTransform; // Fill < Bar < Pill (아이콘·바·숫자 한 줄)
                if (pill == null) return;
                st = new BarShakeState { pill = pill, rest = pill.anchoredPosition };
            }
            float dt = Time.unscaledDeltaTime;
            if (last >= 0f && v - last > max * barShakeMinPct * 0.01f && Time.timeSinceLevelLoad > 1.5f) st.t = barShakeTime; // 먹기·치료 등으로 확 늘었을 때만 (이어하기로 불러올 때는 안 흔들림)
            last = v;
            if (st.t > 0f)
            {
                st.t -= dt;
                float k = Mathf.Clamp01(st.t / Mathf.Max(0.01f, barShakeTime)); // 점점 잦아듦
                float x = Mathf.Sin(st.t * 55f) * barShakeAmp * k;
                st.pill.anchoredPosition = st.rest + new Vector2(x, 0f);
                st.pill.localScale = Vector3.one * (1f + 0.12f * k * k); // 살짝 커졌다가 돌아옴
            }
            else if (st.pill.localScale.x != 1f || st.pill.anchoredPosition != st.rest) { st.pill.anchoredPosition = st.rest; st.pill.localScale = Vector3.one; }
        }

        // ---------- 돈 들어올 때: 돈이 생긴 자리에서 황금물고기가 튀어나와 왼쪽 위 지갑으로 드르르륵 ----------
        [Header("돈 들어올 때 황금물고기")]
        [Tooltip("튀어나오는 시간 (초)")] public float coinPopTime = 0.22f;
        [Tooltip("지갑까지 날아가는 시간 (초)")] public float coinFlyTime = 0.55f;
        [Tooltip("물고기 사이 간격 (초)")] public float coinStagger = 0.055f;
        [Tooltip("물고기 크기 (화면 픽셀)")] public float coinFishSize = 40f;

        class FlyFish { public RectTransform rt; public Image im; public Vector2 from, pop, to; public float t, delay, spin; public int value; }
        readonly System.Collections.Generic.List<FlyFish> flyers = new System.Collections.Generic.List<FlyFish>();
        int coinFlying;          // 아직 날아가는 중인 돈 (숫자에 아직 안 더함)
        float coinPunch;         // 지갑 아이콘 통통
        Text coinPlusText; int coinPlusSum; float coinPlusT;
        Sprite fishSprite; RectTransform coinIcon; Canvas coinCanvas;

        RectTransform CoinIcon()
        {
            if (coinIcon != null) return coinIcon;
            if (coinText == null || coinText.transform.parent == null) return null;
            foreach (Transform t in coinText.transform.parent) if (t != coinText.transform && t.GetComponent<Image>() != null) { coinIcon = (RectTransform)t; break; }
            return coinIcon;
        }

        void OnCoinsGained(int amount, Vector3 at, bool hasPos)
        {
            var icon = CoinIcon();
            if (icon == null || coinText == null) return;
            if (coinCanvas == null) { var cv = coinText.GetComponentInParent<Canvas>(); coinCanvas = cv != null ? cv.rootCanvas : null; }
            if (coinCanvas == null) return;
            if (fishSprite == null) { fishSprite = Resources.Load<Sprite>("UI/ic_cash01"); if (fishSprite == null) fishSprite = Resources.Load<Sprite>("UI/ic_goldfish"); } // 날아가는 돈: 지폐 한 장 (카지노 에셋 Cash_01 복사본)
            var canvasRt = (RectTransform)coinCanvas.transform;
            Camera uiCam = coinCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : coinCanvas.worldCamera;
            // 출발: 돈이 생긴 자리 (화면 밖이면 펠리컨, 그것도 안 되면 화면 가운데)
            Vector2 screen = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var cam = Camera.main;
            bool ok = false;
            if (cam != null && hasPos) ok = OnScreen(cam, at, out screen);
            if (!ok && cam != null && p != null) ok = OnScreen(cam, p.transform.position + Vector3.up * 0.8f, out screen);
            if (!ok) screen = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 from; RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screen, uiCam, out from);
            Vector2 to = canvasRt.InverseTransformPoint(icon.position);
            int n = Mathf.Clamp(Mathf.RoundToInt(3f + Mathf.Log10(Mathf.Max(1, amount)) * 2f), 4, 14); // 100원 7마리, 1000원 9마리, 1만원 11마리
            n = Mathf.Min(n, amount);
            int each = amount / n, rest = amount - each * n;
            coinFlying += amount;
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("GoldFishCoin", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rt = (RectTransform)go.transform; rt.SetParent(canvasRt, false);
                rt.sizeDelta = new Vector2(coinFishSize * 1.15f, coinFishSize * 1.15f);
                var im = go.GetComponent<Image>(); im.sprite = fishSprite; im.preserveAspect = true; im.raycastTarget = false;
                rt.anchoredPosition = from; rt.localScale = Vector3.zero;
                Vector2 pop = from + Random.insideUnitCircle.normalized * Random.Range(45f, 95f) + Vector2.up * 30f; // 사방으로 톡톡 튀어나옴
                flyers.Add(new FlyFish { rt = rt, im = im, from = from, pop = pop, to = to, delay = i * coinStagger, spin = Random.Range(-1f, 1f), value = each + (i == n - 1 ? rest : 0) });
            }
        }

        static bool OnScreen(Camera cam, Vector3 world, out Vector2 screen)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            screen = s;
            return s.z > 0.1f && s.x >= 0f && s.x <= Screen.width && s.y >= 0f && s.y <= Screen.height;
        }

        void UpdateCoinFly()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                if (f.rt == null) { coinFlying -= f.value; flyers.RemoveAt(i); continue; }
                if (f.delay > 0f) { f.delay -= dt; continue; }
                f.t += dt;
                Vector2 pos; float sc;
                if (f.t < coinPopTime)
                {
                    float u = f.t / coinPopTime; float e = 1f - (1f - u) * (1f - u); // 튀어나올 땐 빠르게 → 느리게
                    pos = Vector2.LerpUnclamped(f.from, f.pop, e);
                    sc = Mathf.Lerp(0.3f, 1.15f, e);
                }
                else
                {
                    float u = Mathf.Clamp01((f.t - coinPopTime) / coinFlyTime); float e = u * u * u; // 지갑 쪽으로 갈수록 빨라짐 (드르르륵)
                    Vector2 ctrl = f.pop + Vector2.up * 120f + (f.pop - f.to).normalized * 40f; // 살짝 위로 휘어 날아감
                    Vector2 a = Vector2.Lerp(f.pop, ctrl, e), b = Vector2.Lerp(ctrl, f.to, e);
                    pos = Vector2.Lerp(a, b, e);
                    sc = Mathf.Lerp(1.15f, 0.65f, e);
                    if (u >= 1f)
                    {
                        coinFlying -= f.value; coinPunch = 1f;
                        coinPlusSum += f.value; coinPlusT = 1.3f;
                        Destroy(f.rt.gameObject); flyers.RemoveAt(i); continue;
                    }
                }
                f.rt.anchoredPosition = pos;
                f.rt.localScale = Vector3.one * sc;
                f.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(f.t * 18f) * 12f * f.spin); // 파닥파닥
            }
            if (flyers.Count == 0 || coinFlying < 0) coinFlying = 0; // 다 도착했으면 숫자 맞춤
            // 지갑 아이콘 통통
            var icon = CoinIcon();
            if (icon != null) { coinPunch = Mathf.MoveTowards(coinPunch, 0f, dt * 5f); icon.localScale = Vector3.one * (1f + 0.35f * coinPunch * coinPunch); }
            // "+500" 글자 (도착한 만큼 쌓임)
            var pt = CoinPlusText();
            if (pt != null)
            {
                coinPlusT -= dt;
                bool on = coinPlusT > 0f && coinPlusSum > 0;
                if (pt.gameObject.activeSelf != on) pt.gameObject.SetActive(on);
                if (on) { pt.text = "+" + coinPlusSum.ToString("N0"); var c = pt.color; c.a = Mathf.Clamp01(coinPlusT / 0.4f); pt.color = c; }
                else coinPlusSum = 0;
            }
        }

        Text CoinPlusText()
        {
            if (coinPlusText != null) return coinPlusText;
            if (coinText == null) return null;
            var go = new GameObject("CoinPlus", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            var rt = (RectTransform)go.transform; rt.SetParent(coinText.transform.parent, false);
            var src = (RectTransform)coinText.transform;
            rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
            rt.anchoredPosition = src.anchoredPosition + new Vector2(0f, -30f); rt.sizeDelta = src.sizeDelta;
            var t = go.GetComponent<Text>(); t.font = coinText.font; t.fontSize = Mathf.RoundToInt(coinText.fontSize * 0.7f); t.fontStyle = FontStyle.Bold;
            t.alignment = coinText.alignment; t.color = new Color(1f, 0.85f, 0.25f, 1f); t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            go.SetActive(false);
            coinPlusText = t;
            return t;
        }

        void ShowToast(string s)
        {
            if (toastRoot == null) return; // 알림 글자 없음
            toastRoot.SetActive(true);
            toastText.text = s;
            toastTimer = 3f;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (p == null || gm == null) return;

            float hp = p.hp / p.MaxHp, hu = p.hunger / p.MaxHunger;
            Fill(hpFill, hp);
            Fill(hungerFill, hu);
            SizeBar(hpFill, p.MaxHp / GameBalance.NumberScale, hpText); // 체력 막대 길이는 숫자 배율과 상관없이 예전 그대로
            BarShake(ref hpShake, hpFill, p.hp, p.MaxHp, ref lastHp);
            BarShake(ref huShake, hungerFill, p.hunger, p.MaxHunger, ref lastHunger);
            SizeBar(hungerFill, p.MaxHunger, hungerText);
            if (hpText != null) hpText.text = Mathf.CeilToInt(p.hp).ToString("N0") + " / " + Mathf.RoundToInt(p.MaxHp).ToString("N0");
            if (hungerText != null) hungerText.text = Mathf.CeilToInt(p.hunger) + " / " + Mathf.RoundToInt(p.MaxHunger);
            if (sizeText != null) sizeText.text = "Growth " + p.growth.ToString("0.00") + "x  ·  Stage " + p.Stage + "  ·  Shake " + p.ShakeDps.ToString("0");

            UpdateCoinFly();
            if (coinText != null) coinText.text = Mathf.Max(0, gm.coins - coinFlying).ToString("N0"); // 날아가는 중인 돈은 물고기가 도착할 때 더해짐
            if (levelText != null) levelText.text = "Island Lv." + gm.islandLevel;
            if (collectionText != null) collectionText.text = "Collection " + gm.collection.Count + " / " + (gm.database != null ? gm.database.creatures.Count : 0);

            if (crosshair != null)
            {
                // 조준점: 작살이나 총을 들고 있으면 (스나이퍼 조준경을 켜면 조준경 십자선을 쓰므로 안 씀)
                bool harpoon = inter != null && inter.heldItem != null && !inter.handGrab && inter.heldItem.kind == ItemKind.Harpoon;
                bool gun = harpoon || (inter != null && inter.GunReady && !inter.Aiming);
                if (crosshair.activeSelf != gun) crosshair.SetActive(gun);
            }

            // 총 탄약: 장전된 탄 / 가진 탄 (오른쪽 아래)
            var held = inter != null ? inter.heldItem : null;
            bool gunHeld = held != null && !inter.handGrab && Names.IsGun(held.kind);
            var at = AmmoText();
            if (at != null)
            {
                if (at.gameObject.activeSelf != gunHeld) at.gameObject.SetActive(gunHeld);
                if (gunHeld) at.text = inter.Reloading ? "Reloading" : "<size=52>" + inter.LoadedRounds(held) + "</size>  / " + (PiratePistol.Is(held) ? 0 : inter.ReserveRounds(held.kind)); // 해적 권총은 보충 탄이 없음: 남은 발 / 0
            }

            bool grabbing = inter != null && inter.heldCreature != null;
            if (grabRoot != null && grabRoot.activeSelf) grabRoot.SetActive(false); // 화면 가운데 물고 있는 생물 체력바는 안 씀 (생물 머리 위 체력바로 바뀜)

            // 상호작용 안내: [1~9] 넣기, [Q] 던지기 같은 부가 안내는 빼고 주 행동 하나만
            string pr = inter != null && !(GameManager.I != null && GameManager.I.inputBlocked) ? CleanPrompt(inter.Prompt) : ""; // 창(메뉴·상점·대화 등)이 열려 있으면 안내 숨김
            string key = "", label = pr;
            if (pr.StartsWith("["))
            {
                int e = pr.IndexOf(']');
                if (e > 0) { key = pr.Substring(1, e - 1); label = pr.Substring(e + 1).Trim(); }
            }
            if (promptRoot != null && promptRoot.activeSelf != (pr.Length > 0)) promptRoot.SetActive(pr.Length > 0);
            // 키보드 키(E·Q 등)와 좌클릭은 글씨로 "[E] Shop" "[LMB] ...", 스페이스만 아이콘
            if (key == "좌클릭") key = "LMB"; // 좌클릭도 글씨로 [LMB]
            bool icon = key == "Space" || key == "스페이스";
            string keyWord = "";
            if (!icon && key.Length > 0) { keyWord = "[" + key + "]"; key = ""; }
            if (promptKeyLabel != null)
            {
                bool kw = keyWord.Length > 0;
                if (promptKeyLabel.gameObject.activeSelf != kw) promptKeyLabel.gameObject.SetActive(kw);
                if (kw) promptKeyLabel.text = keyWord;
            }
            else if (keyWord.Length > 0) label = keyWord + " " + label;
            if (promptText != null && promptText.gameObject.activeSelf != (label.Length > 0)) promptText.gameObject.SetActive(label.Length > 0);
            if (promptKeyRoot != null && promptKeyRoot.activeSelf != (key.Length > 0)) promptKeyRoot.SetActive(key.Length > 0);
            if (key.Length > 0 && key != lastKey) { lastKey = key; SetKeyIcon(key); }
            if (promptText != null) promptText.text = label;

            int cap = inv != null ? inv.Capacity : 5;
            for (int i = 0; i < slotRoots.Length; i++)
            {
                slotRoots[i].SetActive(i < cap);
                var w = inv != null ? inv.slots[i] : null;
                var ic = IconOf(w);
                var im = SlotIcon(i);
                if (im != null)
                {
                    if (im.sprite != ic) im.sprite = ic;
                    im.enabled = ic != null;
                    bool cooked = w != null && (w.cookedItem || (w.creature != null && w.creature.cooked));
                    im.color = cooked ? cookedIconTint : Color.white; // 구운 생물·버섯은 구운 색으로
                }
                // 테두리: 선택한 칸만
                var bd = slotRoots[i].transform.Find("Border");
                bool selOn = inter != null && inter.SelectedSlot == i;
                if (bd != null && bd.gameObject.activeSelf != selOn) bd.gameObject.SetActive(selOn);
                var ct = SlotCount(i);
                if (ct != null) { int n = inv != null ? inv.Count(i) : 0; ct.text = n > 1 ? "x" + n : ""; }
                slotItemTexts[i].text = w != null && ic == null ? w.DisplayName : ""; // 사진이 있으면 사진, 없으면 이름 글자
            }

            UpdateHeldName();

            if (toastTimer > 0f && toastRoot != null)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f) toastRoot.SetActive(false);
            }
        }

        // ---------- 총 조준 화면 ----------
        static Texture2D scopeTex;

        /// 동그란 조준경 구멍 (바깥은 검게, 가장자리는 부드럽게, 테두리 링)
        static Texture2D ScopeTex()
        {
            if (scopeTex != null) return scopeTex;
            const int N = 512;
            scopeTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 0.5f; // 0 가운데 ~ 1 가장자리
                    float a = Mathf.Clamp01((r - 0.9f) / 0.03f); // 바깥 검정
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.885f) / 0.012f) * 0.9f; // 안쪽 테두리 링
                    float vig = Mathf.Clamp01((r - 0.6f) / 0.3f) * 0.35f; // 렌즈 가장자리 살짝 어둡게
                    px[y * N + x] = new Color32(0, 0, 0, (byte)(Mathf.Max(a, Mathf.Max(ring, vig)) * 255f));
                }
            scopeTex.SetPixels32(px); scopeTex.Apply();
            return scopeTex;
        }

        void OnGUI()
        {
            // 스나이퍼 조준경만 그림 (권총·샷건 가늠쇠 그림은 없음)
            if (inter == null || !inter.Aiming || !inter.HoldingSniper || Event.current.type != EventType.Repaint) return;
            float W = Screen.width, H = Screen.height, cx = W * 0.5f, cy = H * 0.5f;
            if (inter.HoldingSniper)
            {
                // 스나이퍼 조준경: 화면 가운데 동그란 구멍 + 십자선, 나머지는 검정
                float d = H * 0.96f;
                var r = new Rect(cx - d * 0.5f, cy - d * 0.5f, d, d);
                GUI.DrawTexture(new Rect(0, 0, r.x + 1f, H), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.black, 0f, 0f);
                GUI.DrawTexture(new Rect(r.xMax - 1f, 0, W - r.xMax + 1f, H), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.black, 0f, 0f);
                GUI.DrawTexture(new Rect(r.x, 0, d, r.y + 1f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.black, 0f, 0f);
                GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, d, H - r.yMax + 1f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.black, 0f, 0f);
                GUI.DrawTexture(r, ScopeTex());
                var line = new Color(0f, 0f, 0f, 0.85f);
                float t = Mathf.Max(2f, H * 0.0025f), gap = H * 0.02f, len = d * 0.45f;
                GUI.DrawTexture(new Rect(cx - len, cy - t * 0.5f, len - gap, t), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, line, 0f, 0f);
                GUI.DrawTexture(new Rect(cx + gap, cy - t * 0.5f, len - gap, t), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, line, 0f, 0f);
                GUI.DrawTexture(new Rect(cx - t * 0.5f, cy - len, t, len - gap), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, line, 0f, 0f);
                GUI.DrawTexture(new Rect(cx - t * 0.5f, cy + gap, t, len - gap), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, line, 0f, 0f);
                float dot = Mathf.Max(4f, H * 0.006f);
                GUI.DrawTexture(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.9f, 0.1f, 0.1f, 0.95f), 0f, dot * 0.5f);
            }
        }

        /// 아이템 사진: 상점 아이템 사진 → 생물 사진 → 같은 종류 상점 아이템 사진 (없으면 null)
        public static Sprite IconOf(WorldItem w)
        {
            if (w == null) return null;
            if (w.shopData != null && w.shopData.icon != null) return w.shopData.icon;
            if (w.creature != null && w.creature.data != null && w.creature.data.icon != null) return w.creature.data.icon;
            var gm = GameManager.I;
            if (gm != null && gm.database != null)
                foreach (var d in gm.database.shopItems)
                    if (d != null && d.kind == w.kind && d.icon != null && w.kind != ItemKind.Boat) return d.icon;
            return null;
        }

        /// i번 칸의 사진 칸 (처음 쓸 때 만듦: 테두리 위, 번호 글자 아래)
        Image SlotIcon(int i)
        {
            if (slotRoots == null || i >= slotRoots.Length || slotRoots[i] == null) return null;
            if (slotIcons == null || slotIcons.Length != slotRoots.Length) slotIcons = new Image[slotRoots.Length];
            if (slotIcons[i] != null) return slotIcons[i];
            var root = slotRoots[i].transform;
            var ex = root.Find("Icon");
            Image im = ex != null ? ex.GetComponent<Image>() : null;
            if (im == null)
            {
                var go = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(root, false);
                var border = root.Find("Border");
                rt.SetSiblingIndex(border != null ? border.GetSiblingIndex() + 1 : 0);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(10f, 10f); rt.offsetMax = new Vector2(-10f, -10f);
                im = go.GetComponent<Image>();
                im.preserveAspect = true; im.raycastTarget = false; im.enabled = false;
            }
            slotIcons[i] = im;
            return im;
        }

        /// i번 칸의 개수 글자 (오른쪽 아래, 처음 쓸 때 만듦)
        Text SlotCount(int i)
        {
            if (slotRoots == null || i >= slotRoots.Length || slotRoots[i] == null) return null;
            if (slotCounts == null || slotCounts.Length != slotRoots.Length) slotCounts = new Text[slotRoots.Length];
            if (slotCounts[i] != null) return slotCounts[i];
            var root = slotRoots[i].transform;
            var ex = root.Find("Count");
            Text t = ex != null ? ex.GetComponent<Text>() : null;
            if (t == null)
            {
                var go = new GameObject("Count", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
                var rt = (RectTransform)go.transform;
                rt.SetParent(root, false);
                rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-8f, 5f); rt.sizeDelta = new Vector2(70f, 26f);
                t = go.GetComponent<Text>();
                var src = slotItemTexts != null && i < slotItemTexts.Length ? slotItemTexts[i] : null;
                if (src != null) t.font = src.font;
                t.color = new Color(0.23f, 0.15f, 0.1f); // 진한 갈색 + 흰 테두리 (사진 위에서도 잘 보이게)
                t.fontSize = 20; t.fontStyle = FontStyle.Bold; // 작게
                t.alignment = TextAnchor.LowerRight; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; // 글자가 칸 높이를 넘어도 잘려서 안 보이는 것 방지
                var ol = go.GetComponent<Outline>(); ol.effectColor = Color.white; ol.effectDistance = new Vector2(2f, -2f);
            }
            t.transform.SetAsLastSibling(); // 사진 위에 보이게
            slotCounts[i] = t;
            return t;
        }

        // 최대치에 비례해 바 길이를 늘리고 숫자는 바 끝 옆에
        void SizeBar(RectTransform fill, float max, Text val)
        {
            if (fill == null) return;
            var bar = fill.parent as RectTransform;
            if (bar == null) return;
            float w = Mathf.Min(barMaxWidth, barWidthPer100 * max / 100f);
            if (Mathf.Abs(bar.sizeDelta.x - w) > 0.5f) bar.sizeDelta = new Vector2(w, bar.sizeDelta.y);
            if (val != null)
            {
                var vr = val.rectTransform;
                vr.anchoredPosition = new Vector2(bar.anchoredPosition.x + w + 12f, vr.anchoredPosition.y);
            }
        }

        string lastKey = null;
        static Sprite keyCap, keySpace, keyMouse;

        /// 상호작용 안내 키를 아이콘으로: E·Q 등은 흰 키캡, 좌클릭은 마우스, 스페이스는 긴 키캡
        void SetKeyIcon(string key)
        {
            if (promptKeyRoot == null) return;
            if (keyCap == null) { keyCap = Resources.Load<Sprite>("UI/key_cap"); keySpace = Resources.Load<Sprite>("UI/key_space"); keyMouse = Resources.Load<Sprite>("UI/key_mouse_left"); }
            bool mouse = key == "LMB" || key == "좌클릭";
            bool space = key == "Space" || key == "스페이스" || key.ToUpperInvariant() == "SPACE";
            var im = promptKeyRoot.GetComponent<Image>();
            if (im != null)
            {
                im.sprite = mouse ? keyMouse : space ? keySpace : keyCap;
                im.type = Image.Type.Simple; im.preserveAspect = false; im.color = Color.white;
            }
            float h = mouse ? 46f : 44f;
            float w = mouse ? 32f : space ? 110f : 41f;
            var le = promptKeyRoot.GetComponent<LayoutElement>();
            if (le != null) { le.minWidth = le.preferredWidth = w; le.minHeight = le.preferredHeight = h; }
            if (promptKeyText != null)
            {
                promptKeyText.text = mouse ? "" : space ? "SPACE" : key;
                promptKeyText.fontSize = space ? 17 : 22;
            }
        }

        static string CleanPrompt(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var parts = s.Split(new[] { "   " }, System.StringSplitOptions.RemoveEmptyEntries);
            foreach (var raw in parts)
            {
                var t = raw.Trim();
                if (t.StartsWith("[1~9]") || t.StartsWith("[Q]")) continue;
                return t;
            }
            var first = parts.Length > 0 ? parts[0].Trim() : "";
            return first.StartsWith("[1~9]") ? "" : first; // [Q]만 있는 경우(미끼·폭탄)는 그대로
        }

        static void Fill(RectTransform r, float v)
        {
            if (r == null) return;
            var im = r.GetComponent<Image>();
            if (im != null && im.type == Image.Type.Filled) { im.fillAmount = Mathf.Clamp01(v); return; }
            r.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
        }
    }
}
