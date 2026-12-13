using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 모닥불: 근처 바닥에 둔 시체·버섯이 cookTime(5초) 후 구워짐 (+30%), 타지 않음. 장작(석탄)은 게임에서 삭제됨 → 불은 항상 기본 세기
    /// 몸 중심이 아니라 몸(충돌 상자)에서 불에 가장 가까운 곳으로 거리를 재서, 고래처럼 큰 애도 몸 일부만 불에 걸치면 구워짐
    public class Campfire : MonoBehaviour
    {
        [Tooltip("불에서 이 거리(m) 안에 몸 일부라도 들어오면 구워짐")] public float radius = 2.5f;
        [Tooltip("불 높이에서 위아래로 이 거리(m)까지 인정 (시체가 불 위에 걸쳐 있어도 됨)")] public float heightRange = 3f;

        static readonly System.Collections.Generic.List<WorldItem> logBuf = new System.Collections.Generic.List<WorldItem>();
        /// 불 커지는 정도 (장작이 삭제되어 항상 0, 불꽃 크기는 기본)
        public float VisualBoost { get { return 0f; } }
        float Radius { get { return radius; } }

        void Update()
        {
            var B = GameManager.I.balance;
            Vector3 fire = transform.position;
            float cookMult = 1f; // 불은 항상 기본 세기 (장작 삭제됨)
            cookingNow.Clear();
            logBuf.Clear(); logBuf.AddRange(WorldItem.All); // 복사본으로 돌림 (도중에 목록이 바뀌어도 오류 안 나게)
            foreach (var w in logBuf)
            {
                // 버섯도 구워짐 (연못에 넣으면 날것보다 비싸게 팔림)
                if (w != null && w.kind == ItemKind.Mushroom && w.OnGround && !w.cookedItem && InRange(w, fire))
                {
                    w.cookTimer += Time.deltaTime * cookMult;
                    Smoke(w, w.cookTimer / Mathf.Max(0.1f, B.cookTime));
                    if (w.cookTimer >= B.cookTime) { w.cookedItem = true; Tint(w.GetComponentsInChildren<Renderer>(true)); DonePuff(w); }
                    continue;
                }
                if (w == null || w.kind != ItemKind.Corpse || !w.OnGround || w.creature == null) continue;
                var c = w.creature;
                if (c.cooked) continue;
                if (!InRange(w, fire)) continue;
                c.cookTimer += Time.deltaTime * cookMult;
                Smoke(w, c.cookTimer / Mathf.Max(0.1f, B.cookTime));
                if (c.cookTimer >= B.cookTime)
                {
                    c.cooked = true; // 색은 CreatureRig 가 cooked 를 보고 어둡게 바꿈
                    CookLook(w, c);
                    DonePuff(w);
                }
            }
            // 굽기가 끝났거나 불에서 멀어지면 연기가 멈추고 남은 연기는 흩어지며 사라짐
            smokeEnd.Clear();
            foreach (var kv in smokes) if (kv.Key == null || !cookingNow.Contains(kv.Key) || (kv.Key.creature != null ? kv.Key.creature.cooked : kv.Key.cookedItem)) smokeEnd.Add(kv.Key);
            foreach (var k in smokeEnd)
            {
                var ps = smokes[k];
                smokes.Remove(k);
                if (ps == null) continue;
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(ps.gameObject, 4f);
            }
        }

        // ---------- 굽는 중 연기 ----------
        readonly Dictionary<WorldItem, ParticleSystem> smokes = new Dictionary<WorldItem, ParticleSystem>();
        readonly HashSet<WorldItem> cookingNow = new HashSet<WorldItem>();
        readonly List<WorldItem> smokeEnd = new List<WorldItem>();
        static Material smokeMat;
        [Header("굽는 연기")]
        [Tooltip("굽는 중 연기 양 (초당, 몸 크기 1m 기준). 다 구워질수록 많아짐")] public float smokeRate = 7f;
        [Tooltip("연기 색 (처음 → 거의 다 구워짐)")] public Color smokeColorRaw = new Color(0.8f, 0.8f, 0.78f, 0.5f), smokeColorDone = new Color(0.36f, 0.33f, 0.31f, 0.5f);

        /// 굽고 있는 몸 위로 연기가 피어오름 (몸 크기만큼 넓게, 다 구워질수록 진하고 많게)
        void Smoke(WorldItem w, float progress)
        {
            cookingNow.Add(w);
            ParticleSystem ps;
            if (!smokes.TryGetValue(w, out ps) || ps == null)
            {
                ps = MakeSmoke(w);
                smokes[w] = ps;
            }
            progress = Mathf.Clamp01(progress);
            var em = ps.emission;
            float sz = (float)ps.GetComponent<SmokeSize>().size;
            em.rateOverTime = smokeRate * Mathf.Lerp(0.5f, 1.6f, progress) * Mathf.Clamp(sz, 0.6f, 6f);
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(smokeColorRaw, smokeColorDone, progress), Color.Lerp(smokeColorRaw, smokeColorDone, Mathf.Min(1f, progress + 0.2f)));
            // 몸 위에 붙어서 따라감 (물고 옮기면 같이 움직임)
            Bounds b; if (BodyBounds(w, out b)) ps.transform.position = new Vector3(b.center.x, b.center.y + b.extents.y * 0.4f, b.center.z);
            ps.transform.rotation = Quaternion.identity;
        }

        class SmokeSize : MonoBehaviour { public float size; }

        static bool BodyBounds(WorldItem w, out Bounds b)
        {
            b = new Bounds(w.transform.position, Vector3.one * 0.5f);
            bool any = false;
            var rc = w.GetComponent<RagdollCorpse>();
            var list = new List<Renderer>(w.GetComponentsInChildren<Renderer>());
            if (rc != null && rc.Renderers != null) list.AddRange(rc.Renderers);
            foreach (var r in list)
            {
                if (r == null || r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null || r.name == "바탕" || r.name == "체력") continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        ParticleSystem MakeSmoke(WorldItem w)
        {
            if (smokeMat == null)
            {
                var src = Resources.Load<Material>("FX/WaterSplashBullet/smoke2_URP");
                if (src != null) { smokeMat = new Material(src); smokeMat.renderQueue = 3100; }
            }
            Bounds b; BodyBounds(w, out b);
            float size = Mathf.Max(b.size.x, b.size.z); // 몸 크기 (m)
            var go = new GameObject("굽는 연기");
            go.transform.SetParent(w.transform, true);
            go.transform.position = new Vector3(b.center.x, b.center.y + b.extents.y * 0.4f, b.center.z);
            go.AddComponent<SmokeSize>().size = size;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // 바람에 날리듯 흩어짐 (몸을 옮겨도 이미 나온 연기는 남음)
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            float s0 = Mathf.Clamp(0.3f + 0.18f * size, 0.38f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(s0 * 0.6f, s0);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.04f; // 천천히 위로
            main.maxParticles = 400;
            main.startColor = smokeColorRaw;
            var em = ps.emission; em.rateOverTime = smokeRate;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(Mathf.Max(0.2f, b.size.x * 0.7f), 0.05f, Mathf.Max(0.2f, b.size.z * 0.7f));
            sh.rotation = new Vector3(-90f, 0f, 0f); // 위로 뿜음
            // 위로 갈수록 바람에 살짝 흔들림
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f); vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.2f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
            // 커지면서 옅어짐
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0.3f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.65f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (smokeMat != null) r.sharedMaterial = smokeMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingFudge = -2f;
            ps.Play();
            return ps;
        }

        /// 다 구워지면 연기가 한 번 퐁 하고 피어오름
        void DonePuff(WorldItem w)
        {
            ParticleSystem ps;
            if (!smokes.TryGetValue(w, out ps) || ps == null) return;
            ps.Emit(Mathf.Clamp(Mathf.RoundToInt(10f * ps.GetComponent<SmokeSize>().size), 8, 40));
        }

        static readonly Color cookTint = new Color(0.42f, 0.3f, 0.22f, 1f);

        /// 구워진 색으로: 생물 전용 색 처리(CreatureRig)가 없는 몸(펠리컨 시체·NPC 등)은 여기서 직접 어둡게 칠함
        public static void CookLook(WorldItem w, Creature c)
        {
            if (c.GetComponentInChildren<CreatureRig>(true) != null) return; // 물고기 등은 CreatureRig 가 알아서 바꿈
            var list = new System.Collections.Generic.List<Renderer>();
            list.AddRange(c.GetComponentsInChildren<Renderer>(true));
            if (w != null) list.AddRange(w.GetComponentsInChildren<Renderer>(true));
            var rc = w != null ? w.GetComponent<RagdollCorpse>() : null; // 내 시체: 몸 모델이 따로 있음
            if (rc != null && rc.Renderers != null) list.AddRange(rc.Renderers);
            Tint(list);
        }

        /// 렌더러들을 구운 색(갈색으로 어둡게)으로 칠함
        static void Tint(System.Collections.Generic.IEnumerable<Renderer> list)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in list)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null) continue;
                    Color baseC = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                    r.GetPropertyBlock(mpb, i);
                    Color cc = new Color(baseC.r * cookTint.r, baseC.g * cookTint.g, baseC.b * cookTint.b, baseC.a);
                    mpb.SetColor("_BaseColor", cc); mpb.SetColor("_Color", cc);
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }

        bool InRange(WorldItem w, Vector3 fire)
        {
            // 몸에서 불과 가장 가까운 점
            Vector3 near = w.transform.position;
            var box = w.GetComponent<BoxCollider>();
            if (box != null && box.enabled) near = box.ClosestPoint(fire);
            else
            {
                var col = w.GetComponentInChildren<Collider>();
                if (col != null) near = col.ClosestPoint(fire);
            }
            float dy = Mathf.Abs(near.y - fire.y);
            if (dy > heightRange) return false;
            Vector2 d = new Vector2(near.x - fire.x, near.z - fire.z);
            return d.sqrMagnitude <= Radius * Radius;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }

        static Material sparkMat;
        /// 장작 넣을 때 불꽃이 확 튐 + 잠깐 환해짐
        static void Sparks(Vector3 at)
        {
            if (sparkMat == null) sparkMat = Resources.Load<Material>("FX/CampfireSpark");
            var go = new GameObject("장작 불꽃");
            go.transform.position = at + Vector3.up * 0.4f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.5f; main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.35f), new Color(1f, 0.38f, 0.05f));
            main.gravityModifier = 0.7f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 300;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 140), new ParticleSystem.Burst(0.12f, 60) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.35f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (sparkMat != null) r.sharedMaterial = sparkMat;
            ps.Play();
            var lg = new GameObject("불꽃 빛"); lg.transform.SetParent(go.transform, false);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.2f); l.range = 9f; l.intensity = 6f; l.shadows = LightShadows.None;
            lg.AddComponent<FadeLight>();
            Destroy(go, 3f);
        }
    }
}
