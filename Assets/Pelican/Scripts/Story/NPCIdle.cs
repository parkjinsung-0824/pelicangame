using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pelican
{
    /// 사람 NPC 대기 동작 (애니메이션 파일 없이 뼈를 직접 살짝 돌림)
    /// 숨쉬기(가슴·어깨 들썩) + 고개 천천히 두리번 + A자세 팔을 몸쪽으로 내림 + 말할 때 입 움찔
    /// seat(앉는 자리)가 있고 그 근처에 있으면 바위에 걸터앉은 자세 (인어)
    /// 플레이하지 않을 때도 씬·게임 화면에 자세가 보임 (인스펙터 값을 바꾸면 바로 반영). 화면에 그릴 때만 잠깐 자세를 잡고 그린 뒤 원래대로 돌려놔서 씬 파일에는 원래 자세가 저장됨
    [ExecuteAlways]
    public class NPCIdle : MonoBehaviour
    {
        [Tooltip("A자세 팔을 몸쪽으로 내리는 각도")] public float armDown = 25f;
        [Tooltip("숨쉬기 한 번 걸리는 시간(초)")] public float breathPeriod = 3.6f;
        [Tooltip("숨쉬기 세기(도)")] public float breathAngle = 2f;
        [Tooltip("고개 두리번 세기(도)")] public float headSway = 5f;
        [Tooltip("말할 때 입(턱)이 움찔하는 최대 각도(도)")] public float jawTalk = 4f;
        [Tooltip("입 움찔 속도")] public float jawSpeed = 14f;

        [Header("앉기 (꼬리 있는 인어용)")]
        [Tooltip("앉는 자리 (바위 위 엉덩이 닿는 곳). 게임에선 씬의 인어 자리 > 앉는 자리 가 자동으로 들어감")] public Transform seat;
        [Tooltip("앉는 자리에서 이 거리(m, 크기 1 기준) 안이면 앉음")] public float seatRange = 0.8f;
        [Tooltip("꼬리 첫 마디를 앞으로 드는 각도")] public float sitTail1 = 75f;
        [Tooltip("꼬리를 옆으로 돌리는 각도")] public float sitTailSide = 20f;
        [Tooltip("꼬리 가운데를 아래로 꺾는 각도")] public float sitTail2 = 60f;
        [Tooltip("꼬리 끝을 꺾는 각도")] public float sitTail3 = 25f;
        [Tooltip("꼬리지느러미를 앞으로 튕기는 각도")] public float sitFin = 30f;

        [Header("사람 앉기 (다리 있는 NPC: 그루터기·의자 등)")]
        [Tooltip("허벅지를 앞으로 드는 각도")] public float sitThigh = 80f;
        [Tooltip("무릎을 굽히는 각도")] public float sitKnee = 80f;
        [Tooltip("엉덩이를 앉는 자리보다 얼마나 위에 둘지 (크기 1 기준 m)")] public float sitSeatLift = 0.06f;
        [Tooltip("앉았을 때 팔을 앞으로 내미는 각도 (손을 무릎 위에)")] public float sitArmForward = 30f;
        [Tooltip("앉았을 때 팔꿈치 굽히는 각도")] public float sitForearm = -35f;

        [Header("쪼그려 앉기 (바닥에, 무릎을 세우고 팔을 무릎 위에)")]
        [Tooltip("켜면 바닥에 쪼그려 앉음 (앉는 자리 없이)")] public bool squat;
        [Tooltip("엉덩이 높이 (크기 1 기준 m)")] public float squatHipHeight = 0.2f;
        [Tooltip("발을 엉덩이보다 앞에 두는 거리 (크기 1 기준 m)")] public float squatFootForward = 0.12f;
        [Tooltip("상체를 앞으로 숙이는 각도")] public float squatLean = 22f;
        [Tooltip("팔을 앞으로 드는 각도 (손이 무릎 위로)")] public float squatArmForward = 55f;
        [Tooltip("팔을 몸쪽으로 모으는 각도")] public float squatArmIn = 10f;
        [Tooltip("팔꿈치 굽히는 각도")] public float squatForearm = -55f;
        float squatBlend;
        float legA = -1f, legB, ankleH; // 허벅지·정강이 길이, 발목 높이 (크기 1 기준, 처음 자세에서 잼)

        [Header("라디오 들고 리듬 타기 (어깨에 라디오)")]
        [Tooltip("켜면 오른손으로 라디오를 어깨에 메고 리듬을 탐")] public bool boombox;
        [Tooltip("들고 있는 라디오 (오른손에 붙음)")] public Transform carried;
        [Tooltip("라디오 위치: 오른손에서 몸 기준으로 얼마나 떨어뜨릴지 (크기 1 기준 m, x 오른쪽 y 위 z 앞)")] public Vector3 carriedOffset = new Vector3(0f, -0.22f, 0f);
        [Tooltip("라디오 방향 (몸 기준 회전)")] public Vector3 carriedEuler = Vector3.zero;
        [Tooltip("박자 (분당)")] public float bpm = 96f;
        [Tooltip("오른팔을 드는 각도")] public float bbArmRaise = 115f;
        [Tooltip("오른팔을 앞뒤로 (음수 = 뒤로)")] public float bbArmForward = 0f;
        [Tooltip("오른 팔꿈치 앞뒤 굽힘")] public float bbForearm = 0f;
        [Tooltip("오른 팔꿈치를 위로 꺾는 각도 (손이 머리 옆 위로)")] public float bbForearmUp = 100f;
        [Tooltip("왼팔: 허리에 손 (팔을 옆으로 벌리는 각도)")] public float bbHipArmOut = 20f;
        [Tooltip("왼 팔꿈치 앞뒤 굽힘")] public float bbHipForearm = 0f;
        [Tooltip("왼 팔꿈치를 안쪽으로 꺾는 각도 (손을 허리에)")] public float bbHipForearmIn = 90f;
        [Tooltip("고개 까딱 세기")] public float bbNod = 9f;
        [Tooltip("몸 좌우 흔들기 세기")] public float bbSway = 4f;
        [Tooltip("무릎 튕기기 세기 (무릎 굽힘 각도)")] public float bbBounce = 10f;

        [Header("손목")]
        [Tooltip("오른 손목 각도 (X 앞뒤로 꺾기, Y 비틀기, Z 옆으로 꺾기)")] public Vector3 rightWrist;
        [Tooltip("켜면 오른 손목을 돌릴 때 들고 있는 라디오도 같이 돌아감")] public bool carriedFollowWrist = true;
        [Tooltip("오른손 비틀기 (0 = 원래 모양, 180 = 손바닥·손등 뒤집음). 라디오는 안 따라 돎")] public float rightHandTwist = 0f;
        [Tooltip("왼 손목 각도 (X 앞뒤로 꺾기, Y 비틀기, Z 옆으로 꺾기)")] public Vector3 leftWrist;

        [Header("쳐다보기")]
        [Tooltip("켜면 고개가 펠리컨을 계속 따라봄")] public bool lookAtPlayer;
        [Tooltip("고개를 좌우로 돌리는 최대 각도")] public float lookMaxYaw = 75f;
        [Tooltip("고개를 위아래로 숙이는 최대 각도")] public float lookMaxPitch = 30f;
        [Tooltip("이 거리(m) 안에 있을 때만 쳐다봄")] public float lookRange = 25f;
        [Tooltip("고개 따라가는 빠르기")] public float lookSpeed = 5f;

        [Header("꼬리 파닥 (인어: 땅에서 움직이거나 싸울 때 물고기처럼)")]
        [Tooltip("꼬리 끝이 좌우로 파닥이는 최대 각도")] public float tailFlap = 35f;
        [Tooltip("파닥 속도")] public float tailFlapSpeed = 10f;
        [Tooltip("앉아 있을 때 꼬리 끝 살랑 각도")] public float tailIdleSway = 5f;
        [Tooltip("옆으로 누워 파닥일 때 상체(허리·가슴·목)를 위아래로 꺾는 각도")] public float flopBodyBend = 25f;
        [Tooltip("옆으로 누워 파닥일 때 꼬리를 위아래로 꺾는 각도")] public float flopTailBend = 45f;
        [Tooltip("옆으로 누워 파닥일 때 꺾는 속도 배수")] public float flopBendSpeed = 1.6f;
        [Tooltip("파닥일 때 팔·고개가 덜렁이는 정도")] public float flopJiggle = 1f;
        [Tooltip("땅에서 파닥일 때 엎드려 눕기 (고래처럼 꼬리를 위아래로)")] public bool lieWhenFlopping = true;
        [Header("헤엄 (꼬리 달린 NPC: 싸울 때 물속)")]
        [Tooltip("꼬리 흔들림 대비 허리·가슴이 같이 휘는 비율 (S자 물결)")] public float swimBody = 0.35f;
        [Tooltip("헤엄칠 때 꼬리 흔들림 배수")] public float swimTailBoost = 1.25f;
        [Tooltip("헤엄칠 때 팔을 몸에 붙이는 각도")] public float swimArmTuck = 15f;
        /// 박치기 직전 몸을 감는 정도 (0~1, 두뇌가 정함)
        [System.NonSerialized] public float coil;
        [Tooltip("누웠을 때 엉덩이 높이 (크기 1 기준 m)")] public float lieHipHeight = 0.28f;
        [Tooltip("누웠을 때 가슴·고개를 드는 각도")] public float lieArch = 25f;

        class Bone { public Transform t; public Quaternion rest; public Vector3 axis, axis2, axisR, axisU, axisF; }
        Bone spine, chest, neck, head, lSh, rSh, lArm, rArm, lFore, rFore, jaw, tail1, tail2, tail3, fin, finTwist;
        Bone lThigh, rThigh, lShin, rShin; // 사람 다리
        Bone lHand, rHandB; // 손목
        float lookYaw, lookPitch, lookW; // 고개 쳐다보기 (부드럽게)
        float tuck; // 생선처럼 옆으로 누워 파닥일 때 팔을 몸에 붙이고 지느러미를 눕힘
        Transform hips; Vector3 hipsRest; Bone hipsB;
        float lieBlend;
        /// 지금 엎드려 있는 정도 (0~1)
        public float Lying { get { return lieBlend; } }
        float jawOpen, sitBlend, flapBlend, flapT;
        Vector3 lastPos, lastVel; bool posInit;
        float jigA, jigAv, jigH, jigHv; // 팔·고개 덜렁임 (스프링)
        float t0;
        [System.NonSerialized] bool ready;
        Creature owner; // 싸우는 NPC(선원·인어·상인)는 죽으면 동작 멈춤

        Transform Find(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            // 믹사모 뼈대 (해적 선원): 이름이 달라서 같은 뼈로 바꿔 찾음
            string m;
            if (MixamoNames.TryGetValue(n, out m))
                foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "mixamorig:" + m) return t;
            return null;
        }
        static readonly Dictionary<string, string> MixamoNames = new Dictionary<string, string>
        {
            { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Spine2" }, { "Neck", "Neck" }, { "Head", "Head" }, { "Jaw_end", "HeadTop_End" },
            { "LeftShoulder", "LeftShoulder" }, { "LeftUpperArm", "LeftArm" }, { "LeftLowerArm", "LeftForeArm" }, { "LeftHand", "LeftHand" }, { "LeftHand_end", "LeftHandIndex1" },
            { "RightShoulder", "RightShoulder" }, { "RightUpperArm", "RightArm" }, { "RightLowerArm", "RightForeArm" }, { "RightHand", "RightHand" }, { "RightHand_end", "RightHandIndex1" },
            { "LeftUpperLeg", "LeftUpLeg" }, { "LeftLowerLeg", "LeftLeg" }, { "LeftFoot", "LeftFoot" }, { "RightUpperLeg", "RightUpLeg" }, { "RightLowerLeg", "RightLeg" }, { "RightFoot", "RightFoot" },
        };

        /// 몸(이 오브젝트) 기준 축을 뼈 자신의 로컬 축으로 바꿔 둠 → 부모가 움직여도 같은 방향으로 돎
        Bone Make(string n, Vector3 axisRoot, Vector3 axisRoot2)
        {
            var t = Find(n); if (t == null) return null;
            var b = new Bone { t = t, rest = t.localRotation };
            allBones.Add(b);
            var inv = Quaternion.Inverse(t.rotation) * transform.rotation;
            b.axis = (inv * axisRoot).normalized; b.axis2 = (inv * axisRoot2).normalized;
            b.axisR = (inv * Vector3.right).normalized; b.axisU = (inv * Vector3.up).normalized; b.axisF = (inv * Vector3.forward).normalized; // 몸 기준 세 축 (손목처럼 자유롭게 돌릴 때)
            return b;
        }
        Bone Make(string n, Vector3 axisRoot) { return Make(n, axisRoot, Vector3.up); }

        void Init()
        {
            if (ready) return;
            ready = true;
            Vector3 R = Vector3.right, U = Vector3.up;
            Vector3 F0 = Vector3.forward;
            spine = Make("Spine", R, F0); chest = Make("Chest", R, F0); neck = Make("Neck", R, F0); // 두 번째 축 = 옆으로 누웠을 때 위아래로 꺾기
            head = Make("Head", U, R); // 좌우(U) + 위아래(R)
            lHand = Make("LeftHand", R); rHandB = Make("RightHand", R);
            lThigh = Make("LeftUpperLeg", R); rThigh = Make("RightUpperLeg", R); lShin = Make("LeftLowerLeg", R); rShin = Make("RightLowerLeg", R);
            lSh = Make("LeftShoulder", Vector3.forward); rSh = Make("RightShoulder", Vector3.forward);
            lArm = ArmBone("LeftUpperArm", "LeftLowerArm"); rArm = ArmBone("RightUpperArm", "RightLowerArm");
            lFore = Make("LeftLowerArm", R, Vector3.forward); rFore = Make("RightLowerArm", R, Vector3.forward); // 앞뒤로 굽힘(R) + 옆으로 굽힘(앞 축)
            jaw = Make("Jaw", R);
            Vector3 F = Vector3.forward;
            tail1 = Make("Tail1", R, F); tail2 = Make("Tail2", R, F); tail3 = Make("Tail3", R, F); fin = Make("TailFin", R, F);
            finTwist = Make("TailFin", U); // 꼬리 길이 방향 축 (지느러미 비틀기)
            hips = Find("Hips"); if (hips != null) hipsRest = hips.localPosition;
            hipsB = Make("Hips", R);
            t0 = Random.value * 10f;
        }

        void Start()
        {
            if (!Application.isPlaying) return; // 편집 중엔 화면 그릴 때만 미리보기
            Init();
            owner = GetComponentInParent<Creature>();
        }

        // ---------- 편집 중 미리보기 ----------
        readonly List<Bone> allBones = new List<Bone>();
        bool previewPosed; Vector3 carriedPos; Quaternion carriedRot;

        void OnEnable()
        {
            if (Application.isPlaying) return;
            RenderPipelineManager.beginCameraRendering += BeginPreview;
            RenderPipelineManager.endCameraRendering += EndPreview;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginPreview;
            RenderPipelineManager.endCameraRendering -= EndPreview;
            if (!Application.isPlaying) RestorePreview();
        }

        void BeginPreview(ScriptableRenderContext ctx, Camera cam)
        {
            if (Application.isPlaying || previewPosed || this == null || !isActiveAndEnabled) return;
            if ((transform.root.gameObject.hideFlags & HideFlags.DontSave) != 0) return; // NPC 자리 미리보기용 복사본은 따로 처리
            ready = false; allBones.Clear(); Init(); // 매번 지금 뼈 상태를 기본 자세로 다시 읽음 → 씬에서 뼈를 직접 돌려도 그린 뒤 원래대로 되돌려지지 않음
            if (allBones.Count == 0) return;
            if (carried != null) { carriedPos = carried.position; carriedRot = carried.rotation; }
            previewPosed = true;
            sitBlend = NearSeat() ? 1f : 0f;
            squatBlend = squat ? 1f : 0f;
            flapBlend = 0f; lieBlend = 0f; tuck = 0f; lookW = 0f; jigA = jigH = 0f;
            Pose(0f, 0f);
            Carry();
        }

        void EndPreview(ScriptableRenderContext ctx, Camera cam) { if (!Application.isPlaying) RestorePreview(); }

        /// 그린 다음 원래 자세로 (씬 파일에 바뀐 자세가 저장되지 않게)
        void RestorePreview()
        {
            if (!previewPosed) return;
            previewPosed = false;
            foreach (var b in allBones) if (b.t != null) b.t.localRotation = b.rest;
            if (hips != null) hips.localPosition = hipsRest;
            if (carried != null) { carried.position = carriedPos; carried.rotation = carriedRot; if (!carried.gameObject.activeSelf) carried.gameObject.SetActive(true); }
        }

        /// 인스펙터에서 값을 바꾸면 화면을 다시 그림
        void OnValidate() { if (!Application.isPlaying) { legA = -1f; } }

        // 팔을 아래(몸쪽)로 내리는 회전축: 팔 방향 × 아래. 두 번째 축 = 앞뒤로 휘두르기
        Bone ArmBone(string n, string child)
        {
            var t = Find(n); var c = Find(child); if (t == null || c == null) return null;
            Vector3 dir = transform.InverseTransformDirection(c.position - t.position).normalized;
            Vector3 ax = Vector3.Cross(dir, Vector3.down).normalized;
            return Make(n, ax, Vector3.right);
        }

        static void Spring(ref float x, ref float v, float force, float dt)
        {
            const float k = 60f, c = 7f; // 탄성·감쇠
            v += (force - k * x - c * v) * dt; x += v * dt;
        }

        static void Rot(Bone b, float deg) { if (b != null) b.t.localRotation = b.rest * Quaternion.AngleAxis(deg, b.axis); }
        /// 몸 기준 X(앞뒤로 꺾기)·Y(비틀기)·Z(옆으로 꺾기) 로 돌림
        static void Rot3(Bone b, Vector3 deg) { if (b != null) b.t.localRotation = b.rest * Quaternion.AngleAxis(deg.y, b.axisU) * Quaternion.AngleAxis(deg.x, b.axisR) * Quaternion.AngleAxis(deg.z, b.axisF); }
        static void Rot2(Bone b, float deg, float deg2) { if (b != null) b.t.localRotation = b.rest * Quaternion.AngleAxis(deg, b.axis) * Quaternion.AngleAxis(deg2, b.axis2); }

        bool NearSeat()
        {
            if (seat == null) return false;
            Vector3 d = seat.position - transform.position; d.y = 0f;
            return d.magnitude < seatRange * Mathf.Max(0.01f, transform.lossyScale.x);
        }

        /// 지금 앉아 있는지 (앉아 있으면 몸을 돌리지 않음 → 바위와 자세가 어긋나지 않게)
        public bool Sitting { get { var mb = owner != null ? owner.brain as MermaidBrain : null; return seat != null && !(mb != null && mb.fighting) && (sitBlend > 0.01f || NearSeat()); } }

        /// 에디터 미리보기용: 앉은 자세를 한 번 적용 (NPCSpot 미리보기에서 부름)
        // ---------- 물렸을 때 축 늘어짐 ----------
        [Header("물렸을 때 (축 늘어짐)")]
        [Tooltip("물려서 흔들릴 때 팔·꼬리가 뒤로 끌리는 정도 (클수록 크게 휘청)")] public float limpDrag = 0.09f;
        [Tooltip("팔·꼬리가 아래로 처지는 세기 (0~1)")] [Range(0f, 1f)] public float limpDroop = 0.85f;
        float limpBlend;
        [Tooltip("켜면 몸 동작은 애니메이터(모션 파일)가 하고, 이 스크립트는 물렸을 때 축 늘어지는 것만 더함 (해적 선원)")] public bool animatorDriven;
        class Limp { public Transform t, child; public float w; public bool arm; public int chain; public Vector3 lastPos, vel; public bool init; public Vector3[] samples; public Transform[] sBone; public Vector3[] sLoc; }
        bool limbSamplesReady;
        [Tooltip("헤엄칠 때 팔이 아래로 처지는 세기 (물에 떠서 약하게)")] [Range(0f, 1f)] public float swimArmDroop = 0.25f;
        [Tooltip("헤엄칠 때 팔이 물살에 뒤로 끌리는 정도")] public float swimArmDrag = 0.25f;
        float lastSwimW;
        List<Limp> limbs;

        void BuildLimbs()
        {
            limbs = new List<Limp>();
            string[][] chains = {
                new[] { "LeftUpperArm", "LeftLowerArm", "LeftHand", "LeftHand_end" },
                new[] { "RightUpperArm", "RightLowerArm", "RightHand", "RightHand_end" },
                new[] { "Tail1", "Tail2", "Tail3", "TailFin", "TailFin_end" },
                new[] { "Neck", "Head", "Jaw_end" },
            };
            float[][] ws = { new[] { 0.75f, 0.6f, 0.45f }, new[] { 0.75f, 0.6f, 0.45f }, new[] { 0.45f, 0.55f, 0.6f, 0.5f }, new[] { 0.15f, 0.3f } };
            for (int c = 0; c < chains.Length; c++)
                for (int i = 0; i + 1 < chains[c].Length; i++)
                {
                    var t = Find(chains[c][i]); var ch = Find(chains[c][i + 1]);
                    if (t != null && ch != null) limbs.Add(new Limp { t = t, child = ch, w = ws[c][i], arm = c < 2, chain = c });
                }
        }

        /// 부리에 물렸을 때: 팔·꼬리·고개가 힘없이 아래로 처지고, 흔들면 뒤로 끌리며 휘청거림 (부모 뼈부터 차례로)
        Matrix4x4 dangleRootPrev; bool dangleRootInit; int dangleFrame = -10;
        void Dangle(float dt, float k, bool armsOnly, float droop, float drag)
        {
            if (limbs == null) BuildLimbs();
            float sc = Mathf.Max(0.01f, transform.lossyScale.x);
            // 인어: 팔·꼬리가 스스로 만든 움직임은 빼고, 몸이 휘둘린 만큼만 끌림 (서로 되먹임돼서 덜덜 떨지 않게 → 휘두르는 대로만 축 늘어져 따라옴)
            bool rootOnly = owner != null && owner.brain is MermaidBrain;
            // 인어: 부리에 물린 쪽(머리면 목·머리, 꼬리면 꼬리)은 부리에 붙들려 있으니 늘어뜨리지 않음 (물린 곳이 부리에서 안 벗어나게)
            var mbH = owner != null ? owner.brain as MermaidBrain : null;
            int heldChain = mbH == null || !owner.grabbed ? -1 : mbH.heldEnd == 1 ? 3 : mbH.heldEnd == 2 ? 2 : -1;
            if (heldChain < 0) limbSamplesReady = false; // 다음에 물리면 그때 자세로 다시
            else if (!limbSamplesReady) BuildLimbSamples();
            Matrix4x4 rootNow = transform.localToWorldMatrix, rootInvNow = transform.worldToLocalMatrix;
            if (!dangleRootInit || Time.frameCount - dangleFrame > 1) { dangleRootPrev = rootNow; dangleRootInit = true; } // 쉬다가 다시 시작하면 그때부터
            dangleFrame = Time.frameCount;
            foreach (var l in limbs)
            {
                if (l.t == null || l.child == null) continue;
                if (armsOnly && !l.arm) continue;
                if (l.chain == heldChain) continue;
                Vector3 tip = l.child.position;
                Vector3 joint = l.t.position; // 관절 위치 (부모 뼈까지 처진 뒤) 가 움직이는 속도로 끌림 계산
                if (!l.init) { l.lastPos = joint; l.vel = Vector3.zero; l.init = true; }
                Vector3 v;
                if (rootOnly) v = (joint - dangleRootPrev.MultiplyPoint3x4(rootInvNow.MultiplyPoint3x4(joint))) / Mathf.Max(dt, 1e-4f); // 몸에 붙은 점이 몸과 같이 움직인 속도
                else v = (joint - l.lastPos) / Mathf.Max(dt, 1e-4f);
                l.lastPos = joint;
                l.vel = Vector3.Lerp(l.vel, v, 1f - Mathf.Exp(-(rootOnly ? 8f : 12f) * dt));
                Vector3 dir = tip - joint; if (dir.sqrMagnitude < 1e-8f) continue;
                // 아래(중력)로 처지되, 움직이는 반대쪽으로 끌림 (흔들면 채찍처럼 휘청)
                Vector3 want = Vector3.down * droop - l.vel / sc * drag;
                if (want.sqrMagnitude < 1e-6f) continue;
                Quaternion d = Quaternion.FromToRotation(dir.normalized, want.normalized);
                l.t.rotation = Quaternion.Slerp(Quaternion.identity, d, l.w * k) * l.t.rotation;
                if (heldChain >= 0) KeepLimbAboveGround(l, sc); // 인어가 머리·꼬리를 물렸을 때: 늘어진 팔·꼬리가 땅을 뚫지 않고 땅 위에 얹힘
            }
            dangleRootPrev = rootNow;
        }

        /// 인어가 물려 있을 때, 몸이 부리 위치에 놓인 뒤(그 프레임 마지막)에 한 번 더: 늘어진 팔·꼬리가 땅을 안 뚫게
        public void ClampHeldLimbs()
        {
            if (limbs == null || !limbSamplesReady || limpBlend <= 0f) return;
            var mbH = owner != null ? owner.brain as MermaidBrain : null;
            int heldChain = mbH == null || !owner.grabbed ? -1 : mbH.heldEnd == 1 ? 3 : mbH.heldEnd == 2 ? 2 : -1;
            if (heldChain < 0) return;
            float sc = Mathf.Max(0.01f, transform.lossyScale.x);
            foreach (var l in limbs)
                if (l.t != null && l.child != null && l.chain != heldChain) KeepLimbAboveGround(l, sc);
        }

        /// 늘어진 팔·꼬리의 살(실제 모델 겉면 점들)이 땅속이면 관절을 중심으로 들어 올려 땅 위에 얹음 (머리 위 바위는 땅으로 안 봄)
        void KeepLimbAboveGround(Limp l, float sc)
        {
            var S = Spawner.I; if (S == null) return;
            if (l.sLoc == null || l.sLoc.Length == 0) return;
            float lift = owner != null ? owner.HangLiftNow : 0f; // 몸을 들어 올린 만큼은 빼고 (들어 올리지 않아도 되게)
            for (int it = 0; it < 4; it++)
            {
                Vector3 j = l.t.position;
                float worst = 0f; Vector3 wp = Vector3.zero;
                for (int i = 0; i < l.sLoc.Length; i++)
                {
                    Vector3 p = l.sBone[i].TransformPoint(l.sLoc[i]); // 이 뼈와 그 아래(손끝·지느러미까지) 살
                    float g = S.GroundBelow(p, Mathf.Max(j.y, p.y) + 0.3f * sc);
                    if (g < -50f) continue; // 바다
                    float pen = g + 0.03f * sc + lift - p.y;
                    if (pen > worst) { worst = pen; wp = p; }
                }
                if (worst <= 0f) return;
                Vector3 v = wp - j;
                Vector3 hor = new Vector3(v.x, 0f, v.z);
                if (hor.sqrMagnitude < 1e-4f * sc * sc) { hor = l.child.position - j; hor.y = 0f; } // 관절 바로 밑: 뼈 방향 쪽으로 눕힘
                if (hor.sqrMagnitude < 1e-8f) return;
                Vector3 axis = Vector3.Cross(hor, Vector3.up); // 이 축으로 돌리면 그 점이 위로 올라감
                float ang = Mathf.Atan2(worst, Mathf.Max(hor.magnitude, 0.05f * sc)) * Mathf.Rad2Deg + 0.5f;
                l.t.rotation = Quaternion.AngleAxis(Mathf.Min(ang, 60f), axis.normalized) * l.t.rotation;
            }
        }

        /// 물렸을 때 한 번: 팔·꼬리 뼈마다 그 뼈에 붙은 실제 모델 겉면 점들 (뼈 로컬) — 땅 검사용
        void BuildLimbSamples()
        {
            limbSamplesReady = true;
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || smr.sharedMesh == null) return;
            var bake = new Mesh();
            smr.BakeMesh(bake, true);
            var V = bake.vertices; var M = smr.transform.localToWorldMatrix; var all = smr.bones;
            var lists = new Dictionary<Transform, List<Vector3>>();
            foreach (var l in limbs) if (l.t != null && !lists.ContainsKey(l.t)) lists[l.t] = new List<Vector3>();
            int stride = Mathf.Max(1, V.Length / 8000);
            for (int k = 0; k < V.Length; k += stride)
            {
                Vector3 w = M.MultiplyPoint3x4(V[k]);
                Transform nb = null; float nd = float.MaxValue;
                for (int b = 0; b < all.Length; b++) { if (all[b] == null) continue; float d = (all[b].position - w).sqrMagnitude; if (d < nd) { nd = d; nb = all[b]; } }
                List<Vector3> li;
                if (nb != null && lists.TryGetValue(nb, out li)) li.Add(nb.InverseTransformPoint(w));
            }
            foreach (var l in limbs)
            {
                List<Vector3> li;
                if (l.t == null || !lists.TryGetValue(l.t, out li) || li.Count == 0) { l.samples = null; continue; }
                int n = Mathf.Min(48, li.Count);
                l.samples = new Vector3[n];
                for (int i = 0; i < n; i++) l.samples[i] = li[(int)((long)i * li.Count / n)];
            }
            // 뼈마다: 자기 살 + 같은 줄기에서 그 아래 뼈들의 살 (위 뼈를 돌리면 아래가 다 따라 움직이므로 같이 검사)
            for (int a = 0; a < limbs.Count; a++)
            {
                var bs = new List<Transform>(); var ls = new List<Vector3>();
                for (int b = a; b < limbs.Count && limbs[b].chain == limbs[a].chain; b++)
                {
                    var sm = limbs[b].samples; if (sm == null) continue;
                    int step = b == a ? 2 : 3; // 자기 살 24개, 아래 뼈는 16개씩
                    for (int i = 0; i < sm.Length; i += step) { bs.Add(limbs[b].t); ls.Add(sm[i]); }
                }
                limbs[a].sBone = bs.ToArray(); limbs[a].sLoc = ls.ToArray();
            }
            Destroy(bake);
        }

        /// 지금 뼈 상태를 기본 자세로 다시 읽음 (자세를 통째로 바꾼 뒤 부름)
        public void Reinit()
        {
            ready = false; allBones.Clear(); legA = -1f; posInit = false; limbs = null;
            Init();
        }

        public void PreviewPose(Transform seatT)
        {
            Init(); seat = seatT;
            sitBlend = NearSeat() ? 1f : 0f;
            Pose(0f, 0f);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || !ready) return;
            if (owner != null && owner.dead)
            {
                if (!deadPosed) CorpsePose();
                return; // 시체는 그 자세 그대로
            }
            if (animatorDriven)
            {
                // 동작은 애니메이터(믹사모 모션)가 정함 → 여기선 부리에 물렸을 때 축 늘어지는 것만 그 위에 더함
                float dtA = Mathf.Max(1e-4f, Time.deltaTime);
                bool limpA = owner != null && owner.grabbed;
                limpBlend = Mathf.MoveTowards(limpBlend, limpA ? 1f : 0f, dtA * (limpA ? 5f : 2.5f));
                if (limpBlend > 0f) Dangle(dtA, Mathf.SmoothStep(0f, 1f, limpBlend), false, limpDroop, limpDrag);
                return;
            }
            float t = Time.time + t0;
            float br = Mathf.Sin(t * 6.2831853f / breathPeriod);          // 숨: -1 내쉼 ~ +1 들이쉼
            float look = Mathf.Sin(t * 0.35f) * 0.7f + Mathf.Sin(t * 0.83f + 1.3f) * 0.3f;
            UpdateLook();
            var mbS = owner != null ? owner.brain as MermaidBrain : null;
            bool canSit = NearSeat() && !(mbS != null && mbS.fighting); // 싸우기 시작하면 바위에서 내려옴
            sitBlend = Mathf.MoveTowards(sitBlend, canSit ? 1f : 0f, Time.deltaTime * 3f);
            squatBlend = Mathf.MoveTowards(squatBlend, squat && tail1 == null ? 1f : 0f, Time.deltaTime * 3f);
            // 움직이거나 싸우는 중이면 꼬리 파닥 + 팔·고개 덜렁
            float dt = Mathf.Max(1e-4f, Time.deltaTime);
            Vector3 pos = transform.position;
            if (!posInit) { lastPos = pos; lastVel = Vector3.zero; posInit = true; }
            Vector3 vel = (pos - lastPos) / dt; Vector3 acc = (vel - lastVel) / dt; lastPos = pos; lastVel = vel;
            float sc = Mathf.Max(0.01f, transform.lossyScale.x);
            var mb = owner != null ? owner.brain as MermaidBrain : null;
            bool limpNow = owner != null && owner.grabbed; // 펠리컨 부리에 물려 있음 → 힘이 빠져 축 늘어짐
            bool flop = !limpNow && ((mb != null && mb.fighting && !mb.singing) || new Vector2(vel.x, vel.z).magnitude > 0.4f * sc);
            flapBlend = Mathf.MoveTowards(flapBlend, flop && sitBlend < 0.5f ? 1f : 0f, dt * 3f);
            // 꼬리 달린 NPC 는 파닥일 땐 엎드려 누움 (두 발로 서 있지 않게)
            lieBlend = Mathf.MoveTowards(lieBlend, !limpNow && lieWhenFlopping && tail1 != null && (flop || (mb != null && mb.fighting)) && sitBlend < 0.5f ? 1f : 0f, dt * 4f); // 노래할 때도 누운 채로
            flapT += dt * tailFlapSpeed * (0.6f + 0.4f * flapBlend) * Mathf.Lerp(1f, flopBendSpeed, tuck);
            float up = Vector3.Dot(acc, transform.up) / sc, side = Vector3.Dot(acc, transform.right) / sc;
            Spring(ref jigA, ref jigAv, Mathf.Clamp(-up * 0.6f, -60f, 60f) * flopJiggle * flapBlend, dt);
            Spring(ref jigH, ref jigHv, Mathf.Clamp(side * 0.5f, -40f, 40f) * flopJiggle * flapBlend, dt);
            tuck = Mathf.MoveTowards(tuck, owner != null && owner.Flopping && !limpNow ? 1f : 0f, dt * 5f);
            Pose(br, look);
            limpBlend = Mathf.MoveTowards(limpBlend, limpNow ? 1f : 0f, dt * (limpNow ? 5f : 2.5f));
            if (limpBlend > 0f) Dangle(dt, Mathf.SmoothStep(0f, 1f, limpBlend), false, limpDroop, limpDrag);
            else if (lastSwimW > 0.01f) Dangle(dt, lastSwimW, true, swimArmDroop, swimArmDrag); // 헤엄칠 땐 팔에 힘을 빼고 물살에 끌려가게
            // 말할 때(대사 글자가 써지는 동안)만 입을 움찔움찔
            var dlg = DialogUI.I;
            bool talking = dlg != null && dlg.Typing && dlg.focus != null && transform.IsChildOf(dlg.focus);
            float ut = Time.unscaledTime + t0;
            float want = talking ? jawTalk * Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(ut * jawSpeed) + 0.25f * Mathf.Sin(ut * jawSpeed * 2.3f + 1.1f)) : 0f;
            jawOpen = Mathf.MoveTowards(jawOpen, want, Time.unscaledDeltaTime * jawTalk * 12f);
            Rot(jaw, jawOpen);
            Carry();
        }

        /// 펠리컨 쪽으로 고개를 돌릴 각도 (몸이 향한 방향 기준, 범위를 넘으면 정면으로 천천히 돌아옴)
        void UpdateLook()
        {
            float wantW = 0f, wantYaw = 0f, wantPitch = 0f;
            var gm = GameManager.I;
            bool heldNow = owner != null && owner.grabbed && owner.brain is MermaidBrain; // 인어: 물려 있으면 고개를 펠리컨 쪽으로 안 돌림 (머리를 물렸을 때 고개가 돌면 몸이 따라 휙휙 돎)
            if (!heldNow && lookAtPlayer && head != null && gm != null && gm.player != null && !gm.player.IsDead)
            {
                Vector3 hp = head.t.position;
                Vector3 target = gm.player.transform.position + Vector3.up * (0.9f * Mathf.Max(0.5f, gm.player.size));
                Vector3 d = target - hp;
                Vector3 f = transform.forward; f.y = 0f;
                Vector3 dh = d; dh.y = 0f;
                if (dh.magnitude < lookRange && f.sqrMagnitude > 1e-4f && dh.sqrMagnitude > 1e-4f)
                {
                    float yaw = Vector3.SignedAngle(f, dh, Vector3.up);
                    if (Mathf.Abs(yaw) <= lookMaxYaw + 30f)
                    {
                        wantW = 1f;
                        wantYaw = Mathf.Clamp(yaw, -lookMaxYaw, lookMaxYaw);
                        wantPitch = Mathf.Clamp(-Mathf.Atan2(d.y, dh.magnitude) * Mathf.Rad2Deg, -lookMaxPitch, lookMaxPitch); // 아래에 있으면 숙임
                    }
                }
            }
            float k = 1f - Mathf.Exp(-(heldNow ? 20f : lookSpeed) * Time.deltaTime);
            lookW = Mathf.Lerp(lookW, wantW, k);
            lookYaw = Mathf.Lerp(lookYaw, wantYaw, k);
            lookPitch = Mathf.Lerp(lookPitch, wantPitch, k);
        }

        /// 쪼그려 앉을 때 허벅지를 드는 각도와 무릎 굽힘 (엉덩이 높이·발 위치에 맞춰 계산)
        void SquatLegs(out float thighDeg, out float kneeDeg)
        {
            thighDeg = 0f; kneeDeg = 0f;
            float sc = Mathf.Max(0.01f, transform.lossyScale.x);
            if (legA < 0f)
            {
                legA = 0.3f; legB = 0.3f; ankleH = 0.05f;
                if (lThigh != null && lShin != null)
                {
                    var foot = Find("LeftFoot");
                    legA = Vector3.Distance(lThigh.t.position, lShin.t.position) / sc;
                    if (foot != null) { legB = Vector3.Distance(lShin.t.position, foot.position) / sc; ankleH = Mathf.Max(0f, (foot.position.y - transform.position.y) / sc); }
                }
            }
            float down = Mathf.Max(0.01f, squatHipHeight - ankleH), fwd = squatFootForward;
            float D = Mathf.Clamp(Mathf.Sqrt(down * down + fwd * fwd), Mathf.Abs(legA - legB) + 0.01f, legA + legB - 0.001f);
            float kneeIn = Mathf.Acos(Mathf.Clamp((legA * legA + legB * legB - D * D) / (2f * legA * legB), -1f, 1f)) * Mathf.Rad2Deg; // 무릎 안쪽 각
            float toFoot = Mathf.Atan2(fwd, down) * Mathf.Rad2Deg;
            float hipOff = Mathf.Acos(Mathf.Clamp((legA * legA + D * D - legB * legB) / (2f * legA * D), -1f, 1f)) * Mathf.Rad2Deg;
            thighDeg = toFoot + hipOff; // 허벅지를 앞으로 드는 각 (무릎이 앞으로)
            kneeDeg = 180f - kneeIn;    // 정강이를 뒤로 굽히는 각
        }

        Transform rHand;
        /// 라디오를 오른손 위치에 붙임 (손을 따라 같이 움직임)
        void Carry()
        {
            if (carried == null) return;
            bool on = boombox && tail1 == null;
            if (carried.gameObject.activeSelf != on) carried.gameObject.SetActive(on);
            if (!on) return;
            if (rHand == null) rHand = Find("RightHand");
            if (rHand == null) return;
            if (legA < 0f) { float a, b; SquatLegs(out a, out b); } // 다리 길이 재 두기 (무릎 튕길 때 씀)
            // 오른 손목을 돌리면 라디오도 손목을 축으로 같이 돌아감
            Quaternion wq = carriedFollowWrist ? Quaternion.AngleAxis(rightWrist.y, Vector3.up) * Quaternion.AngleAxis(rightWrist.x, Vector3.right) * Quaternion.AngleAxis(rightWrist.z, Vector3.forward) : Quaternion.identity;
            carried.position = rHand.position + transform.TransformVector(wq * carriedOffset);
            carried.rotation = transform.rotation * wq * Quaternion.Euler(carriedEuler);
        }

        bool deadPosed;
        /// 죽는 순간: 팔을 몸에 붙이고 꼬리를 펴서 가지런히 누운 자세로 고정, 시체 상자를 그 몸에 딱 맞춤 (바닥에 붕 뜨지 않고, 펠리컨이 몸 가운데를 물게)
        void CorpsePose()
        {
            deadPosed = true;
            if (!ready) return;
            sitBlend = 0f; flapBlend = 0f; lieBlend = 0f; tuck = 1f; jawOpen = 0f; jigA = jigH = 0f;
            Pose(0f, 0f);
            Rot(jaw, 0f);
            var box = owner.GetComponent<BoxCollider>();
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (box == null || smr == null) return;
            // 지금 자세 그대로 구운 메시로 크기 계산 (팔을 붙인 자세가 반영됨)
            var baked = new Mesh(); smr.BakeMesh(baked, false);
            var v = baked.vertices; var tr = smr.transform; var ot = owner.transform;
            Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = ot.InverseTransformPoint(tr.position + tr.rotation * v[i]);
                mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p);
            }
            Destroy(baked);
            box.center = (mn + mx) * 0.5f;
            box.size = (mx - mn) * 0.92f;
        }

        /// 위로는 크게, 아래로는 조금만 (-0.35 ~ 1)
        static float Arch(float ph) { float c = Mathf.Sin(ph); return c > 0f ? c : c * 0.35f; }

        void Pose(float br, float look)
        {
            float s = Mathf.SmoothStep(0f, 1f, sitBlend);
            float lie = Mathf.SmoothStep(0f, 1f, lieBlend);
            // 옆으로 누워 파닥: 몸 전체를 활처럼 위아래로 크게 꺾음 (머리·꼬리가 같이 들림 → 반대로는 조금만, 땅에 덜 박히게)
            float tkB = Mathf.SmoothStep(0f, 1f, tuck);
            float upSign = Vector3.Dot(transform.right, Vector3.up) >= 0f ? 1f : -1f;
            float bend = 0f;
            if (tkB > 0f) { float c0 = Mathf.Sin(flapT); bend = -upSign * flopBodyBend * (c0 > 0f ? c0 : c0 * 0.35f) * tkB; }
            Rot(hipsB, 90f * lie); // 몸 전체를 앞으로 눕힘 (배가 바닥)
            float sq = Mathf.SmoothStep(0f, 1f, squatBlend);
            float bbS = boombox && tail1 == null ? 1f : 0f;
            float swayS = Mathf.Sin((Time.time + t0) * bpm / 60f * Mathf.PI);
            // 헤엄 (꼬리 달린 NPC 가 물속에서 파닥일 때): 머리→꼬리로 흐르는 S자 물결이 몸 전체에. 위쪽은 작게, 꼬리로 갈수록 크게
            float swimW = tail1 != null ? flapBlend * (1f - tkB) * (1f - lie) : 0f;
            lastSwimW = Application.isPlaying ? swimW : 0f;
            float pulse = 0.75f + 0.25f * Mathf.Sin(flapT * 0.37f); // 힘차게 찼다가 살짝 풀었다가 (같은 박자로 기계처럼 흔들리지 않게)
            float swA = tailFlap * swimW * pulse;
            float bodyW = swA * swimBody;
            Rot2(spine, -br * breathAngle * 0.4f - 3f * s - lieArch * 0.5f * lie + squatLean * 0.6f * sq, bend * 0.8f + bbSway * swayS * bbS + bodyW * Mathf.Sin(flapT + 0.9f) - coil * 18f);
            Rot2(chest, -br * breathAngle * 0.6f - lieArch * 0.5f * lie + squatLean * 0.4f * sq, bend - bodyW * 0.55f * Mathf.Sin(flapT + 1.9f) - coil * 10f); // 가슴·고개는 들어 앞을 봄                         // 들이쉴 때 가슴을 살짝 폄
            // 라디오 리듬: 박자에 맞춰 고개 까딱, 몸 좌우로 살짝, 무릎 튕김
            float bb = boombox && tail1 == null ? 1f : 0f;
            float beatPh = (Time.time + t0) * bpm / 60f * Mathf.PI * 2f;
            float nod = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(beatPh), 2f); // 박자마다 툭 숙임
            float sway = Mathf.Sin(beatPh * 0.5f);
            Rot2(neck, br * breathAngle * 0.5f + 4f * s - lieArch * 0.6f * lie + bbNod * nod * bb, bend * 0.7f - bodyW * 0.45f * Mathf.Sin(flapT + 2.7f) + coil * 12f); // 몸이 흔들려도 고개는 반대로 → 시선은 앞을 향함                  // 고개는 반대로 → 머리 높이 거의 그대로
            Rot2(head, look * headSway * (1f - lookW) + lookYaw * lookW + Mathf.Clamp(jigH, -25f, 25f), lookPitch * lookW);
            Rot(lSh, br * breathAngle * 0.6f); Rot(rSh, -br * breathAngle * 0.6f); // 어깨 들썩
            // 팔: 서 있을 땐 몸쪽으로 내림. 앉으면 한 손은 바위 짚고(뒤로), 한 손은 가슴 쪽으로
            float ja = Mathf.Clamp(jigA, -45f, 45f);
            float tk = Mathf.SmoothStep(0f, 1f, tuck) * 25f + swimArmTuck * swimW; // 옆으로 누우면·헤엄치면 팔을 몸통에 붙임 (물 저항 적게)
            bool human = tail1 == null; // 다리 있는 NPC (꼬리 없음)
            if (human && bb > 0f && s < 0.01f && sq < 0.01f)
            {
                // 라디오를 오른쪽 어깨에 메고 왼손은 허리에, 무릎은 박자마다 살짝 굽힘
                Rot2(rArm, armDown - bbArmRaise + br * 1.2f, bbArmForward);
                Rot2(rFore, bbForearm, bbForearmUp);
                Rot2(lArm, armDown - bbHipArmOut + br * 1.2f, 0f);
                Rot2(lFore, bbHipForearm, bbHipForearmIn);
                float kb = bbBounce * nod;
                Rot(lThigh, -kb * 0.5f); Rot(rThigh, -kb * 0.5f);
                Rot(lShin, kb); Rot(rShin, kb);
            }
            else if (human && sq > 0f)
            {
                // 쪼그려 앉기: 발은 바닥에 그대로, 엉덩이를 내리고 무릎을 세움 (다리 2마디를 삼각형으로 풀어서 각도 계산)
                float thigh, knee; SquatLegs(out thigh, out knee);
                Rot(lThigh, -thigh * sq); Rot(rThigh, -thigh * sq);
                Rot(lShin, knee * sq); Rot(rShin, knee * sq);
                Rot2(lArm, Mathf.Lerp(armDown, armDown - squatArmIn, sq) + br * 1.2f, -squatArmForward * sq);
                Rot2(rArm, Mathf.Lerp(armDown, armDown - squatArmIn, sq) + br * 1.2f, -squatArmForward * sq);
                Rot(lFore, squatForearm * sq);
                Rot(rFore, squatForearm * sq);
            }
            else if (human)
            {
                // 앉으면 허벅지를 앞으로, 무릎을 굽히고, 두 손을 무릎 위에
                Rot(lThigh, -sitThigh * s); Rot(rThigh, -sitThigh * s);
                Rot(lShin, sitKnee * s); Rot(rShin, sitKnee * s);
                Rot2(lArm, armDown + br * 1.2f - ja + tk, -sitArmForward * s);
                Rot2(rArm, armDown + br * 1.2f - ja + tk, -sitArmForward * s);
                Rot(lFore, sitForearm * s);
                Rot(rFore, sitForearm * s);
            }
            else
            {
                Rot2(lArm, armDown + br * 1.2f + 5f * s - ja + tk, -45f * s);
                Rot2(rArm, armDown + br * 1.2f + 20f * s - ja + tk, 15f * s);
                Rot(lFore, -100f * s);
                Rot(rFore, -10f * s);
            }
            Rot3(rHandB, rightWrist + new Vector3(0f, rightHandTwist, 0f)); Rot3(lHand, leftWrist); // 손목 (오른손은 기본으로 뒤집어 둠)
            // 꼬리: 앞으로 들어 바위 위에 걸치고, 가운데에서 아래로 꺾어 늘어뜨림
            // 꼬리 좌우 물결 (뿌리→끝으로 갈수록 크고 늦게) — 파닥일 땐 크게, 앉아 있을 땐 살랑
            float A = tailFlap * flapBlend * (swimW > 0f ? Mathf.Lerp(1f, pulse * swimTailBoost, swimW) : 1f), sw = tailIdleSway * s;
            float lat = 1f - lie; // 좌우 비율 (누우면 위아래로 파닥)
            float w1 = A * 0.35f * Mathf.Sin(flapT) + sw * 0.2f * Mathf.Sin(flapT * 0.15f);
            float w2 = A * 0.6f * Mathf.Sin(flapT - 0.9f) + sw * 0.5f * Mathf.Sin(flapT * 0.15f - 0.7f);
            float w3 = A * 0.85f * Mathf.Sin(flapT - 1.8f) + sw * 0.8f * Mathf.Sin(flapT * 0.15f - 1.4f);
            float w4 = A * 1.0f * Mathf.Sin(flapT - 2.7f) + sw * Mathf.Sin(flapT * 0.15f - 2.1f);
            // 생선처럼 옆으로 누워 있을 땐 꼬리를 땅 반대쪽(위)으로만 튕김 → 지느러미가 땅에 박히지 않음
            if (tkB > 0f)
            {
                float TB = flopTailBend * flapBlend;
                float u1 = upSign * TB * 0.6f * Arch(flapT - 0.15f);
                float u2 = upSign * TB * 0.8f * Arch(flapT - 0.35f);
                float u3 = upSign * TB * 1.0f * Arch(flapT - 0.55f);
                float u4 = upSign * TB * 0.8f * Arch(flapT - 0.8f);
                w1 = Mathf.Lerp(w1, u1, tkB); w2 = Mathf.Lerp(w2, u2, tkB); w3 = Mathf.Lerp(w3, u3, tkB); w4 = Mathf.Lerp(w4, u4, tkB);
            }
            // 박치기 직전 꼬리를 한쪽으로 확 감음 (coil)
            Rot2(tail1, -sitTail1 * s + w1 * lie, sitTailSide * s + w1 * lat + coil * 28f);
            Rot2(tail2, sitTail2 * s + w2 * lie, w2 * lat + coil * 38f);
            Rot2(tail3, sitTail3 * s + w3 * lie, w3 * lat + coil * 42f);
            Rot2(fin, -sitFin * s + w4 * lie, w4 * lat + coil * 30f);
            if (finTwist != null && tuck > 0f) fin.t.localRotation *= Quaternion.AngleAxis(90f * Mathf.SmoothStep(0f, 1f, tuck), finTwist.axis); // 옆으로 누우면 지느러미도 바닥에 눕힘
            // 엉덩이를 앉는 자리 높이로
            if (hips != null)
            {
                hips.localPosition = hipsRest;
                if (boombox && tail1 == null && sitBlend < 0.01f && squatBlend < 0.01f && legA > 0f)
                {
                    // 무릎을 굽힌 만큼 엉덩이를 내려서 발이 바닥에 붙어 있게
                    float kb = bbBounce * Mathf.Pow(0.5f + 0.5f * Mathf.Sin((Time.time + t0) * bpm / 60f * Mathf.PI * 2f), 2f) * Mathf.Deg2Rad;
                    float drop = legA * (1f - Mathf.Cos(kb * 0.5f)) + legB * (1f - Mathf.Cos(kb * 0.5f));
                    hips.position -= Vector3.up * drop * Mathf.Max(0.01f, transform.lossyScale.x);
                }
                else if (squatBlend > 0f && tail1 == null)
                {
                    Vector3 w = hips.position; // 쪼그려 앉기: 엉덩이를 바닥 가까이
                    w.y = Mathf.Lerp(w.y, transform.position.y + squatHipHeight * Mathf.Max(0.01f, transform.lossyScale.x), Mathf.SmoothStep(0f, 1f, squatBlend));
                    hips.position = w;
                }
                else if (s > 0f && seat != null)
                {
                    Vector3 w = hips.position;
                    if (tail1 == null) w = Vector3.Lerp(w, seat.position + Vector3.up * (sitSeatLift * Mathf.Max(0.01f, transform.lossyScale.x)), s); // 사람: 엉덩이를 자리 가운데 위로
                    else w.y = Mathf.Lerp(w.y, seat.position.y, s);
                    hips.position = w;
                }
                else if (lie > 0f)
                {
                    Vector3 w = hips.position; // 누우면 엉덩이를 바닥 가까이 (Visual 이 뛰어오르면 같이 올라감)
                    w.y = Mathf.Lerp(w.y, transform.position.y + lieHipHeight * Mathf.Max(0.01f, transform.lossyScale.x), lie);
                    hips.position = w;
                }
            }
        }
    }
}
