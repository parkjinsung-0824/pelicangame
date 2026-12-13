using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 발이 땅에 딱 닿게: 애니메이션 몸(래그돌이 따라가는 목표 자세)의 발바닥 정점을 매 프레임 재서,
    /// 디딘 발바닥이 땅에 닿도록 엉덩이 뼈를 위아래로 보정함. 래그돌은 이 자세를 따라감.
    /// (래그돌 메시는 발끝이 처져서 기준으로 쓰면 몸이 붕 뜸 → 애니메이션 몸 기준)
    [DefaultExecutionOrder(150)]
    public class PelicanGroundSnap : MonoBehaviour
    {
        [Tooltip("보정 최대 범위 (크기 1 기준, m)")] public float maxDown = 0.6f, maxUp = 0.3f;
        [Tooltip("보정이 따라가는 속도 (m/s, 크기 1 기준)")] public float followSpeed = 3f;
        [Tooltip("발바닥을 지면보다 이만큼 띄움 (파고들지 않게)")] public float footClearance = 0.005f;

        PelicanController ctrl;
        CharacterController cc;
        PelicanRagdoll rag;
        Transform model, hips;
        SkinnedMeshRenderer visible;   // 화면에 보이는 몸 (래그돌이 있으면 래그돌)
        readonly List<int> footLVerts = new List<int>(), footRVerts = new List<int>();
        readonly List<Vector3> verts = new List<Vector3>();
        Mesh baked;
        float offset;

        void Start()
        {
            ctrl = GetComponent<PelicanController>();
            cc = GetComponent<CharacterController>();
            rag = GetComponent<PelicanRagdoll>();
            baked = new Mesh();
        }

        void OnDestroy() { if (baked != null) Destroy(baked); }

        bool Find()
        {
            if (model == null) model = PelicanWobble.FindModel(transform);
            if (model == null) return false;
            if (hips == null)
                foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == "Hips") { hips = t; break; }
            Transform root = model; // 래그돌이 아니라 애니메이션 몸 기준
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.sharedMesh == null) return false;
            if (smr != visible)
            {
                visible = smr;
                footLVerts.Clear(); footRVerts.Clear();
                var bones = smr.bones;
                int iL = -1, iR = -1;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    if (bones[i].name == "Foot.L") iL = i;
                    else if (bones[i].name == "Foot.R") iR = i;
                }
                var bw = smr.sharedMesh.boneWeights;
                for (int i = 0; i < bw.Length; i++)
                {
                    if (bw[i].weight0 < 0.5f) continue;
                    if (bw[i].boneIndex0 == iL) footLVerts.Add(i);
                    else if (bw[i].boneIndex0 == iR) footRVerts.Add(i);
                }
            }
            return hips != null && footLVerts.Count > 0 && footRVerts.Count > 0;
        }

        void LateUpdate()
        {
            // 일시정지(timeScale 0) 중에는 Wobble 이 자세를 초기화하지 않으므로 여기서도 아무것도 안 함 (보정이 누적되는 버그 방지)
            if (Time.deltaTime <= 0f) return;
            if (!Find()) return;
            float s = Mathf.Max(0.01f, transform.lossyScale.y);
            float target = 0f;
            bool inWater = ctrl != null && ctrl.InWater;
            // 배 탈 때는 발 위치를 자리(BoatSeat)가 정함 → 땅 맞춤 안 함 (배가 기울면 배 충돌체에 맞춰 엉덩이를 끌어내려 몸이 가라앉던 버그)
            bool riding = ctrl != null && ctrl.RidingBoat;
            if (!inWater && !riding)
            {
                visible.BakeMesh(baked);
                baked.GetVertices(verts);
                float needL, needR;
                bool hl = FootNeed(footLVerts, out needL);
                bool hr = FootNeed(footRVerts, out needR);
                if (hl || hr)
                {
                    // 어느 발도 땅에 안 묻히는 만큼 (디딘 발이 딱 닿음)
                    float need = Mathf.Max(hl ? needL : float.MinValue, hr ? needR : float.MinValue);
                    if (Mathf.Abs(need) < 0.008f * s) need = 0f; // 미세 떨림 방지
                    bool nearGround = cc == null || cc.isGrounded || need > -0.35f * s;
                    // Wobble 이 매 프레임 자세를 초기화한 뒤라 측정값에 이전 보정이 안 들어가 있음 → 필요한 양 그대로가 목표
                    if (nearGround) target = Mathf.Clamp(need, -maxDown * s, maxUp * s);
                }
            }
            offset = Mathf.MoveTowards(offset, target, followSpeed * s * Time.deltaTime);
            if (Mathf.Abs(offset) > 0.0001f) hips.position += Vector3.up * offset;
        }

        /// 한 발의 가장 낮은 발바닥 정점이 그 밑 땅에 닿으려면 움직여야 할 높이 (+면 올려야 함)
        bool FootNeed(List<int> idx, out float need)
        {
            need = 0f;
            var tr = visible.transform;
            float low = float.MaxValue; Vector3 lowP = Vector3.zero;
            for (int i = 0; i < idx.Count; i++)
            {
                int k = idx[i];
                if (k >= verts.Count) continue;
                // BakeMesh 결과는 이미 크기(scale)가 반영돼 있음 → 위치·회전만 적용 (TransformPoint 를 쓰면 크기가 두 번 곱해져 발이 땅속에 있는 걸로 잘못 재서 몸을 띄웠음)
                Vector3 w = tr.position + tr.rotation * verts[k];
                if (w.y < low) { low = w.y; lowP = w; }
            }
            if (low == float.MaxValue) return false;
            float g;
            if (!Ground(lowP, out g)) return false;
            need = g + footClearance - low;
            return true;
        }

        /// 그 지점 밑 지면 (자기 몸·트리거·굴러다니는 물건 제외)
        bool Ground(Vector3 at, out float y)
        {
            y = 0f;
            float best = float.MinValue;
            var hits = Physics.RaycastAll(at + Vector3.up * 0.8f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == cc || PelicanRagdoll.IsOwnPart(c) || c.transform.IsChildOf(transform)) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (best == float.MinValue) return false;
            y = best;
            return true;
        }
    }
}
