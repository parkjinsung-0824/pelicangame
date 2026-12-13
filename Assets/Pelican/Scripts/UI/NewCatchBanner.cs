using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    /// 새 생물을 처음 잡았을 때 화면 위쪽 가운데에 크게 뜨는 배너
    /// 등급 색 빛줄기 + 잡은 생물 3D 모습(빙글빙글) + "NEW!" + 이름 + 등급. 뿅 튀어나왔다가 잠시 뒤 사라짐 (게임은 안 멈춤)
    /// 여러 마리를 연달아 처음 잡으면 차례로 하나씩 보여줌
    public class NewCatchBanner : MonoBehaviour
    {
        /// 떠 있는 시간 (초)
        public static float hold = 1.6f;
        /// 뿅 튀어나오는 시간 (초)
        public static float popTime = 0.35f;
        /// 사라지는 시간 (초)
        public static float fadeTime = 0.25f;
        /// 화면 위쪽에서 배너 가운데까지 거리 (1080p 기준 픽셀)
        public static float topOffset = 300f;

        const int PreviewLayer = 31;               // 생물 미리보기 전용 레이어 (비어 있는 칸)
        static readonly Vector3 StagePos = new Vector3(0f, -5000f, 0f); // 메인 카메라가 안 보는 먼 곳
        struct Pending { public Creature c; public CreatureData d; }
        static readonly Queue<Pending> queue = new Queue<Pending>();
        static bool quitting;
        static NewCatchBanner current;
        static Canvas canvas;
        static Texture2D rayTex;
        static Font dmgFont, korFont;

        float age;
        RectTransform root;
        CanvasGroup group;
        RectTransform rays;
        /// 생물 뒤 후광 빛줄기 보이기 (꺼둠)
        public static bool showRays = false;
        GameObject stage;
        Transform spin;
        Camera previewCam;
        RenderTexture rt;
        readonly List<Mesh> bakedMeshes = new List<Mesh>();

        /// 새 생물 잡음
        public static void Show(Creature c)
        {
            if (c == null || c.data == null) return;
            if (current != null) { queue.Enqueue(new Pending { c = c, d = c.data }); return; }
            Begin(c, c.data);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { hold = 1.6f; popTime = 0.35f; fadeTime = 0.25f; topOffset = 300f; queue.Clear(); current = null; canvas = null; quitting = false; Application.quitting -= OnQuit; Application.quitting += OnQuit; } // 플레이할 때마다 기본값으로 (도메인 리로드 꺼져 있어도)
        static void OnQuit() { quitting = true; queue.Clear(); }

        static void Begin(Creature c, CreatureData d)
        {
            EnsureCanvas();
            var go = new GameObject("새 생물 배너", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(canvas.transform, false);
            current = go.AddComponent<NewCatchBanner>();
            current.Build(c, d);
        }

        static void EnsureCanvas()
        {
            if (canvas != null) return;
            var cgo = new GameObject("새 생물 배너 화면", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 36; // 생물 옆 글자 위
            var sc = cgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 1f;
        }

        static Font DmgFont() { if (dmgFont == null) dmgFont = Resources.Load<Font>("UI/Peralta-Damage"); return dmgFont != null ? dmgFont : UITheme.Font; }
        static Font KorFont() { if (korFont == null) korFont = Resources.Load<Font>("UI/HEEJOY-Bold"); return korFont != null ? korFont : UITheme.Font; }

        void Build(Creature c, CreatureData data)
        {
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(700f, 520f);
            root.anchoredPosition = new Vector2(0f, -topOffset);
            group = GetComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;

            Color gc = Names.GradeColor(data.grade);

            // 등급 색 빛줄기: 켜면 생물 뒤에 후광이 돎 (지금은 끔)
            if (showRays)
            {
                if (rayTex == null) rayTex = MakeRays(256, 14);
                var rgo = new GameObject("빛줄기", typeof(RectTransform), typeof(RawImage));
                rgo.transform.SetParent(transform, false);
                rays = (RectTransform)rgo.transform; rays.sizeDelta = new Vector2(460f, 460f); rays.anchoredPosition = new Vector2(0f, 20f);
                var ri = rgo.GetComponent<RawImage>(); ri.texture = rayTex; ri.color = new Color(gc.r, gc.g, gc.b, 0.8f); ri.raycastTarget = false;
            }

            // 잡은 생물 3D 모습
            var pgo = new GameObject("생물 모습", typeof(RectTransform), typeof(RawImage));
            pgo.transform.SetParent(transform, false);
            var prt = (RectTransform)pgo.transform; prt.sizeDelta = new Vector2(300f, 300f); prt.anchoredPosition = new Vector2(0f, 20f);
            var pimg = pgo.GetComponent<RawImage>(); pimg.raycastTarget = false;
            if (c != null) BuildPreview(c); // 그 사이 먹혀서 없어졌으면 모습 없이 글자만
            if (rt != null) pimg.texture = rt; else pimg.enabled = false;

            // 글자
            Label("NEW", "NEW!", 72, new Vector2(0f, 205f), DamagePopup.color, DmgFont());
            Label("이름", data.displayName, 60, new Vector2(0f, -160f), Color.white, KorFont());
            Label("등급", Names.GradeNames[(int)data.grade], 30, new Vector2(0f, -212f), new Color(Mathf.Lerp(gc.r, 1f, 0.3f), Mathf.Lerp(gc.g, 1f, 0.3f), Mathf.Lerp(gc.b, 1f, 0.3f), 1f), DmgFont());

            Apply(0f);
        }

        Text Label(string name, string s, int size, Vector2 pos, Color col, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform; r.sizeDelta = new Vector2(900f, size * 1.6f); r.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.text = s; t.font = font; t.fontSize = size; t.color = col; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        static Texture2D MakeRays(int size, int count)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float h = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - h, dy = y + 0.5f - h;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / h;
                    float ang = Mathf.Atan2(dy, dx);
                    float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * count * 0.5f)), 6f); // 빛줄기
                    float glow = Mathf.Clamp01(1f - r) ; glow *= glow;                     // 가운데 은은한 빛
                    float a = Mathf.Clamp01(ray * Mathf.Clamp01(1f - r) * 0.9f + glow * 0.8f) * Mathf.Clamp01((1f - r) * 4f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(); return t;
        }

        /// 잡은 생물의 겉모습만 복사해서 먼 곳에 두고 전용 카메라로 찍음 (스크립트·충돌체 없이 메시만)
        /// 생물 프리팹이 있으면 프리팹의 기본 자세 그대로 (물려서 뒤집히거나 몸이 꺾인 모습 말고), 없으면 지금 모습을 생물 기준 방향으로 바로 세워서
        void BuildPreview(Creature c)
        {
            Transform src = c.data != null && c.data.prefab != null ? c.data.prefab.transform : c.transform;
            bool live = src == c.transform;
            Matrix4x4 toRoot = src.worldToLocalMatrix; // 생물 기준 공간 (위아래·앞뒤가 바로 선)
            var rs = src.GetComponentsInChildren<Renderer>(true);
            var parts = new List<KeyValuePair<Mesh, Renderer>>();
            var mats = new List<Matrix4x4>();
            Bounds b = new Bounds(); bool any = false;
            foreach (var r in rs)
            {
                if (r == null) continue;
                if (live && (!r.enabled || !r.gameObject.activeInHierarchy)) continue;
                if (!live && !r.gameObject.activeSelf) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r.GetComponent<TextMesh>() != null || r.name == "바탕" || r.name == "체력") continue;
                Mesh m = null; Matrix4x4 rel;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null)
                {
                    if (smr.sharedMesh == null) continue;
                    if (live) { m = new Mesh(); smr.BakeMesh(m, true); bakedMeshes.Add(m); rel = toRoot * Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); }
                    else { m = smr.sharedMesh; rel = toRoot * r.transform.localToWorldMatrix; } // 프리팹: 기본 자세 메시 그대로
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    m = mf.sharedMesh; rel = toRoot * r.transform.localToWorldMatrix;
                }
                parts.Add(new KeyValuePair<Mesh, Renderer>(m, r)); mats.Add(rel);
                var mb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = rel.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z));
                    if (!any) { b = new Bounds(corner, Vector3.zero); any = true; } else b.Encapsulate(corner);
                }
            }
            if (parts.Count == 0) return;

            stage = new GameObject("새 생물 미리보기 (임시)");
            stage.transform.position = StagePos;
            spin = new GameObject("돌기").transform; spin.SetParent(stage.transform, false);
            var holder = new GameObject("모습").transform; holder.SetParent(spin, false);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float k = maxDim > 0.0001f ? 1f / maxDim : 1f; // 가장 긴 쪽 = 1
            holder.localScale = Vector3.one * k;
            holder.localPosition = -b.center * k; // 몸 가운데가 돌기 축에 오게
            for (int i = 0; i < parts.Count; i++)
            {
                var r = parts[i].Value; var rel = mats[i];
                var go = new GameObject(r.name);
                go.layer = PreviewLayer;
                go.transform.SetParent(holder, false);
                go.transform.localPosition = rel.GetColumn(3);
                go.transform.localRotation = rel.rotation;
                go.transform.localScale = rel.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = parts[i].Key;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = r.sharedMaterials;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            // 옆모습이 보이게 (생물 앞쪽이 화면 오른쪽)
            spin.localRotation = Quaternion.Euler(0f, -90f, 0f);

            rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            rt.Create();
            var cgo = new GameObject("미리보기 카메라");
            cgo.transform.SetParent(stage.transform, false);
            cgo.transform.localPosition = new Vector3(0f, 0.25f, -2.6f);
            cgo.transform.LookAt(stage.transform.position);
            previewCam = cgo.AddComponent<Camera>();
            previewCam.clearFlags = CameraClearFlags.SolidColor;
            previewCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            previewCam.cullingMask = 1 << PreviewLayer;
            previewCam.fieldOfView = 26f; previewCam.nearClipPlane = 0.05f; previewCam.farClipPlane = 20f;
            previewCam.targetTexture = rt;
            previewCam.depth = -50;
            var ad = cgo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            ad.renderPostProcessing = false; ad.renderShadows = false;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            if (spin != null) spin.Rotate(0f, 60f * Time.unscaledDeltaTime, 0f, Space.Self);
            if (rays != null) rays.localRotation = Quaternion.Euler(0f, 0f, -age * 18f);
            Apply(age);
            if (age >= popTime + hold + fadeTime) Destroy(gameObject);
        }

        /// 뿅: 작게 시작 → 크게 튀었다가 → 제 크기, 끝날 때도 뿅: 살짝 부풀었다가 → 쏙 작아지며 사라짐
        void Apply(float t)
        {
            float s, a = 1f;
            if (t < popTime)
            {
                float k = t / popTime;
                s = k < 0.6f ? Mathf.Lerp(0.2f, 1.18f, Mathf.Sin(k / 0.6f * Mathf.PI * 0.5f)) : Mathf.Lerp(1.18f, 1f, Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f));
                a = Mathf.Clamp01(k * 3f);
            }
            else
            {
                s = 1f;
                float f = (t - popTime - hold) / fadeTime;
                if (f > 0f)
                {
                    f = Mathf.Clamp01(f);
                    s = f < 0.3f ? Mathf.Lerp(1f, 1.12f, Mathf.Sin(f / 0.3f * Mathf.PI * 0.5f)) : Mathf.Lerp(1.12f, 0f, Mathf.Pow((f - 0.3f) / 0.7f, 1.6f));
                    a = f < 0.6f ? 1f : 1f - (f - 0.6f) / 0.4f;
                }
            }
            root.localScale = Vector3.one * s;
            root.anchoredPosition = new Vector2(0f, -topOffset);
            group.alpha = a;
        }

        void OnDestroy()
        {
            if (previewCam != null) previewCam.targetTexture = null;
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (stage != null) Destroy(stage);
            foreach (var m in bakedMeshes) if (m != null) Destroy(m);
            if (current == this)
            {
                current = null;
                if (!quitting && canvas != null && queue.Count > 0) { var n = queue.Dequeue(); if (n.d != null) Begin(n.c, n.d); } // 다음 새 생물
            }
        }
    }
}
