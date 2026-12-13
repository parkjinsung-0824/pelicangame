using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 테스트용 키: F3 날기 모드 켜기/끄기 (마크 크리에이티브처럼), F4 펠리컨 크기 키우기
    public class DevCheats : MonoBehaviour
    {
        [Tooltip("F4 한 번에 커지는 크기")] public float sizeStep = 0.5f;
        GUIStyle st;

        void Update()
        {
            var k = Keyboard.current;
            var gm = GameManager.I;
            if (k == null || gm == null || gm.player == null) return;
            var ctrl = gm.player.GetComponent<PelicanController>();
            if (k.f3Key.wasPressedThisFrame && ctrl != null)
            {
                ctrl.flyMode = !ctrl.flyMode;
                gm.Toast(ctrl.flyMode ? "날기 모드 켜짐 — WASD 이동 · 스페이스 위 · 왼쪽 Ctrl 아래 · Shift 빠르게 [F3 끄기]" : "날기 모드 꺼짐");
            }
            if (k.f4Key.wasPressedThisFrame)
            {
                var p = gm.player;
                float s = p.growth + sizeStep;
                if (p.growth >= PelicanStats.MaxSize - 0.001f) s = 1f; // 최대(2.5배)에서 한 번 더 누르면 처음으로
                p.SetSize(s);
                gm.Toast("펠리컨 성장 " + p.growth.ToString("0.0") + "배" + (p.growth >= PelicanStats.MaxSize - 0.001f ? " (최대 — 한 번 더 누르면 1배로)" : ""));
            }
        }

        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;
            var ctrl = gm.player.GetComponent<PelicanController>();
            if (ctrl == null || !ctrl.flyMode) return;
            if (st == null) { st = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold }; st.normal.textColor = new Color(0.6f, 1f, 1f); }
            GUI.Label(new Rect(Screen.width - 260, Screen.height - 40, 250, 30), "Fly mode on [F3]", st);
        }
    }
}
