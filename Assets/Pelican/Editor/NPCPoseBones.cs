using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Pelican.EditorTools
{
    /// 씬 화면에 NPC 자세 모델의 뼈를 그려서, 블렌더 리깅처럼 뼈를 바로 클릭해서 고르고 회전 툴로 돌릴 수 있게 함.
    /// 대상: NPC 자리(NPCSpot) 밑의 "자세 (뼈를 돌려서 자세 잡기)" 모델.
    /// 메뉴 Pelican / NPC 자세 뼈 보이기 로 켜고 끔
    [InitializeOnLoad]
    public static class NPCPoseBones
    {
        const string PrefKey = "Pelican.NPCPoseBones.Show";
        const string Menu = "Pelican/NPC 자세 뼈 보이기";
        static readonly Color BoneColor = new Color(0.25f, 0.75f, 1f, 0.9f);
        static readonly Color SelColor = new Color(1f, 0.6f, 0.1f, 1f);

        static NPCPoseBones()
        {
            SceneView.duringSceneGui += OnScene;
        }

        static bool Show { get { return EditorPrefs.GetBool(PrefKey, true); } set { EditorPrefs.SetBool(PrefKey, value); } }

        [MenuItem(Menu)]
        static void Toggle() { Show = !Show; SceneView.RepaintAll(); }

        [MenuItem(Menu, true)]
        static bool ToggleCheck() { UnityEditor.Menu.SetChecked(Menu, Show); return true; }

        /// 뼈 목록: 리그(이름에 Rig) 밑의 모든 트랜스폼 (_end 끝뼈 포함, 리그 자신 제외)
        static void Bones(Transform poseRoot, List<Transform> list)
        {
            foreach (var t in poseRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith("_Rig")) continue;
                foreach (var b in t.GetComponentsInChildren<Transform>(true)) if (b != t && b.GetComponent<Renderer>() == null) list.Add(b);
            }
        }

        static void OnScene(SceneView sv)
        {
            if (!Show || Application.isPlaying) return;
            var bones = new List<Transform>();
            foreach (var spot in Object.FindObjectsByType<NPCSpot>(FindObjectsSortMode.None))
            {
                var p = spot.PoseRoot();
                if (p != null && p.gameObject.activeInHierarchy) Bones(p, bones);
            }
            if (bones.Count == 0) return;
            var sel = Selection.activeTransform;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always; // 몸 안에 있어도 보이게
            foreach (var b in bones)
            {
                bool isEnd = b.name.EndsWith("_end");
                bool selected = b == sel;
                float size = HandleUtility.GetHandleSize(b.position) * 0.06f;
                Handles.color = selected ? SelColor : BoneColor;
                // 뼈 모양: 부모 뼈에서 이 뼈까지 마름모
                var parent = b.parent;
                if (parent != null && bones.Contains(parent)) DrawBone(parent.position, b.position, parent == sel ? SelColor : BoneColor);
                if (isEnd) continue; // 끝점은 고르지 않음
                if (Handles.Button(b.position, Quaternion.identity, size, size * 1.3f, Handles.SphereHandleCap))
                {
                    Selection.activeTransform = b;
                    Tools.current = Tool.Rotate; // 고르면 바로 회전
                }
            }
            if (sel != null && bones.Contains(sel))
            {
                Handles.color = SelColor;
                Handles.Label(sel.position + Vector3.up * HandleUtility.GetHandleSize(sel.position) * 0.15f, sel.name, EditorStyles.boldLabel);
            }
        }

        static void DrawBone(Vector3 a, Vector3 b, Color c)
        {
            Vector3 d = b - a; float len = d.magnitude; if (len < 1e-5f) return;
            Vector3 f = d / len;
            Vector3 up = Mathf.Abs(Vector3.Dot(f, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 r = Vector3.Cross(f, up).normalized * len * 0.1f; Vector3 u = Vector3.Cross(r, f).normalized * len * 0.1f;
            Vector3 m = a + d * 0.2f;
            Handles.color = c;
            Vector3[] ring = { m + r, m + u, m - r, m - u };
            for (int i = 0; i < 4; i++)
            {
                Handles.DrawLine(a, ring[i]); Handles.DrawLine(ring[i], b); Handles.DrawLine(ring[i], ring[(i + 1) % 4]);
            }
        }
    }
}
