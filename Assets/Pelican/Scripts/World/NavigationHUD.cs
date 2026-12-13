using UnityEngine;

namespace Pelican
{
    /// 지도 안내: 멀리 있는 목표 섬 위에 화살표와 거리(km) 표시. 집에서 멀어지면 집 섬도 표시
    public class NavigationHUD : MonoBehaviour
    {
        public Color questColor = new Color(1f, 0.85f, 0.25f);
        public Color homeColor = new Color(0.55f, 0.9f, 1f);
        public Color chestColor = new Color(1f, 0.6f, 0.3f);
        [Tooltip("(테스트용) 켜면 지도와 상관없이 모든 섬(퀘스트 섬·보물섬·집 섬)에 화살표 표시")] public bool showAllIslands;
        [Tooltip("목표 섬 위 표시 높이 (m)")] public float markerHeight = 25f;
        GUIStyle style, shadow;

        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm == null || gm.player == null || gm.inputBlocked || DeathScreen.Showing) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            }
            Vector3 pp = gm.player.transform.position;
            if (showAllIslands)
            {
                foreach (var q in QuestIsland.All)
                    if (q != null) Draw(cam, q.transform.position + Vector3.up * markerHeight, pp, StoryManager.IslandName(q.index), questColor);
                foreach (var it in Interactable.All)
                {
                    var ch = it as TreasureChest;
                    if (ch != null && !ch.opened) Draw(cam, ch.transform.position + Vector3.up * 12f, pp, "Treasure Island", chestColor);
                }
                if (new Vector2(pp.x, pp.z).magnitude > 60f) Draw(cam, new Vector3(0f, Sea.Level + markerHeight, 0f), pp, "Home Island", homeColor);
                return;
            }
            if (gm.navTarget >= 0)
            {
                var q = QuestIsland.Get(gm.navTarget);
                if (q != null && !q.cleared) Draw(cam, q.transform.position + Vector3.up * markerHeight, pp, StoryManager.IslandName(q.index), questColor);
            }
            if (gm.hasNavPoint) Draw(cam, gm.navPoint + Vector3.up * markerHeight, pp, gm.navLabel, questColor);
            // 설치한 드론: 멀어지면 드론 색 화살표와 거리
            foreach (var dr in DroneUnit.Deployed)
            {
                if (dr == null) continue;
                Vector3 dp = dr.transform.position; float hd = new Vector2(dp.x - pp.x, dp.z - pp.z).magnitude;
                if (hd > dr.arrowDistance) Draw(cam, dp + Vector3.up * 2f, pp, "Drone", dr.color.grayscale < 0.2f ? new Color(0.25f, 0.25f, 0.28f) : dr.color);
            }
            if (new Vector2(pp.x, pp.z).magnitude > gm.balance.boatHomeNavDistance) // 집 섬에서 멀어지면 (배가 있든 없든) 집 방향 표시
                Draw(cam, new Vector3(0f, Sea.Level + markerHeight, 0f), pp, "Home Island", homeColor);
        }

        void Draw(Camera cam, Vector3 world, Vector3 from, string label, Color col)
        {
            float km = new Vector2(world.x - from.x, world.z - from.z).magnitude / 1000f;
            // 섬 이름 없이 화살표와 거리(m)만 (테스트용 '모든 섬 표시'일 때만 이름도)
            string dist = Mathf.RoundToInt(km * 1000f).ToString("N0") + "m";
            string text = "▼\n" + (showAllIslands ? label + "\n" : "") + dist;
            Vector3 sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            if (behind) { sp.x = Screen.width - sp.x; sp.y = 0f; }
            float m = 70f;
            sp.x = Mathf.Clamp(sp.x, m, Screen.width - m);
            sp.y = Mathf.Clamp(sp.y, m, Screen.height - m);
            if (behind || sp.x <= m || sp.x >= Screen.width - m || sp.y <= m) text = (behind ? "◀ ▶\n" : "") + (showAllIslands ? label + "\n" : "") + dist;
            var r = new Rect(sp.x - 120f, Screen.height - sp.y - 45f, 240f, 90f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, shadow);
            style.normal.textColor = col;
            GUI.Label(r, text, style);
        }
    }
}
