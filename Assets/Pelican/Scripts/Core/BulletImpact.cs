using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Pelican
{
    /// 총알이 맞은 자리 효과
    /// - 땅·바위·나무·벽: 총알 구멍 자국 (URP 데칼, 굴곡진 면·벽에도 그대로 묻음) + 흙먼지가 퍽
    ///   최대 maxCount(50)개, lifeTime(10초) 뒤 서서히 사라짐 (넘으면 오래된 것부터 사라짐)
    /// - 바다: 물보라 (WaterFX.Small)
    public static class BulletImpact
    {
        public static int maxCount = 50;
        /// 총알 자국이 남아 있는 시간 (초). 끝나기 전 1.5초 동안 서서히 옅어짐
        public static float lifeTime = 10f;
        /// 총알 자국 지름 (m, 펠리컨 크기 1 기준)
        public static float holeSize = 0.3f;

        static readonly Queue<GameObject> holes = new Queue<GameObject>();
        static Material[] mats;

        /// 땅·물체에 맞음 (p = 맞은 곳, n = 면 방향, scale = 펠리컨 크기)
        public static void Hit(Vector3 p, Vector3 n, Collider c, float scale)
        {
            if (n.sqrMagnitude < 1e-4f) n = Vector3.up;
            scale = Mathf.Max(0.6f, scale);
            Dust(p, n, scale);
            if (c == null || !CanMark(c)) return;
            if (p.y < Sea.Level - 0.05f) return; // 물속 바닥엔 자국 안 남김
            Hole(p, n, scale);
        }

        /// 움직이는 것(물건·생물·배·펠리컨)에는 자국을 안 남김 (자국이 허공에 떠 버림)
        static bool CanMark(Collider c)
        {
            if (c.isTrigger || PelicanRagdoll.IsOwnPart(c) || c is CharacterController) return false;
            var rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;
            if (c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<WorldItem>() != null || c.GetComponentInParent<Boat>() != null) return false;
            return true;
        }

        static void Hole(Vector3 p, Vector3 n, float scale)
        {
            if (mats == null)
            {
                var list = new List<Material>();
                foreach (var m in Resources.LoadAll<Material>("FX")) if (m.name.StartsWith("BulletHole")) list.Add(m);
                mats = list.ToArray();
            }
            if (mats.Length == 0) return;
            var go = new GameObject("총알 자국");
            float s = holeSize * scale * Random.Range(0.85f, 1.15f);
            go.transform.position = p;
            go.transform.rotation = Quaternion.LookRotation(-n, Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up)
                                    * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var dp = go.AddComponent<DecalProjector>();
            dp.material = mats[Random.Range(0, mats.Length)];
            dp.size = new Vector3(s, s, Mathf.Clamp(s * 0.8f, 0.12f, 0.4f));
            dp.startAngleFade = 60f; dp.endAngleFade = 80f; // 비스듬한 면엔 길게 늘어나지 않게
            dp.pivot = Vector3.zero;
            dp.fadeFactor = 1f;
            dp.drawDistance = 80f;
            go.AddComponent<BloodDecalFade>().life = lifeTime; // 10초 뒤 서서히 사라짐 (핏자국과 같은 방식)
            holes.Enqueue(go);
            while (holes.Count > maxCount)
            {
                var old = holes.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }

        /// 물보라 크기 (펠리컨 크기 1 기준)
        public static float splashScale = 3f; // 멀리서 쏴도 보이게

        /// 바다에 맞음: 물보라 (WaterFX.Small)
        public static void Water(Vector3 p, float scale)
        {
            scale = Mathf.Max(0.6f, scale);
            WaterFX.Small(p, splashScale * scale);
            WaterFX.Big(p, 0.3f * scale); // 가운데 작은 물기둥 + 물결 (멀리서도 튄 게 보이게)
        }

        // ---------- 흙먼지 (땅에 맞으면 퍽) ----------
        static ParticleSystem dustPs, chipPs;
        static Material softMat;

        static void Dust(Vector3 p, Vector3 n, float scale)
        {
            var ps = DustPs();
            if (ps == null) return;
            var ep = new ParticleSystem.EmitParams();
            Color baseC = SurfaceColor(p, n);
            int count = Random.Range(6, 9);
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (n + Random.insideUnitSphere * 0.7f).normalized;
                ep.position = p + n * 0.03f;
                ep.velocity = dir * Random.Range(0.6f, 1.8f) * Mathf.Sqrt(scale);
                ep.startSize = Random.Range(0.08f, 0.16f) * scale;
                ep.startLifetime = Random.Range(0.45f, 0.8f);
                var c = Color.Lerp(baseC, new Color(0.82f, 0.76f, 0.64f), 0.45f); c.a = 0.75f;
                ep.startColor = c;
                ps.Emit(ep, 1);
            }
            // 작은 부스러기 (빠르게 튀었다 떨어짐)
            var cps = ChipPs();
            for (int i = 0; i < 5; i++)
            {
                Vector3 dir = (n * 1.2f + Random.insideUnitSphere).normalized;
                ep.position = p + n * 0.02f;
                ep.velocity = dir * Random.Range(1.8f, 3.2f) * Mathf.Sqrt(scale);
                ep.startSize = Random.Range(0.025f, 0.045f) * scale;
                ep.startLifetime = Random.Range(0.35f, 0.6f);
                var c = baseC * 0.7f; c.a = 1f;
                ep.startColor = c;
                cps.Emit(ep, 1);
            }
        }

        /// 맞은 면의 대략적인 색 (재질 색). 못 찾으면 모래색
        static Color SurfaceColor(Vector3 p, Vector3 n)
        {
            RaycastHit h;
            if (Physics.Raycast(p + n * 0.2f, -n, out h, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                var r = h.collider.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor"))
                {
                    var c = r.sharedMaterial.GetColor("_BaseColor");
                    if (c.maxColorComponent > 0.05f && c != Color.white) return c;
                }
            }
            return new Color(0.8f, 0.72f, 0.56f);
        }

        static Material SoftMat()
        {
            if (softMat != null) return softMat;
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)) * 1.4f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply();
            softMat = new Material(Shader.Find("Sprites/Default")) { name = "SoftDot", mainTexture = t };
            return softMat;
        }

        static ParticleSystem MakePs(string name, float gravity, AnimationCurve size)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 800;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, size);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = SoftMat();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static ParticleSystem DustPs()
        {
            if (dustPs == null) dustPs = MakePs("총알 흙먼지", 0.12f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f))); // 퍼지며 커짐
            return dustPs;
        }

        static ParticleSystem ChipPs()
        {
            if (chipPs == null) chipPs = MakePs("총알 부스러기", 1.6f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.9f), new Keyframe(1f, 0.2f)));
            return chipPs;
        }
    }
}
