using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pelican
{
    /// 지도 (작은 미니맵은 연결하면 표시, M키 큰 지도는 없앰). 위에서 내려다보는 카메라 두 대로 그림 (북쪽이 위)
    public class Minimap : MonoBehaviour
    {
        [Header("작은 지도 (오른쪽 위)")]
        public RawImage miniImage;
        public RectTransform miniArrow;
        [Tooltip("작은 지도에 보이는 반경 (m)")] public float miniRadius = 70f;

        [Header("큰 지도 (M키)")]
        public GameObject bigRoot;
        public RawImage bigImage;
        public RectTransform bigArrow;
        [Tooltip("큰 지도 반경 (m). 0이면 퀘스트 섬 위치에 맞춰 자동")] public float bigRadius = 0f;

        [Tooltip("지도에서 아무것도 없는 곳 색")] public Color seaColor = new Color(0.3f, 0.6f, 0.72f);

        Camera miniCam, bigCam;
        RenderTexture miniRT, bigRT;
        float bigR;
        float savedBias = -1f;
        bool savedFog;
        System.Collections.Generic.List<GameObject> labels = new System.Collections.Generic.List<GameObject>();
        System.Collections.Generic.List<Renderer> hideOnBig = new System.Collections.Generic.List<Renderer>();

        void Start()
        {
            if (miniImage != null) // 작은 지도가 없으면 카메라도 안 만듦
            {
                miniRT = new RenderTexture(384, 384, 24);
                miniCam = MakeCam("Minimap Camera (작은 지도)", miniRT);
                miniImage.texture = miniRT;
            }
            bigRT = new RenderTexture(1024, 1024, 24);
            bigCam = MakeCam("Minimap Camera (큰 지도)", bigRT);
            bigCam.enabled = false;
            if (bigImage != null) bigImage.texture = bigRT;
            if (bigRoot != null) bigRoot.SetActive(false);
            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;
            if (miniCam != null) Destroy(miniCam.gameObject);
            if (bigCam != null) Destroy(bigCam.gameObject);
            if (miniRT != null) miniRT.Release();
            if (bigRT != null) bigRT.Release();
        }

        // 위에서 볼 때 먼 섬이 LOD로 사라지지 않게 지도 카메라에서만 LOD 거리 늘림
        void OnBegin(ScriptableRenderContext ctx, Camera c)
        {
            if (c != miniCam && c != bigCam) return;
            savedBias = QualitySettings.lodBias;
            QualitySettings.lodBias = 1000f;
            savedFog = RenderSettings.fog;
            RenderSettings.fog = false; // 위에서 내려다볼 때 안개 때문에 하얗게 덮이지 않게
            if (c == bigCam) foreach (var r in hideOnBig) if (r != null) r.enabled = false; // 큰 지도: 플레이어 주변 물·바닥 판이 네모로 보이지 않게
        }

        void OnEnd(ScriptableRenderContext ctx, Camera c)
        {
            if (c != miniCam && c != bigCam) return;
            if (savedBias > 0f) QualitySettings.lodBias = savedBias;
            RenderSettings.fog = savedFog;
            if (c == bigCam) foreach (var r in hideOnBig) if (r != null) r.enabled = true;
        }

        Camera MakeCam(string n, RenderTexture rt)
        {
            var go = new GameObject(n);
            go.hideFlags = HideFlags.DontSave;
            var c = go.AddComponent<Camera>();
            c.orthographic = true;
            c.targetTexture = rt;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = seaColor;
            c.cullingMask = ~(1 << 5);
            c.nearClipPlane = 1f;
            c.farClipPlane = 3000f;
            c.depth = -10f;
            c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var d = c.GetUniversalAdditionalCameraData();
            d.renderShadows = false;
            d.renderPostProcessing = false;
            return c;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || bigRoot == null) return;
            if (bigRoot.activeSelf) SetBig(false); // M키 큰 지도는 없앰 (늘 닫혀 있음)
        }

        void SetBig(bool on)
        {
            bigRoot.SetActive(on);
            bigCam.enabled = on;
            if (!on) return;
            bigR = bigRadius;
            if (bigR <= 0f)
            {
                float m = 300f;
                foreach (var q in QuestIsland.All)
                    if (q != null) m = Mathf.Max(m, new Vector2(q.transform.position.x, q.transform.position.z).magnitude + 150f);
                bigR = m;
            }
            bigCam.orthographicSize = bigR;
            MakeLabels();
            hideOnBig.Clear();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                var m = r.sharedMaterial;
                string sh = m != null && m.shader != null ? m.shader.name : "";
                if (sh.Contains("StylizedWater") || sh.Contains("SeaFloor") || r.GetComponentInParent<SeaDecorTag>() != null) hideOnBig.Add(r);
            }
            bigCam.transform.position = new Vector3(0f, 800f, 0f);
        }

        // 큰 지도 위 섬 이름 (섬이 작아서 점으로만 보이니 이름 표시)
        void MakeLabels()
        {
            foreach (var g in labels) if (g != null) Destroy(g);
            labels.Clear();
            if (bigImage == null) return;
            AddLabel("Home Island", Vector3.zero);
            foreach (var q in QuestIsland.All)
                if (q != null) AddLabel(q.displayName, q.transform.position);
            if (bigArrow != null) bigArrow.SetAsLastSibling();
        }

        void AddLabel(string text, Vector3 world)
        {
            var g = new GameObject("Label " + text, typeof(RectTransform));
            var rt = (RectTransform)g.transform;
            rt.SetParent(bigImage.transform, false);
            rt.sizeDelta = new Vector2(220f, 60f);
            rt.pivot = new Vector2(0.5f, 0.72f); // 점이 섬 위치에 오도록
            var r = bigImage.rectTransform.rect;
            rt.anchoredPosition = new Vector2(world.x / (2f * bigR) * r.width, world.z / (2f * bigR) * r.height);
            var t = g.AddComponent<Text>();
            t.font = UITheme.Font;
            t.text = "●\n" + text;
            t.fontSize = 22;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1f, 0.97f, 0.9f);
            t.raycastTarget = false;
            var o = g.AddComponent<Outline>();
            o.effectColor = new Color(0.1f, 0.15f, 0.2f, 0.7f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            labels.Add(g);
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;
            Vector3 pp = gm.player.transform.position;
            if (miniCam != null)
            {
                miniCam.orthographicSize = miniRadius;
                miniCam.transform.position = new Vector3(pp.x, pp.y + 400f, pp.z);
            }

            float yaw = 0f;
            var cam = Camera.main;
            if (cam != null) { var f = cam.transform.forward; yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
            var rot = Quaternion.Euler(0f, 0f, -yaw);
            if (miniArrow != null) miniArrow.localRotation = rot;

            if (bigRoot != null && bigRoot.activeSelf && bigArrow != null && bigImage != null)
            {
                var r = bigImage.rectTransform.rect;
                bigArrow.anchoredPosition = new Vector2(pp.x / (2f * bigR) * r.width, pp.z / (2f * bigR) * r.height);
                bigArrow.localRotation = rot;
            }
        }
    }
}
