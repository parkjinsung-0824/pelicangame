using UnityEngine;

namespace Pelican
{
    /// 간단한 효과 (폭발 구, 노래 음표, 물기둥)
    public class QuestFx : MonoBehaviour
    {
        float t, life, size;
        Vector3 vel;
        bool grow, spout, ring, gravity;
        float rad; Vector3 baseP;
        Material fadeMat; Color fadeCol; // 반투명 효과: 끝날수록 흐려짐

        public static void Boom(Vector3 p, float size)
        {
            var g = Placeholder.Part(PrimitiveType.Sphere, null, p, Vector3.one * 0.2f, new Color(1f, 0.55f, 0.15f));
            g.name = "폭발 (임시)";
            var f = g.AddComponent<QuestFx>(); f.life = 0.45f; f.size = size; f.grow = true;
        }

        public static void Note(Vector3 p)
        {
            var g = Placeholder.Part(PrimitiveType.Sphere, null, p, Vector3.one * 0.18f, new Color(0.75f, 0.4f, 1f));
            g.name = "음표 (임시)";
            var f = g.AddComponent<QuestFx>(); f.life = 1.2f; f.vel = new Vector3(Random.Range(-0.6f, 0.6f), 1.5f, Random.Range(-0.6f, 0.6f));
        }

        // ---------- 물기둥 (반투명, 위로 갈수록 퍼지는 왕관 모양 + 수면에 퍼지는 물결 + 물방울) ----------
        static Mesh flareMesh, ringMesh;
        static Material dropMat;

        static Material WaterMat(Color c)
        {
            var m = new Material(Shader.Find("Sprites/Default")); // 반투명·양면, 빌드에 항상 포함되는 셰이더
            m.color = c; m.renderQueue = 3100; // 바닷물(3000)보다 나중에
            return m;
        }

        /// 높이 1, 아래는 좁고 위로 갈수록 나팔처럼 퍼지는 관 (아래 반지름 0.55 → 위 2.0)
        static Mesh Flare()
        {
            if (flareMesh != null) return flareMesh;
            const int segs = 24, rings = 10;
            var v = new Vector3[(rings + 1) * (segs + 1)];
            var tri = new int[rings * segs * 6];
            for (int r = 0; r <= rings; r++)
            {
                float y = r / (float)rings;
                float rr = 0.55f + 1.45f * Mathf.Pow(y, 2.2f);
                for (int s = 0; s <= segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    v[r * (segs + 1) + s] = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                }
            }
            int k = 0;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int a = r * (segs + 1) + s, b = a + segs + 1;
                    tri[k++] = a; tri[k++] = b; tri[k++] = a + 1;
                    tri[k++] = a + 1; tri[k++] = b; tri[k++] = b + 1;
                }
            flareMesh = new Mesh { name = "물기둥" };
            flareMesh.vertices = v; flareMesh.triangles = tri; flareMesh.RecalculateBounds();
            return flareMesh;
        }

        /// 수면에 눕는 고리 (바깥 반지름 1, 안쪽 0.75)
        static Mesh Ring()
        {
            if (ringMesh != null) return ringMesh;
            const int segs = 36;
            var v = new Vector3[(segs + 1) * 2];
            var tri = new int[segs * 6];
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[s * 2] = d * 0.75f; v[s * 2 + 1] = d;
            }
            int k = 0;
            for (int s = 0; s < segs; s++)
            {
                int a = s * 2;
                tri[k++] = a; tri[k++] = a + 1; tri[k++] = a + 2;
                tri[k++] = a + 2; tri[k++] = a + 1; tri[k++] = a + 3;
            }
            ringMesh = new Mesh { name = "물결" };
            ringMesh.vertices = v; ringMesh.triangles = tri; ringMesh.RecalculateBounds();
            return ringMesh;
        }

        static QuestFx MeshFx(string name, Mesh mesh, Vector3 p, Color c, float life)
        {
            var g = new GameObject(name);
            g.transform.position = p;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            var f = g.AddComponent<QuestFx>();
            f.fadeCol = c; f.fadeMat = WaterMat(c); mr.sharedMaterial = f.fadeMat;
            f.life = life; f.baseP = p;
            g.transform.localScale = Vector3.one * 0.01f;
            return f;
        }

        /// 물기둥: 수면에서 솟으면서 퍼졌다가 가라앉음
        public static void Spout(Vector3 p, float height, float radius)
        {
            p.y = Sea.Level;
            // 바깥 물기둥 (넓고 옅게) + 안쪽 물기둥 (좁고 진하게, 조금 더 높이)
            var o = MeshFx("물기둥", Flare(), p, new Color(0.82f, 0.94f, 1f, 0.38f), 1.25f); o.spout = true; o.size = height; o.rad = radius;
            var n = MeshFx("물기둥 속", Flare(), p, new Color(0.95f, 0.99f, 1f, 0.55f), 1.0f); n.spout = true; n.size = height * 1.15f; n.rad = radius * 0.5f;
            // 수면에 퍼지는 물결 두 겹
            Vector3 rp = p + Vector3.up * 0.06f;
            var r1 = MeshFx("물결", Ring(), rp, new Color(1f, 1f, 1f, 0.55f), 1.3f); r1.ring = true; r1.rad = radius; r1.size = radius * 4.5f;
            var r2 = MeshFx("물결", Ring(), rp, new Color(1f, 1f, 1f, 0.4f), 1.7f); r2.ring = true; r2.rad = radius * 0.5f; r2.size = radius * 6.5f;
            // 물방울
            if (dropMat == null) dropMat = WaterMat(new Color(0.88f, 0.96f, 1f, 0.6f));
            for (int i = 0; i < 16; i++)
            {
                var d = Placeholder.Part(PrimitiveType.Sphere, null, p + Vector3.up * 0.2f, Vector3.one * Random.Range(0.12f, 0.3f) * radius, Color.white);
                d.name = "물방울";
                var dr = d.GetComponent<Renderer>(); dr.sharedMaterial = dropMat; dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var q = d.AddComponent<QuestFx>(); q.life = 1.4f; q.gravity = true;
                float a = Random.value * Mathf.PI * 2f, sp = Random.Range(1.5f, 3.5f) * radius;
                q.vel = new Vector3(Mathf.Cos(a) * sp, Random.Range(5f, 9f) * Mathf.Sqrt(height / 5f), Mathf.Sin(a) * sp);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / life);
            if (spout)
            {
                float h = Mathf.Max(0.01f, size * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.7f)); // 빨리 솟고 천천히 가라앉음
                float w = rad * (0.7f + 1.1f * u);                                            // 솟으면서 옆으로 퍼짐
                transform.localScale = new Vector3(w, h, w);
                transform.position = baseP;
                SetAlpha(u < 0.45f ? 1f : 1f - (u - 0.45f) / 0.55f);
            }
            else if (ring)
            {
                float w = Mathf.Lerp(rad, size, 1f - (1f - u) * (1f - u));
                transform.localScale = new Vector3(w, 1f, w);
                SetAlpha(1f - u);
            }
            else if (grow) transform.localScale = Vector3.one * Mathf.Lerp(0.2f, size, t / life);
            else { transform.position += vel * Time.deltaTime; if (gravity) vel.y -= 16f * Time.deltaTime; }
            if (t >= life) Destroy(gameObject);
        }

        void SetAlpha(float k)
        {
            if (fadeMat == null) return;
            var c = fadeCol; c.a *= Mathf.Clamp01(k); fadeMat.color = c;
        }

        void OnDestroy() { if (fadeMat != null) Destroy(fadeMat); }
    }
}
