using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Pelican.EditorTools
{
    /// 플레이 중에 대화 카메라 자리(TalkCameraSpot)를 옮기거나 돌리거나 시야각을 바꾸면,
    /// 플레이를 멈춘 뒤에도 그 값이 씬에 그대로 남게 함 (유니티는 원래 플레이 중 변경을 되돌림).
    /// 남긴 뒤엔 씬이 "저장 안 됨" 상태가 되니 Ctrl+S 로 저장하면 됨
    [InitializeOnLoad]
    public static class TalkCameraPlayModeKeeper
    {
        const string Key = "Pelican.TalkCamKeeper";

        [System.Serializable] class Item { public string path; public Vector3 lp; public Quaternion lr; public float fov; }
        [System.Serializable] class Data { public List<Item> start = new List<Item>(); public List<Item> changed = new List<Item>(); }

        static TalkCameraPlayModeKeeper() { EditorApplication.playModeStateChanged += OnChange; }

        static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return t.gameObject.scene.name + ":" + sb;
        }

        static List<Item> Snapshot()
        {
            var list = new List<Item>();
            foreach (var s in Object.FindObjectsByType<TalkCameraSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var c = s.GetComponent<Camera>();
                list.Add(new Item { path = PathOf(s.transform), lp = s.transform.localPosition, lr = s.transform.localRotation, fov = c != null ? c.fieldOfView : 60f });
            }
            return list;
        }

        static void OnChange(PlayModeStateChange st)
        {
            if (st == PlayModeStateChange.EnteredPlayMode)
            {
                var d = new Data { start = Snapshot() };
                SessionState.SetString(Key, JsonUtility.ToJson(d));
            }
            else if (st == PlayModeStateChange.ExitingPlayMode)
            {
                var raw = SessionState.GetString(Key, "");
                if (string.IsNullOrEmpty(raw)) return;
                var d = JsonUtility.FromJson<Data>(raw);
                d.changed.Clear();
                foreach (var now in Snapshot())
                {
                    var was = d.start.Find(x => x.path == now.path);
                    if (was == null) continue;
                    if ((was.lp - now.lp).sqrMagnitude > 1e-8f || Quaternion.Angle(was.lr, now.lr) > 0.01f || Mathf.Abs(was.fov - now.fov) > 0.01f) d.changed.Add(now);
                }
                SessionState.SetString(Key, JsonUtility.ToJson(d));
            }
            else if (st == PlayModeStateChange.EnteredEditMode)
            {
                var raw = SessionState.GetString(Key, "");
                SessionState.EraseString(Key);
                if (string.IsNullOrEmpty(raw)) return;
                var d = JsonUtility.FromJson<Data>(raw);
                if (d.changed.Count == 0) return;
                int n = 0;
                foreach (var s in Object.FindObjectsByType<TalkCameraSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var it = d.changed.Find(x => x.path == PathOf(s.transform));
                    if (it == null) continue;
                    Undo.RecordObject(s.transform, "플레이 중 바꾼 대화 카메라 자리");
                    s.transform.localPosition = it.lp; s.transform.localRotation = it.lr;
                    var c = s.GetComponent<Camera>();
                    if (c != null) { Undo.RecordObject(c, "플레이 중 바꾼 대화 카메라 시야각"); c.fieldOfView = it.fov; }
                    EditorSceneManager.MarkSceneDirty(s.gameObject.scene);
                    n++;
                }
                if (n > 0) Debug.Log("[Pelican] 플레이 중에 바꾼 대화 카메라 자리 " + n + "개를 씬에 남겼어요. Ctrl+S 로 저장하세요.");
            }
        }
    }
}
