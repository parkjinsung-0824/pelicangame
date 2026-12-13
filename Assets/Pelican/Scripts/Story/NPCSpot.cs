using UnityEngine;

namespace Pelican
{
    /// NPC 고정 자리. 게임에서 이 자리·방향에 NPC 가 나옴.
    /// 에디터 씬 화면에선 NPC 모습을 미리 보여줌 (미리보기는 씬에 저장되지 않음, 플레이하면 사라짐)
    [ExecuteAlways]
    [SelectionBase]
    public class NPCSpot : MonoBehaviour
    {
        [Tooltip("0 = 1번 섬")] public int island;
        [Tooltip("NPC 이름 (StoryManager 가 찾을 때 씀)")] public string npcName = "안내인";
        [Tooltip("미리보기 모델 (비우면 Resources/NPC/ 에서 previewResource 로 찾음)")] public GameObject previewModel;
        public string previewResource = "NPC/NPC1_Guide";

        /// 씬에서 직접 뼈를 돌려 자세를 잡는 모델 (이 자리의 자식, 이 이름). 있으면 게임에서 이 자세로 나옴
        public const string PoseName = "자세 (뼈를 돌려서 자세 잡기)";

        /// 직접 잡은 자세 모델 (없으면 null)
        public Transform PoseRoot()
        {
            foreach (Transform c in transform) if (c.name == PoseName) return c;
            return null;
        }

        void Awake()
        {
            // 게임 중엔 자세 모델을 숨김 (자세만 읽어서 진짜 NPC 에 옮김)
            if (Application.isPlaying) { var p = PoseRoot(); if (p != null) p.gameObject.SetActive(false); }
        }

        /// 직접 잡은 자세를 게임에 나온 NPC 모델에 그대로 옮김 (뼈 이름·구조가 같은 모델).
        /// target = NPC 모델 (프리팹을 꺼낸 것). 뼈마다 위치·회전을 복사하고, 대기 동작(NPCIdle) 설정도 복사
        public void ApplyPose(Transform target)
        {
            var p = PoseRoot();
            if (p == null || target == null) return;
            var map = new System.Collections.Generic.Dictionary<string, Transform>();
            Collect(target, "", map);
            // 원래(프리팹) 자세·설정을 기억해 둠 → 싸움이 시작되면 원래 뼈대로 돌아가서 헤엄침
            var mem = target.gameObject.GetComponent<NPCPoseRestore>(); if (mem == null) mem = target.gameObject.AddComponent<NPCPoseRestore>();
            mem.Remember(target);
            var src = new System.Collections.Generic.Dictionary<string, Transform>();
            Collect(p, "", src);
            foreach (var kv in src)
            {
                if (kv.Key == "") continue; // 맨 위(모델 전체)의 위치·크기는 그대로
                Transform d;
                if (map.TryGetValue(kv.Key, out d)) { d.localPosition = kv.Value.localPosition; d.localRotation = kv.Value.localRotation; d.localScale = kv.Value.localScale; }
            }
            var si = p.GetComponentInChildren<NPCIdle>(true); var di = target.GetComponentInChildren<NPCIdle>(true);
            if (si != null && di != null) { var seat = di.seat; var carried = di.carried; JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(si), di); di.seat = seat; di.carried = carried; }
        }

        static void Collect(Transform t, string path, System.Collections.Generic.Dictionary<string, Transform> map)
        {
            if (!map.ContainsKey(path)) map[path] = t;
            foreach (Transform c in t) Collect(c, path == "" ? c.name : path + "/" + c.name, map);
        }

        public static NPCSpot Find(int island, string npcName)
        {
            foreach (var s in FindObjectsByType<NPCSpot>(FindObjectsSortMode.None))
                if (s.island == island && s.npcName == npcName) return s;
            return null;
        }

        /// 같은 섬·이름의 자리 전부 (하이어라키 이름순)
        public static System.Collections.Generic.List<NPCSpot> FindAll(int island, string npcName)
        {
            var l = new System.Collections.Generic.List<NPCSpot>();
            foreach (var s in FindObjectsByType<NPCSpot>(FindObjectsSortMode.None))
                if (s.island == island && s.npcName == npcName) l.Add(s);
            l.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
            return l;
        }

#if UNITY_EDITOR
        GameObject preview;
        const string PreviewName = "(미리보기 - 저장 안 됨)";

        void OnEnable() { if (!Application.isPlaying) UnityEditor.EditorApplication.delayCall += Build; }
        void OnDisable() { Clear(); }

        GameObject Source() { return previewModel != null ? previewModel : Resources.Load<GameObject>(previewResource); }

        void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name == PreviewName) DestroyImmediate(c.gameObject);
            }
            preview = null;
        }

        void Build()
        {
            if (this == null || Application.isPlaying || !isActiveAndEnabled) return;
            Clear();
            if (PoseRoot() != null) return; // 직접 자세 잡는 모델이 있으면 미리보기는 안 만듦 (겹치지 않게)
            var src = Source(); if (src == null) return;
            preview = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(src);
            if (preview == null) preview = Instantiate(src);
            preview.name = PreviewName;
            foreach (var t in preview.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            preview.transform.SetParent(transform, false);
            FixScale();
        }

        /// 섬 크기를 바꿔도 NPC 는 원래 크기 (게임에서도 섬 크기와 상관없이 프리팹 크기로 나옴)
        void FixScale()
        {
            var src = Source(); if (preview == null || src == null) return;
            Vector3 want = src.transform.localScale, ps = transform.lossyScale;
            preview.transform.localPosition = Vector3.zero; preview.transform.localRotation = Quaternion.identity;
            preview.transform.localScale = new Vector3(want.x / Mathf.Max(1e-4f, ps.x), want.y / Mathf.Max(1e-4f, ps.y), want.z / Mathf.Max(1e-4f, ps.z));
        }

        void Update()
        {
            if (Application.isPlaying) { if (preview != null) Clear(); return; }
            if (PoseRoot() != null) { if (preview != null) Clear(); return; } // 직접 자세 잡는 모델이 있으면 미리보기 없음
            if (preview == null) { Build(); return; }
            FixScale();
            var idle = preview.GetComponentInChildren<NPCIdle>();
            if (idle != null) idle.PreviewPose(Seat()); // 앉는 자리가 있으면 앉은 자세로 미리보기
        }

        /// 이 자리 밑의 "앉는 자리" (없으면 null)
        public Transform Seat()
        {
            foreach (var c in GetComponentsInChildren<Transform>(true)) if (c.name == "앉는 자리") return c;
            return null;
        }
#endif
#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p, 0.4f);
            Gizmos.DrawLine(p + Vector3.up * 0.1f, p + Vector3.up * 0.1f + transform.forward * 1.2f); // 바라보는 방향
        }
#endif
    }
}
