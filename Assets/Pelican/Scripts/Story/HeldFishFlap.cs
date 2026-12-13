using UnityEngine;

namespace Pelican
{
    /// NPC 가 손에 들고 있는 물고기 (장식용, 생물 아님)
    /// 꼬리(손으로 쥔 곳)는 딱 고정하고, 몸통만 조금씩 파닥거림. 가끔 한 번씩 세게 파닥
    /// 물고기 모델(프리팹)의 몸통 "Body" 와 CreatureSwim 셰이더를 그대로 씀
    public class HeldFishFlap : MonoBehaviour
    {
        [Tooltip("평소 파닥임: 몸통이 옆으로 휘는 각도 (도)")] public float idleAngle = 6f;
        [Tooltip("가끔 세게 파닥일 때 각도 (도)")] public float burstAngle = 22f;
        [Tooltip("평소 파닥이는 빠르기 (초당 번수)")] public float idleSpeed = 1.2f;
        [Tooltip("세게 파닥일 때 빠르기 (초당 번수)")] public float burstSpeed = 3f;
        [Tooltip("세게 파닥이는 간격 (초, 이 범위에서 무작위)")] public Vector2 burstEvery = new Vector2(1.8f, 4.5f);
        [Tooltip("세게 파닥이는 시간 (초)")] public float burstTime = 0.7f;
        [Tooltip("쥔 곳: 꼬리 끝에서 몸길이의 몇 % 지점")] [Range(0f, 0.3f)] public float gripFromTail = 0.05f;

        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        float t, burst, nextBurst;

        static readonly int ID_Rig = Shader.PropertyToID("_Rig"), ID_BMin = Shader.PropertyToID("_BMin"), ID_BMax = Shader.PropertyToID("_BMax"),
            ID_T = Shader.PropertyToID("_AnimT"), ID_Amp = Shader.PropertyToID("_AnimAmp"), ID_Pin = Shader.PropertyToID("_Pin"),
            ID_DT = Shader.PropertyToID("_DTail"), ID_DH = Shader.PropertyToID("_DHead");
        float headLen; // 쥔 곳에서 머리 끝까지 (셰이더의 휘는 길이 계산과 같게)
        Transform body; Vector3 pinM; float lh; // 쥔 곳(메시 기준), 쥔 곳~머리 끝 길이
        Transform[] eyes; Vector3[] eyePos; Quaternion[] eyeRot; // 눈은 따로 붙은 물체라 몸통 휘는 만큼 같이 옮김

