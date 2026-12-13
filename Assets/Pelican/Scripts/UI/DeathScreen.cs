using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pelican
{
    /// 죽었을 때: 화면이 흑백으로 바뀌고, 좌클릭 또는 스페이스바를 꾹 누르면 다시 살아남
    public class DeathScreen : MonoBehaviour
    {
        [Tooltip("꾹 눌러야 하는 시간 (초)")] public float holdTime = 1.2f;

        static DeathScreen inst;
        PelicanStats target;
        Volume vol;
        float hold, fade;
        bool active;
        GUIStyle big, small;

        public static void Show(PelicanStats s)
        {
            if (inst == null)
            {
                var go = new GameObject("Death Screen (흑백)");
                inst = go.AddComponent<DeathScreen>();
            }
            inst.target = s;
            inst.active = true;
            inst.hold = 0f;
            CloseWindows();
            inst.HideCanvases(true);
        }

        /// 죽어서 이 화면이 떠 있는 중 (다른 화면 글씨들은 안 그림)
        public static bool Showing { get { return inst != null && inst.active; } }

        /// 열려 있던 창(상점·ATM·도박기계·대화·ESC 메뉴·컬렉션)을 모두 닫음
        static void CloseWindows()
        {
            if (PauseMenu.I != null) PauseMenu.I.CloseAll();
            if (ShopUI.I != null && ShopUI.I.IsOpen) ShopUI.I.Close();
            if (ATM.Active != null) ATM.Active.Close();
            if (GambleMachine.Active != null) GambleMachine.Active.ForceClose();
            if (DialogUI.I != null) DialogUI.I.ForceClose();
            var col = FindFirstObjectByType<CollectionUI>();
            if (col != null && col.IsOpen) col.Close();
        }

        // 죽어 있는 동안 화면의 모든 UI 캔버스를 숨김 (살아나면 원래대로)
        readonly System.Collections.Generic.List<CanvasGroup> hidden = new System.Collections.Generic.List<CanvasGroup>();
        readonly System.Collections.Generic.List<float> hiddenAlpha = new System.Collections.Generic.List<float>();
        void HideCanvases(bool hide)
        {
            if (hide)
            {
                if (hidden.Count > 0) return;
                foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (cv == null || !cv.isRootCanvas) continue;
                    var g = cv.GetComponent<CanvasGroup>();
                    if (g == null) g = cv.gameObject.AddComponent<CanvasGroup>();
                    hidden.Add(g); hiddenAlpha.Add(g.alpha);
                    g.alpha = 0f; g.blocksRaycasts = false;
                }
            }
            else
            {
                for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) { hidden[i].alpha = hiddenAlpha[i]; hidden[i].blocksRaycasts = true; }
                hidden.Clear(); hiddenAlpha.Clear();
            }
        }

        void Awake()
        {
            vol = gameObject.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1000f;
            vol.weight = 0f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var ca = prof.Add<ColorAdjustments>(true);
            ca.saturation.Override(-100f);
            ca.postExposure.Override(-0.35f);
            ca.contrast.Override(10f);
            var vg = prof.Add<Vignette>(true);
            vg.intensity.Override(0.45f);
            vg.smoothness.Override(0.6f);
            vg.color.Override(Color.black);
            vol.sharedProfile = prof;
        }

        void Update()
        {
            fade = Mathf.MoveTowards(fade, active ? 1f : 0f, Time.unscaledDeltaTime * (active ? 1.5f : 3f));
            vol.weight = fade;
            if (!active) return;
            if (target == null || !target.IsDead) { active = false; HideCanvases(false); return; }
            var k = Keyboard.current; var m = Mouse.current;
            bool held = (k != null && k.spaceKey.isPressed) || (m != null && m.leftButton.isPressed);
            if (fade < 0.6f) held = false; // 죽자마자 누르고 있던 입력은 무시
            hold = held ? hold + Time.unscaledDeltaTime : Mathf.Max(0f, hold - Time.unscaledDeltaTime * 2f);
            if (hold >= holdTime)
            {
                active = false;
                hold = 0f;
                HideCanvases(false);
                target.Revive();
            }
        }

        void OnGUI()
        {
            if (!active || fade < 0.05f) return;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                small = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            }
            var c = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            big.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
            small.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            float cy = Screen.height * 0.42f;
            GUI.Label(new Rect(0, cy - 60, Screen.width, 90), "You died", big);
            GUI.Label(new Rect(0, cy + 40, Screen.width, 40), "Hold LMB or Space to revive", small);
            float w = 320f, h = 10f;
            var bar = new Rect((Screen.width - w) * 0.5f, cy + 92, w, h);
            GUI.color = new Color(1f, 1f, 1f, 0.25f * fade); GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.9f * fade); GUI.DrawTexture(new Rect(bar.x, bar.y, w * Mathf.Clamp01(hold / holdTime), h), Texture2D.whiteTexture);
            GUI.color = c;
        }
    }
}
