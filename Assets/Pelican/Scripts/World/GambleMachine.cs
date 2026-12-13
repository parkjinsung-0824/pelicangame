using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 도박기계: [E] 로 쓰면 카메라가 모니터를 보고, 걸 돈을 넣은 뒤 70% / 50% / 30% 중 하나를 고름.
    /// 슬롯 3칸이 돌다가 셋이 다 맞으면 성공(건 돈 × 배율을 받음), 아니면 꽝(건 돈이 사라짐)
    public class GambleMachine : Interactable
    {
        /// 지금 보고 있는 도박기계 (없으면 null)
        public static GambleMachine Active { get; private set; }

        [Tooltip("쓰는 동안 카메라가 가는 자리 (비우면 자식 '카메라 자리')")] public Transform cameraSpot;
        [Tooltip("성공 확률 (%) — 버튼 3개")] public float[] chances = { 70f, 50f, 30f };
        [Tooltip("성공했을 때 배율 — 위 확률과 순서대로 짝")] public float[] mults = { 1.5f, 2f, 3f };
        [Tooltip("슬롯이 도는 시간 (초)")] public float spinTime = 2.4f;

        static readonly string[] symbols = { "7", "STAR", "BELL", "GOLD", "LUCK", "BAR" };
        string amountStr = "100";
        int bet, payout;
        bool spinning, win;
        float spinT, tick;
        string result = "";
        Color resultCol = UITheme.TextMain;
        readonly int[] reel = new int[3];
        readonly int[] final = new int[3];
        GUIStyle titleS, labelS, btnS, fieldS, reelS, resultS, smallS;

        GameManager GM { get { return GameManager.I; } }

        public override string Prompt { get { return Active == null ? "[E] Gamble" : ""; } }

        public override void Interact(PelicanInteractor who)
        {
            if (Active != null) return;
            if (cameraSpot == null) cameraSpot = transform.Find("카메라 자리");
            Active = this;
            result = "";
            GM.SetUI(true, false);
            ThirdPersonCamera.ViewSpot = cameraSpot;
        }

        void Close()
        {
            if (spinning) return; // 도는 중엔 못 나감
            Active = null;
            ThirdPersonCamera.ViewSpot = null;
            if (GM != null) GM.SetUI(false, false);
        }

        /// 죽었을 때 등: 도는 중이어도 바로 닫음
        public void ForceClose() { spinning = false; Close(); }

        protected override void OnDisable() { base.OnDisable(); if (Active == this) { spinning = false; Close(); } }

        void Play(int i)
        {
            if (spinning) return;
            int amt;
            if (!int.TryParse(amountStr, out amt) || amt <= 0) { result = "Enter a bet"; resultCol = UITheme.TextMain; return; }
            if (amt > GM.coins) { result = "Not enough coins"; resultCol = UITheme.TextMain; return; }
            if (!GM.TrySpend(amt)) return;
            bet = amt;
            win = Random.value * 100f < chances[i];
            payout = win ? Mathf.RoundToInt(bet * mults[i]) : 0;
            if (win) { int s = Random.Range(0, symbols.Length); final[0] = final[1] = final[2] = s; }
            else
            {
                for (int k = 0; k < 3; k++) final[k] = Random.Range(0, symbols.Length);
                if (final[0] == final[1] && final[1] == final[2]) final[2] = (final[2] + 1 + Random.Range(0, symbols.Length - 1)) % symbols.Length; // 꽝이면 셋이 다 같지 않게
            }
            spinning = true; spinT = 0f; tick = 0f; result = "";
        }

        void Update()
        {
            if (Active != this) return;
            var k = Keyboard.current;
            if (k != null && k.escapeKey.wasPressedThisFrame) { PauseMenu.EscUsedFrame = Time.frameCount; Close(); return; }
            if (!spinning) return;
            float dt = Time.unscaledDeltaTime;
            spinT += dt; tick -= dt;
            if (tick <= 0f)
            {
                tick = 0.06f;
                for (int r = 0; r < 3; r++)
                    reel[r] = spinT >= spinTime * (0.5f + 0.25f * r) ? final[r] : Random.Range(0, symbols.Length); // 왼쪽부터 하나씩 멈춤
            }
            if (spinT >= spinTime)
            {
                spinning = false;
                for (int r = 0; r < 3; r++) reel[r] = final[r];
                if (win)
                {
                    GM.AddCoinsAt(payout, transform.position);
                    result = "Win!  +" + payout.ToString("N0") + " coins"; resultCol = UITheme.TextMain;
                    GM.Toast("도박 성공! " + bet.ToString("N0") + "원 → " + payout.ToString("N0") + "원");
                }
                else
                {
                    result = "Miss!  -" + bet.ToString("N0") + " coins"; resultCol = UITheme.TextMain;
                    GM.Toast("꽝! " + bet.ToString("N0") + "원이 사라졌다");
                }
            }
        }

        void OnGUI()
        {
            if (Active != this) return;
            if (titleS == null)
            {
                var f = UITheme.Font;
                titleS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; titleS.normal.textColor = UITheme.TextMain;
                labelS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 22, alignment = TextAnchor.MiddleLeft }; labelS.normal.textColor = UITheme.TextMain;
                smallS = new GUIStyle(labelS) { fontSize = 18, alignment = TextAnchor.MiddleCenter }; smallS.normal.textColor = UITheme.TextSub;
                btnS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 22, alignment = TextAnchor.MiddleCenter }; // 글씨 버튼 (UITheme.GlassButton)
                fieldS = UITheme.FieldStyle(GUI.skin.textField, 26, TextAnchor.MiddleRight); // 입력칸 (흰 글씨 + 아래 선)
                reelS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; reelS.normal.textColor = UITheme.TextMain;
                resultS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            // 화면 크기에 맞춰 같은 비율로 (세로 1080 기준)
            float gs = Screen.height / 1080f; GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(gs, gs, 1f));
            float SW = Screen.width / gs, SH = 1080f;
            float w = 620f, h = 500f;
            var r = new Rect((SW - w) * 0.5f, (SH - h) * 0.5f, w, h);
            UITheme.RoundRect(r, UITheme.GlassStrong, 14f); // 어두운 반투명 창 (테두리 없음)
            GUI.Label(new Rect(r.x, r.y + 14f, w, 44f), "Gamble", titleS);

            // 슬롯 3칸
            float rw = 150f, rh = 110f, gap = 20f, rx = r.x + (w - (rw * 3f + gap * 2f)) * 0.5f, ry = r.y + 70f;
            for (int i = 0; i < 3; i++)
            {
                var rr = new Rect(rx + i * (rw + gap), ry, rw, rh);
                UITheme.RoundRect(rr, UITheme.Card, 10f); // 옅은 칸
                GUI.Label(rr, symbols[reel[i]], reelS);
            }
            resultS.normal.textColor = resultCol;
            GUI.Label(new Rect(r.x, ry + rh + 8f, w, 44f), spinning ? "Rolling..." : result, resultS);

            GUI.enabled = !spinning;
            // 걸 돈
            float y = ry + rh + 64f;
            GUI.Label(new Rect(r.x + 36f, y, w - 72f, 40f), "Bet   (coins " + GM.coins.ToString("N0") + ")", labelS);
            y += 44f;
            UITheme.FieldBox(new Rect(r.x + 36f, y, 190f, 42f));
            string s = GUI.TextField(new Rect(r.x + 36f, y, 190f, 42f), amountStr, 9, fieldS);
            if (s != amountStr) { var sb = new System.Text.StringBuilder(); foreach (char ch in s) if (ch >= '0' && ch <= '9') sb.Append(ch); amountStr = sb.ToString(); }
            float bx = r.x + 240f;
            if (UITheme.GlassButton(new Rect(bx, y, 80f, 42f), "+100", btnS)) Add(100);
            if (UITheme.GlassButton(new Rect(bx + 86f, y, 96f, 42f), "+1,000", btnS)) Add(1000);
            if (UITheme.GlassButton(new Rect(bx + 188f, y, 76f, 42f), "All", btnS)) amountStr = GM.coins.ToString();
            if (UITheme.GlassButton(new Rect(bx + 270f, y, 76f, 42f), "Clear", btnS)) amountStr = "";
            // 도박하기 버튼 3개
            y += 60f;
            float bw = (w - 72f - 2f * 16f) / 3f;
            for (int i = 0; i < chances.Length && i < mults.Length && i < 3; i++)
                if (UITheme.GlassButton(new Rect(r.x + 36f + i * (bw + 16f), y, bw, 84f), chances[i].ToString("0") + "%  Gamble\nWin ×" + mults[i].ToString("0.#"), btnS)) Play(i);
            y += 96f;
            if (UITheme.GlassButton(new Rect(r.x + w - 36f - 150f, y, 150f, 40f), "Leave (ESC)", btnS)) Close();
            GUI.enabled = true;
            GUI.Label(new Rect(r.x + 36f, y, w - 240f, 40f), "Lose and the bet is gone", smallS);
        }

        void Add(int v)
        {
            int cur; int.TryParse(amountStr, out cur);
            amountStr = Mathf.Min(GM.coins, cur + v).ToString();
        }
    }
}
