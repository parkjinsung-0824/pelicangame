using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 왼쪽 위 "생물 생성" 버튼. F1(또는 버튼 클릭)으로 목록을 열고, 이름을 누르면 펠리컨 앞에 1배 크기로 생성.
    public class CreatureSpawnPanel : MonoBehaviour
    {
        [Tooltip("펠리컨 앞 몇 m에 생성할지")] public float spawnDistance = 3f;
        [Tooltip("생성 크기 배율")] public float spawnSize = 1f;

        bool open;
        Vector2 scroll;
        GUIStyle btn, title;

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f1Key.wasPressedThisFrame) Toggle();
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
            // 화면 버튼은 안 보임 (F1 키로 열고 닫음)
            if (!open) return;

            var gm = GameManager.I;
            if (gm == null || gm.database == null) return;
            var list = gm.database.creatures;
            const int cols = 4; const float bw = 130f, bh = 34f, pad = 6f;
            int rows = (list.Count + cols - 1) / cols;
            float w = cols * (bw + pad) + pad + 20f;
            float h = Mathf.Min(Screen.height - 80f, 40f + rows * (bh + pad) + pad);
            var area = new Rect(12, 54, w, h);
            GUI.Box(area, "");
            GUI.Label(new Rect(area.x + 10, area.y + 6, w, 28), "Click to spawn in front (" + spawnSize + "x)", title);
            var view = new Rect(0, 0, w - 20f, rows * (bh + pad) + pad);
            scroll = GUI.BeginScrollView(new Rect(area.x, area.y + 36, w, h - 40), scroll, view);
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                if (d == null) continue;
                var r = new Rect(pad + (i % cols) * (bw + pad), pad + (i / cols) * (bh + pad), bw, bh);
                if (GUI.Button(r, d.displayName, btn)) SpawnInFront(d);
            }
            GUI.EndScrollView();
        }

        void SpawnInFront(CreatureData d)
        {
            var gm = GameManager.I;
            var sp = Spawner.I != null ? Spawner.I : FindFirstObjectByType<Spawner>();
            if (gm == null || gm.player == null || sp == null) return;
            var pt = gm.player.transform;
            Vector3 fwd = pt.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 0.001f ? Vector3.forward : fwd.normalized;
            float s = Mathf.Max(1f, gm.player.size);
            Vector3 pos = pt.position + fwd * (spawnDistance * s);
            float g = sp.GroundY(pos);
            bool water = g < Sea.Level - 0.2f;
            switch (d.habitat)
            {
                case Habitat.Sky:
                    pos.y = pt.position.y + 3f * s;
                    break;
                case Habitat.Land:
                    if (water) { pos = sp.RandomLandPos(); g = sp.GroundY(pos); }
                    pos.y = g + 0.5f;
                    break;
                default:
                    if (!water && !d.amphibious) pos = sp.ClampToWater(pos);
                    else if (!water) pos.y = g + 0.5f;
                    if (water || !d.amphibious) pos.y = sp.WaterY - 0.6f;
                    break;
            }
            sp.Spawn(d, pos, spawnSize, (SizeTier)0);
            gm.Toast(d.displayName + " 생성");
        }
    }
}
