using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 5개 섬을 모두 끝내면 나오는 엔딩 화면. 좌클릭 또는 스페이스바로 닫고 계속 놀 수 있음
    public class EndingScreen : MonoBehaviour
    {
        static EndingScreen inst;
        float t;
        GUIStyle big, mid, small;

        public static void Show()
        {
            if (inst != null) return;
            var go = new GameObject("Ending Screen (엔딩)");
            inst = go.AddComponent<EndingScreen>();
            if (GameManager.I != null) GameManager.I.inputBlocked = true;
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (t < 3f) return; // 바로 넘어가지 않게
            var k = Keyboard.current; var m = Mouse.current;
            if ((k != null && k.spaceKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame))
            {
                if (GameManager.I != null) GameManager.I.inputBlocked = false;
                inst = null;
                Destroy(gameObject);
            }
        }

        void OnGUI()
        {
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 60, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                mid = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
                small = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            }
            float a = Mathf.Clamp01(t / 1.5f);
            var c = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f * a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, a);
            big.normal.textColor = Color.white;
            mid.normal.textColor = Color.white;
            small.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
            float cy = Screen.height * 0.4f;
            GUI.Label(new Rect(0, cy - 70, Screen.width, 90), "You survived the Pelican Game", big);
            GUI.Label(new Rect(0, cy + 30, Screen.width, 40), "Every island's story is complete", mid);
            GUI.Label(new Rect(0, cy + 90, Screen.width, 40), "- END -", mid);
            if (t >= 3f) GUI.Label(new Rect(0, cy + 160, Screen.width, 30), "[LMB / Space] Continue", small);
            GUI.color = c;
        }
    }
}
