using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 총 헤드샷 판정: 머리 뼈("Head", 믹사모 "mixamorig:Head")가 있는 생물만.
    /// 머리 뼈(와 그 아래 뼈, 부리는 뺌)에 붙은 몸 겉면 점들로 지금 자세의 머리 구를 만들고, 총알 줄기가 그 구를 지나가면 헤드샷
    public static class HeadHit
    {
        class Info
        {
            public bool none;
            public SkinnedMeshRenderer smr;
            public Mesh mesh;            // 머리 점을 고른 모델 (바뀌면 다시 고름)
            public Vector3[] meshVerts; public BoneWeight[] meshWeights;
            public int[] verts;          // 머리 부분 점 (모델 기준)
            public Transform head;
        }
        static readonly Dictionary<Creature, Info> cache = new Dictionary<Creature, Info>();

        static bool IsHeadName(string n) { return n == "Head" || n.EndsWith(":Head"); }

        static Info Build(Creature c)
        {
            var info = new Info();
            foreach (var t in c.GetComponentsInChildren<Transform>(true)) if (IsHeadName(t.name)) { info.head = t; break; }
            if (info.head == null) { info.none = true; return info; }
            // 머리 뼈 + 그 아래 뼈 (부리는 머리가 아님)
            var set = new HashSet<Transform>();
            foreach (var t in info.head.GetComponentsInChildren<Transform>(true))
                if (!t.name.ToLower().Contains("beak")) set.Add(t);
            foreach (var smr in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh; var bones = smr.bones;
                if (mesh == null || bones == null) continue;
                var idx = new HashSet<int>();
                for (int i = 0; i < bones.Length; i++) if (bones[i] != null && set.Contains(bones[i])) idx.Add(i);
                if (idx.Count == 0) continue;
                var bw = mesh.boneWeights;
                if (bw == null || bw.Length == 0) continue;
                var list = new List<int>();
                for (int v = 0; v < bw.Length; v++)
                {
                    var w = bw[v]; // 가장 많이 붙은 뼈가 머리 쪽이면 머리 점
                    int top = w.boneIndex0; float tw = w.weight0;
                    if (w.weight1 > tw) { top = w.boneIndex1; tw = w.weight1; }
                    if (w.weight2 > tw) { top = w.boneIndex2; tw = w.weight2; }
                    if (w.weight3 > tw) { top = w.boneIndex3; }
                    if (idx.Contains(top)) list.Add(v);
                }
                if (list.Count > 0) { info.smr = smr; info.mesh = mesh; info.meshVerts = mesh.vertices; info.meshWeights = bw; info.verts = list.ToArray(); break; }
            }
            return info;
        }

        static readonly List<Vector3> pts = new List<Vector3>();

        /// 지금 자세의 머리 구 (월드). 머리 뼈가 없으면 false. 어떤 경우에도 예외를 밖으로 내지 않음 (총 쏘기가 멈추지 않게)
        public static bool HeadSphere(Creature c, out Vector3 center, out float radius)
        {
            center = Vector3.zero; radius = 0f;
            try { return HeadSphereInner(c, out center, out radius); }
            catch (System.Exception e)
            {
                Debug.LogWarning("[HeadHit] " + (c != null ? c.name : "?") + " 머리 판정 실패 → 이 생물은 헤드샷 없이 처리: " + e.Message);
                if (c != null) cache[c] = new Info { none = true };
                center = Vector3.zero; radius = 0f;
                return false;
            }
        }

        static bool HeadSphereInner(Creature c, out Vector3 center, out float radius)
        {
            center = Vector3.zero; radius = 0f;
            if (c == null) return false;
            Info info;
            // 모델이 바뀌었으면(인어 등) 머리 점을 다시 고름
            if (cache.TryGetValue(c, out info) && !info.none && info.smr != null && info.smr.sharedMesh != info.mesh) info = null;
            if (info == null || (info.head == null && !info.none))
            {
                if (cache.Count > 64) { var dead = new List<Creature>(); foreach (var k in cache.Keys) if (k == null) dead.Add(k); foreach (var k in dead) cache.Remove(k); } // 없어진 생물 정리
                info = Build(c); cache[c] = info;
            }
            if (info.none || info.head == null) return false;
            pts.Clear();
            if (info.smr != null && info.verts != null && info.mesh != null)
            {
                var meshVerts = info.meshVerts; var meshWeights = info.meshWeights;
                var bones = info.smr.bones; var bind = info.mesh.bindposes;
                foreach (int v in info.verts)
                {
                    if (v < 0 || v >= meshVerts.Length || v >= meshWeights.Length) continue;
                    // 스키닝 그대로 계산 (지금 자세)
                    var w = meshWeights[v]; Vector3 p = meshVerts[v]; Vector3 s = Vector3.zero;
                    s += Skin(bones, bind, w.boneIndex0, w.weight0, p);
                    s += Skin(bones, bind, w.boneIndex1, w.weight1, p);
                    s += Skin(bones, bind, w.boneIndex2, w.weight2, p);
                    s += Skin(bones, bind, w.boneIndex3, w.weight3, p);
                    pts.Add(s);
                }
            }
            if (pts.Count < 4)
            {
                // 머리 점을 못 읽으면 머리 뼈와 목 사이 길이로 대강
                float len = info.head.parent != null ? Vector3.Distance(info.head.position, info.head.parent.position) : 0.1f;
                center = info.head.position; radius = Mathf.Max(0.05f, len * 0.8f);
                return true;
            }
            Vector3 sum = Vector3.zero; foreach (var p in pts) sum += p;
            center = sum / pts.Count;
            float r2 = 0f; foreach (var p in pts) r2 = Mathf.Max(r2, (p - center).sqrMagnitude);
            radius = Mathf.Sqrt(r2) * 0.9f; // 귀·턱 끝까지 감싸는 구보다 살짝 작게
            return true;
        }

        static Vector3 Skin(Transform[] bones, Matrix4x4[] bind, int i, float w, Vector3 p)
        {
            if (w <= 0f || i < 0 || i >= bones.Length || bones[i] == null || i >= bind.Length) return Vector3.zero;
            return (bones[i].localToWorldMatrix * bind[i]).MultiplyPoint3x4(p) * w;
        }

        /// 총알 줄기가 maxDist 안에서 처음 지나가는 머리 (몸 판정 상자 밖으로 나온 머리도 맞음: 선원은 앉은 자세로 상자를 맞춰서 서면 머리가 상자 위로 나옴)
        public static bool Raycast(Ray ray, float maxDist, Creature skip, out Creature hit, out float dist)
        {
            hit = null; dist = maxDist;
            foreach (var c in Creature.Alive)
            {
                if (c == null || c == skip || c.dead || c.gone || c.grabbed) continue;
                if (c.brain != null && c.brain.Invulnerable) continue;
                Info info; if (cache.TryGetValue(c, out info) && info.none) continue; // 머리 없는 생물은 바로 건너뜀
                Vector3 to = c.transform.position - ray.origin;
                float along = Vector3.Dot(to, ray.direction);
                if (along < -10f || along > maxDist + 10f) continue;
                if ((to - ray.direction * along).sqrMagnitude > 100f) continue; // 줄기에서 10m 넘게 떨어진 생물은 안 봄
                Vector3 center; float r;
                if (!HeadSphere(c, out center, out r)) continue;
                Vector3 oc = center - ray.origin;
                float t = Vector3.Dot(oc, ray.direction);
                float off2 = (oc - ray.direction * t).sqrMagnitude;
                if (off2 > r * r) continue;
                float enter = t - Mathf.Sqrt(r * r - off2);
                if (enter < 0f || enter >= dist) continue;
                dist = enter; hit = c;
            }
            return hit != null;
        }

        /// 총알 줄기가 머리를 지나가면 true (머리 뼈 없는 생물은 항상 false)
        public static bool Test(Creature c, Ray ray, float maxDist)
        {
            Vector3 center; float r;
            if (!HeadSphere(c, out center, out r)) return false;
            Vector3 oc = center - ray.origin;
            float t = Vector3.Dot(oc, ray.direction);
            if (t < 0f || t - r > maxDist) return false;
            return (oc - ray.direction * t).sqrMagnitude <= r * r;
        }
    }
}
