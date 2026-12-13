using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 보스전 체력바: 싸움이 시작된 보스(인어·어미 펠리컨·해적 선원·고래섬 고래)의 체력을 화면 위 가운데에 표시.
    /// 같은 이름끼리(선원 여러 명, 고래 여러 마리)는 한 줄로 합쳐서 보여줌. 죽으면 사라짐
    public class BossHealthBar : MonoBehaviour
    {
        [Tooltip("체력바 너비 (화면 너비 비율)")] public float widthRatio = 0.42f;
        [Tooltip("체력바 높이 (픽셀)")] public float barHeight = 18f;
        [Tooltip("화면 위에서 띄우는 거리 (픽셀)")] public float topMargin = 28f;
        public Color fillColor = new Color(0.86f, 0.18f, 0.2f, 1f);
        public Color lagColor = new Color(1f, 0.84f, 0.35f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<BossHealthBar>() != null) return;
            var go = new GameObject("보스 체력바");
            go.AddComponent<BossHealthBar>();
        }

        class Group { public string name, key; public float hp, maxHp; public int count; public Creature pick; public float pickScore; }
        readonly List<Group> groups = new List<Group>();
        readonly Dictionary<string, float> lag = new Dictionary<string, float>(); // 깎인 부분이 천천히 따라 줄어드는 노란 바
        GUIStyle nameStyle, shadowStyle;

        void Collect()
        {
            groups.Clear();
            foreach (var c in Creature.Alive)
            {
                if (c == null || c.dead || c.brain == null || !c.brain.BossFighting) continue;
                string n = c.data != null && !string.IsNullOrEmpty(c.data.displayName) && !c.questNPC ? c.data.displayName : c.name;
                Group g = null;
                foreach (var x in groups) if (x.name == n) { g = x; break; }
                if (g == null) { g = new Group { name = n, key = n, pickScore = float.MinValue }; groups.Add(g); }
                g.hp += Mathf.Max(0f, c.hp); g.maxHp += Mathf.Max(1f, c.maxHp); g.count++;
                // 해적 선원: 여러 명이면 가장 최근에 문 선원 한 명의 체력만 (아직 안 물었으면 가장 가까운 선원)
                if (c.brain is CrewBrain)
                {
                    var pl = GameManager.I != null ? GameManager.I.player : null;
                    float score = c.lastBittenTime > -998f ? 100000f + c.lastBittenTime : (pl != null ? -(pl.transform.position - c.transform.position).sqrMagnitude : 0f);
                    if (score > g.pickScore) { g.pickScore = score; g.pick = c; }
                }
            }
            foreach (var g in groups)
                if (g.pick != null)
                {
                    g.hp = Mathf.Max(0f, g.pick.hp); g.maxHp = Mathf.Max(1f, g.pick.maxHp);
                    g.key = g.name + "#" + g.pick.GetInstanceID(); // 다른 선원으로 바뀌면 노란 바도 새로
                }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || DeathScreen.Showing) return;
            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;
            Collect();
            if (groups.Count == 0) { lag.Clear(); return; }
            if (nameStyle == null)
            {
                nameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 20, fontStyle = FontStyle.Bold, font = UITheme.Font };
                nameStyle.normal.textColor = UITheme.Cream;
                shadowStyle = new GUIStyle(nameStyle); shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            }
            // 화면 크기에 맞춰 같은 비율로 (세로 1080 기준)
            float gs = Screen.height / 1080f; GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(gs, gs, 1f));
            float SW = Screen.width / gs, SH = 1080f;
            float w = SW * widthRatio;
            float x = (SW - w) * 0.5f;
            float y = topMargin;
            foreach (var g in groups)
            {
                float k = Mathf.Clamp01(g.hp / g.maxHp);
                float l; if (!lag.TryGetValue(g.key, out l) || l < k) l = k;
                l = Mathf.MoveTowards(l, k, Time.unscaledDeltaTime * 0.5f);
                lag[g.key] = l;
                string label = g.pick != null ? (g.count > 1 ? g.name + "  (남은 " + g.count + "명)" : g.name) : (g.count > 1 ? g.name + " ×" + g.count : g.name);
                var lr = new Rect(x, y, w, 26f);
                GUI.Label(new Rect(lr.x + 2f, lr.y + 2f, lr.width, lr.height), label, shadowStyle);
                GUI.Label(lr, label, nameStyle);
                y += 28f;
                var bg = new Rect(x, y, w, barHeight);
                UITheme.RoundRect(bg, UITheme.Navy, barHeight * 0.5f, 2f, new Color(1f, 1f, 1f, 0.55f));
                var inner = new Rect(bg.x + 3f, bg.y + 3f, bg.width - 6f, bg.height - 6f);
                if (l > 0f) UITheme.RoundRect(new Rect(inner.x, inner.y, inner.width * l, inner.height), lagColor, inner.height * 0.5f);
                if (k > 0f) UITheme.RoundRect(new Rect(inner.x, inner.y, inner.width * k, inner.height), fillColor, inner.height * 0.5f);
                y += barHeight + 12f;
            }
        }
    }
}
