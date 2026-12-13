using UnityEngine;

namespace Pelican
{
    /// 물고기 시체가 멈췄는데 지느러미로 서 있거나 비스듬히 걸쳐 있으면, 천천히 옆으로 눕힘 (진짜 죽은 생선처럼)
    /// 물려 있거나 날아가는 중에는 아무것도 안 함
    [RequireComponent(typeof(Rigidbody))]
    public class CorpseLieDown : MonoBehaviour
    {
        [Tooltip("멈춘 뒤 이만큼(초) 지나면 눕힘")] public float waitTime = 0.35f;
        [Tooltip("눕는 데 걸리는 시간 (초)")] public float lieTime = 0.25f;
        [Tooltip("이 이상 옆으로 누워 있으면 그대로 둠 (1 = 완전히 옆)")] public float sideEnough = 0.85f;

        Rigidbody rb; WorldItem item;
        float still; bool turning; float turnT; Quaternion from, to;

        void Awake() { rb = GetComponent<Rigidbody>(); item = GetComponent<WorldItem>(); }

        void FixedUpdate()
        {
            if (rb == null) return;
            if (rb.isKinematic || (item != null && item.held) || transform.parent != null) { still = 0f; turning = false; return; }
            if (turning)
            {
                turnT += Time.fixedDeltaTime / Mathf.Max(0.05f, lieTime);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(turnT));
                rb.MoveRotation(Quaternion.Slerp(from, to, e));
                rb.angularVelocity = Vector3.zero;
                if (turnT >= 1f) { turning = false; still = 0f; }
                return;
            }
            bool slow = rb.linearVelocity.sqrMagnitude < 0.09f && rb.angularVelocity.sqrMagnitude < 1f;
            if (!slow) { still = 0f; return; }
            still += Time.fixedDeltaTime;
            if (still < waitTime) return;
            float side = Vector3.Dot(transform.right, Vector3.up);
            if (Mathf.Abs(side) >= sideEnough) { still = 0f; return; } // 이미 옆으로 누움
            // 머리 방향(수평)은 그대로 두고, 가까운 쪽 옆구리로 눕힘
            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            float roll = side >= 0f ? 90f : -90f; // 오른쪽 옆구리가 위로 가까우면 그쪽으로
            from = rb.rotation;
            to = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            turning = true; turnT = 0f;
            rb.WakeUp();
        }
    }
}