        void Start()
        {
            body = transform.Find("Body");
            if (body == null) { enabled = false; return; }
            mr = body.GetComponent<MeshRenderer>();
            var mf = body.GetComponent<MeshFilter>();
            if (mr == null || mf == null || mf.sharedMesh == null) { enabled = false; return; }
            var b = mf.sharedMesh.bounds;
            mpb = new MaterialPropertyBlock();
            mr.GetPropertyBlock(mpb);
            mpb.SetFloat(ID_Rig, (int)RigGroup.StandardFish);
            mpb.SetFloat("_HasLeg", mf.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) ? 1f : 0f);
            mpb.SetFloat("_HasPivot", mf.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2) ? 1f : 0f);
            mpb.SetVector(ID_BMin, b.min);
            mpb.SetVector(ID_BMax, b.max);
            // 메시 기준 앞(머리) = +Z → 꼬리 = 가장 작은 Z
            Vector3 pin = new Vector3(b.center.x, b.center.y, b.min.z + b.size.z * gripFromTail);
            mpb.SetVector(ID_Pin, new Vector4(pin.x, pin.y, pin.z, 1f));
            mpb.SetFloat(ID_T, 0f);
            mpb.SetFloat(ID_Amp, 0f); // 헤엄 동작은 끔 (헤엄은 머리를 고정하고 꼬리를 흔들어서)
            mpb.SetVector(ID_DT, Vector4.zero);
            headLen = Mathf.Max(b.max.z - pin.z, 0.5f * b.size.z);
            pinM = pin; lh = b.max.z - pin.z;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in transform) if (c.name.StartsWith("Eye")) list.Add(c);
            eyes = list.ToArray(); eyePos = new Vector3[eyes.Length]; eyeRot = new Quaternion[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) { eyePos[i] = eyes[i].localPosition; eyeRot[i] = eyes[i].localRotation; }
            mr.SetPropertyBlock(mpb);
            t = Random.value * 50f;
            nextBurst = Time.time + Random.Range(burstEvery.x, burstEvery.y);
        }

        void Update()
        {
            if (mpb == null) return;
            if (Time.time >= nextBurst) { burst = 1f; nextBurst = Time.time + burstTime + Random.Range(burstEvery.x, burstEvery.y); }
            burst = Mathf.MoveTowards(burst, 0f, Time.deltaTime / Mathf.Max(0.05f, burstTime));
            float k = burst * burst * (3f - 2f * burst); // 부드럽게 줄어듦
            float ang = Mathf.Lerp(idleAngle, burstAngle, k) * Mathf.Deg2Rad;
            t += Time.deltaTime * Mathf.Lerp(idleSpeed, burstSpeed, k) * Mathf.PI * 2f;
            // 쥔 곳(꼬리)은 고정, 거기서 머리 쪽 몸통을 좌우로 휨 (위아래도 살짝)
            float side = Mathf.Sin(t) * ang, up = Mathf.Sin(t * 0.5f + 1.3f) * ang * 0.3f;
            mpb.SetVector(ID_DH, new Vector4(side * headLen * 0.5f, up * headLen * 0.5f, 0f, 0f));
            mr.SetPropertyBlock(mpb);
            MoveEyes(Mathf.Clamp(side, -1.4f, 1.4f), Mathf.Clamp(up, -1.4f, 1.4f));
        }

        /// 셰이더가 몸통을 휘는 것과 같은 계산으로 눈 위치·방향을 옮김 (위아래 먼저, 그다음 좌우)
        void MoveEyes(float aH, float aV)
        {
            if (eyes == null || body == null || lh <= 1e-4f) return;
            Quaternion bl = body.localRotation, bli = Quaternion.Inverse(bl);
            for (int i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                // 몸통 메시 기준 좌표로
                Vector3 m = body.InverseTransformPoint(transform.TransformPoint(eyePos[i]));
                Quaternion r = Quaternion.identity;
                float s = m.z - pinM.z;
                if (s > 0f)
                {
                    float cy = pinM.y;
                    m = Bend(m, s, aV, true, cy, ref r);
                    s = m.z - pinM.z; // 위아래로 휜 뒤 다시 잼 (셰이더와 같은 순서)
                    if (s > 0f) m = Bend(m, s, aH, false, cy, ref r);
                }
                eyes[i].localPosition = transform.InverseTransformPoint(body.TransformPoint(m));
                eyes[i].localRotation = bl * r * bli * eyeRot[i];
            }
        }

        Vector3 Bend(Vector3 p, float s, float A, bool vertical, float cy, ref Quaternion r)
        {
            if (Mathf.Abs(A) < 1e-4f) return p;
            float th = A * s / lh;
            float ca = lh / A * (1f - Mathf.Cos(th)), cb = lh / A * Mathf.Sin(th);
            if (!vertical)
            {
                float u = p.x;
                r = Quaternion.AngleAxis(th * Mathf.Rad2Deg, Vector3.up) * r;
                return new Vector3(ca + u * Mathf.Cos(th), p.y, pinM.z + cb - u * Mathf.Sin(th));
            }
            float v = p.y - cy;
            r = Quaternion.AngleAxis(-th * Mathf.Rad2Deg, Vector3.right) * r;
            return new Vector3(p.x, cy + ca + v * Mathf.Cos(th), pinM.z + cb - v * Mathf.Sin(th));
        }
    }
}
