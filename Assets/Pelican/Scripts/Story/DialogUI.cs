using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// NPC 대사. 기본은 말하는 NPC 머리 위 말풍선 (글자가 써지고 몇 초 뒤 자동으로 다음 줄, 그동안 펠리컨은 자유롭게 움직임, 카메라 확대 없음)
    /// 선택지(Choice)만 예전처럼 화면 아래 대화창 (1·2 키 / 버튼)
    public class DialogUI : MonoBehaviour
    {
        public static DialogUI I { get; private set; }

        string speaker;
        string[] lines;
        int idx;
        System.Action onDone, onA, onB;
        string choiceA, choiceB;
        bool open;
        int openFrame;
        bool closePending;
        System.Action pendingCallback;
        GUIStyle box, nameStyle, textStyle, btn, hint, bubbleStyle;
        [Tooltip("글자가 써지는 속도 (초당 글자 수)")] public float charsPerSecond = 28f;
        float shown; // 지금 줄에서 보이는 글자 수 (채팅 치듯 하나씩)

        [Header("말풍선")]
        [Tooltip("켜면 대사를 NPC 머리 위 말풍선으로 띄움 (끄면 예전 화면 아래 대화창)")] public bool bubbleMode = true;
        [Tooltip("한 줄이 다 써진 뒤 떠 있는 시간(초)")] public float holdSeconds = 2.2f;
        [Tooltip("글자 하나당 더 떠 있는 시간(초): 긴 줄은 더 오래")] public float holdPerChar = 0.05f;
        [Tooltip("머리 위로 얼마나 띄울지 (m, NPC 크기 1 기준)")] public float aboveHead = 0.55f;
        [Tooltip("말풍선 글자 크기 (1080p 기준)")] public int bubbleFontSize = 42;
        [Tooltip("말풍선 폰트 (비우면 히조이 Resources/UI/HEEJOY-Bold)")] public Font bubbleFont;
        [Tooltip("새 줄이 뿅 튀어나오는 시간(초)")] public float popTime = 0.28f;
        [Tooltip("뿅 할 때 최대로 커지는 배율")] public float popOvershoot = 1.22f;
        [Tooltip("켜면 좌클릭으로 대사를 빨리 넘김 (써지는 중이면 한 번에 다 보여주고, 다 써졌으면 다음 줄)")] public bool clickToSkip = true;
        [Tooltip("켜면 글자 뒤에 회색 상자·꼬리를 깔음 (끄면 글자만)")] public bool bubbleBox = false;
        [Tooltip("말풍선 회색 상자 진하기 (0 투명 ~ 1 불투명, 상자를 켰을 때만)")] [Range(0f, 1f)] public float bubbleAlpha = 0.55f;
        [Tooltip("말풍선 최대 너비 (1080p 기준 픽셀)")] public float bubbleMaxWidth = 560f;
        float hold, lineStart;
        bool usedUI; // 화면 아래 대화창을 열어서 조작을 막았는지 (말풍선은 안 막음)
        Transform talker, anchor; // 말하는 NPC, 말풍선을 띄울 머리
        static Texture2D tailTex;

        /// 지금 글자가 써지는 중인지 (NPC 입이 이때만 움직임)
        public bool Typing { get { return open && lines != null && idx < lines.Length && shown < lines[idx].Length; } }

        public bool IsOpen { get { return open || closePending; } }

        /// 지금 말풍선으로 말하는 중 (화면 아래 창이 아님 → 카메라 확대·ESC 막기 안 함)
        public bool BubbleNow { get { return IsOpen && !usedUI; } }

        /// 지금 말하는 NPC. 대화가 완전히 끝나면 비움 (말풍선 위치·입 움직임에 씀)
        [System.NonSerialized] public Transform focus;

        void Awake() { I = this; }

        public void Say(string who, string[] text, System.Action done = null)
        {
            speaker = who; lines = text; idx = 0; onDone = done; choiceA = choiceB = null; onA = onB = null; shown = 0f; hold = 0f; lineStart = Time.unscaledTime;
            if (bubbleMode) { FindTalker(who); if (focus == null && talker != null) focus = talker; }
            Open(!bubbleMode);
        }

        public void Choice(string who, string text, string a, string b, System.Action pickA, System.Action pickB)
        {
            speaker = who; lines = new[] { text }; idx = 0; onDone = null; shown = 0f; hold = 0f;
            choiceA = a; choiceB = b; onA = pickA; onB = pickB;
            Open(true);
        }

        void Open(bool lockUI)
        {
            open = true; closePending = false; openFrame = Time.frameCount;
            if (lockUI && !usedUI) { usedUI = true; if (GameManager.I != null) GameManager.I.SetUI(true, false); }
            else if (!lockUI && usedUI) { usedUI = false; if (GameManager.I != null) GameManager.I.SetUI(false, false); }
        }

        /// 말하는 NPC 찾기: 말 건 NPC(focus) → 이름이 같은 말 거는 NPC → 이름이 같은 오브젝트
        void FindTalker(string who)
        {
            talker = focus;
            if (talker == null && !string.IsNullOrEmpty(who))
            {
                foreach (var it in Interactable.All) { var q = it as QuestNPC; if (q != null && q.isActiveAndEnabled && q.npcName == who) { talker = q.transform; break; } }
                if (talker == null) { var go = GameObject.Find(who); if (go != null) talker = go.transform; }
            }
            anchor = null;
            if (talker != null)
                foreach (var t in talker.GetComponentsInChildren<Transform>()) if (t.name == "Head" || t.name == "mixamorig:Head") { anchor = t; break; }
        }

        /// 죽었을 때 등: 대화를 바로 닫음 (이어지는 일은 안 함)
        public void ForceClose()
        {
            if (!open && !closePending) return;
            open = false; closePending = false; pendingCallback = null; focus = null;
            if (usedUI) { usedUI = false; if (GameManager.I != null) GameManager.I.SetUI(false, false); }
        }

        void Close(System.Action cb)
        {
            open = false;
            closePending = true; // 같은 프레임의 E 입력이 다시 말 걸기로 이어지지 않게 다음 프레임에 닫음
            pendingCallback = cb;
        }

        void Update()
        {
            if (closePending)
            {
                closePending = false;
                if (usedUI) { usedUI = false; if (GameManager.I != null) GameManager.I.SetUI(false, false); }
                var cb = pendingCallback; pendingCallback = null;
                if (cb != null) cb();
                if (!open) focus = null; // 이어지는 대사가 없으면 비움
                return;
            }
            if (open && lines != null && idx < lines.Length && shown < lines[idx].Length) shown += Time.unscaledDeltaTime * charsPerSecond;
            if (!open || Time.frameCount == openFrame) return;
            if (!usedUI)
            {
                // 말풍선: 다 써지면 잠깐 보여주고 자동으로 다음 줄 (키 입력 안 받음 → 펠리컨 조작과 안 겹침)
                if (lines == null || idx >= lines.Length) { Close(onDone); return; }
                var mb = Mouse.current;
                if (clickToSkip && mb != null && mb.leftButton.wasPressedThisFrame) { Next(); return; } // 좌클릭: 빨리 넘기기
                if (shown < lines[idx].Length) return;
                hold += Time.deltaTime;
                if (hold >= holdSeconds + holdPerChar * lines[idx].Length) { hold = 0f; Next(); }
                return;
            }
            var k = Keyboard.current; var m = Mouse.current;
            // ESC: 대화에서 나감. 선택지에서는 아무것도 고르지 않고 나감(다시 말 걸 수 있음), 대사 중에는 남은 대사만 건너뜀(보상·다음 진행은 그대로)
            if (k != null && k.escapeKey.wasPressedThisFrame) { PauseMenu.EscUsedFrame = Time.frameCount; Close(choiceA != null ? null : onDone); return; }
            if (choiceA != null)
            {
                if (k != null && k.digit1Key.wasPressedThisFrame) Close(onA);
                else if (k != null && k.digit2Key.wasPressedThisFrame) Close(onB);
                return;
            }
            bool next = (k != null && k.spaceKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
            bool prev = m != null && m.rightButton.wasPressedThisFrame;
            if (next) Next();
            else if (prev && idx > 0) { idx--; shown = lines[idx].Length; } // 이전 줄은 이미 읽었으니 한 번에
        }

        void Next()
        {
            // 아직 써지는 중이면 이 줄을 한 번에 다 보여주기만 함
            if (lines != null && idx < lines.Length && shown < lines[idx].Length) { shown = lines[idx].Length; return; }
            idx++; shown = 0f; hold = 0f; lineStart = Time.unscaledTime;
            if (idx >= lines.Length) Close(onDone);
        }

        void OnGUI()
        {
            if (!open || lines == null || idx >= lines.Length) return;
            if (!usedUI) { if (Event.current.type == EventType.Repaint) DrawBubble(); return; }
            if (box == null)
            {
                box = new GUIStyle(GUI.skin.box);
                nameStyle = new GUIStyle(GUI.skin.label) { font = UITheme.Font, fontSize = 30, alignment = TextAnchor.MiddleLeft };
                nameStyle.normal.textColor = UITheme.TextMain; nameStyle.fontStyle = FontStyle.Bold; // 말하는 사람 이름은 흰 굵은 글씨
                textStyle = new GUIStyle(GUI.skin.label) { font = UITheme.Font, fontSize = 30, wordWrap = true };
                textStyle.normal.textColor = UITheme.TextMain;
                btn = new GUIStyle(GUI.skin.label) { font = UITheme.Font, fontSize = 26, alignment = TextAnchor.MiddleCenter };
                hint = new GUIStyle(GUI.skin.label) { font = UITheme.Font, fontSize = 20, alignment = TextAnchor.LowerRight };
                hint.normal.textColor = UITheme.TextSub;
            }
            float w = Mathf.Min(900f, Screen.width - 40f), h = 190f;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 30f, w, h);
            // 어두운 반투명 상자 (퀘스트 상자와 같은 모양), 이름은 상자 안 왼쪽 위 흰 굵은 글씨
            if (Event.current.type == EventType.Repaint) UITheme.GlassBox(r, 12f, false, true);
            if (!string.IsNullOrEmpty(speaker)) GUI.Label(new Rect(r.x + 24, r.y + 12, w - 48, 40), speaker, nameStyle);
            GUI.Label(new Rect(r.x + 24, r.y + 56, w - 48, 100), lines[idx].Substring(0, Mathf.Clamp((int)shown, 0, lines[idx].Length)), textStyle);
            if (choiceA != null)
            {
                if (UITheme.GlassButton(new Rect(r.x + 20, r.y + h - 62, 210, 48), "1. " + choiceA, btn)) Close(onA);
                if (UITheme.GlassButton(new Rect(r.x + 246, r.y + h - 62, 210, 48), "2. " + choiceB, btn)) Close(onB);
            }
            GUI.Label(new Rect(r.x, r.y, w - 16, h - 8), choiceA != null ? "[ESC] Leave" : (idx > 0 ? "[RMB] Back   " : "") + "[LMB / Space] Next   [ESC] Leave", hint);
        }

        // ---------- 말풍선 ----------
        static Texture2D MakeTail(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++) // y=0 이 아래 (뾰족한 끝)
                for (int x = 0; x < w; x++)
                {
                    float half = (w * 0.5f) * (y + 0.5f) / h;
                    float a = Mathf.Clamp01(half - Mathf.Abs(x + 0.5f - w * 0.5f) + 0.5f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(); return t;
        }

        /// 말풍선 꼬리 끝이 올 머리 위 점 (월드)
        bool AnchorPoint(out Vector3 p)
        {
            p = Vector3.zero;
            if (talker == null) return false;
            float s = Mathf.Max(0.01f, talker.lossyScale.y);
            if (anchor != null) { p = anchor.position + Vector3.up * aboveHead * s; return true; }
            var rs = talker.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { p = talker.position + Vector3.up * 2f * s; return true; }
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            p = new Vector3(b.center.x, b.max.y + 0.3f * s, b.center.z); return true;
        }

        void DrawBubble()
        {
            if (tailTex == null) tailTex = MakeTail(32, 22);
            float ui = Screen.height / 1080f;
            if (bubbleFont == null) bubbleFont = Resources.Load<Font>("UI/HEEJOY-Bold");
            if (bubbleStyle == null) { bubbleStyle = new GUIStyle(GUI.skin.label) { font = bubbleFont != null ? bubbleFont : UITheme.Font, alignment = TextAnchor.MiddleCenter, wordWrap = true }; bubbleStyle.normal.textColor = UITheme.TextMain; }
            bubbleStyle.fontSize = Mathf.RoundToInt(bubbleFontSize * ui);

            string line = lines[idx];
            string txt = line.Substring(0, Mathf.Clamp((int)shown, 0, line.Length));
            float padX = 26f * ui, padY = 16f * ui, maxW = bubbleMaxWidth * ui;
            var full = new GUIContent(line); // 크기는 다 써진 문장 기준 (써지는 동안 상자가 안 늘어나게)
            float w = Mathf.Min(maxW, bubbleStyle.CalcSize(full).x) + padX * 2f;
            float h = bubbleStyle.CalcHeight(full, w - padX * 2f) + padY * 2f;
            float tailH = 20f * ui, tailW = 30f * ui;

            Vector3 wp; var cam = Camera.main;
            float cx, by; bool tail = false;
            if (cam != null && AnchorPoint(out wp))
            {
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) return; // 카메라 뒤
                cx = sp.x; by = Screen.height - sp.y; tail = true;
            }
            else { cx = Screen.width * 0.5f; by = Screen.height - 140f * ui; } // 말하는 NPC 를 못 찾으면 화면 아래 가운데
            var r = new Rect(cx - w * 0.5f, by - (tail ? tailH : 0f) - h, w, h);
            r.x = Mathf.Clamp(r.x, 8f, Screen.width - w - 8f); r.y = Mathf.Clamp(r.y, 8f, Screen.height - h - 8f);

            // 뿅: 작게 시작 → 크게 튀었다가 → 제 크기 (꼬리 끝을 기준으로), 처음엔 살짝 투명
            float pt = popTime > 0f ? Mathf.Clamp01((Time.unscaledTime - lineStart) / popTime) : 1f;
            float sc = pt < 0.55f ? Mathf.Lerp(0.2f, popOvershoot, Mathf.Sin(pt / 0.55f * Mathf.PI * 0.5f)) : Mathf.Lerp(popOvershoot, 1f, Mathf.SmoothStep(0f, 1f, (pt - 0.55f) / 0.45f));
            var oldM = GUI.matrix; var oldC = GUI.color;
            GUIUtility.ScaleAroundPivot(new Vector2(sc, sc), new Vector2(Mathf.Clamp(cx, r.x, r.xMax), r.yMax));
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(pt * 3f));
            var col = UITheme.Glass; col.a = bubbleAlpha;
            if (bubbleBox) UITheme.RoundRect(r, col, 12f * ui);
            if (bubbleBox && tail && r.yMax < Screen.height - 8f)
            {
                var old = GUI.color; GUI.color = col;
                GUI.DrawTexture(new Rect(Mathf.Clamp(cx, r.x + 16f * ui, r.xMax - 16f * ui) - tailW * 0.5f, r.yMax, tailW, tailH), tailTex);
                GUI.color = old;
            }
            GUI.Label(new Rect(r.x + padX, r.y + padY, w - padX * 2f, h - padY * 2f), txt, bubbleStyle);
            GUI.matrix = oldM; GUI.color = oldC;
        }
    }
}
