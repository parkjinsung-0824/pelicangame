using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Pelican
{
    /// 피: (1) 바닥·바위·벽에 칠해지는 핏자국 (URP 데칼이라 굴곡진 면·벽에도 그대로 묻음)
    ///     최대 maxCount(20)개, 넘으면 가장 먼저 생긴 자국부터 사라짐
    /// (2) 물고 흔들 때 쏟아지는 자글자글한 네모 피 조각 (파티클, 땅에 떨어지면 잠깐 남았다가 사라짐)
    /// 핏자국 수명: life 초 뒤 사라짐 (마지막 1.5초 동안 옅어짐)
    public class BloodDecalFade : MonoBehaviour
    {
        public float life = 10f;
        float t;
        DecalProjector dp;
        void Awake() { dp = GetComponent<DecalProjector>(); }
        void Update()
        {
            t += Time.deltaTime;
            if (dp != null) dp.fadeFactor = Mathf.Clamp01((life - t) / 1.5f);
            if (t >= life) Destroy(gameObject);
        }
    }

    public static class BloodDecal
    {
        public static int maxCount = 40; // 큰 생물은 핏자국이 여러 개씩 묻으니 넉넉히
        /// 핏자국이 남아 있는 시간 (초). 끝나기 전 1.5초 동안 서서히 옅어짐
        public static float lifeTime = 10f;
        static readonly Queue<GameObject> decals = new Queue<GameObject>();
        static Material[] mats, scorchMats;
        static int order;

        /// p 아래 바닥에 핏자국 하나 (size = 지름 m)
        public static void Spawn(Vector3 p, float size = 1.5f) { Make(p, size, false); }

        /// 육지(바다 위로 나온 땅)일 때만 핏자국. 생겼으면 true
        public static bool SpawnOnLand(Vector3 p, float size = 1.2f) { return Make(p, size, true); }

        /// 폭발 그을음: 터진 자리에 크게 하나 남는 검은 폭발 자국 (육지에서만, 수명·사라지는 방식은 핏자국과 같음)
        public static bool SpawnScorch(Vector3 p, float size) { return Make(p, size, true, true); }

        static Material[] Load(string prefix)
        {
            var list = new List<Material>();
            foreach (var m in Resources.LoadAll<Material>("FX")) if (m.name.StartsWith(prefix)) list.Add(m);
            return list.ToArray();
        }

        static bool Make(Vector3 p, float size, bool landOnly, bool scorch = false)
        {
            Vector3 point, normal; Collider hitCol;
            if (!FindGround(p, out point, out normal, out hitCol)) return false;
            if (landOnly && point.y < Sea.Level + 0.02f) return false;
            if (mats == null) mats = Load("BloodDecal");
            if (scorchMats == null) scorchMats = Load("ScorchBlast");
            var set = scorch ? scorchMats : mats;
            if (set == null || set.Length == 0) return false;
            var go = new GameObject(scorch ? "그을음 자국" : "핏자국");
            float s = scorch ? size : size * Mathf.Lerp(0.5f, 1.8f, Mathf.Pow(Random.value, 1.6f)); // 폭발 자국은 정한 크기 그대로. 핏자국은 0.5~1.8배 (작은 게 더 자주)
            float asp = scorch ? 1f : Random.Range(0.75f, 1.3f); // 핏자국은 살짝 길쭉한 것도 섞임 (가로/세로 비율)
            // 면에 수직으로 내려다보며 칠함 (면 위아래로 조금씩 감싸서 울퉁불퉁한 곳·벽에도 묻음)
            go.transform.position = point;
            go.transform.rotation = Quaternion.LookRotation(-normal, Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up)
                                    * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var dp = go.AddComponent<DecalProjector>();
            dp.material = set[Random.Range(0, set.Length)];
            // 그을음: 움직이는 바닥(해적선 갑판 등)에 생기면 같이 움직이게 붙임
            if (scorch && hitCol != null && hitCol.attachedRigidbody != null) go.transform.SetParent(hitCol.attachedRigidbody.transform, true);
            dp.size = new Vector3(s * asp, s / asp, Mathf.Clamp(s * 0.5f, 0.5f, 1.2f));
            // 면과 비스듬한 곳(기둥 옆면·지붕 끝 등)에는 안 묻게 → 길게 늘어난 줄무늬 없이 면에만 칠해짐
            dp.startAngleFade = 55f;
            dp.endAngleFade = 75f;
            dp.pivot = Vector3.zero; // 가운데가 면에 오게 (앞뒤로 깊이만큼 감쌈)
            dp.fadeFactor = 1f;
            dp.drawDistance = 120f;
            go.AddComponent<BloodDecalFade>().life = lifeTime; // 10초 뒤 서서히 사라짐
            order = (order + 1) % 1000;
            decals.Enqueue(go);
            while (decals.Count > maxCount)
            {
                var old = decals.Dequeue();
                if (old != null) Object.Destroy(old);
            }
            return true;
        }

        /// 바로 아래 바닥 (생물·물건·펠리컨·트리거는 무시)
        static bool FindGround(Vector3 p, out Vector3 point, out Vector3 normal, out Collider hitCol)
        {
            point = p; normal = Vector3.up; hitCol = null;
            // 부딪힌 바로 그 자리에만: 바로 아래 4m 안의 바닥만 (깊은 물 위에서 부딪히면 바다 밑엔 안 생김)
            var hits = Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool found = false;
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null || PelicanRagdoll.IsOwnPart(c) || c is CharacterController) continue;
                if (c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<WorldItem>() != null) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; hitCol = c; found = true; }
            }
            return found;
        }

        // ---------- 쏟아지는 네모 피 조각 ----------
        static ParticleSystem squares;
        static float carry;

        /// p 에서 피 조각을 amount 개 쏟음 (소수점은 다음 번에 이어서)
        public static void Squirt(Vector3 p, float amount) { Squirt(p, amount, 1f); }

        /// scale: 몸 크기 배율 (1 = 고등어 정도). 클수록 피 조각이 크고 멀리 퍼짐
        public static void Squirt(Vector3 p, float amount, float scale)
        {
            scale = Mathf.Max(0.2f, scale);
            carry += amount;
            int n = Mathf.FloorToInt(carry);
            if (n <= 0) return;
            carry -= n;
            var ps = Squares();
            if (ps == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.8f + 0.25f;
                ep.position = p + Random.insideUnitSphere * (0.12f * scale);
                ep.velocity = dir.normalized * Random.Range(1.5f, 4.2f) * Mathf.Sqrt(scale);
                ep.startSize = Random.Range(0.035f, 0.09f) * scale;
                ep.startLifetime = Random.Range(0.7f, 1.3f);
                float k = Random.value;
                ep.startColor = Color.Lerp(new Color(0.86f, 0.2f, 0.22f), new Color(0.68f, 0.1f, 0.13f), k); // 조금씩 다른 빨강
                ps.Emit(ep, 1);
            }
        }

        static ParticleSystem Squares()
        {
            if (squares != null) return squares;
            var go = new GameObject("피 조각 (네모)");
            Object.DontDestroyOnLoad(go);
            squares = go.AddComponent<ParticleSystem>();
            squares.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = squares.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.8f;
            main.maxParticles = 2500;
            main.startRotation = 0f;
            var em = squares.emission; em.enabled = false;
            var sh = squares.shape; sh.enabled = false;
            // 끝날 때 작아지며 사라짐
            var sol = squares.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            // 땅·바위에 떨어지면 튀지 않고 멈춤
            var col = squares.collision; col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.dampen = 0.9f; col.bounce = 0.05f; col.lifetimeLoss = 0f;
            col.quality = ParticleSystemCollisionQuality.Medium;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard; // 정사각형 그대로 (자글자글한 네모)
            var m = Resources.Load<Material>("FX/BloodSquare");
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            squares.Play();
            return squares;
        }
    }
}
