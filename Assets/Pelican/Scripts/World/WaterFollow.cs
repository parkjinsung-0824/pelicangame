using UnityEngine;

namespace Pelican
{
    /// 넓은 바다: 바다 메시를 카메라를 따라 격자 단위로 옮김 (물결은 월드 좌표라 이어짐). 높이는 그대로
    /// 에디터 씬 화면에서도 씬 카메라 밑에 바다를 그려줌 (오브젝트는 안 옮겨서 씬이 바뀌지 않음)
    [DefaultExecutionOrder(-500)]
    [ExecuteAlways]
    public class WaterFollow : MonoBehaviour
    {
        [Tooltip("이 간격(m)으로만 움직임 (바다 메시 격자 간격의 배수)")] public float snap = 6f;
        Transform cam;

        void LateUpdate()
        {
            if (!Application.isPlaying) return; // 에디터에선 오브젝트를 옮기지 않음
            if (cam == null) { if (Camera.main == null) return; cam = Camera.main.transform; }
            Vector3 p = transform.position;
            p.x = Mathf.Round(cam.position.x / snap) * snap;
            p.z = Mathf.Round(cam.position.z / snap) * snap;
            transform.position = p;
        }

#if UNITY_EDITOR
        void OnEnable() { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += DrawInSceneView; }
        void OnDisable() { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= DrawInSceneView; }

        /// 씬 화면 카메라에만: 카메라 밑으로 옮긴 위치에 바다를 한 번 더 그림
        void DrawInSceneView(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
        {
            if (Application.isPlaying || c == null || c.cameraType != CameraType.SceneView) return;
            var mf = GetComponent<MeshFilter>(); var mr = GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null || !mr.enabled) return;
            Vector3 p = transform.position;
            p.x = Mathf.Round(c.transform.position.x / snap) * snap;
            p.z = Mathf.Round(c.transform.position.z / snap) * snap;
            if ((p - transform.position).sqrMagnitude < 1f) return; // 원래 자리면 이미 그려져 있음
            var m = Matrix4x4.TRS(p, transform.rotation, transform.lossyScale);
            var mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length && i < mf.sharedMesh.subMeshCount; i++)
            {
                if (mats[i] == null) continue;
                var rp = new RenderParams(mats[i]) { camera = c, layer = gameObject.layer, shadowCastingMode = mr.shadowCastingMode, receiveShadows = mr.receiveShadows };
                Graphics.RenderMesh(rp, mf.sharedMesh, i, m);
            }
        }
#endif
    }
}
