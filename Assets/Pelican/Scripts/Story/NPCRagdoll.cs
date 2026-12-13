using UnityEngine;
using System.Collections.Generic;

namespace Pelican
{
    /// 죽으면 물리 래그돌로 축 늘어짐 (몸통·머리·팔·꼬리). 시체를 물고 다니면 매달려 덜렁임
    /// 엉덩이 뼈가 생물 본체(시체 물리)에 관절로 붙어 있어서 시체를 따라감
    public class NPCRagdoll : MonoBehaviour
    {
        [Tooltip("죽으면 래그돌 켜기")] public bool onDeath = true;
        [Tooltip("몸 전체 무게 (kg)")] public float totalMass = 30f;
        [Tooltip("관절이 꺾이는 최대 각도")] public float swingLimit = 45f;

        class Part { public string name, parent, child; public float radius, mass; public Vector3 tip; }
        Creature owner; bool active;
        readonly List<Collider> cols = new List<Collider>();

        void Start() { owner = GetComponentInParent<Creature>(); }

        void LateUpdate()
        {
            if (!active && onDeath && owner != null && owner.dead) Activate();
        }

        Transform Find(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        public void Activate()
        {
            if (active) return;
            active = true;
            var idle = GetComponent<NPCIdle>(); if (idle != null) idle.enabled = false;
            foreach (var an in GetComponentsInChildren<Animator>()) an.enabled = false;
            float s = Mathf.Max(0.01f, transform.lossyScale.x);
            // 이름, 부모, 끝 방향 뼈, 굵기(크기1 m), 무게 비율
            var parts = new[] {
                new Part{ name="Hips", parent=null, child="Spine", radius=0.12f, mass=0.18f },
                new Part{ name="Spine", parent="Hips", child="Chest", radius=0.11f, mass=0.12f },
                new Part{ name="Chest", parent="Spine", child="Neck", radius=0.12f, mass=0.14f },
                new Part{ name="Head", parent="Chest", child=null, radius=0.11f, mass=0.08f },
                new Part{ name="LeftUpperArm", parent="Chest", child="LeftLowerArm", radius=0.04f, mass=0.03f },
                new Part{ name="LeftLowerArm", parent="LeftUpperArm", child="LeftHand", radius=0.035f, mass=0.025f },
                new Part{ name="RightUpperArm", parent="Chest", child="RightLowerArm", radius=0.04f, mass=0.03f },
                new Part{ name="RightLowerArm", parent="RightUpperArm", child="RightHand", radius=0.035f, mass=0.025f },
                new Part{ name="Tail1", parent="Hips", child="Tail2", radius=0.1f, mass=0.12f },
                new Part{ name="Tail2", parent="Tail1", child="Tail3", radius=0.08f, mass=0.1f },
                new Part{ name="Tail3", parent="Tail2", child="TailFin", radius=0.06f, mass=0.07f },
                new Part{ name="TailFin", parent="Tail3", child=null, radius=0.07f, mass=0.05f },
            };
            var bodies = new Dictionary<string, Rigidbody>();
            Rigidbody rootRb = owner != null ? owner.GetComponent<Rigidbody>() : null;
            // 시체 상자를 납작하게 → 몸이 보이지 않는 상자 위에 걸치지 않고 바닥에 눕도록 (상자는 집기·먹기용으로 남김)
            var box = owner != null ? owner.GetComponent<BoxCollider>() : null;
            if (box != null)
            {
                var bs = box.size;
                box.size = new Vector3(Mathf.Min(bs.x, 0.45f), bs.y, Mathf.Min(bs.z, 0.6f));
            }
            foreach (var p in parts)
            {
                var t = Find(p.name); if (t == null) continue;
                var c = p.child != null ? Find(p.child) : null;
                Vector3 tipW = c != null ? c.position : t.position + t.up * (p.radius * 2f * s);
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(0.2f, totalMass * p.mass); rb.linearDamping = 0.3f; rb.angularDamping = 2f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var cap = t.gameObject.AddComponent<CapsuleCollider>();
                Vector3 tipL = t.InverseTransformPoint(tipW);
                float len = tipL.magnitude;
                cap.direction = Mathf.Abs(tipL.x) > Mathf.Abs(tipL.y) ? (Mathf.Abs(tipL.x) > Mathf.Abs(tipL.z) ? 0 : 2) : (Mathf.Abs(tipL.y) > Mathf.Abs(tipL.z) ? 1 : 2);
                float ls = t.lossyScale.x;
                cap.radius = p.radius * s / ls; cap.height = Mathf.Max(len + 2f * cap.radius * 0.5f, 2f * cap.radius);
                cap.center = tipL * 0.5f;
                cols.Add(cap);
                bodies[p.name] = rb;
                Rigidbody parentRb = null;
                if (p.parent != null) bodies.TryGetValue(p.parent, out parentRb);
                if (p.parent == null) parentRb = rootRb;
                if (parentRb != null)
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = parentRb;
                    Vector3 ax = tipL.sqrMagnitude > 1e-8f ? tipL.normalized : Vector3.up; // 뼈 방향으로 비틀기
                    j.axis = ax; j.swingAxis = Vector3.Cross(ax, Mathf.Abs(ax.x) < 0.9f ? Vector3.right : Vector3.forward).normalized;
                    var pc = parentRb.GetComponent<Collider>(); if (pc != null) Physics.IgnoreCollision(cap, pc); // 이웃 마디끼리만 안 부딪힘
                    j.enableProjection = true;
                    var lo = j.lowTwistLimit; lo.limit = -20f; j.lowTwistLimit = lo;
                    var hi = j.highTwistLimit; hi.limit = 20f; j.highTwistLimit = hi;
                    var s1 = j.swing1Limit; s1.limit = p.parent == null ? 10f : swingLimit; j.swing1Limit = s1;
                    var s2 = j.swing2Limit; s2.limit = p.parent == null ? 10f : swingLimit; j.swing2Limit = s2;
                }
            }
            // 본체 상자와는 부딪히지 않게 (마디끼리는 이웃만 무시 → 꼬리가 몸을 뚫지 않음)
            var own = owner != null ? owner.GetComponents<Collider>() : new Collider[0];
            for (int i = 0; i < cols.Count; i++)
            {
                foreach (var o in own) Physics.IgnoreCollision(cols[i], o);
            }
        }
    }
}
