using UnityEngine;

namespace Pelican
{
    /// 배 자리 표시: 배 프리팹 안에 넣어두면 그 위치가 탑승 자리가 됨 (발 닿는 위치).
    /// 번호 0 = 운전석 (처음 탄 펠리컨). 씬/프리팹 화면에서 옮기면 바로 반영됨
    public class BoatSeat : MonoBehaviour
    {
        [Tooltip("자리 번호 (0 = 운전석, 1~3 = 같이 타는 자리)")] public int index;

        void OnDrawGizmos()
        {
            Gizmos.color = index == 0 ? new Color(1f, 0.2f, 0.2f, 0.9f) : new Color(0.2f, 0.8f, 1f, 0.9f);
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p + Vector3.up * 0.35f, 0.3f);
            Gizmos.DrawWireSphere(p + Vector3.up * 0.85f, 0.2f);
            Gizmos.DrawLine(p, p + transform.forward * 0.6f);
        }
    }
}
