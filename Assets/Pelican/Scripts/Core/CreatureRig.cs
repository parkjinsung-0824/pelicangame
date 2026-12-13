using UnityEngine;

namespace Pelican
{
    /// 코드 리깅: 뼈대 없이 정점을 움직여서 헤엄/걷기/날갯짓 애니메이션을 만듭니다.
    /// 몸통 정점 계산은 셰이더(Pelican/CreatureSwim)가 GPU에서 하고, 여기서는 상태값과 눈 위치만 넘겨줌.
    /// 생물 모델(프리팹) 루트에 붙어 있고, 몸통 메시는 자식 "Body", 눈은 "Eye.L"/"Eye.R".
    /// 메시 기준: 앞(머리) = +Z, 위 = +Y, 옆 = X
    public class CreatureRig : MonoBehaviour
    {
        [Tooltip("비워두면 생물 데이터의 리깅 그룹을 씀")] public bool overrideRig;
        public RigGroup rig = RigGroup.StandardFish;
        [Tooltip("움직임 크기 배율")] public float amplitude = 1f;
        [Tooltip("움직임 속도 배율")] public float frequency = 1f;
        [Tooltip("카메라에서 이 거리(m)보다 멀면 애니메이션 생략")] public float cullDistance = 45f;

        [Header("거리별 모델 (가까우면 고퀄리티, 멀면 가벼운 모델)")]
        [Tooltip("가까이 있을 때 쓰는 고퀄리티 모델 (비우면 기본 모델)")] public Mesh lodNear;
        [Tooltip("멀리 있을 때 쓰는 가벼운 모델 (비우면 기본 모델)")] public Mesh lodFar;
        [Tooltip("카메라 거리가 몸길이의 몇 배 이내면 고퀄리티")] public float lodNearRatio = 10f;
        [Tooltip("카메라 거리가 몸길이의 몇 배 넘으면 가벼운 모델")] public float lodFarRatio = 40f;
        MeshFilter bodyMf; Mesh lodMid; int lodLevel = -1;


        static readonly int ID_Rig = Shader.PropertyToID("_Rig"), ID_BMin = Shader.PropertyToID("_BMin"), ID_BMax = Shader.PropertyToID("_BMax"),
                            ID_T = Shader.PropertyToID("_AnimT"), ID_Amp = Shader.PropertyToID("_AnimAmp"),
                            ID_WalkT = Shader.PropertyToID("_WalkT"), ID_WalkAmp = Shader.PropertyToID("_WalkAmp"), ID_Hop = Shader.PropertyToID("_HopAir");

        Creature owner;
        Transform body;
        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        float minX, maxX, minY, maxY, minZ, maxZ, len, hgt, wid;
        bool tall, elongated, ready;
        Transform[] eyes;
        Vector3[] eyeBase;
        Vector3 bodyBasePos, bodyBaseScale;
        Vector3 lastPos;
        float speedSm, t, grabBlend, deadBlend = 1f, lastAmp = -1f;
        float walkT, walkAmp, hopAir;
        // 아주 살짝 래그돌 느낌: 가속/감속·방향 전환 때 몸이 관성으로 출렁 (스프링)
        [Tooltip("관성 출렁임 세기 (0 = 끔)")] public float inertiaWobble = 1f;
        [Tooltip("살아 있을 때 래그돌(척추 물리) 세기. 0 = 끔 (찌그러짐 방지)")] public float ragdoll = 0f;
        [Tooltip("죽었을 때만 쓰는 래그돌 세기 (시체가 축 늘어짐)")] public float deadRagdoll = 0f;
        [Tooltip("펠리컨에게 물려 있을 때 몸이 힘없이 축 처지는 세기 (0 = 안 처짐)")] public float grabLimp = 1f;
        [Tooltip("물려 있을 때 꼬리·다리 버둥거림 세기 (0 = 완전히 축 늘어짐, 1 = 예전처럼 버둥)")] public float grabStruggle = 0.12f;
        static readonly int ID_Dead = Shader.PropertyToID("_Dead"), ID_DeadSeed = Shader.PropertyToID("_DeadSeed");
        float deadSeed, deadFlop;
        static readonly int ID_Peck = Shader.PropertyToID("_Peck");
        float peck, peckT = 1f; int lastPeck;
        static readonly int ID_Color = Shader.PropertyToID("_BaseColor");
        [Tooltip("구웠을 때 색 (어둡게)")] public Color cookedTint = new Color(0.42f, 0.3f, 0.22f, 1f);
        float cook, lastCook = -1f;
        bool cookInit;
        Renderer[] eyeR; MaterialPropertyBlock eyeMpb;
        // ---- 시체 축 늘어짐 (관절 4개: 꼬리, 머리, 왼쪽, 오른쪽) ----
        static readonly int ID_DT = Shader.PropertyToID("_DTail"), ID_DH = Shader.PropertyToID("_DHead"), ID_DL = Shader.PropertyToID("_DLeft"), ID_DR = Shader.PropertyToID("_DRight");
        readonly Vector4[] jDef = new Vector4[4];
        readonly Vector3[] jVel = new Vector3[4], jPrevPos = new Vector3[4], jPrevV = new Vector3[4];
        bool jInit;
        [Tooltip("시체가 축 처지는 정도 (몸 길이 비율)")] public float limpAmount = 0.16f;

