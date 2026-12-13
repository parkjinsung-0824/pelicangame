using UnityEngine;

namespace Pelican
{
    /// NPC 대화 카메라 자리. 씬에서 이 오브젝트를 옮기고 돌리면 대화할 때 카메라가 정확히 이 자리·방향에서 보여줌
    /// 붙어 있는 Camera 컴포넌트는 미리보기·시야각(Field of View) 용도로만 씀 (게임에선 꺼져 있음)
    /// 팁: 씬 화면을 원하는 각도로 맞춘 뒤 이 오브젝트 선택 → 메뉴 GameObject > Align With View
    public class TalkCameraSpot : MonoBehaviour
    {
        public float FieldOfView { get { var c = GetComponent<Camera>(); return c != null ? c.fieldOfView : 60f; } }

        void Awake() { var c = GetComponent<Camera>(); if (c != null) c.enabled = false; }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);
            var c = GetComponent<Camera>();
            float fov = c != null ? c.fieldOfView : 60f;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawFrustum(Vector3.zero, fov, 1.2f, 0.05f, 16f / 9f);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
