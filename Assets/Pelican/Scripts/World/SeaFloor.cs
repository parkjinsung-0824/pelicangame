using UnityEngine;

namespace Pelican
{
    /// 바다 전체 기본 모래 바닥. 카메라를 따라 움직이고(WaterFollow), 높낮이는 셰이더에서 만듦.
    /// 깊은 곳·얕은 곳이 넓게 섞여 있고, 섬 근처에서는 섬 밑바닥까지 자연스럽게 올라옴.
    /// FloorHeight() 는 셰이더와 같은 계산이라 장식 배치에 씀.
    [ExecuteAlways]
    public class SeaFloor : MonoBehaviour
    {
        [Tooltip("가장 얕은 곳 깊이 (m)")] public float shallowDepth = 2.2f;
        [Tooltip("가장 깊은 곳 깊이 (m)")] public float deepDepth = 11f;
        [Tooltip("얕은/깊은 지역 크기 (m)")] public float regionSize = 140f;
        [Tooltip("섬 가장자리에서 원래 깊이까지 이어지는 거리 (m)")] public float ramp = 18f;

        public static SeaFloor I { get; private set; }
        static readonly Vector4[] buf = new Vector4[32];
        static int count;
        float nextScan;

        void OnEnable() { I = this; nextScan = 0f; Push(); }
        void OnDisable() { if (I == this) I = null; }

        void LateUpdate()
        {
            var p = transform.position;
            float y = Sea.Level - deepDepth - 1f;
            if (Mathf.Abs(p.y - y) > 0.001f) { p.y = y; transform.position = p; }
            if (Time.realtimeSinceStartup >= nextScan) { nextScan = Time.realtimeSinceStartup + 2f; Push(); }
            var r = GetComponent<Renderer>();
            if (r != null) r.localBounds = new Bounds(Vector3.up * (deepDepth * 0.5f + 3f), new Vector3(600f, deepDepth + 10f, 600f));
        }

        public void Push()
        {
            int n = 0;
            var sp = Spawner.I != null ? Spawner.I : FindFirstObjectByType<Spawner>();
            if (sp != null)
            {
                if (sp.islandCollider != null) Add(sp.islandCollider, ref n);
                foreach (var c in sp.extraIslands) if (c != null) Add(c, ref n);
            }
            count = n;
            Shader.SetGlobalVectorArray("_SeaIslands", buf);
            Shader.SetGlobalFloat("_SeaIslandCount", n);
            Shader.SetGlobalFloat("_SeaFloorRamp", ramp);
            Shader.SetGlobalVector("_SeaFloorParams", new Vector4(Sea.Level, shallowDepth, deepDepth, regionSize));
        }

        static void Add(Collider c, ref int n)
        {
            if (n >= buf.Length) return;
            var b = c.bounds;
            buf[n++] = new Vector4(b.center.x, b.center.z, Mathf.Max(b.extents.x, b.extents.z) * 0.75f, b.min.y);
        }

        // ---- 셰이더(SeaFloor.shader)와 똑같은 계산 ----
        static float Frac(float x) { return x - Mathf.Floor(x); }
        static float Hash(float x, float y)
        {
            float px = Frac(x * 0.1031f), py = Frac(y * 0.1031f), pz = Frac(x * 0.1031f);
            float d = px * (py + 33.33f) + py * (pz + 33.33f) + pz * (px + 33.33f);
            px += d; py += d; pz += d;
            return Frac((px + py) * pz);
        }
        static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        /// 섬을 빼고 바다 바닥 높이
        public float OpenFloorHeight(float x, float z)
        {
            float s = Mathf.Max(1f, regionSize);
            float n1 = Noise(x / s + 17.3f, z / s - 41.7f) * 0.65f + Noise(x / (s * 0.45f) - 7.1f, z / (s * 0.45f) + 3.9f) * 0.35f;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n1 - 0.3f) / 0.4f));
            float depth = Mathf.Lerp(shallowDepth, deepDepth, t);
            depth += (Noise(x / 22f + 5.5f, z / 22f + 9.1f) - 0.5f) * 1.2f;
            return Sea.Level - Mathf.Max(1.2f, depth);
        }

        public float FloorHeight(float x, float z)
        {
            float h = OpenFloorHeight(x, z);
            float b = h;
            for (int i = 0; i < count; i++)
            {
                var s = buf[i];
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(s.x, s.y));
                float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - s.z) / Mathf.Max(0.01f, ramp)));
                h = Mathf.Max(h, Mathf.Lerp(b, s.w + 0.4f, t * t * (3 - 2 * t)));
            }
            return h;
        }

        /// 이끼 덮인 정도 0~1 (셰이더의 이끼 무늬와 같은 자리)
        public float MossMask(float x, float z)
        {
            float m = Noise(x / 38f - 3.7f, z / 38f + 12.9f) * 0.7f + Noise(x / 9f + 8.2f, z / 9f - 1.3f) * 0.3f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((m - 0.56f) / 0.08f));
        }

        /// 섬(및 섬 주변 경사) 위인지
        public bool NearIsland(float x, float z, float extra)
        {
            for (int i = 0; i < count; i++)
            {
                var s = buf[i];
                if (Vector2.Distance(new Vector2(x, z), new Vector2(s.x, s.y)) < s.z + ramp + extra) return true;
            }
            return false;
        }
    }
}
