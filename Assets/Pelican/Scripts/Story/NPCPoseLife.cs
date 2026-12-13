using UnityEngine;

namespace Pelican
{
    /// 씬에서 잡아둔 자세(뼈 회전) 그대로 두고, 플레이 중에만 그 위에 살짝 더함
    /// 숨쉬기(가슴·어깨 들썩) + 펠리컨이 가까이 오면 고개를 그쪽으로 돌림
    /// 팔·다리 뼈는 건드리지 않음 → 씬에서 고친 팔 자세 그대로 유지
    /// Mixamo 뼈 이름(mixamorig:Head 등)과 일반 이름(Head 등) 둘 다 찾음
    public class NPCPoseLife : MonoBehaviour
    {
        [Header("쳐다보기")]
        [Tooltip("이 거리(m) 안에 펠리컨이 오면 고개를 돌림")] public float lookRange = 5f;
        [Tooltip("고개가 돌아가는 최대 각도(도)")] public float lookMaxAngle = 70f;
        [Tooltip("고개 따라가는 빠르기")] public float lookSpeed = 4f;
        [Tooltip("목이 나눠 도는 비율 (0 = 머리만, 1 = 목만)")] [Range(0f, 1f)] public float neckShare = 0.35f;

        [Header("숨쉬기")]
        [Tooltip("숨 한 번 걸리는 시간(초)")] public float breathPeriod = 3.8f;
        [Tooltip("가슴 들썩 세기(도)")] public float breathAngle = 2f;
        [Tooltip("어깨 들썩 세기(도)")] public float shoulderAngle = 1.2f;

        Transform spine1, spine2, neck, head, lSh, rSh;
        Quaternion rSpine1, rSpine2, rNeck, rHead, rLSh, rRSh;
        Quaternion look = Quaternion.identity;
        float phase;
        bool ready;

        void Start()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                int c = n.LastIndexOf(':'); if (c >= 0) n = n.Substring(c + 1);
                if (n == "Spine1") spine1 = t;
                else if (n == "Spine2" || n == "Chest") spine2 = t;
                else if (n == "Neck") neck = t;
                else if (n == "Head") head = t;
                else if (n == "LeftShoulder") lSh = t;
                else if (n == "RightShoulder") rSh = t;
            }
            if (spine1) rSpine1 = spine1.localRotation;
            if (spine2) rSpine2 = spine2.localRotation;
            if (neck) rNeck = neck.localRotation;
            if (head) rHead = head.localRotation;
            if (lSh) rLSh = lSh.localRotation;
            if (rSh) rRSh = rSh.localRotation;
            phase = Random.value * 10f;
            ready = head != null;
        }

        void LateUpdate()
        {
            if (!ready) return;

            // 숨쉬기: 들이쉴 때 가슴을 살짝 펴고 어깨가 올라감, 목은 반대로 돌려 머리 위치 유지
            float br = Mathf.Sin((Time.time + phase) * 6.2831853f / Mathf.Max(0.5f, breathPeriod));
            if (spine1) spine1.localRotation = rSpine1 * Quaternion.Euler(-br * breathAngle * 0.4f, 0f, 0f);
            if (spine2) spine2.localRotation = rSpine2 * Quaternion.Euler(-br * breathAngle * 0.6f, 0f, 0f);
            if (neck) neck.localRotation = rNeck * Quaternion.Euler(br * breathAngle * 0.8f, 0f, 0f);
            head.localRotation = rHead;
            if (lSh) lSh.localRotation = rLSh * Quaternion.Euler(-br * shoulderAngle, 0f, 0f);
            if (rSh) rSh.localRotation = rRSh * Quaternion.Euler(-br * shoulderAngle, 0f, 0f);

            // 쳐다보기: 얼굴 정면(머리 뼈 +Z)을 펠리컨 쪽으로, 최대 각도까지만
            Quaternion want = Quaternion.identity;
            var gm = GameManager.I;
            if (gm != null && gm.player != null && !gm.player.IsDead)
            {
                Vector3 target = gm.player.transform.position + Vector3.up * (0.5f * Mathf.Max(0.5f, gm.player.size));
                Vector3 d = target - head.position;
                if (d.magnitude < lookRange)
                {
                    Vector3 face = head.rotation * Vector3.forward;
                    float ang = Vector3.Angle(face, d);
                    if (ang <= lookMaxAngle + 40f)
                    {
                        want = Quaternion.FromToRotation(face, d);
                        if (ang > lookMaxAngle) want = Quaternion.Slerp(Quaternion.identity, want, lookMaxAngle / ang);
                    }
                }
            }
            look = Quaternion.Slerp(look, want, 1f - Mathf.Exp(-lookSpeed * Time.deltaTime));

            if (neck) neck.rotation = Quaternion.Slerp(Quaternion.identity, look, neckShare) * neck.rotation;
            head.rotation = Quaternion.Slerp(Quaternion.identity, look, neck ? 1f - neckShare : 1f) * head.rotation;
        }
    }
}
