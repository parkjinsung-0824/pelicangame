using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 보스가 죽을 때 몸이 터짐: 몸 여러 곳에서 피 조각이 크게 터지고, 바닥에 큰 핏자국 (도형 조각은 없음).
    /// 시체는 안 남고, 시체값(연못에 넣으면 받던 돈)은 바로 지갑으로 들어옴
    public static class BodyBurst
    {
        public static void Explode(Creature c)
        {
            if (c == null) return;
            // 몸 겉면 점들(월드) — 피가 터져 나올 자리
            var pts = new List<Vector3>();
            Bounds b;
            if (!SampleBody(c, pts, out b)) b = new Bounds(c.transform.position, Vector3.one);
            // 물속(고래 등)에서 터지면 피는 물 위로 솟구쳐 나옴
            bool overSea = Spawner.I == null || Spawner.I.GroundY(b.center) < Sea.Level - 0.1f;
            if (overSea)
                for (int i = 0; i < pts.Count; i++) { var q = pts[i]; if (q.y < Sea.Level + 0.3f) { q.y = Sea.Level + 0.3f; pts[i] = q; } }
            Vector3 center = b.center;
            if (overSea && center.y < Sea.Level + 0.3f) center.y = Sea.Level + 0.3f;
            float L = Mathf.Max(0.5f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            float k = Mathf.Clamp(L / 1.2f, 1f, 8f); // 고등어(약 1.2m) = 1
            float sq = Mathf.Sqrt(k);

            // 시체값은 바로 지갑으로
            var gm = GameManager.I;
            int v = c.Price;
            if (gm != null && v > 0)
            {
                gm.AddCoinsAt(v, center); // 터진 몸에서 황금물고기가 날아감
                string n = c.data != null ? c.data.displayName : "";
                gm.Toast(n + " → 코인 " + v);
                DamagePopup.SpawnText(center + Vector3.up * (b.extents.y + 0.6f), n + "\n+" + v.ToString("N0") + " coins", new Color(1f, 0.85f, 0.25f), 2.6f, 3f);
            }

            // 피 조각: 몸 여러 곳에서 크게 터짐
            int spots = Mathf.Clamp(Mathf.RoundToInt(3f + k), 4, 10);
            float sizeK = Mathf.Pow(k, 0.6f);
            for (int i = 0; i < spots; i++)
            {
                Vector3 p = pts.Count > 0 ? pts[Random.Range(0, pts.Count)] : center + Random.insideUnitSphere * L * 0.3f;
                BloodDecal.Squirt(p, 35f * sq, sizeK * 1.2f);
            }
            // 바닥 핏자국: 몸 아래 크게 하나 + 둘레에 몇 개
            BloodDecal.SpawnOnLand(center, L * 1.1f);
            int ring = Mathf.Clamp(Mathf.RoundToInt(2f + k * 0.5f), 3, 6);
            for (int i = 0; i < ring; i++)
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(0.4f, 0.9f) * L;
                BloodDecal.SpawnOnLand(center + new Vector3(o.x, 0f, o.y), L * Random.Range(0.35f, 0.6f));
            }
            // 물 위(물속)에서 터지면 물보라
            if (overSea && b.min.y < Sea.Level + 1f)
            {
                Vector3 wp = new Vector3(center.x, Sea.Level, center.z);
                if (L < 2.5f) WaterFX.Small(wp, L * 1.2f); else WaterFX.Big(wp, L / 3f);
            }

            Object.Destroy(c.gameObject); // 몸은 터져서 없어짐
        }

        /// 몸 모델 겉면에서 고르게 뽑은 점들과 몸 전체 범위 (큰 부분일수록 점을 많이 — 눈알 같은 작은 부분은 거의 안 뽑힘)
        static bool SampleBody(Creature c, List<Vector3> pts, out Bounds bounds)
        {
            bounds = new Bounds(); bool any = false;
            var rs = new List<Renderer>();
            foreach (var r in c.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.GetComponent<TextMesh>() != null || r.name == "바탕" || r.name == "체력") continue; // 이름표·체력바
                if (!(r is SkinnedMeshRenderer) && r.GetComponent<MeshFilter>() == null) continue;
                rs.Add(r);
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!any) return false;
            float tot = 0f; foreach (var r in rs) tot += r.bounds.size.sqrMagnitude;
            foreach (var r in rs)
            {
                int per = Mathf.RoundToInt(120f * r.bounds.size.sqrMagnitude / Mathf.Max(1e-6f, tot));
                if (per <= 0) continue;
                Mesh m = null; bool temp = false;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) { if (smr.sharedMesh == null) continue; m = new Mesh(); smr.BakeMesh(m, true); temp = true; }
                else { var mf = r.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable) m = mf.sharedMesh; }
                if (m != null)
                {
                    var V = m.vertices;
                    Matrix4x4 M = r.transform.localToWorldMatrix;
                    for (int i = 0; i < per && V.Length > 0; i++) pts.Add(M.MultiplyPoint3x4(V[Random.Range(0, V.Length)]));
                }
                else
                {
                    // 모델을 못 읽으면 범위 안 아무 점
                    var rb = r.bounds;
                    for (int i = 0; i < per; i++)
                        pts.Add(rb.center + Vector3.Scale(rb.extents, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f))) * 0.8f);
                }
                if (temp) Object.Destroy(m);
            }
            return pts.Count > 0;
        }
    }
}
