using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 바다 바닥 장식 (바위·산호·해초)을 카메라 주변에 고르게 흩뿌림.
    /// 칸(cell)마다 위치가 정해져 있어서 다시 와도 같은 자리에 같은 장식이 있음. 섬 위·섬 주변 경사에는 안 놓음.
    [ExecuteAlways]
    [RequireComponent(typeof(SeaFloor))]
    public class SeaDecor : MonoBehaviour
    {
        [System.Serializable]
        public class Kind
        {
            public string name;
            public Mesh mesh;
            public Material material;
            [Tooltip("크기 (m, 최소~최대)")] public Vector2 size = new Vector2(1f, 2f);
            [Tooltip("이끼 덮인 곳: 칸 하나에 평균 몇 개")] public float perCellInMoss = 1f;
            [Tooltip("맨 모래 바닥: 칸 하나에 평균 몇 개 (가끔 하나씩)")] public float perCellOutside = 0.05f;
            [Tooltip("하나 놓을 때 바로 옆에 같이 모여 나는 개수 (최대)")] public int groupMax = 0;
            public bool isRock;
            [Tooltip("바닥에 묻히는 비율")] [Range(0, 0.8f)] public float sink = 0.1f;
        }

        public List<Kind> kinds = new List<Kind>();
        [Tooltip("칸 크기 (m)")] public float cellSize = 16f;
        [Tooltip("카메라에서 이 거리까지만 장식을 둠 (m)")] public float radius = 170f;
        [Tooltip("섬 경사 밖으로 이만큼 더 떨어져서 놓음 (m)")] public float islandMargin = 4f;
        public int seed = 1234;

        SeaFloor floor;
        Transform holder;
        readonly Dictionary<Vector2Int, List<GameObject>> live = new Dictionary<Vector2Int, List<GameObject>>();
        readonly Dictionary<int, Stack<GameObject>> pool = new Dictionary<int, Stack<GameObject>>();
        Vector2Int lastCell = new Vector2Int(int.MinValue, int.MinValue);
        float nextCheck;

        void OnEnable() { floor = GetComponent<SeaFloor>(); lastCell = new Vector2Int(int.MinValue, int.MinValue); }

        void OnDisable() { Clear(); }

        void Clear()
        {
            if (holder != null) { if (Application.isPlaying) Destroy(holder.gameObject); else DestroyImmediate(holder.gameObject); }
            holder = null; live.Clear(); pool.Clear();
        }

        Transform CamT()
        {
            var c = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null && UnityEditor.SceneView.lastActiveSceneView.camera != null)
                c = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            return c != null ? c.transform : null;
        }

        void LateUpdate() { Refresh(false); }

        /// 카메라 주변 장식을 다시 맞춤 (force = 지금 바로)
        public void Refresh(bool force) { RefreshAt(CamT() != null ? CamT().position : Vector3.zero, force); }

        public void RefreshAt(Vector3 center, bool force)
        {
            if (floor == null) floor = GetComponent<SeaFloor>();
            if (floor == null || kinds.Count == 0) return;
            if (!force && Time.realtimeSinceStartup < nextCheck) return;
            nextCheck = Time.realtimeSinceStartup + 0.2f;
            if (holder == null)
            {
                var h = new GameObject("바다 바닥 장식 (자동 생성)");
                h.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
                holder = h.transform;
            }
            var cc = new Vector2Int(Mathf.FloorToInt(center.x / cellSize), Mathf.FloorToInt(center.z / cellSize));
            if (!force && cc == lastCell) return;
            lastCell = cc;
            int r = Mathf.CeilToInt(radius / cellSize);
            float r2 = (radius + cellSize) * (radius + cellSize);

            var drop = new List<Vector2Int>();
            foreach (var kv in live)
            {
                float dx = (kv.Key.x + 0.5f) * cellSize - center.x, dz = (kv.Key.y + 0.5f) * cellSize - center.z;
                if (dx * dx + dz * dz > r2) drop.Add(kv.Key);
            }
            foreach (var k in drop) { foreach (var g in live[k]) Recycle(g); live.Remove(k); }

            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    var k = new Vector2Int(cc.x + x, cc.y + z);
                    if (live.ContainsKey(k)) continue;
                    float dx = (k.x + 0.5f) * cellSize - center.x, dz = (k.y + 0.5f) * cellSize - center.z;
                    if (dx * dx + dz * dz > radius * radius) continue;
                    live[k] = FillCell(k);
                }
        }

        List<GameObject> FillCell(Vector2Int c)
        {
            var list = new List<GameObject>();
            var rng = new System.Random(unchecked(seed * 73856093 ^ c.x * 19349663 ^ c.y * 83492791));
            for (int ki = 0; ki < kinds.Count; ki++)
            {
                var kd = kinds[ki];
                if (kd.mesh == null || kd.material == null) continue;
                float maxD = Mathf.Max(kd.perCellInMoss, kd.perCellOutside);
                int tries = Mathf.CeilToInt(maxD * 1.5f);
                for (int i = 0; i < tries; i++)
                {
                    float x = (c.x + (float)rng.NextDouble()) * cellSize, z = (c.y + (float)rng.NextDouble()) * cellSize;
                    float moss = floor.MossMask(x, z);
                    float dens = Mathf.Lerp(kd.perCellOutside, kd.perCellInMoss, moss);
                    if (rng.NextDouble() > dens / (tries)) continue;
                    Place(ki, kd, x, z, rng, list);
                    int g = kd.groupMax > 0 ? rng.Next(0, kd.groupMax + 1) : 0;
                    if (moss < 0.3f) g = Mathf.Min(g, 1);
                    for (int k = 0; k < g; k++)
                    {
                        float a = (float)rng.NextDouble() * 6.2832f, r = 0.6f + (float)rng.NextDouble() * 1.6f;
                        Place(ki, kd, x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r, rng, list, 0.75f);
                    }
                }
            }
            return list;
        }

        void Place(int ki, Kind kd, float x, float z, System.Random rng, List<GameObject> list, float sizeMul = 1f)
        {
            float s = Mathf.Lerp(kd.size.x, kd.size.y, (float)rng.NextDouble()) * sizeMul;
            float yaw = (float)rng.NextDouble() * 360f, tilt = ((float)rng.NextDouble() - 0.5f) * 14f;
            if (floor.NearIsland(x, z, islandMargin)) return;
            float y = floor.FloorHeight(x, z);
            float depth = Sea.Level - y;
            float top = kd.mesh.bounds.max.y * s;
            if (!kd.isRock && top > depth - 0.25f) { s *= Mathf.Max(0f, depth - 0.25f) / Mathf.Max(0.01f, top); if (s < kd.size.x * 0.4f) return; }
            float e = 0.8f;
            var nrm = new Vector3(floor.FloorHeight(x - e, z) - floor.FloorHeight(x + e, z), 2f * e, floor.FloorHeight(x, z - e) - floor.FloorHeight(x, z + e)).normalized;
            var go = Get(ki, kd);
            var t = go.transform;
            t.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, nrm, 0.6f)) * Quaternion.Euler(tilt, yaw, 0f);
            t.localScale = Vector3.one * s;
            t.position = new Vector3(x, y - kd.mesh.bounds.size.y * s * kd.sink - 0.05f, z);
            go.SetActive(true);
            list.Add(go);
        }

        GameObject Get(int ki, Kind kd)
        {
            Stack<GameObject> st;
            if (pool.TryGetValue(ki, out st) && st.Count > 0) return st.Pop();
            var g = new GameObject(kd.name);
            g.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            g.transform.SetParent(holder, false);
            g.AddComponent<MeshFilter>().sharedMesh = kd.mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = kd.material;
            r.shadowCastingMode = kd.isRock ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (kd.isRock) { var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = kd.mesh; mc.convex = true; }
            var tag = g.AddComponent<SeaDecorTag>(); tag.kind = ki;
            return g;
        }

        void Recycle(GameObject g)
        {
            if (g == null) return;
            g.SetActive(false);
            var tag = g.GetComponent<SeaDecorTag>();
            Stack<GameObject> st;
            if (!pool.TryGetValue(tag.kind, out st)) { st = new Stack<GameObject>(); pool[tag.kind] = st; }
            st.Push(g);
        }
    }

}
