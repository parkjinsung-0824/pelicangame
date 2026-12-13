using UnityEngine;

namespace Pelican
{
    /// 섬이 카메라에서 멀어지면 서서히 흐려지며 사라짐 (딱 끊기지 않게 점점 투명하게 흩어짐).
    /// LODGroup 크로스페이드를 써서 충돌·게임 진행은 그대로
    public class FarHide : MonoBehaviour
    {
        [Tooltip("섬 가장자리에서 카메라까지 이 거리(m)에서 완전히 사라짐")] public float hideDistance = 260f;
        [Tooltip("이 거리(m)부터 서서히 흐려지기 시작")] public float fadeStartDistance = 150f;

        [Tooltip("켜면 예전처럼 서서히 흐려짐. 끄면 안개 끝 거리까지 그대로 보이다가 안개에 가려짐 (마인크래프트처럼)")] public bool fade = false;

        void Start() { Setup(); }

        void OnValidate() { if (Application.isPlaying && isActiveAndEnabled) Setup(); }

        void Setup()
        {
            var rs = GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float radius = Mathf.Max(b.extents.x, b.extents.z);

            var g = GetComponent<LODGroup>();
            if (g == null) g = gameObject.AddComponent<LODGroup>();
            g.fadeMode = fade ? LODFadeMode.CrossFade : LODFadeMode.None;
            g.animateCrossFading = false; // 거리에 따라 서서히
            g.localReferencePoint = transform.InverseTransformPoint(b.center);
            float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            g.size = size / Mathf.Max(1e-4f, transform.lossyScale.x);

            // 화면 높이 비율 ↔ 거리 (세로 시야 60도 기준, LOD Bias 반영)
            var cam = Camera.main;
            float fov = cam != null ? cam.fieldOfView : 60f;
            float k = 2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float bias = Mathf.Max(0.01f, QualitySettings.lodBias);
            float hideD = fade ? hideDistance : Mathf.Max(hideDistance, RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear ? RenderSettings.fogEndDistance : (cam != null ? cam.farClipPlane : hideDistance)); // 안 흐리게 할 땐 안개가 완전히 덮는 거리까지 보임
            float dEnd = hideD + radius, dStart = Mathf.Min(fadeStartDistance, hideD - 1f) + radius;
            float hEnd = Mathf.Clamp(size / (k * dEnd) * bias, 0.0001f, 0.99f);
            float hStart = Mathf.Clamp(size / (k * dStart) * bias, hEnd + 0.0001f, 1f);
            float width = Mathf.Clamp01((hStart - hEnd) / Mathf.Max(1e-4f, 1f - hEnd));
            g.SetLODs(new[] { new LOD(hEnd, rs) { fadeTransitionWidth = fade ? width : 0f } });
            foreach (var r in rs) if (r != null) r.enabled = true;
        }
    }
}
