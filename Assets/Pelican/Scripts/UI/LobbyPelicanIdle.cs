using UnityEngine;

namespace Pelican
{
    /// 로비 배경 펠리컨의 가만히 있을 때 동작 (애니메이터 없이 뼈를 직접 살짝 움직임)
    /// 숨쉬기(가슴이 부풀었다 줄었다 + 몸이 살짝 오르내림) · 고개 움직임(가끔 두리번, 갸웃) · 날개 파닥(가끔 몇 번)
    public class LobbyPelicanIdle : MonoBehaviour
    {
        [Header("뼈 (비우면 이름으로 찾음)")]
        public Transform hips, chest, neck1, neck2, head, wingL, wingR;

        [Header("숨쉬기")]
        [Tooltip("숨 한 번 걸리는 시간 (초)")] public float breathPeriod = 3.2f;
        [Tooltip("가슴이 부푸는 정도")] public float breathScale = 0.03f;
        [Tooltip("몸이 오르내리는 높이 (m)")] public float breathBob = 0.015f;

        [Header("고개")]
        [Tooltip("두리번 최대 각도 (좌우)")] public float lookYaw = 35f;
        [Tooltip("위아래 최대 각도")] public float lookPitch = 12f;
        [Tooltip("갸웃 최대 각도")] public float tilt = 14f;
        [Tooltip("다음 고개 움직임까지 (초, 최소~최대)")] public Vector2 lookInterval = new Vector2(1.6f, 3.8f);
        [Tooltip("고개가 따라가는 빠르기")] public float lookSpeed = 4f;

        [Header("날개 파닥")]
        [Tooltip("다음 파닥까지 (초, 최소~최대)")] public Vector2 flapInterval = new Vector2(4f, 8f);
        [Tooltip("파닥 횟수")] public int flapCount = 3;
        [Tooltip("한 번 파닥 시간 (초)")] public float flapTime = 0.28f;
        [Tooltip("날개 올라가는 각도")] public float flapAngle = 55f;

        Quaternion rHips, rChest, rNeck1, rNeck2, rHead, rWingL, rWingR;
        Vector3 sChest, pHips;
        Vector3 look, lookTarget; // x 두리번, y 위아래, z 갸웃
        float nextLook, nextFlap, flapStart = -99f;

        void Start()
        {
            var all = GetComponentsInChildren<Transform>(true);
            if (hips == null) hips = Find(all, "Hips");
            if (chest == null) chest = Find(all, "Chest");
            if (neck1 == null) neck1 = Find(all, "Neck1");
            if (neck2 == null) neck2 = Find(all, "Neck2");
            if (head == null) head = Find(all, "Head");
            if (wingL == null) wingL = Find(all, "Wing1.L");
            if (wingR == null) wingR = Find(all, "Wing1.R");
            if (hips != null) { rHips = hips.localRotation; pHips = hips.localPosition; }
            if (chest != null) { rChest = chest.localRotation; sChest = chest.localScale; }
            if (neck1 != null) rNeck1 = neck1.localRotation;
            if (neck2 != null) rNeck2 = neck2.localRotation;
            if (head != null) rHead = head.localRotation;
            if (wingL != null) rWingL = wingL.localRotation;
            if (wingR != null) rWingR = wingR.localRotation;
            nextLook = Time.time + 1f;
            nextFlap = Time.time + Random.Range(2f, 4f);
        }

        static Transform Find(Transform[] all, string n) { foreach (var t in all) if (t.name == n) return t; return null; }

        void LateUpdate()
        {
            float t = Time.time, dt = Time.deltaTime;
            if (t >= nextLook)
            {
                // 가끔은 정면(카메라)을 다시 봄
                lookTarget = Random.value < 0.3f ? Vector3.zero
                    : new Vector3(Random.Range(-lookYaw, lookYaw), Random.Range(-lookPitch, lookPitch * 0.6f), Random.Range(-tilt, tilt));
                nextLook = t + Random.Range(lookInterval.x, lookInterval.y);
            }
            look = Vector3.Lerp(look, lookTarget, 1f - Mathf.Exp(-lookSpeed * dt));
            if (t >= nextFlap) { flapStart = t; nextFlap = t + Random.Range(flapInterval.x, flapInterval.y); }
            Pose(t);
        }

        /// t 시각의 자세 (숨·고개·날개)
        void Pose(float t, float flapOverride = -1f)
        {
            var body = transform;
            float breath = Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.1f, breathPeriod)); // -1 ~ 1
            if (hips != null)
            {
                hips.localRotation = rHips;
                hips.localPosition = pHips;
                hips.position += body.up * breathBob * (breath * 0.5f + 0.5f);
            }
            if (chest != null)
            {
                chest.localRotation = rChest;
                chest.localScale = sChest * (1f + breathScale * breath);
            }
            // 고개: 목 두 마디와 머리에 나눠서 (자연스럽게 휘게)
            if (neck1 != null) { neck1.localRotation = rNeck1; neck1.rotation = Quaternion.AngleAxis(look.x * 0.35f, body.up) * Quaternion.AngleAxis(-look.y * 0.3f, body.right) * neck1.rotation; }
            if (neck2 != null) { neck2.localRotation = rNeck2; neck2.rotation = Quaternion.AngleAxis(look.x * 0.3f, body.up) * Quaternion.AngleAxis(-look.y * 0.3f, body.right) * neck2.rotation; }
            if (head != null) { head.localRotation = rHead; head.rotation = Quaternion.AngleAxis(look.x * 0.35f, body.up) * Quaternion.AngleAxis(-look.y * 0.4f, body.right) * Quaternion.AngleAxis(look.z, body.forward) * head.rotation; }
            // 날개: 파닥이는 동안만 위아래로 (끝은 부드럽게 멈춤)
            float flap = 0f;
            float ft = t - flapStart, total = flapTime * flapCount;
            if (ft >= 0f && ft < total)
            {
                float env = Mathf.Sin(Mathf.Clamp01(ft / total) * Mathf.PI); // 처음·끝은 약하게
                flap = Mathf.Max(0f, Mathf.Sin(ft / flapTime * Mathf.PI * 2f)) * env;
            }
            if (flapOverride >= 0f) flap = flapOverride;
            float idleWing = breath * 2f; // 숨 쉴 때 날개도 아주 살짝
            if (wingL != null) { wingL.localRotation = rWingL; wingL.rotation = Quaternion.AngleAxis(-(flap * flapAngle + idleWing), body.forward) * wingL.rotation; }
            if (wingR != null) { wingR.localRotation = rWingR; wingR.rotation = Quaternion.AngleAxis(flap * flapAngle + idleWing, body.forward) * wingR.rotation; }
        }

        /// (에디터 미리보기용) 고개·날개 값을 직접 넣어서 자세 잡기
        public void PreviewPose(Vector3 lookAngles, float flap01)
        {
            if (hips == null) Start();
            look = lookAngles;
            Pose(0f, flap01);
        }
    }
}
