using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 던진 폭탄: 일정 시간 뒤 또는 물에 닿으면 터짐. 범위 안 생물에게 큰 데미지 (약한 건 한 번에 죽어서 둥둥 뜸, 보스·큰 건 데미지만)
    public class Bomb : MonoBehaviour
    {
        float t;
        bool done;
        /// 연쇄 폭발로 불붙은 폭탄: 이 시간(초) 뒤에 터짐 (-1 = 원래 심지 시간)
        float chainFuse = -1f;
        public bool Done { get { return done; } }
        /// 폭발 한가운데 있을 때 펠리컨이 잃는 체력 (최대 체력 비율, 멀수록 줄어듦)
        public static float playerHitPct = 0.25f;

        /// 근처 폭발에 휘말려 delay 초 뒤 터지게 함 (이미 불붙은 폭탄이면 더 빨리 터지는 쪽으로)
        public static void Ignite(WorldItem w, float delay)
        {
            if (w == null) return;
            var b = w.GetComponent<Bomb>();
            if (b == null) b = w.gameObject.AddComponent<Bomb>();
            if (b.done) return;
            float left = (b.chainFuse >= 0f ? b.chainFuse : GameManager.I.balance.bombFuse) - b.t;
            if (delay < left) { b.chainFuse = b.t + delay; }
        }

        void Update()
        {
            if (done) return;
            t += Time.deltaTime;
            var B = GameManager.I.balance;
            float fuse = chainFuse >= 0f ? chainFuse : B.bombFuse;
            if (t >= fuse || (t > 0.15f && transform.position.y < Sea.Level + 0.1f)) Explode();
        }

        void OnCollisionEnter(Collision c)
        {
            if (!done && t > 0.25f && c.collider != null && Spawner.I != null && Spawner.I.IsIsland(c.collider) && t > GameManager.I.balance.bombFuse * 0.5f) Explode();
        }

        void Explode()
        {
            done = true;
            var B = GameManager.I.balance;
            Vector3 c = transform.position;
            int killed, hurt;
            // 범위 안 생물 데미지 + 가까이 있으면 펠리컨도 다침 + 폭발 이펙트
            Explosion.At(c, B.bombRadius, B.bombDamage * GameBalance.NumberScale, playerHitPct, out killed, out hurt);
            if (killed + hurt > 0) GameManager.I.Toast("펑! " + (killed > 0 ? killed + "마리 잡음 " : "") + (hurt > 0 ? hurt + "마리 데미지" : ""));
            Destroy(gameObject);
        }
    }

    public class BombFlash : MonoBehaviour
    {
        public float radius = 6f;
        float t;
        void Update()
        {
            t += Time.deltaTime / 0.35f;
            transform.localScale = Vector3.one * Mathf.Lerp(0.5f, radius * 2f, t);
            if (t >= 1f) Destroy(gameObject);
        }
    }

    /// 폭발 (폭탄·해적 권총 공용): 범위 안 생물에게 데미지, 가까이 있으면 펠리컨도 다침, 폭발 이펙트 (땅: 로우폴리 폭발, 바다: 물기둥)
    public static class Explosion
    {

        /// radius 안 생물에게 damage (총 데미지 아님 → 보스도 그대로), 펠리컨은 가운데에서 최대체력 × playerPct, 가장자리로 갈수록 줄어듦.
        /// 돌려주는 값: 잡은 수, 다치게 한 수
        [Tooltip("연쇄 폭발: 범위 안 폭탄이 터지기까지 걸리는 시간 (초, 최소~최대 사이 무작위)")] public static float chainDelayMin = 0.12f, chainDelayMax = 0.35f;
        [Tooltip("폭발에 날아가는 속도 (m/s, 가운데 기준, 가장자리로 갈수록 약해짐)")] public static float pushSpeed = 18f;
        [Tooltip("이 무게(kg)보다 무거우면 그만큼 덜 날아감")] public static float pushMassRef = 6f;
        [Tooltip("화면 흔들림: 바로 옆 세기 / 흔들리는 시간(초) / 범위의 몇 배 거리까지 느껴지는지")] public static float shakeAmount = 1f, shakeTime = 0.55f, shakeReach = 4f;

        public static void At(Vector3 pos, float radius, float damage, float playerPct, out int killed, out int hurt)
        {
            killed = 0; hurt = 0;
            var list = new List<Creature>(Creature.Alive);
            foreach (var cr in list)
            {
                if (cr == null || cr.dead) continue;
                if ((cr.transform.position - pos).magnitude > radius) continue;
                if (cr.brain != null && cr.brain.Invulnerable) continue;
                bool dies = cr.hp <= damage;
                cr.Damage(damage, false);
                if (dies) killed++; else hurt++;
            }
            // 펠리컨: 가까이 있으면 다침
            var gm = GameManager.I;
            var p = gm != null ? gm.player : null;
            if (p != null && playerPct > 0f && !p.IsDead)
            {
                Vector3 body = p.transform.position + Vector3.up * (0.5f * Mathf.Max(0.5f, p.size));
                float d = Vector3.Distance(body, pos);
                if (d < radius) p.TakeDamage(p.MaxHp * playerPct * (1f - d / radius));
            }
            // 화면 흔들림: 가까울수록 세게
            if (p != null)
            {
                float d = Vector3.Distance(p.transform.position, pos);
                float k = 1f - d / Mathf.Max(1f, radius * shakeReach);
                if (k > 0f) ThirdPersonCamera.Shake(shakeAmount * k, shakeTime);
            }
            Chain(pos, radius);
            Push(pos, radius);
            Fx(pos, radius);
        }

        /// 연쇄 폭발: 범위 안 바닥에 놓인 폭탄(던진 것 포함)에 불이 붙어 잠깐 뒤 같이 터짐
        static void Chain(Vector3 pos, float radius)
        {
            foreach (var w in WorldItem.All)
            {
                if (w == null || w.kind != ItemKind.Bomb || !w.OnGround || !w.gameObject.activeInHierarchy) continue;
                if ((w.transform.position - pos).sqrMagnitude > radius * radius) continue;
                var b = w.GetComponent<Bomb>();
                if (b != null && b.Done) continue;
                Bomb.Ignite(w, UnityEngine.Random.Range(chainDelayMin, chainDelayMax));
            }
        }

        /// 범위 안에서 물리로 움직이는 것(물건·시체·배 등)을 바깥·위로 날려 보냄 (펠리컨 몸·물고 있는 것·폭탄은 제외)
        static void Push(Vector3 pos, float radius)
        {
            var done = new HashSet<Rigidbody>();
            foreach (var col in Physics.OverlapSphere(pos, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var rb = col.attachedRigidbody;
                if (rb == null || rb.isKinematic || !done.Add(rb)) continue;
                if (PelicanRagdoll.IsOwnPart(col) || col is CharacterController) continue;
                var w = rb.GetComponent<WorldItem>();
                if (w != null && (w.held || w.kind == ItemKind.Bomb)) continue; // 폭탄은 안 날아가고 그 자리에서 같이 터짐 (땅에 자국이 남게)
                Vector3 to = rb.worldCenterOfMass - pos;
                float d = to.magnitude;
                float k = 1f - Mathf.Clamp01(d / radius);
                if (k <= 0f) continue;
                Vector3 dir = d > 0.05f ? to / d : Vector3.up;
                dir = (dir + Vector3.up * 0.8f).normalized; // 위로 들려서 날아감
                float massK = Mathf.Min(1f, pushMassRef / Mathf.Max(0.01f, rb.mass));
                rb.AddForce(dir * (pushSpeed * (0.35f + 0.65f * k) * massK), ForceMode.VelocityChange);
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 6f * massK, ForceMode.VelocityChange);
            }
        }

        /// 폭발 이펙트만 (크기는 범위에 맞춤).
        /// 바다 위: 원래 물 효과(큰 물기둥). 땅·공중: 로우폴리 폭발 (불덩이·불똥·파편·연기·그을림, 범위 끝까지)
        public static void Fx(Vector3 pos, float radius)
        {
            bool overSea = Spawner.I == null || Spawner.I.GroundY(pos) < Sea.Level - 0.1f;
            if (overSea && pos.y < Sea.Level + 1f)
            {
                WaterFX.Big(new Vector3(pos.x, Sea.Level, pos.z), Mathf.Max(0.5f, radius / 3f)); // 물 위에서 터지면 물기둥 (범위에 맞춘 크기)
                // 물에서도 땅과 똑같은 불꽃 폭발 (수면 높이에서, 그을음 자국은 안 남김)
                LowPolyExplosion.Spawn(new Vector3(pos.x, Mathf.Max(pos.y, Sea.Level), pos.z), radius, true);
                return;
            }
            LowPolyExplosion.Spawn(pos, radius);
        }

        [Tooltip("폭발 자국 지름 = 폭발 범위 × 이 값")] public static float scorchSize = 1.3f;

        /// 터진 자리 땅에 크게 하나 남는 검은 폭발 자국 (가운데 시커멓고 바깥으로 그을음 줄기가 뻗은 모양)
        public static void Scorch(Vector3 ground, float radius)
        {
            BloodDecal.SpawnScorch(ground, radius * scorchSize);
        }
    }

    /// 로우폴리 폭발: 각진 불덩이가 노랗게 부풀었다 주황·빨강으로 식으며 떠오르고, 불똥 줄기가 범위 끝까지 튐.
    /// 땅에서 터지면 핏자국처럼 불규칙한 검은 그을음 자국이 남음 (데칼). 조각은 모두 이 오브젝트 밑에서 직접 움직임 (파티클 아님)
    public class LowPolyExplosion : MonoBehaviour
    {
        static Mesh ico, box; static Material opaque, glow;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly Color cWhite = new Color(1f, 0.95f, 0.75f), cYel = new Color(1f, 0.78f, 0.12f), cOr = new Color(1f, 0.42f, 0.05f), cRed = new Color(0.78f, 0.13f, 0.03f), cDark = new Color(0.25f, 0.2f, 0.19f);

        enum Kind { Fire, Spark }
        class Piece
        {
            public Kind kind; public Transform t; public Renderer r;
            public Vector3 a, b; public float delay, life, size, spin; public int layer;
        }
        readonly List<Piece> pieces = new List<Piece>();
        MaterialPropertyBlock mpb;
        Vector3 c; float R, t; bool onGround;

        public static void Spawn(Vector3 pos, float radius) { Spawn(pos, radius, false); }

        /// onWater: 물 위에서 터짐 → 바닥 판정·그을음 자국 없이 수면에서 불꽃만
        public static void Spawn(Vector3 pos, float radius, bool onWater)
        {
            var go = new GameObject("폭발 (로우폴리)");
            go.transform.position = pos;
            var e = go.AddComponent<LowPolyExplosion>();
            e.water = onWater;
            e.Init(pos, radius);
        }
        bool water;

        static float Out3(float u) { u = Mathf.Clamp01(u); return 1f - (1f - u) * (1f - u) * (1f - u); }
        static Color FireCol(float u)
        {
            if (u < 0.08f) return Color.Lerp(cWhite, cYel, u / 0.08f);
            if (u < 0.35f) return Color.Lerp(cYel, cOr, (u - 0.08f) / 0.27f);
            if (u < 0.75f) return Color.Lerp(cOr, cRed, (u - 0.35f) / 0.4f);
            return Color.Lerp(cRed, cDark, (u - 0.75f) / 0.25f);
        }

        static void Setup()
        {
            if (ico != null) return;
            // 각진 구 (정이십면체를 한 번 쪼갬, 면마다 따로 정점 → 각지게 보임)
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var v0 = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            for (int i = 0; i < v0.Length; i++) v0[i] = v0[i].normalized;
            int[] f0 = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var tv = new List<Vector3>();
            for (int i = 0; i < f0.Length; i += 3)
            {
                Vector3 a = v0[f0[i]], b = v0[f0[i + 1]], c = v0[f0[i + 2]];
                Vector3 ab = ((a + b) * 0.5f).normalized, bc = ((b + c) * 0.5f).normalized, ca = ((c + a) * 0.5f).normalized;
                tv.Add(a); tv.Add(ab); tv.Add(ca); tv.Add(b); tv.Add(bc); tv.Add(ab); tv.Add(c); tv.Add(ca); tv.Add(bc); tv.Add(ab); tv.Add(bc); tv.Add(ca);
            }
            var vv = new Vector3[tv.Count]; var ii = new int[tv.Count];
            for (int i = 0; i < tv.Count; i++) { vv[i] = tv[i] * 0.5f; ii[i] = i; }
            ico = new Mesh { name = "폭발 각진 구" }; ico.vertices = vv; ico.triangles = ii; ico.RecalculateNormals(); ico.RecalculateBounds();
            box = BoxMesh();
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            opaque = new Material(sh) { name = "폭발 (불투명)" }; opaque.SetFloat("_Smoothness", 0.05f);
            glow = new Material(opaque) { name = "폭발 (빛남)" }; glow.EnableKeyword("_EMISSION"); glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; glow.SetFloat("_Cull", 0f); // 앞뒤 다 보이게 (얇은 불똥)
        }

        /// 1m 정육면체 (면마다 따로 정점)
        static Mesh BoxMesh()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up, r = Vector3.Cross(u, d);
                int s0 = v.Count; Vector3 c0 = d * 0.5f;
                v.Add(c0 + (-r - u) * 0.5f); v.Add(c0 + (r - u) * 0.5f); v.Add(c0 + (r + u) * 0.5f); v.Add(c0 + (-r + u) * 0.5f);
                for (int k = 0; k < 4; k++) n.Add(d);
                tri.Add(s0); tri.Add(s0 + 2); tri.Add(s0 + 1); tri.Add(s0); tri.Add(s0 + 3); tri.Add(s0 + 2);
            }
            var m = new Mesh { name = "폭발 막대" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        Piece Add(Kind k, Material m, Mesh mesh)
        {
            var go = new GameObject(k.ToString());
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var p = new Piece { kind = k, t = go.transform, r = r };
            pieces.Add(p);
            go.SetActive(false);
            return p;
        }

        void Init(Vector3 pos, float radius)
        {
            Setup();
            mpb = new MaterialPropertyBlock();
            c = pos; R = Mathf.Max(1f, radius);
            // 바로 밑 땅 (가까우면 그을림·파편이 땅에 닿음)
            RaycastHit h = default(RaycastHit);
            onGround = !water && Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out h, 3f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<Creature>() == null;
            if (onGround) c.y = h.point.y;
            // 불덩이: 바깥 큰 주황 구 8개 + 안쪽 노란 구 6개
            for (int layer = 0; layer < 2; layer++)
                for (int i = 0; i < (layer == 0 ? 8 : 6); i++)
                {
                    var p = Add(Kind.Fire, glow, ico); p.layer = layer;
                    Vector3 o = Random.insideUnitSphere * R * (layer == 0 ? 0.26f : 0.14f); o.y = Mathf.Abs(o.y) * 0.8f;
                    p.a = o; p.delay = Random.Range(0f, 0.06f); p.life = Random.Range(0.5f, 0.7f) * (layer == 0 ? 1f : 0.8f);
                    p.size = R * (layer == 0 ? Random.Range(0.36f, 0.5f) : Random.Range(0.26f, 0.34f)); p.spin = Random.Range(40f, 120f);
                    p.t.localRotation = Random.rotation;
                }
            // 불똥 줄기: 범위 끝까지
            for (int i = 0; i < 26; i++)
            {
                var p = Add(Kind.Spark, glow, box);
                Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.9f + 0.1f; p.a = d.normalized;
                p.life = Random.Range(0.35f, 0.55f); p.size = R * Random.Range(0.7f, 1f);
            }
            // 그을음 자국 (땅에서만, 핏자국과 같은 데칼)
            if (onGround) Explosion.Scorch(c, R);
            Tick(0f);
        }

        void Update() { t += Time.deltaTime; Tick(t); }

        void Set(Piece p, Color col, float em)
        {
            p.r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, col);
            if (em > 0f) mpb.SetColor(EmissionId, col * em);
            p.r.SetPropertyBlock(mpb);
        }

        void Tick(float tt)
        {
            bool alive = false;
            Vector3 up = Vector3.up;
            foreach (var p in pieces)
            {
                float lt = tt - p.delay;
                bool on = lt >= 0f && lt < p.life;
                if (p.t.gameObject.activeSelf != on) p.t.gameObject.SetActive(on);
                if (lt < p.life) alive = true;
                if (!on) continue;
                float u = lt / p.life;
                switch (p.kind)
                {
                    case Kind.Fire:
                        {
                            float grow = Out3(u / 0.22f), shrink = 1f - Mathf.Clamp01((u - 0.3f) / 0.7f);
                            p.t.position = c + up * (0.9f + u * 2f) * Mathf.Sqrt(R / 6f) + p.a * (0.7f + u * 0.7f);
                            p.t.localScale = Vector3.one * (p.size * grow * shrink);
                            p.t.Rotate(Vector3.up, p.spin * Time.deltaTime, Space.World);
                            float uc = p.layer == 0 ? u : u * 0.6f; // 안쪽은 더 오래 노랗게
                            Set(p, FireCol(uc), Mathf.Lerp(p.layer == 0 ? 0.9f : 1.4f, 0.1f, u));
                            break;
                        }
                    case Kind.Spark:
                        {
                            float dist = p.size * Out3(u);
                            p.t.position = c + up * 0.9f + p.a * dist + Vector3.down * 3f * lt * lt;
                            p.t.rotation = Quaternion.LookRotation(p.a);
                            p.t.localScale = new Vector3(0.08f, 0.08f, Mathf.Lerp(1.3f, 0.2f, u) * Mathf.Sqrt(R / 6f));
                            Set(p, u < 0.5f ? cYel : cOr, 2f);
                            break;
                        }
                }
            }
            if (!alive && tt > 0.1f) Destroy(gameObject);
        }
    }
}
