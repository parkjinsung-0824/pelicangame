using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 왼쪽 위 "아이템 생성" 버튼 (생물 생성 버튼 옆). F2(또는 버튼 클릭)로 목록을 열고, 이름을 누르면 펠리컨 앞에 떨어뜨림.
    public class ItemSpawnPanel : MonoBehaviour
    {
        [Tooltip("펠리컨 앞 몇 m에 생성할지")] public float spawnDistance = 2f;
        [Tooltip("코인 버튼으로 생성할 코인 양")] public int coinAmount = 10;

        bool open;
        Vector2 scroll;
        GUIStyle btn, title;

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f2Key.wasPressedThisFrame) Toggle();
            if (open && k.escapeKey.wasPressedThisFrame) Toggle();
        }

        void Toggle()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            if (!open && gm.inputBlocked) return; // 다른 창이 열려 있으면 무시
            open = !open;
            gm.SetUI(open, false);
        }

        void OnGUI()
        {
            if (btn == null)
            {
                btn = new GUIStyle(GUI.skin.button) { fontSize = 16 };
                title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            }
            // 화면 버튼은 안 보임 (F2 키로 열고 닫음)
            if (!open) return;

            var gm = GameManager.I;
            if (gm == null || gm.database == null) return;
            var list = gm.database.shopItems;
            int count = list.Count + 3; // + 코인·돈주머니·금괴
            const int cols = 3; const float bw = 150f, bh = 34f, pad = 6f;
            int rows = (count + cols - 1) / cols;
            float w = cols * (bw + pad) + pad + 20f;
            float h = Mathf.Min(Screen.height - 80f, 40f + rows * (bh + pad) + pad);
            var area = new Rect(188, 54, w, h);
            GUI.Box(area, "");
            GUI.Label(new Rect(area.x + 10, area.y + 6, w, 28), "Click to spawn in front", title);
            var view = new Rect(0, 0, w - 20f, rows * (bh + pad) + pad);
            scroll = GUI.BeginScrollView(new Rect(area.x, area.y + 36, w, h - 40), scroll, view);
            for (int i = 0; i < count; i++)
            {
                var r = new Rect(pad + (i % cols) * (bw + pad), pad + (i / cols) * (bh + pad), bw, bh);
                if (i < 3)
                {
                    int amt = i == 0 ? coinAmount : i == 1 ? Mathf.Max(gm.database.moneyBagFrom, 1000) : Mathf.Max(gm.database.goldBarFrom, 5000);
                    string label = (i == 0 ? "Coins " : i == 1 ? "Money bag " : "Gold bar ") + amt;
                    if (GUI.Button(r, label, btn)) { gm.SpawnCoins(FrontPos(), amt); gm.Toast(label + " 생성"); }
                    continue;
                }
                var d = list[i - 3];
                if (d == null || d.kind == ItemKind.IslandUpgrade || d.kind == ItemKind.Bait) continue; // 섬 업그레이드는 물건이 아님, 섬 업그레이드 미끼는 삭제됨
                if (GUI.Button(r, d.displayName, btn)) { gm.SpawnShopItem(d, FrontPos()); gm.Toast(d.displayName + " 생성"); }
            }
            GUI.EndScrollView();
        }

        Vector3 FrontPos()
        {
            var gm = GameManager.I;
            var pt = gm.player.transform;
            Vector3 fwd = pt.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 0.001f ? Vector3.forward : fwd.normalized;
            float s = Mathf.Max(1f, gm.player.size);
            Vector3 pos = pt.position + fwd * (spawnDistance * s);
            var sp = Spawner.I;
            float g = sp != null ? sp.GroundY(pos) : pt.position.y;
            pos.y = Mathf.Max(g, Sea.Level) + 0.6f; // 땅 또는 수면 위에서 떨어뜨림
            return pos;
        }
    }
}
