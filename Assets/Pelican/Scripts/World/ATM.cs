using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// ATM: [E] 로 창을 열어 지갑에 있는 돈을 원하는 만큼 꺼냄 → 그 돈이 ATM 앞으로 뿅 나옴 (물어서 슬롯머신 등에 쓸 수 있음)
    public class ATM : Interactable
    {
        /// 지금 창이 열려 있는 ATM (없으면 null)
        public static ATM Active { get; private set; }
        [Tooltip("돈이 나오는 곳 (비우면 ATM 앞, 펠리컨 쪽)")] public Transform outlet;

        string amountStr = "";
        string msg = "";
        GUIStyle titleS, labelS, btnS, fieldS, msgS;
        GameManager GM { get { return GameManager.I; } }

        public override string Prompt { get { return Active == null ? "[E] ATM" : ""; } }

        public override void Interact(PelicanInteractor who)
        {
            if (Active != null) return;
            Active = this; msg = ""; amountStr = "";
            GM.SetUI(true, false);
        }

        public void Close()
        {
            if (Active != this) return;
            Active = null;
            if (GM != null) GM.SetUI(false, false);
        }

        protected override void OnDisable() { base.OnDisable(); Close(); }

        void Update()
        {
            if (Active != this) return;
            var k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame) { PauseMenu.EscUsedFrame = Time.frameCount; Close(); }
            else if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Withdraw();
        }

        void Withdraw()
        {
            int amt;
            if (!int.TryParse(amountStr, out amt) || amt <= 0) { msg = "Enter an amount"; return; }
            if (amt > GM.coins) { msg = "Not enough balance"; return; }
            if (!GM.TrySpend(amt)) return;
            Vector3 dir = transform.forward;
            var pl = GM.player;
            Vector3 c = transform.position;
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); c = b.center; }
            if (pl != null) { var d = pl.transform.position - c; d.y = 0f; if (d.sqrMagnitude > 0.01f) dir = d.normalized; }
            Vector3 pos = outlet != null ? outlet.position : new Vector3(c.x, transform.position.y + 1.0f, c.z) + dir * 1.0f;
            var w = GM.SpawnCoins(pos, amt);
            if (w.rb != null) w.rb.linearVelocity = dir * 1.5f + Vector3.up * 2f;
            GM.Toast(amt.ToString("N0") + "원을 출금했다");
            msg = amt.ToString("N0") + " coins withdrawn!";
            amountStr = "";
        }

        void Add(int v) { int cur; int.TryParse(amountStr, out cur); amountStr = Mathf.Min(GM.coins, cur + v).ToString(); }

        void OnGUI()
        {
            if (Active != this) return;
            if (titleS == null)
            {
                var f = UITheme.Font;
                titleS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; titleS.normal.textColor = UITheme.TextMain;
                labelS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 24, alignment = TextAnchor.MiddleLeft }; labelS.normal.textColor = UITheme.TextMain;
                msgS = new GUIStyle(labelS) { alignment = TextAnchor.MiddleCenter, fontSize = 22 }; msgS.normal.textColor = UITheme.TextMain;
                btnS = new GUIStyle(GUI.skin.label) { font = f, fontSize = 22, alignment = TextAnchor.MiddleCenter }; // 글씨 버튼 (UITheme.GlassButton)
                fieldS = UITheme.FieldStyle(GUI.skin.textField, 28, TextAnchor.MiddleRight); // 입력칸 (흰 글씨 + 아래 선)
            }
            float gs = Screen.height / 1080f; GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(gs, gs, 1f));
            float SW = Screen.width / gs, SH = 1080f;
            float w = 560f, h = 400f;
            var r = new Rect((SW - w) * 0.5f, (SH - h) * 0.5f, w, h);
            UITheme.RoundRect(r, UITheme.GlassStrong, 14f); // 어두운 반투명 창 (테두리 없음)
            GUI.Label(new Rect(r.x, r.y + 16f, w, 44f), "ATM", titleS);
            float y = r.y + 80f;
            GUI.Label(new Rect(r.x + 36f, y, w - 72f, 36f), "Wallet   " + GM.coins.ToString("N0") + " coins", labelS);
            y += 50f;
            GUI.Label(new Rect(r.x + 36f, y, 140f, 46f), "Amount", labelS);
            GUI.SetNextControlName("atm_amount");
            UITheme.FieldBox(new Rect(r.x + 180f, y, w - 216f, 46f));
            string s = GUI.TextField(new Rect(r.x + 180f, y, w - 216f, 46f), amountStr, 9, fieldS);
            if (s != amountStr) { var sb = new System.Text.StringBuilder(); foreach (char ch in s) if (ch >= '0' && ch <= '9') sb.Append(ch); amountStr = sb.ToString(); }
            GUI.FocusControl("atm_amount");
            y += 60f;
            float bw = (w - 72f - 3f * 10f) / 4f;
            if (UITheme.GlassButton(new Rect(r.x + 36f, y, bw, 44f), "+100", btnS)) Add(100);
            if (UITheme.GlassButton(new Rect(r.x + 36f + (bw + 10f), y, bw, 44f), "+1,000", btnS)) Add(1000);
            if (UITheme.GlassButton(new Rect(r.x + 36f + (bw + 10f) * 2f, y, bw, 44f), "All", btnS)) amountStr = GM.coins.ToString();
            if (UITheme.GlassButton(new Rect(r.x + 36f + (bw + 10f) * 3f, y, bw, 44f), "Clear", btnS)) amountStr = "";
            y += 58f;
            GUI.Label(new Rect(r.x, y, w, 34f), msg, msgS);
            y += 44f;
            if (UITheme.AccentButton(new Rect(r.x + 36f, y, (w - 82f) * 0.5f, 52f), "Withdraw (Enter)", btnS)) Withdraw();
            if (UITheme.GlassButton(new Rect(r.x + 46f + (w - 82f) * 0.5f, y, (w - 82f) * 0.5f, 52f), "Close (ESC)", btnS)) Close();
        }
    }
}