        /// 셰이더의 시체 처짐과 같은 계산 (눈이 몸에서 떨어지지 않게)
        Vector3 LimpAt(Vector3 p)
        {
            float cz = (minZ + maxZ) * 0.5f;
            float wt = Mathf.Clamp01((cz - p.z) / (len * 0.5f)); wt *= wt;
            float wh = Mathf.Clamp01((p.z - cz) / (len * 0.5f)); wh *= wh;
            float lat = rig == RigGroup.Bird ? Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.08f) / (wid * 0.42f)) : Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.25f) / (wid * 0.25f)) * 0.5f;
            return (Vector3)jDef[0] * wt + (Vector3)jDef[1] * wh + (Vector3)(p.x < 0 ? jDef[2] : jDef[3]) * lat;
        }

        [Tooltip("살아 있을 때도 중력·관성으로 흐물거림 (대왕문어 등)")] public bool alwaysLimp;
        [Header("시체 래그돌 (물고 흔들거나 던지면 흐느적)")]
        [Tooltip("시체가 휘는 최대 정도 (몸 길이 비율)")] public float deadLimpAmount = 0.28f;
        [Tooltip("시체 탄성 (작을수록 흐느적)")] public float deadStiffness = 35f;
        [Tooltip("시체 감쇠 (작을수록 오래 출렁임)")] public float deadDamping = 0.3f;
        [Tooltip("움직임에 휘둘리는 정도")] public float deadInertia = 1.1f;

        Vector3 JointRest(int j)
        {
            float cy = (minY + maxY) * 0.5f, cz = (minZ + maxZ) * 0.5f;
            switch (j) { case 0: return new Vector3(0f, cy, minZ); case 1: return new Vector3(0f, cy, maxZ); case 2: return new Vector3(minX, (minY + cy) * 0.5f, cz); default: return new Vector3(maxX, (minY + cy) * 0.5f, cz); }
        }

        bool gripNow;
        /// 휘지 않은 몸의 한 점(월드) → 지금 화면에 보이는(물려서 휜) 위치
        public Vector3 DeformedWorld(Vector3 worldRest)
        {
            if (!ready || !gripNow || body == null || rig == RigGroup.Cephalopod) return worldRest;
            Vector3 pm = body.InverseTransformPoint(worldRest);
            pm = PinnedLimp(pm, PinMesh().z);
            return body.TransformPoint(pm);
        }
        static readonly int ID_Pin = Shader.PropertyToID("_Pin");
        /// 문 곳 (몸 메시 기준 좌표)
        Vector3 PinMesh()
        {
            if (owner == null || body == null) return Vector3.zero;
            return body.InverseTransformPoint(owner.transform.TransformPoint(owner.gripLocal));
        }
        /// 셰이더와 똑같은 휘기 (문 곳 고정, 양쪽으로 축 처짐) — 눈이 몸에서 안 떨어지게
        static Vector3 BendC(Vector3 p, float zh, float dirZ, float L, float A, bool vertical, float cy)
        {
            float s = Mathf.Max(0f, (p.z - zh) * dirZ);
            if (s <= 0f || Mathf.Abs(A) < 1e-4f || L <= 1e-5f) return p;
            float ds = s / 8f, ca = 0f, cb = 0f;
            for (int i = 0; i < 8; i++) { float th = A * Mathf.Clamp01((i + 0.5f) * ds / L); ca += Mathf.Sin(th) * ds; cb += Mathf.Cos(th) * ds; }
            float thE = A * Mathf.Clamp01(s / L);
            float zc = zh + dirZ * cb;
            if (!vertical) { float u = p.x; return new Vector3(ca + u * Mathf.Cos(thE), p.y, zc - dirZ * u * Mathf.Sin(thE)); }
            float v = p.y - cy;
            return new Vector3(p.x, cy + ca + v * Mathf.Cos(thE), zc - dirZ * v * Mathf.Sin(thE));
        }
        Vector3 PinnedLimp(Vector3 q, float pinZ)
        {
            float cy = (minY + maxY) * 0.5f;
            float Lt = pinZ - minZ, Lh = maxZ - pinZ;
            float Dt = Mathf.Max(Lt, 0.5f * len), Dh = Mathf.Max(Lh, 0.5f * len);
            if (Lt > 0.05f * len)
            {
                q = BendC(q, pinZ, -1f, Lt, Mathf.Clamp(jDef[0].y * 2f / Dt, -1.4f, 1.4f), true, cy);
                q = BendC(q, pinZ, -1f, Lt, Mathf.Clamp(jDef[0].x * 2f / Dt, -1.4f, 1.4f), false, cy);
            }
            if (Lh > 0.05f * len)
            {
                q = BendC(q, pinZ, 1f, Lh, Mathf.Clamp(jDef[1].y * 2f / Dh, -1.4f, 1.4f), true, cy);
                q = BendC(q, pinZ, 1f, Lh, Mathf.Clamp(jDef[1].x * 2f / Dh, -1.4f, 1.4f), false, cy);
            }
            return q;
        }
        Vector3 appliedDef; // 몸을 되돌린 거리: 처짐 계산할 때는 빼고 잼 (되돌림이 또 처짐을 키워 몸이 미친 듯이 도는 것 방지)
        [Tooltip("물려 있을 때 더 흐느적거리는 정도 (1 = 시체와 같음, 클수록 더 축 늘어지고 출렁임)")] public float grabFloppy = 1.6f;
        /// 물린 지점이 처짐 때문에 밀려난 거리 (월드). 몸을 이만큼 되돌려 문 곳이 부리 끝에 딱 붙게 함
        public Vector3 GripDeformWorld()
        {
            // 셰이더가 문 곳을 고정하고 그 양쪽만 휘므로 몸을 옮길 필요 없음
            appliedDef = Vector3.zero;
            return Vector3.zero;
        }
        /// 부리가 문 지점 (이 모델의 로컬 z)
        float GripZ()
        {
            if (owner == null) return (minZ + maxZ) * 0.5f;
            Vector3 gp = owner.transform.TransformPoint(owner.gripLocal);
            return transform.InverseTransformPoint(gp).z;
        }
        int GripIndex()
        {
            return Mathf.Clamp(Mathf.RoundToInt((GripZ() - minZ) / Mathf.Max(1e-4f, len) * (SN - 1)), 0, SN - 1);
        }

        void SimLimp(float dt, bool dead, bool grabbed = false)
        {
            if (!dead && !grabbed && !alwaysLimp) { for (int j = 0; j < 4; j++) { jDef[j] = Vector4.zero; jVel[j] = Vector3.zero; } jInit = false; return; }
            float sc = Mathf.Max(1e-4f, transform.lossyScale.x);
            bool rag = dead || grabbed; // 시체·물려 있음: 래그돌처럼 흐느적
            float flop = gripNow ? grabFloppy : 1f;
            float maxDef = (rag ? deadLimpAmount : limpAmount) * Mathf.Max(len, wid) * flop;
            Vector3 gL = transform.InverseTransformDirection(Physics.gravity) / sc;
            float K = (rag ? deadStiffness : 160f) / flop, C = 2f * Mathf.Sqrt(K) * (rag ? deadDamping : 0.7f) / Mathf.Sqrt(flop); // 살아 있을 땐 살짝 덜렁이다 금방 멈춤
            float inertia = rag ? deadInertia : 0.5f;
            for (int j = 0; j < 4; j++)
            {
                Vector3 wp = transform.TransformPoint(JointRest(j)) + (gripNow ? appliedDef : Vector3.zero);
                if (!jInit) { jPrevPos[j] = wp; jPrevV[j] = Vector3.zero; }
                Vector3 v = (wp - jPrevPos[j]) / dt; Vector3 a = (v - jPrevV[j]) / dt;
                jPrevPos[j] = wp; jPrevV[j] = v;
                Vector3 aL = Vector3.ClampMagnitude(transform.InverseTransformDirection(a) / sc, 400f);
                // 중력 쪽으로 처짐 + 몸이 움직인 반대쪽으로 쏠림 (관성)
                Vector3 target = gL.normalized * maxDef;
                Vector3 d = jDef[j];
                jVel[j] += ((target - d) * K - jVel[j] * C - aL * inertia) * dt;
                d += jVel[j] * dt;
                d = Vector3.ClampMagnitude(d, maxDef * 1.3f);
                // 바닥에 놓였으면 땅속으로 안 처짐
                if (Spawner.I != null)
                {
                    Vector3 wpd = transform.TransformPoint(JointRest(j) + d);
                    float gy = Spawner.I.GroundY(wpd);
                    if (gy > -50f && wpd.y < gy + 0.02f)
                    {
                        wpd.y = gy + 0.02f;
                        d = transform.InverseTransformPoint(wpd) - JointRest(j);
                        jVel[j] = Vector3.zero;
                    }
                }
                jDef[j] = d;
            }
            jInit = true;
        }
        Quaternion lastRotW = Quaternion.identity;
        float deadPose;
        [Header("새: 활공 / 날갯짓")]
        [Tooltip("이 속도(m/s) 이상 오르내리면 날갯짓")] public float flapClimbSpeed = 1.2f;
        [Tooltip("펠리컨에게 이 속도(m/s) 이상으로 다가오면 날갯짓")] public float flapApproachSpeed = 1.5f;
        [Tooltip("다가올 때 날갯짓하는 거리 (m)")] public float flapApproachRange = 35f;
        [Tooltip("펠리컨과 이 거리(m) 안이면 항상 날갯짓")] public float flapCloseRange = 10f;
        [Tooltip("이 속도(m/s)보다 느리면 날갯짓 (속도를 받아야 활공)")] public float glideMinSpeed = 3f;
        float flapBlend = 1f, birdVy, birdDd, prevBirdDist; Vector3 prevBirdPos; bool birdInit;
        [Tooltip("하늘을 날 때 몸을 앞으로 눕히는 각도 (서 있는 모델 → 수평)")] public float flyPitchDeg = 50f;
        [Tooltip("땅(또는 물) 위 이 높이(몸길이 배) 이상이면 나는 중")] public float flyHeightBodies = 0.8f;
        float flyBlend, wingFold;
        Quaternion[] eyeBaseRot;
        static readonly int ID_FlyPitch = Shader.PropertyToID("_FlyPitch");
        [Header("목 돌려 펠리컨 바라보기")]
        public bool lookAtPlayer;
        [Tooltip("목 관절 위치 (메시 기준, 바운드 비율 0~1)")] public Vector3 neckPivot01 = new Vector3(0.5f, 0.75f, 0.6f);
        [Tooltip("머리로 칠 범위: 몸 폭 대비 비율")] public float headWidth = 0.22f;
        public float maxYaw = 80f, maxPitch = 35f;
        static readonly int ID_Look = Shader.PropertyToID("_Look"), ID_Neck = Shader.PropertyToID("_NeckPivot");
        float lookYaw, lookPitch, carry;
        static readonly int ID_Carry = Shader.PropertyToID("_Carry");
        const int SN = 5;
        static readonly int[] ID_Sp = { Shader.PropertyToID("_Spine0"), Shader.PropertyToID("_Spine1"), Shader.PropertyToID("_Spine2"), Shader.PropertyToID("_Spine3"), Shader.PropertyToID("_Spine4") };
        Vector3[] sPos, sPrev; readonly Vector4[] sOff = new Vector4[SN]; bool sInit;
        Vector3 lastVel, lastPosW; Vector2 tilt, tiltVel; Quaternion baseRot;

        void Start()
        {
            if (ready) return;
            owner = GetComponentInParent<Creature>();
            if (!overrideRig && owner != null && owner.data != null) rig = owner.data.rig;
            body = transform.Find("Body");
            if (body == null) { enabled = false; return; }
            var mf = body.GetComponent<MeshFilter>();
            bodyMf = mf; if (lodMid == null) lodMid = mf.sharedMesh;
            mr = body.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null) { enabled = false; return; }
            var b = mf.sharedMesh.bounds;
            minX = b.min.x; maxX = b.max.x; minY = b.min.y; maxY = b.max.y; minZ = b.min.z; maxZ = b.max.z;
            len = Mathf.Max(0.001f, maxZ - minZ); hgt = Mathf.Max(0.001f, maxY - minY); wid = Mathf.Max(0.001f, maxX - minX);
            tall = hgt > len * 0.9f;
            elongated = len > 1.5f * Mathf.Max(hgt, wid);

            mpb = new MaterialPropertyBlock();
            mr.GetPropertyBlock(mpb);
            mpb.SetFloat(ID_Rig, (int)rig);
            mpb.SetFloat("_HasLeg", mf.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) ? 1f : 0f);
            mpb.SetFloat("_HasPivot", mf.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2) ? 1f : 0f);
            mpb.SetVector(ID_BMin, b.min);
            mpb.SetVector(ID_BMax, b.max);
            mpb.SetFloat(ID_T, 0f);
            mpb.SetFloat(ID_Amp, 0f);
            mr.SetPropertyBlock(mpb);

            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in transform) if (c.name.StartsWith("Eye")) list.Add(c);
            eyes = list.ToArray();
            eyeBase = new Vector3[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) eyeBase[i] = eyes[i].localPosition;
            eyeBaseRot = new Quaternion[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) eyeBaseRot[i] = eyes[i].localRotation;
            bodyBasePos = body.localPosition; bodyBaseScale = body.localScale;
            lastPos = transform.position;
            baseRot = transform.localRotation; lastPosW = transform.position;
            deadSeed = Random.value;
            t = Random.value * 100f;
            ready = true;
        }

        /// 에디터 미리보기용: 특정 시점 자세를 한 번 적용
        public void PreviewPose(float time, float amp, float walk = 0f)
        {
            Start();
            if (!ready) return;
            t = time; walkT = time * 6f; walkAmp = walk;
            Apply(amp);
        }

        float swimBlend;

        /// 카메라와의 거리(몸길이 기준)에 따라 모델 교체. 경계에서 깜빡이지 않게 여유를 둠
        void UpdateLod(Camera cam)
        {
            if (bodyMf == null || lodMid == null || (lodNear == null && lodFar == null) || cam == null) return;
            float worldLen = Mathf.Max(0.05f, len * body.lossyScale.z);
            float ratio = Vector3.Distance(cam.transform.position, transform.position) / worldLen;
            int want = lodLevel < 0 ? 1 : lodLevel;
            if (ratio < lodNearRatio * (want == 0 ? 1.2f : 1f)) want = 0;
            else if (ratio > lodFarRatio * (want == 2 ? 0.85f : 1f)) want = 2;
            else want = 1;
            if (want == lodLevel) return;
            lodLevel = want;
            Mesh m = want == 0 ? lodNear : want == 2 ? lodFar : null;
            bodyMf.sharedMesh = m != null ? m : lodMid;
        }

        void Apply(float amp)
        {
            mpb.SetFloat(ID_T, t);
            mpb.SetFloat(ID_Amp, amp);
            mpb.SetFloat(ID_WalkT, walkT);
            mpb.SetFloat(ID_WalkAmp, walkAmp);
            mpb.SetFloat(ID_Hop, hopAir);
            for (int i = 0; i < SN; i++) mpb.SetVector(ID_Sp[i], sOff[i]);
            Vector3 pin = gripNow ? PinMesh() : Vector3.zero;
            mpb.SetVector(ID_Pin, gripNow ? new Vector4(pin.x, pin.y, pin.z, 1f) : Vector4.zero);
            mpb.SetFloat(ID_Carry, carry);
            mpb.SetFloat(ID_Dead, deadPose);
            float flyPitch = rig == RigGroup.Bird ? Mathf.SmoothStep(0f, 1f, flyBlend) * flyPitchDeg : 0f;
            mpb.SetFloat(ID_FlyPitch, flyPitch * Mathf.Deg2Rad);
            mpb.SetFloat(ID_Peck, peck);
            mpb.SetColor(ID_Color, Color.Lerp(Color.white, cookedTint, cook));
            if (eyeR == null) { eyeR = new Renderer[eyes.Length]; for (int i = 0; i < eyes.Length; i++) eyeR[i] = eyes[i] != null ? eyes[i].GetComponent<Renderer>() : null; }
            if (cook != lastCook)
            {
                lastCook = cook;
                if (eyeMpb == null) eyeMpb = new MaterialPropertyBlock();
                foreach (var er in eyeR)
                {
                    if (er == null) continue;
                    for (int m = 0; m < er.sharedMaterials.Length; m++)
                    {
                        var em = er.sharedMaterials[m];
                        Color baseC = em != null && em.HasProperty(ID_Color) ? em.GetColor(ID_Color) : Color.white;
                        er.GetPropertyBlock(eyeMpb, m);
                        eyeMpb.SetColor(ID_Color, Color.Lerp(baseC, baseC * cookedTint, cook)); // 눈도 같이 구워짐
                        er.SetPropertyBlock(eyeMpb, m);
                    }
                }
            }
            mpb.SetVector(ID_DT, jDef[0]); mpb.SetVector(ID_DH, jDef[1]); mpb.SetVector(ID_DL, jDef[2]); mpb.SetVector(ID_DR, jDef[3]);
            mpb.SetFloat(ID_DeadSeed, deadSeed);
            mpb.SetVector(ID_Look, new Vector4(lookYaw, lookPitch, lookAtPlayer ? 1f : 0f, 0f));
            mpb.SetVector(ID_Neck, new Vector4(NeckPivot.x, NeckPivot.y, NeckPivot.z, headWidth));
            mr.SetPropertyBlock(mpb);
            Vector3 bob = Vector3.up * Mathf.Abs(Mathf.Sin(walkT)) * 0.045f * hgt * walkAmp;
            for (int i = 0; i < eyes.Length; i++) if (eyes[i] != null) eyes[i].localPosition = eyeBase[i] + bob; // 머리는 고정(뼈대식 휘기) → 눈도 머리에 딱 붙어 있음
            if (gripNow && rig != RigGroup.Bird && rig != RigGroup.Cephalopod)
            {
                // 물려 있으면 머리 쪽도 휘므로 눈도 셰이더와 똑같이 옮김
                var bmE = Matrix4x4.TRS(body.localPosition, body.localRotation, body.localScale);
                var bmEi = bmE.inverse;
                float pz = PinMesh().z;
                for (int i = 0; i < eyes.Length; i++)
                {
                    if (eyes[i] == null) continue;
                    Vector3 pm = bmEi.MultiplyPoint3x4(eyeBase[i] + bob);
                    eyes[i].localPosition = bmE.MultiplyPoint3x4(PinnedLimp(pm, pz));
                }
            }
            // 새가 몸을 눕혀 날 때: 눈도 셰이더와 똑같이 돌려서 머리에 붙어 있게
            if (rig == RigGroup.Bird && eyeBaseRot != null)
            {
                float fp = Mathf.SmoothStep(0f, 1f, flyBlend) * flyPitchDeg;
                var bm = Matrix4x4.TRS(body.localPosition, body.localRotation, body.localScale);
                var bmi = bm.inverse;
                Vector3 c = new Vector3(0f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
                // 셰이더의 새 머리 회전과 똑같이 (눈이 머리에서 안 떨어지게)
                float sa = Mathf.Min(amp, 1.8f);
                float flyF = Mathf.Clamp01(fp * Mathf.Deg2Rad / 0.85f);
                float hp = (Mathf.Sin(t * 6f + 0.6f) * 0.06f + Mathf.Sin(t * 1.3f) * 0.04f) * sa + peck * 0.6f + (-0.6f + Mathf.Sin(t * 0.9f) * 0.06f) * flyF;
                float hy = (Mathf.Sin(t * 0.7f) * 0.25f + Mathf.Sin(t * 1.9f + 0.5f) * 0.1f) * Mathf.Min(sa, 1f) + (Mathf.Sin(t * 0.5f) * 0.22f + Mathf.Sin(t * 1.3f + 1.1f) * 0.06f) * flyF;
                Vector3 neck = new Vector3(0f, minY + 0.62f * hgt, minZ + 0.55f * len);
                Quaternion qh = Quaternion.Euler(0f, hy * Mathf.Rad2Deg, 0f) * Quaternion.Euler(hp * Mathf.Rad2Deg, 0f, 0f);
                Quaternion qr = Quaternion.Euler(fp, 0f, 0f);
                Quaternion rr = body.localRotation * (qr * qh) * Quaternion.Inverse(body.localRotation);
                for (int i = 0; i < eyes.Length; i++)
                {
                    if (eyes[i] == null) continue;
                    Vector3 pm = bmi.MultiplyPoint3x4(eyeBase[i] + bob);
                    pm = neck + qh * (pm - neck);
                    eyes[i].localPosition = bm.MultiplyPoint3x4(c + qr * (pm - c));
                    eyes[i].localRotation = rr * eyeBaseRot[i];
                }
            }
            lastAmp = amp;
        }

        void LateUpdate()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float worldLen = Mathf.Max(0.05f, len * transform.lossyScale.z);
            float v = (transform.position - lastPos).magnitude / dt;
            lastPos = transform.position;
            speedSm = Mathf.Lerp(speedSm, Mathf.Clamp01(v / (worldLen * 2.5f)), 1f - Mathf.Exp(-dt * 4f));
            bool grabbed = owner != null && owner.grabbed && !owner.dead;
            bool dead = owner != null && owner.dead;
            gripNow = owner != null && owner.Gripped; // 부리에 물려 있음 (시체 포함)
            bool flopping = owner != null && owner.Flopping; // 땅 위에서 파닥: 물렸을 때보다 더 세게 꼬리를 침
            grabBlend = Mathf.MoveTowards(grabBlend, flopping ? 1.6f : (grabbed ? grabStruggle : 0f), dt * 6f); // 물리면 버둥대지 않고 힘이 빠짐
            deadBlend = Mathf.MoveTowards(deadBlend, dead ? 0f : 1f, dt * 1.5f);

            // 안 보이거나 멀면 계산 생략 (GPU 셰이더라 원래 가볍지만 눈/값 갱신도 아낌)
            var cam = Camera.main;
            UpdateLod(cam);
            bool far = cam != null && (cam.transform.position - transform.position).sqrMagnitude > cullDistance * cullDistance;
            if (far || !mr.isVisible)
            {
                if (lastAmp != 0f && far) Apply(0f);
                return;
            }

            SimSpine(dt, grabbed, dead);
            deadPose = 0f;
            if (rig == RigGroup.Bird)
            {
                // 나는 중인지 (땅·수면에서 충분히 떠 있고, 물리거나 죽지 않음)
                bool flying = false;
                bool attacking = owner != null && owner.Attacking && !dead && !grabbed; // 때릴 때는 원래 모션 그대로
                if (!dead && !grabbed && !attacking && owner != null && owner.data != null && owner.data.habitat == Habitat.Sky)
                {
                    float g = Spawner.I != null ? Spawner.I.GroundY(transform.position) : -100f;
                    float above = transform.position.y - Mathf.Max(g, Sea.Level);
                    flying = above > flyHeightBodies * worldLen;
                }
                flyBlend = Mathf.MoveTowards(flyBlend, flying ? 1f : 0f, dt * (attacking ? 6f : 2f)); // 공격하면 바로 원래 자세로
                // 날개 접기: 날 때만 펴고, 죽음·물림·땅에서는 접음 → T자 자세가 절대 안 나옴
                float foldWant = dead ? 1f : grabbed ? 0.75f : attacking ? 0f : 0.9f;
                foldWant = Mathf.Lerp(foldWant, 0f, flyBlend);
                wingFold = Mathf.MoveTowards(wingFold, foldWant, dt * 2.5f);
                deadPose = wingFold;
            }
            UpdateLook(dt, dead);
            carry = Mathf.MoveTowards(carry, owner != null && owner.Carrying ? 1f : 0f, dt * 4f);

            // 걷기(관절 다리): 이동 속도에 맞춰 다리를 휘두름. 물리면 허우적
            bool walker = rig == RigGroup.Crustacean || rig == RigGroup.Quadruped || rig == RigGroup.Turtle;
            walkAmp = walker ? deadBlend * Mathf.Max(Mathf.Clamp01(speedSm * 1.6f), grabBlend) : 0f;
            walkT += dt * (3f + 9f * speedSm + grabBlend * 10f);
            hopAir = 0f;

            // 관성 출렁임 (육지 생물만, 아주 살짝)
            bool landish = walker || rig == RigGroup.Frog;
            if (landish && inertiaWobble > 0f && !grabbed && !dead)
            {
                Vector3 vel = (transform.position - lastPosW) / dt; lastPosW = transform.position;
                Vector3 acc = (vel - lastVel) / dt; lastVel = vel;
                Vector3 la = transform.parent != null ? transform.parent.InverseTransformDirection(acc) : acc;
                Vector2 target = new Vector2(Mathf.Clamp(-la.z * 0.6f, -7f, 7f), Mathf.Clamp(la.x * 0.6f, -7f, 7f)) * inertiaWobble;
                tiltVel += ((target - tilt) * 70f - tiltVel * 5f) * dt; // 살짝 더 통통 튀게 (쫀득)
                tilt += tiltVel * dt;
                // 서서 걷는 동물(수달): 땅에서 걸을 때 몸 전체를 좌우로 뒤뚱 (디딘 발 쪽으로 기움)
                float roll = 0f, yaw = 0f;
                if (rig == RigGroup.Quadruped && tall && !Creature.InWater(transform.position))
                {
                    roll = -Mathf.Cos(walkT) * 13f * walkAmp;
                    yaw = Mathf.Sin(walkT) * 6f * walkAmp;
                }
                transform.localRotation = baseRot * Quaternion.Euler(tilt.x, yaw, tilt.y + roll);
            }
            else if (landish) { tilt = Vector2.zero; tiltVel = Vector2.zero; lastVel = Vector3.zero; lastPosW = transform.position; transform.localRotation = baseRot; }

            // 수달 수영: 깊은 바다에 들어가면 몸을 앞으로 눕혀 엎드려 헤엄 (다리는 걷기 동작으로 물장구)
            swimBlend = Mathf.MoveTowards(swimBlend, owner != null && owner.Swimming && !dead && !grabbed ? 1f : 0f, dt * 3f);
            if (landish && swimBlend > 0.001f) transform.localRotation = transform.localRotation * Quaternion.Euler(66f * Mathf.SmoothStep(0f, 1f, swimBlend), 0f, 0f); // 머리를 들고 헤엄

            // 개구리: 땅에서는 점프할 때만 다리를 쭉 펴고 몸을 늘림 (물렸을 땐 버둥)
            if (rig == RigGroup.Frog && grabBlend < 0.01f && !dead)
            {
                float hp = owner != null ? owner.HopPhase : -1f;
                float air = hp >= 0f ? Mathf.Sin(Mathf.Clamp01(hp) * Mathf.PI) : 0f;
                hopAir = air * deadBlend;
                t = Mathf.PI * 0.5f / 7f; // 다리 편 자세
                Apply(amplitude * deadBlend * 1.8f * air);
                body.localPosition = bodyBasePos;
                body.localScale = new Vector3(bodyBaseScale.x * (1f - air * 0.06f), bodyBaseScale.y * (1f + air * 0.12f), bodyBaseScale.z * (1f + air * 0.1f));
                return;
            }

            float freq = frequency * (1f + speedSm * 1.2f + grabBlend * 2.2f);
            float amp = amplitude * deadBlend * (0.55f + speedSm * 0.6f + grabBlend * 1.1f);
            if (grabbed && !flopping) amp *= grabStruggle; // 물려 있으면 꼬리·지느러미 젓기도 거의 멈춤
            // 새: 멀리서 속도를 받아 날 때는 날개를 쭉 편 채 활공, 다가오거나 오르내릴 때만 날갯짓
            if (rig == RigGroup.Bird && !dead && grabBlend < 0.01f && owner != null && owner.data != null && owner.data.habitat == Habitat.Sky)
            {
                Vector3 bp = transform.position;
                Vector3 bv = birdInit ? (bp - prevBirdPos) / dt : Vector3.zero;
                prevBirdPos = bp;
                var pl = GameManager.I != null ? GameManager.I.player : null;
                float dist = pl != null ? Vector3.Distance(bp, pl.transform.position) : 999f;
                float dd = birdInit ? (dist - prevBirdDist) / dt : 0f;
                prevBirdDist = dist;
                birdInit = true;
                float k = 1f - Mathf.Exp(-dt * 3f);
                birdVy = Mathf.Lerp(birdVy, bv.y, k);
                birdDd = Mathf.Lerp(birdDd, dd, k);
                float hs = new Vector2(bv.x, bv.z).magnitude;
                bool flap = Mathf.Abs(birdVy) > flapClimbSpeed
                            || (birdDd < -flapApproachSpeed && dist < flapApproachRange)
                            || dist < flapCloseRange
                            || owner.Attacking
                            || hs < glideMinSpeed;
                flapBlend = Mathf.MoveTowards(flapBlend, flap ? 1f : 0f, dt * (flap ? 3f : 1.2f));
                amp *= flapBlend;
                freq *= Mathf.Lerp(0.6f, 1f, flapBlend);
            }
            t += dt * freq;
            // 시체: 관절 동작(발 굴리기·꼬리 젓기)은 없고, 중력·관성으로만 축 늘어짐
            if (dead) { amp = 0f; walkAmp = 0f; deadFlop = 0f; }
            SimLimp(dt, dead, grabbed);
            // 불에 구우면 서서히 어두운 갈색으로
            bool wantCook = owner != null && owner.cooked;
            if (!cookInit) { cookInit = true; if (wantCook) cook = 1f; } // 처음부터 구워진 채로 나온 것(토한 구운 생물)은 바로 어두운 색
            cook = Mathf.MoveTowards(cook, wantCook ? 1f : 0f, dt * 1.5f);
            // 독수리 쪼기: 공격 중이면 목을 쭉 내밀어 콕콕 (빠르게 찌르고 천천히 돌아옴), 몸도 앞으로 숙임
            if (rig == RigGroup.Bird)
            {
                bool atk = owner != null && owner.Attacking && !dead && !grabbed;
                // 데미지를 줄 때마다 딱 한 번 쪼기 (빠르게 찌르고 천천히 빼기)
                int pc = owner != null ? owner.PeckCount : 0;
                if (pc != lastPeck) { lastPeck = pc; if (!dead && !grabbed) peckT = 0f; }
                if (peckT < 1f) { peckT += dt / 0.45f; float ph = Mathf.Clamp01(peckT); peck = ph < 0.3f ? Mathf.SmoothStep(0f, 1f, ph / 0.3f) : Mathf.SmoothStep(1f, 0f, (ph - 0.3f) / 0.7f); }
                else peck = 0f;
                transform.localRotation = baseRot * Quaternion.Euler(peck * 18f, 0f, 0f);
            }
            Apply(amp);

            if (rig == RigGroup.Frog) { body.localPosition = bodyBasePos; body.localScale = bodyBaseScale; }
        }

        // ---------- 목 돌려 바라보기 ----------
        Vector3 NeckPivot { get { return new Vector3(Mathf.Lerp(minX, maxX, neckPivot01.x), Mathf.Lerp(minY, maxY, neckPivot01.y), Mathf.Lerp(minZ, maxZ, neckPivot01.z)); } }

        void UpdateLook(float dt, bool dead)
        {
            float ty = 0f, tp = 0f;
            var pl = GameManager.I != null ? GameManager.I.player : null;
            if (lookAtPlayer && !dead && pl != null)
            {
                Vector3 head = pl.transform.position + Vector3.up * (1.5f * pl.size);
                Vector3 l = transform.InverseTransformPoint(head) - NeckPivot;
                ty = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, -maxYaw, maxYaw) * Mathf.Deg2Rad;
                tp = Mathf.Clamp(Mathf.Atan2(l.y, new Vector2(l.x, l.z).magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch) * Mathf.Deg2Rad;
            }
            float k = 1f - Mathf.Exp(-dt * 6f);
            lookYaw = Mathf.Lerp(lookYaw, ty, k);
            lookPitch = Mathf.Lerp(lookPitch, tp, k);
        }

        Vector3 HeadLookOff(Vector3 p)
        {
            if (!lookAtPlayer) return Vector3.zero;
            Vector3 n = NeckPivot;
            float w = Mathf.Clamp01((p.y - (n.y - 0.03f * hgt)) / (0.1f * hgt)) * Mathf.Clamp01(1f - Mathf.Abs(p.x) / (wid * headWidth));
            if (w <= 0f) return Vector3.zero;
            Vector3 q = p - n;
            float cy = Mathf.Cos(lookYaw), sy = Mathf.Sin(lookYaw);
            q = new Vector3(q.x * cy + q.z * sy, q.y, -q.x * sy + q.z * cy);
            float cp = Mathf.Cos(lookPitch), sp = Mathf.Sin(lookPitch);
            q = new Vector3(q.x, q.y * cp + q.z * sp, -q.y * sp + q.z * cp);
            return (n + q - p) * w;
        }

        // ---------- 래그돌 척추 (꼬리 0 ~ 머리 4, 가운데 마디가 몸 중심에 고정) ----------
        Vector3 Rest(int i) { return new Vector3(0f, (minY + maxY) * 0.5f, Mathf.Lerp(minZ, maxZ, i / (SN - 1f))); }

        Vector3 SpineAt(float z)
        {
            float f = Mathf.Clamp01((z - minZ) / len) * (SN - 1);
            int i = Mathf.Min((int)f, SN - 2);
            return Vector3.Lerp(sOff[i], sOff[i + 1], f - i);
        }

        void SimSpine(float dt, bool grabbed, bool dead)
        {
            float rd = dead ? deadRagdoll : grabbed ? grabLimp : ragdoll; // 살아 있을 땐 보통 0 (안 찌그러짐), 물리면·죽으면 축 늘어짐
            if (rd <= 0f) { for (int i = 0; i < SN; i++) sOff[i] = Vector4.zero; sInit = false; return; }
            float segW = len / (SN - 1) * transform.lossyScale.z;
            int mid = SN / 2;
            if (!sInit || (transform.TransformPoint(Rest(mid)) - sPos[mid]).sqrMagnitude > segW * segW * 16f)
            {
                if (sPos == null) { sPos = new Vector3[SN]; sPrev = new Vector3[SN]; }
                for (int i = 0; i < SN; i++) { sPos[i] = transform.TransformPoint(Rest(i)); sPrev[i] = Vector3.zero; }
                sInit = true;
            }
            bool water = Creature.InWater(transform.position) && transform.position.y < Sea.Level;
            // 상태별 단단함 (스프링): 물려 있으면 흐물흐물, 물속은 단단, 죽어서 누워 있으면 아주 단단. 몸이 클수록 더 처짐
            float worldLen = Mathf.Max(0.05f, len * transform.lossyScale.z);
            float kb = gripNow ? 110f / grabFloppy : (grabbed || dead) ? 110f : (water ? 500f : 350f); // 죽으면 축 늘어짐, 물려 있으면 더 흐물흐물
            float K = kb / worldLen / Mathf.Max(0.05f, rd);
            float D = Mathf.Sqrt(K) * 0.9f; // 살짝 출렁이며 멈춤
            Vector3 g = (water && !grabbed) ? Vector3.zero : Physics.gravity;
            float h = Mathf.Min(dt, 1f / 30f);
            int pin = gripNow ? GripIndex() : mid; // 물려 있으면 부리가 문 곳이 고정되고 나머지가 늘어짐
            for (int i = 0; i < SN; i++)
            {
                Vector3 target = transform.TransformPoint(Rest(i));
                if (i == pin) { sPos[i] = target; sPrev[i] = Vector3.zero; continue; }
                Vector3 vel = sPrev[i]; // sPrev 를 속도로 사용
                vel += (g + (target - sPos[i]) * K - vel * D) * h;
                sPos[i] += vel * h;
                sPrev[i] = vel;
            }
            for (int it = 0; it < 2; it++)
            {
                for (int i = pin + 1; i < SN; i++) { Vector3 d = sPos[i] - sPos[i - 1]; if (d.sqrMagnitude > 1e-8f) sPos[i] = sPos[i - 1] + d.normalized * segW; }
                for (int i = pin - 1; i >= 0; i--) { Vector3 d = sPos[i] - sPos[i + 1]; if (d.sqrMagnitude > 1e-8f) sPos[i] = sPos[i + 1] + d.normalized * segW; }
            }
            // 시체: 늘어진 몸이 땅속으로 파고들지 않게
            if (dead && !grabbed && Spawner.I != null)
                for (int i = 0; i < SN; i++)
                {
                    float gy = Spawner.I.GroundY(sPos[i]);
                    if (gy > -50f && sPos[i].y < gy + 0.02f) { sPos[i].y = gy + 0.02f; sPrev[i] = Vector3.zero; }
                }
            for (int i = 0; i < SN; i++)
            {
                Vector3 off = transform.InverseTransformPoint(sPos[i]) - Rest(i);
                sOff[i] = Vector3.ClampMagnitude(off, (gripNow ? 0.18f * grabFloppy : 0.18f) * len);
            }
            // 물린 곳은 늘어져도 부리에서 안 떨어지게: 문 지점의 처짐만큼 몸 전체를 되돌림
            if (gripNow)
            {
                Vector3 g0 = SpineAt(GripZ());
                for (int i = 0; i < SN; i++) sOff[i] -= (Vector4)g0;
            }
        }

        // 0 = 머리, 1 = 꼬리
        float Tail(float z) { return Mathf.Clamp01((maxZ - z) / len); }

        Vector3 Offset(Vector3 p, float amp)
        {
            const float TAU = Mathf.PI * 2f;
            switch (rig)
            {
                case RigGroup.StandardFish:
                {
                    float k = Tail(p.z);
                    float w = Mathf.Pow(k, 1.6f);
                    float fph = t * 7f - k * TAU * 0.8f;
                    return new Vector3((Mathf.Sin(fph) + 0.3f * Mathf.Sin(2f * fph + 0.6f) * k) * w * 0.075f * len * amp, 0f, 0f);
                }
                case RigGroup.Eel:
                {
                    float k = Tail(p.z);
                    float w = 0.25f + 0.75f * k;
                    return new Vector3(Mathf.Sin(t * 5f - k * TAU * 1.4f) * w * 0.07f * len * amp, 0f, 0f);
                }
                case RigGroup.Whale:
                {
                    float k = Tail(p.z);
                    float w = Mathf.Pow(k, 2f);
                    return new Vector3(0f, Mathf.Sin(t * 3.5f - k * TAU * 0.6f) * w * 0.09f * len * amp, 0f);
                }
                case RigGroup.Flat:
                {
                    float side = Mathf.Abs(p.x) / (wid * 0.5f);
                    float w = Mathf.Pow(Mathf.Clamp01(side), 1.5f);
                    float k = Tail(p.z);
                    float tail = Mathf.Pow(Mathf.Clamp01((k - 0.6f) / 0.4f), 2f);
                    return new Vector3(Mathf.Sin(t * 4f - k * 4f) * tail * 0.05f * len * amp,
                                       Mathf.Sin(t * 4f - k * 3f) * w * 0.12f * wid * amp, 0f);
                }
                case RigGroup.Cephalopod:
                {
                    if (elongated)
                    {
                        // 오징어: 머리 쪽(+Z) 다리가 흐느적, 몸통은 살짝 출렁
                        float k = Mathf.Clamp01((p.z - (maxZ - 0.35f * len)) / (0.35f * len));
                        float ang = Mathf.Atan2(p.y, p.x);
                        float mantle = Mathf.Sin(t * 3f) * 0.02f * (1f - k);
                        return new Vector3(Mathf.Sin(t * 5f + ang * 3f - k * 5f) * k * 0.06f * len * amp + p.x * mantle,
                                           Mathf.Cos(t * 5f + ang * 3f - k * 5f) * k * 0.06f * len * amp + p.y * mantle, 0f);
                    }
                    else
                    {
                        // 문어: 아래쪽 다리들이 바깥으로 갈수록 크게 물결
                        float low = Mathf.Clamp01((minY + hgt * 0.55f - p.y) / (hgt * 0.55f));
                        float r = new Vector2(p.x, p.z).magnitude / (Mathf.Max(wid, len) * 0.5f);
                        float w = low * Mathf.Clamp01(r);
                        float ang = Mathf.Atan2(p.z, p.x);
                        float s = Mathf.Sin(t * 3.5f + ang * 4f - r * 6f);
                        return new Vector3(-Mathf.Sin(ang) * s * w * 0.05f * wid * amp,
                                           Mathf.Cos(t * 3.5f + ang * 4f - r * 6f) * w * 0.05f * hgt * amp,
                                           Mathf.Cos(ang) * s * w * 0.05f * wid * amp);
                    }
                }
                case RigGroup.Crustacean:
                {
                    // 다리: 몸 아래·바깥쪽, 좌우·앞뒤로 엇갈려 위아래
                    float low = Mathf.Clamp01((minY + hgt * 0.5f - p.y) / (hgt * 0.5f));
                    float side = Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.15f) / (wid * 0.35f));
                    float ph = (p.x > 0 ? 0f : Mathf.PI) + p.z / len * 6f;
                    float leg = low * side * Mathf.Max(0f, Mathf.Sin(t * 9f + ph)) * 0.06f * hgt * amp;
                    // 집게(앞쪽): 살짝 벌렸다 오므림
                    float front = Mathf.Clamp01((p.z - (maxZ - 0.3f * len)) / (0.3f * len));
                    float clawSide = Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.22f) / (wid * 0.15f)) * Mathf.Clamp01((minY + hgt * 0.75f - p.y) / (hgt * 0.2f));
                    float claw = Mathf.Sin(t * 4f) * front * clawSide * 0.06f * len * amp;
                    return new Vector3(Mathf.Sign(p.x) * claw, leg, 0f);
                }
                case RigGroup.Quadruped:
                {
                    if (tall)
                    {
                        // 서 있는 동물(수달): 몸 좌우로 뒤뚱
                        float up = Mathf.Clamp01((p.y - minY) / hgt);
                        return new Vector3(-Mathf.Cos(walkT) * up * 0.05f * hgt * Mathf.Max(amp * 0.3f, walkAmp), Mathf.Abs(Mathf.Sin(walkT)) * 0.045f * hgt * walkAmp, 0f);
                    }
                    else
                    {
                        // 악어 등: 몸통 S자 + 다리 들썩
                        float k = Tail(p.z);
                        float low = Mathf.Clamp01((minY + hgt * 0.45f - p.y) / (hgt * 0.45f));
                        float side = Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.2f) / (wid * 0.3f));
                        float ph = (p.x > 0 ? 0f : Mathf.PI) + (p.z > (minZ + maxZ) * 0.5f ? 0f : Mathf.PI);
                        return new Vector3(Mathf.Sin(t * 5f - k * TAU * 0.9f) * (0.2f + 0.8f * k) * 0.035f * len * amp,
                                           low * side * Mathf.Max(0f, Mathf.Sin(t * 8f + ph)) * 0.05f * hgt * amp, 0f);
                    }
                }
                case RigGroup.Turtle:
                {
                    // 지느러미발 노 젓기 + 머리 까딱
                    float side = Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.3f) / (wid * 0.2f));
                    float ph = (p.x > 0 ? 0f : Mathf.PI) + (p.z > (minZ + maxZ) * 0.5f ? 0f : Mathf.PI);
                    float head = Mathf.Clamp01((p.z - (maxZ - 0.2f * len)) / (0.2f * len));
                    return new Vector3(0f, side * Mathf.Sin(t * 5f + ph) * 0.05f * hgt * amp + head * Mathf.Sin(t * 2.5f) * 0.04f * hgt * amp,
                                       side * Mathf.Cos(t * 5f + ph) * 0.04f * len * amp);
                }
                case RigGroup.Frog:
                {
                    // 뒷다리(뒤·아래쪽) 접었다 폈다
                    float back = Mathf.Clamp01((minZ + 0.45f * len - p.z) / (0.45f * len));
                    float low = Mathf.Clamp01((minY + hgt * 0.5f - p.y) / (hgt * 0.5f));
                    float kick = Mathf.Max(0f, Mathf.Sin(t * 7f)) * back * low;
                    return new Vector3(0f, 0f, -kick * 0.08f * len * amp);
                }
                case RigGroup.Bird:
                {
                    // 날개(바깥쪽) 위아래 퍼덕
                    float glide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.3f, 0.5f, Mathf.Sin(t * 0.45f)));
                    float fa = amp * Mathf.Lerp(0.15f, 1f, glide);
                    float s = Mathf.Clamp01((Mathf.Abs(p.x) - wid * 0.08f) / (wid * 0.42f));
                    return new Vector3(0f, -Mathf.Sin(t * 6f) * 0.03f * hgt * fa * (1f - s), 0f);
                }
            }
            return Vector3.zero;
        }
    }
}
