using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 액티브 래그돌 (휴먼 폴 플랫 방식)
    /// - 보이지 않는 "애니메이션 모델"(PelicanWobble 이 움직이는 모델)을 목표 자세로 삼고,
    ///   눈에 보이는 "물리 모델"이 관절 힘으로 그 자세를 따라감 → 늦게 따라오고, 부딪히고, 휘청거림
    /// - 엉덩이는 스프링 힘으로 플레이어 위치를 따라감
    /// - 세게 맞으면 힘이 빠져서 쓰러졌다가 다시 일어남
    /// 게임 로직(이동·잡기·충돌 판정)은 기존 플레이어 오브젝트가 그대로 담당합니다.
    [DefaultExecutionOrder(200)]
    public class PelicanRagdoll : MonoBehaviour
    {
        [Tooltip("PelicanWobble 이 움직이는 모델 (보이지 않게 됨)")] public Transform animatedModel;

        [Header("테스트")]
        [Tooltip("켜면 목·머리·부리만 래그돌. 나머지 몸(엉덩이·가슴·다리·날개·꼬리)은 애니메이션 자세에 딱 붙어서 움직이고 쓰러지지 않음")] public bool neckOnly = true;

        [Header("엉덩이 따라가기 (클수록 단단하게 붙음)")]
        public float positionSpring = 500f;
        public float positionDamper = 35f;
        public float rotationSpring = 250f;
        public float rotationDamper = 25f;

        [Header("관절 (작을수록 흐느적)")]
        public float jointSpring = 260f;
        public float jointDamper = 12f;

        [Tooltip("평소 목·머리 관절 힘 배율 (클수록 마우스로 돌린 방향을 단단히 유지, 1이면 다른 관절과 같음)")] public float neckStiffness = 2.5f;
        [Tooltip("다리(허벅지·정강이·발) 관절 힘 배율 (작을수록 다리가 느슨하게 흔들리며 걷는 느낌, 1이면 다른 관절과 같음)")] public float legStiffness = 0.5f;
        [Header("방향 전환할 때 하체 힘")]
        [Tooltip("방향을 빠르게 틀 때 다리 관절 힘 배율 (평소 legStiffness → 이 값까지 올라감)")] public float legTurnStiffness = 2.5f;
        [Tooltip("방향을 빠르게 틀 때 엉덩이 회전 힘 배율 (몸통이 늦게 돌아 하체가 꺾이는 것 방지)")] public float hipTurnBoost = 2f;
        [Tooltip("초당 이 각도로 돌 때 위 값이 최대로 적용")] public float turnRateFull = 200f;
        [Tooltip("물고 흔들 때 목·머리 관절 힘 배율 (클수록 휘두르는 동작이 그대로 보임)")] public float shakeNeckStiffness = 2.5f;

        [Header("쓰러짐")]
        [Tooltip("최대 체력 대비 이 비율 이상 한 번에 맞으면 쓰러짐")] public float knockdownThreshold = 0.12f;
        public float minDownTime = 0.8f, maxDownTime = 2.5f;
        public float recoverTime = 0.8f;
        [Tooltip("몸이 이 각도 이상 기울면 쓰러짐")] public float tipOverAngle = 75f;

        [Header("물")]
        public float buoyancy = 1.4f;

        public bool IsDown { get { return downTimer > 0f; } }
        /// 죽어서 온몸에 힘이 빠진 상태 (흐느적 쓰러짐)
        public bool LimpDead { get { return limpDead; } }
        /// 물리 몸(엉덩이) 위치 — 죽었을 때 카메라·시체 위치에 씀
        public Vector3 BodyPosition { get { return hips != null && hips.rb != null ? hips.rb.position : transform.position; } }
        public Quaternion BodyRotation { get { return hips != null && hips.rb != null ? hips.rb.rotation : transform.rotation; } }
        bool limpDead;
        public Transform RagdollRoot { get { return rag != null ? rag.transform : null; } }

        class Part
        {
            public Transform anim, phys;
            public Rigidbody rb;
            public ConfigurableJoint joint;
            public Quaternion startLocal;
            public float support; // 이 관절이 버텨야 하는 질량 (자기 + 끝쪽 뼈들)
        }

        static readonly Dictionary<string, float> Mass = new Dictionary<string, float>
        {
            { "Hips", 4f }, { "Chest", 2.5f }, { "Neck1", 0.5f }, { "Neck2", 0.4f }, { "Neck3", 0.35f }, { "Head", 0.6f }, { "Beak", 0.3f },
            { "Tail", 0.4f }, { "Wing1.L", 0.4f }, { "Wing2.L", 0.3f }, { "Wing3.L", 0.2f }, { "Wing1.R", 0.4f }, { "Wing2.R", 0.3f }, { "Wing3.R", 0.2f },
            { "Thigh.L", 0.6f }, { "Shin.L", 0.3f }, { "Foot.L", 0.3f }, { "Thigh.R", 0.6f }, { "Shin.R", 0.3f }, { "Foot.R", 0.3f },
        };
        // 모델 단위(키 1 기준) 반지름
        static readonly Dictionary<string, float> Radius = new Dictionary<string, float>
        {
            { "Hips", 0.15f }, { "Chest", 0.11f }, { "Neck1", 0.035f }, { "Neck2", 0.03f }, { "Neck3", 0.03f }, { "Head", 0.06f }, { "Beak", 0.035f },
            { "Tail", 0.04f }, { "Wing1.L", 0.04f }, { "Wing2.L", 0.035f }, { "Wing3.L", 0.03f }, { "Wing1.R", 0.04f }, { "Wing2.R", 0.035f }, { "Wing3.R", 0.03f },
            { "Thigh.L", 0.035f }, { "Shin.L", 0.03f }, { "Foot.L", 0.03f }, { "Thigh.R", 0.035f }, { "Shin.R", 0.03f }, { "Foot.R", 0.03f },
        };
        static readonly Dictionary<string, float> DefaultLength = new Dictionary<string, float>
        {
            { "Head", 0.14f }, { "Tail", 0.32f }, { "Foot.L", 0.14f }, { "Foot.R", 0.14f }, { "Wing3.L", 0.17f }, { "Wing3.R", 0.17f }, { "Hips", 0.3f },
        };

        GameObject rag;
        readonly List<Part> parts = new List<Part>();
        Part hips;
        float builtScale, downTimer, recoverT = 1f, staggerTimer;
        float turnFactor, lastYaw; // 방향 전환 정도 (0~1)
        bool kinematicApplied;

        static bool IsNeckPart(string n) { return n.StartsWith("Neck") || n == "Head" || n == "Beak"; }

        /// 목만 래그돌: 몸은 애니메이션 자세로 바로 이동(키네마틱), 목·머리는 관절 힘으로 따라감
        void NeckOnlyStep()
        {
            if (!kinematicApplied)
            {
                foreach (var p in parts) if (!IsNeckPart(p.phys.name)) p.rb.isKinematic = true;
                kinematicApplied = true;
            }
            float scale = Mathf.Max(0.5f, transform.lossyScale.y);
            if ((hips.anim.position - hips.rb.position).magnitude > 4f * scale) { Snap(); return; }
            ApplyDrives(Mathf.Lerp(0.04f, 1f, Strength));
            foreach (var p in parts)
            {
                if (p.rb.isKinematic) { p.rb.MovePosition(p.anim.position); p.rb.MoveRotation(p.anim.rotation); }
                else if (p.joint != null) SetTargetRotationLocal(p.joint, p.anim.localRotation, p.startLocal);
            }
        }
        PelicanStats stats;
        PelicanInteractor inter;
        CharacterController cc;
        PhysicsMaterial slippery;
        static readonly HashSet<Collider> ownColliders = new HashSet<Collider>();

        public static bool IsOwnPart(Collider c) { return c != null && ownColliders.Contains(c); }
        /// 펠리컨 래그돌 몸의 콜라이더들
        public static IEnumerable<Collider> OwnColliders { get { return ownColliders; } }

        void Start()
        {
            stats = GetComponent<PelicanStats>();
            inter = GetComponent<PelicanInteractor>();
            cc = GetComponent<CharacterController>();
            if (stats != null) { stats.OnDamaged += OnDamaged; stats.OnRespawn += Snap; }
            if (animatedModel == null) animatedModel = PelicanWobble.FindModel(transform); // 참조가 끊겨도 자동으로 찾음
            if (animatedModel == null) { Debug.LogWarning("[PelicanRagdoll] 모델을 찾지 못함"); enabled = false; return; }
            slippery = new PhysicsMaterial("PelicanRagdoll") { dynamicFriction = 0.15f, staticFriction = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
            Build();
        }

        void OnDestroy()
        {
            if (stats != null) { stats.OnDamaged -= OnDamaged; stats.OnRespawn -= Snap; }
            Clear();
        }

        // ---------- 생성 ----------
        void Build()
        {
            kinematicApplied = false;
            var old = rag;
            var oldParts = new List<Part>(parts);
            parts.Clear();

            foreach (var r in animatedModel.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            rag = Instantiate(animatedModel.gameObject);
            rag.name = "Pelican Ragdoll (물리)";
            rag.transform.SetPositionAndRotation(animatedModel.position, animatedModel.rotation);
            rag.transform.localScale = animatedModel.lossyScale;
            foreach (var r in animatedModel.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var smr in rag.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            builtScale = transform.lossyScale.y;

            var animMap = new Dictionary<string, Transform>();
            foreach (var t in animatedModel.GetComponentsInChildren<Transform>(true)) animMap[t.name] = t;

            foreach (var t in rag.GetComponentsInChildren<Transform>(true))
            {
                float mass;
                if (!Mass.TryGetValue(t.name, out mass)) continue;
                Transform a;
                if (!animMap.TryGetValue(t.name, out a)) continue;
                var p = new Part { anim = a, phys = t, startLocal = t.localRotation };
                p.rb = t.gameObject.AddComponent<Rigidbody>();
                p.rb.mass = mass;
                p.rb.interpolation = RigidbodyInterpolation.Interpolate;
                p.rb.solverIterations = 20;
                p.rb.solverVelocityIterations = 8;
                p.rb.maxAngularVelocity = 30f;
                AddCollider(t);
                parts.Add(p);
                if (t.name == "Hips") hips = p;
            }

            // 관절: 부모 쪽 물리 뼈에 연결
            foreach (var p in parts)
            {
                if (p == hips) continue;
                Rigidbody parentRb = null;
                for (var t = p.phys.parent; t != null && parentRb == null; t = t.parent) parentRb = t.GetComponent<Rigidbody>();
                if (parentRb == null) continue;
                var j = p.phys.gameObject.AddComponent<ConfigurableJoint>();
                j.connectedBody = parentRb;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Free;
                j.rotationDriveMode = RotationDriveMode.Slerp;
                p.joint = j;
            }

            // 충돌 무시: 자기 몸끼리, 플레이어 캐릭터 컨트롤러
            ownColliders.Clear();
            var cols = rag.GetComponentsInChildren<Collider>();
            foreach (var c in cols) ownColliders.Add(c);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cc != null) Physics.IgnoreCollision(cols[i], cc);
                for (int k = i + 1; k < cols.Length; k++) Physics.IgnoreCollision(cols[i], cols[k]);
            }

            // 무는 위치(BeakPoint)를 물리 부리 끝으로 옮김 (물고 있는 물건도 같이 이동)
            if (inter != null && inter.beak != null)
            {
                foreach (var t in rag.GetComponentsInChildren<Transform>(true))
                    if (t.name == "BeakTip") { inter.beak.SetParent(t, false); inter.beak.localPosition = Vector3.zero; break; }
            }

            foreach (var p in parts)
            {
                p.support = 0f;
                foreach (var q in parts) if (q.phys == p.phys || q.phys.IsChildOf(p.phys)) p.support += q.rb.mass;
            }
            ApplyDrives(1f);
            if (old != null) Destroy(old);
            oldParts.Clear();
        }

        void AddCollider(Transform t)
        {
            float r = Radius[t.name];
            float len;
            Transform child = null;
            foreach (Transform c in t) if (Mass.ContainsKey(c.name) || c.name == "BeakTip") { child = c; break; }
            if (t.name == "Hips" || child == null) len = DefaultLength.ContainsKey(t.name) ? DefaultLength[t.name] : 0.1f;
            else len = child.localPosition.magnitude;

            if (t.name == "Head")
            {
                var s = t.gameObject.AddComponent<SphereCollider>();
                s.radius = r; s.center = new Vector3(0, len * 0.4f, 0); s.sharedMaterial = slippery;
                return;
            }
            var cap = t.gameObject.AddComponent<CapsuleCollider>();
            cap.direction = 1; // 뼈의 +Y 방향 = 뼈 길이 방향
            cap.radius = r;
            cap.height = Mathf.Max(len, r * 2f);
            cap.center = new Vector3(0, len * 0.5f, 0);
            cap.sharedMaterial = slippery;
        }

        void ApplyDrives(float strength)
        {
            foreach (var p in parts)
            {
                if (p.joint == null) continue;
                string bn = p.phys.name;
                bool isNeck = bn.StartsWith("Neck") || bn == "Head" || bn == "Beak";
                bool isLeg = bn.StartsWith("Thigh") || bn.StartsWith("Shin") || bn.StartsWith("Foot");
                float mult = isLeg ? Mathf.Lerp(legStiffness, legTurnStiffness, turnFactor) : !isNeck ? 1f : (inter != null && inter.Shaking ? Mathf.Max(shakeNeckStiffness, neckStiffness) : neckStiffness);
                var d = new JointDrive
                {
                    positionSpring = jointSpring * p.support * strength * mult,
                    positionDamper = jointDamper * p.support * Mathf.Max(0.2f, strength) * Mathf.Sqrt(mult),
                    maximumForce = float.MaxValue
                };
                p.joint.slerpDrive = d;
            }
        }

        void Clear()
        {
            if (rag != null) Destroy(rag);
            parts.Clear();
            ownColliders.Clear();
        }

        // ---------- 매 프레임 ----------
        void Update()
        {
            // 크기가 바뀌면 다시 만듦 (먹을 때마다 아주 조금씩 커지므로 3% 단위로)
            if (rag != null && Mathf.Abs(transform.lossyScale.y - builtScale) / builtScale > 0.03f) Build();

            if (downTimer > 0f)
            {
                downTimer -= Time.deltaTime;
                if (downTimer <= 0f) recoverT = 0f;
            }
            else if (recoverT < 1f) recoverT = Mathf.Min(1f, recoverT + Time.deltaTime / recoverTime);
            staggerTimer -= Time.deltaTime;
        }

        float Strength
        {
            get
            {
                if (downTimer > 0f) return 0f;
                float s = recoverT;
                if (staggerTimer > 0f) s *= 0.35f;
                return s;
            }
        }

        void FixedUpdate()
        {
            if (rag == null || hips == null) return;
            if (limpDead) { LimpStep(); return; }
            if (neckOnly) { NeckOnlyStep(); return; }
            if (kinematicApplied)
            {
                foreach (var p in parts) p.rb.isKinematic = false; // 전체 래그돌로 되돌림
                kinematicApplied = false;
            }
            float strength = Strength;
            // 방향 전환 속도 측정 → 빠르게 돌수록 하체에 힘
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
            lastYaw = yaw;
            float want = Mathf.Clamp01(yawRate / Mathf.Max(1f, turnRateFull));
            turnFactor = Mathf.MoveTowards(turnFactor, want, Time.fixedDeltaTime * (want > turnFactor ? 12f : 3f));
            ApplyDrives(Mathf.Lerp(0.04f, 1f, strength));

            // 관절 목표 자세 = 애니메이션 모델의 자세
            foreach (var p in parts)
                if (p.joint != null) SetTargetRotationLocal(p.joint, p.anim.localRotation, p.startLocal);

            // 엉덩이: 스프링으로 따라가기 (힘 빠지면 안 따라감)
            var rb = hips.rb;
            Vector3 target = hips.anim.position;
            float scale = Mathf.Max(0.5f, transform.lossyScale.y);
            if ((target - rb.position).magnitude > 4f * scale) { Snap(); return; }
            if (strength > 0f)
            {
                Vector3 acc = (target - rb.position) * positionSpring - rb.linearVelocity * positionDamper;
                acc -= Physics.gravity; // 중력 상쇄
                rb.AddForce(acc * strength, ForceMode.Acceleration);
                Quaternion q = hips.anim.rotation * Quaternion.Inverse(rb.rotation);
                float ang; Vector3 axis;
                q.ToAngleAxis(out ang, out axis);
                if (ang > 180f) ang -= 360f;
                if (!float.IsNaN(axis.x) && Mathf.Abs(ang) > 0.01f)
                {
                    float hipMult = Mathf.Lerp(1f, hipTurnBoost, turnFactor);
                    rb.AddTorque((axis * (ang * Mathf.Deg2Rad) * rotationSpring * hipMult - rb.angularVelocity * rotationDamper * Mathf.Sqrt(hipMult)) * strength, ForceMode.Acceleration);
                }

                // 외부 충격으로 너무 기울면 쓰러짐
                if (Quaternion.Angle(rb.rotation, hips.anim.rotation) > tipOverAngle && recoverT >= 1f)
                    Knockdown(1.2f);
            }
            else if (inter != null)
            {
                // 쓰러져 있는 동안: 보이지 않는 플레이어 위치를 쓰러진 몸 쪽으로 끌어옴 (일어날 때 순간이동 방지)
                var ctrl = GetComponent<PelicanController>();
                Vector3 hp = rb.position;
                if (ctrl != null) ctrl.Teleport(new Vector3(hp.x, transform.position.y, hp.z), false);
            }

            // 물에 뜨기
            var sp = Spawner.I;
            float islandR = sp != null ? sp.islandRadius : 12f;
            foreach (var p in parts)
            {
                Vector3 pos = p.rb.worldCenterOfMass;
                if (pos.y < Sea.Level)
                {
                    p.rb.AddForce(Vector3.up * (-Physics.gravity.y * buoyancy + (Sea.Level - pos.y) * 20f), ForceMode.Acceleration);
                    p.rb.linearVelocity *= 0.98f;
                }
            }
        }

        /// 죽었을 때: 모든 관절 힘을 빼고 그대로 흐느적 쓰러짐 (물에서는 뜸)
        void LimpStep()
        {
            ApplyDrives(0.02f);
            foreach (var p in parts)
            {
                Vector3 pos = p.rb.worldCenterOfMass;
                if (pos.y < Sea.Level)
                {
                    p.rb.AddForce(Vector3.up * (-Physics.gravity.y * buoyancy + (Sea.Level - pos.y) * 20f), ForceMode.Acceleration);
                    p.rb.linearVelocity *= 0.98f;
                }
            }
        }

        /// 지금 쓰러져 있는 몸 모양 그대로 굳힌 복사본 (부활할 때 그 자리에 시체로 남김).
        /// 반환되는 루트는 원점(0,0,0)에 있고, 자식들은 origin 기준 상대 위치
        public GameObject BakeBodySnapshot(Vector3 origin)
        {
            var root = new GameObject("Visual");
            if (rag == null) return root;
            foreach (var smr in rag.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                var m = new Mesh(); m.name = "죽은 펠리컨";
                smr.BakeMesh(m, true);
                var g = new GameObject(smr.name);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = smr.transform.position - origin;
                g.transform.localRotation = smr.transform.rotation;
                g.AddComponent<MeshFilter>().sharedMesh = m;
                g.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
            }
            foreach (var mr in rag.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mr.enabled) continue;
                var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var g = new GameObject(mr.name);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = mr.transform.position - origin;
                g.transform.localRotation = mr.transform.rotation;
                g.transform.localScale = mr.transform.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
            }
            return root;
        }

        /// 부활할 때: 지금 흐느적 쓰러져 있는 래그돌 몸을 통째로 그 자리에 시체로 남기고, 내 몸은 새 래그돌로 다시 만듦.
        /// 시체는 같은 모델·같은 뼈 그대로라 모양이 깨지지 않고, 물고 다니면 계속 흐느적거림. 다른 시체처럼 먹을 수 있음
        public WorldItem LeaveCorpse()
        {
            if (rag == null || hips == null) return null;
            var body = rag;
            var hipRb = hips.rb;
            // 부리 위치 표시는 내 몸 쪽으로 돌려놓음 (새 래그돌을 만들 때 다시 부리 끝으로 붙음)
            if (inter != null && inter.beak != null && inter.beak.IsChildOf(body.transform)) inter.beak.SetParent(transform, true);
            // 시체: 플레이어와 다시 부딪히게, 모든 뼈 물리로
            foreach (var p in parts)
            {
                p.rb.isKinematic = false;
                foreach (var c in p.phys.GetComponents<Collider>()) if (cc != null) Physics.IgnoreCollision(c, cc, false);
            }
            body.name = "펠리컨 (내 시체)";
            // 먹기·가격 계산용 정보 (보이지 않는 곳에 둠)
            var info = new GameObject("시체 정보");
            info.SetActive(false);
            info.transform.SetParent(body.transform, false);
            var cr = info.AddComponent<Creature>();
            var data = ScriptableObject.CreateInstance<CreatureData>();
            data.displayName = "펠리컨 (내 시체)"; data.habitat = Habitat.Land; data.grade = Grade.Rare; data.sizeClass = SizeClass.M; data.visualLength = 1f;
            cr.data = data; cr.dead = true; cr.questNPC = true; cr.persistent = true;
            var link = hipRb.gameObject.AddComponent<RagdollCorpse>();
            link.Setup(body, buoyancy);
            var w = hipRb.gameObject.AddComponent<WorldItem>();
            w.kind = ItemKind.Corpse;
            w.creature = cr;
            // 새 몸 만들기 (예전 몸은 건드리지 않게 먼저 떼어냄)
            rag = null; hips = null; parts.Clear();
            limpDead = false;
            Build();
            Snap();
            return w;
        }

        /// 죽음 ↔ 부활. 죽으면 몸 전체가 물리로 풀려서 쓰러지고, 살아나면 원래대로
        public void SetDead(bool on)
        {
            limpDead = on;
            if (on)
            {
                foreach (var p in parts) p.rb.isKinematic = false;
                kinematicApplied = false;
                if (hips != null) hips.rb.AddForce(transform.forward * 1.2f + Vector3.up * 0.5f, ForceMode.VelocityChange);
            }
            else Snap();
        }

        // ---------- 외부 호출 ----------
        void OnDamaged(float fraction)
        {
            if (neckOnly) { staggerTimer = 0.25f; return; } // 목만 래그돌일 때는 몸이 안 쓰러짐
            if (fraction >= knockdownThreshold) Knockdown(Mathf.Lerp(minDownTime, maxDownTime, (fraction - knockdownThreshold) / 0.5f));
            else staggerTimer = 0.25f;
        }

        /// 힘이 빠져서 쓰러짐 (seconds 동안)
        public void Knockdown(float seconds)
        {
            if (neckOnly) return;
            downTimer = Mathf.Max(downTimer, seconds);
            recoverT = 0f;
            if (hips != null) hips.rb.AddForce(Random.insideUnitSphere * 2f + Vector3.up, ForceMode.VelocityChange);
        }

        /// 배 타는 동안: 물리 몸이 한 박자 늦게 따라와서 빨리 달리면 뒤로 밀려 보이는 것 방지 → 매 프레임 자세에 딱 붙임
        PelicanController rideCtrl;
        void LateUpdate()
        {
            if (rideCtrl == null) rideCtrl = GetComponent<PelicanController>();
            if (rideCtrl != null && rideCtrl.RidingBoat && hips != null) Snap();
        }

        /// 물리 몸을 애니메이션 자세로 순간이동 (리스폰, 너무 멀어졌을 때)
        public void Snap()
        {
            downTimer = 0f; recoverT = 1f;
            foreach (var p in parts)
            {
                p.rb.position = p.anim.position;
                p.rb.rotation = p.anim.rotation;
                p.phys.SetPositionAndRotation(p.anim.position, p.anim.rotation);
                if (!p.rb.isKinematic) { p.rb.linearVelocity = Vector3.zero; p.rb.angularVelocity = Vector3.zero; } // 고정(kinematic)된 뼈는 속도를 못 줌 (경고 방지)
            }
        }

        /// ConfigurableJoint 목표 회전을 로컬 회전 기준으로 설정
        static void SetTargetRotationLocal(ConfigurableJoint joint, Quaternion targetLocal, Quaternion startLocal)
        {
            Vector3 right = joint.axis;
            Vector3 forward = Vector3.Cross(joint.axis, joint.secondaryAxis).normalized;
            Vector3 up = Vector3.Cross(forward, right).normalized;
            Quaternion worldToJoint = Quaternion.LookRotation(forward, up);
            Quaternion result = Quaternion.Inverse(worldToJoint);
            result *= Quaternion.Inverse(targetLocal) * startLocal;
            result *= worldToJoint;
            joint.targetRotation = result;
        }
    }
}
