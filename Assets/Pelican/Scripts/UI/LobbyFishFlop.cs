using UnityEngine;

namespace Pelican
{
    /// 로비 배경: 땅에 놓인 물고기가 옆으로 누워서 가끔 팔딱 뛰고, 꼬리를 파닥이고, 몸을 뒤집음 (애니메이터 없이 몸 전체를 움직임)
    public class LobbyFishFlop : MonoBehaviour
    {
        [Tooltip("다음 팔딱까지 (초, 최소~최대)")] public Vector2 hopInterval = new Vector2(0.6f, 2.2f);
        [Tooltip("팔딱 높이 (m)")] public float hopHeight = 0.16f;
        [Tooltip("팔딱 한 번 시간 (초)")] public float hopTime = 0.34f;
        [Tooltip("꼬리 파닥 각도")] public float wiggleAngle = 28f;
        [Tooltip("꼬리 파닥 빠르기")] public float wiggleSpeed = 32f;
        [Tooltip("뒤집힐 확률 (팔딱 한 번마다)")] [Range(0f, 1f)] public float flipChance = 0.35f;
        [Tooltip("처음 자리에서 이만큼(m)까지만 움직임")] public float wander = 0.25f;

        Vector3 home;
        float groundY, liftSide, liftUp; // 누웠을 때 / 바로 섰을 때 몸 가운데가 땅에서 떠 있는 높이
        float yaw, side = 1f, fromSide = 1f;
        float hopStart = -99f, nextHop;
        Vector3 from, to;
        float twitchEnd;

        void Start()
        {
            home = transform.position;
            yaw = transform.eulerAngles.y;
            // 누운 자세에서 몸 아래쪽이 땅에 닿게 높이 계산
            var r = GetComponentInChildren<Renderer>();
            groundY = home.y;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            liftUp = r != null ? transform.position.y - r.bounds.min.y : 0.05f;
            transform.rotation = Quaternion.Euler(0f, yaw, 90f * side);
            liftSide = r != null ? transform.position.y - r.bounds.min.y : 0.05f;
            from = to = new Vector3(home.x, 0f, home.z);
            nextHop = Time.time + Random.Range(0.2f, 1.2f);
        }

        void Update()
        {
            float t = Time.time;
            if (t >= nextHop && t - hopStart > hopTime)
            {
                hopStart = t;
                nextHop = t + hopTime + Random.Range(hopInterval.x, hopInterval.y);
                fromSide = side;
                if (Random.value < flipChance) side = -side; // 공중에서 몸을 뒤집음
                from = new Vector3(transform.position.x, 0f, transform.position.z);
                var off = Random.insideUnitCircle * 0.12f;
                to = from + new Vector3(off.x, 0f, off.y);
                var d = to - new Vector3(home.x, 0f, home.z);
                if (d.magnitude > wander) to = new Vector3(home.x, 0f, home.z) + d.normalized * wander; // 멀리 가지 않게
                yaw += Random.Range(-50f, 50f);
            }
            float h = 0f, roll = 90f * side, wig = 0f;
            float k = (t - hopStart) / hopTime;
            Vector3 p = to;
            if (k >= 0f && k < 1f)
            {
                h = 4f * hopHeight * k * (1f - k);                       // 포물선으로 뛰어오름
                roll = Mathf.Lerp(90f * fromSide, 90f * side, Mathf.SmoothStep(0f, 1f, k)); // 뒤집기
                wig = Mathf.Sin(k * wiggleSpeed * 0.5f) * wiggleAngle;    // 공중에서 꼬리 파닥
                p = Vector3.Lerp(from, to, k);
            }
            else if (t < twitchEnd) wig = Mathf.Sin(t * wiggleSpeed) * wiggleAngle * 0.4f;
            else if (Random.value < 0.004f) twitchEnd = t + Random.Range(0.25f, 0.5f); // 땅에서도 가끔 꼬리만 파닥
            // 바로 서 있는 순간(뒤집는 중간)에는 몸이 더 떠야 땅에 안 묻힘
            float upright = 1f - Mathf.Abs(Mathf.Sin(roll * Mathf.Deg2Rad));
            transform.position = new Vector3(p.x, groundY + h + Mathf.Lerp(liftSide, liftUp, upright), p.z);
            transform.rotation = Quaternion.Euler(0f, yaw + wig, roll);
        }
    }
}
