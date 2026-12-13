using UnityEngine;

namespace Pelican
{
    /// 화면 왼쪽 위에 받은 퀘스트 목록을 섬 이름과 함께 보여줌 (StoryManager.CurrentQuest, 한 줄에 한 섬)
    public class QuestHUD : MonoBehaviour
    {
        [Tooltip("화면 왼쪽·위에서 띄우는 거리 (픽셀) — 돈 바로 아래")] public Vector2 margin = new Vector2(24f, 84f);
        [Tooltip("상자 너비 (픽셀)")] public float width = 540f;
        GUIStyle title, body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<QuestHUD>() != null || FindFirstObjectByType<StoryManager>() == null) return;
            new GameObject("퀘스트 글씨").AddComponent<QuestHUD>();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var sm = StoryManager.I; var gm = GameManager.I;
            if (sm == null || gm == null || gm.player == null || gm.player.IsDead || gm.inputBlocked || DeathScreen.Showing) return; // 상점·대화 등 창이 열려 있으면 숨김
            string q = sm.CurrentQuest;
            if (string.IsNullOrEmpty(q)) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { font = UITheme.Font, fontSize = 18, fontStyle = FontStyle.Bold };
                title.normal.textColor = UITheme.TextSub; // 제목은 흐린 흰 글씨
                body = new GUIStyle(GUI.skin.label) { font = UITheme.Font, fontSize = 22, wordWrap = true };
                body.normal.textColor = UITheme.TextMain;
            }
            // 화면 크기에 맞춰 같은 비율로 (세로 1080 기준)
            float gs = Screen.height / 1080f; GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(gs, gs, 1f));
            float SW = Screen.width / gs, SH = 1080f;
            float h = body.CalcHeight(new GUIContent(q), width - 32f);
            var r = new Rect(margin.x, margin.y, width, h + 52f);
            UITheme.GlassBox(r, 12f); // 어두운 반투명 상자
            GUI.Label(new Rect(r.x + 16f, r.y + 8f, width - 32f, 26f), "Quest", title);
            GUI.Label(new Rect(r.x + 16f, r.y + 36f, width - 32f, h + 4f), q, body);
        }
    }
}
