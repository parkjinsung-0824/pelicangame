using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Pelican.EditorTools
{
    /// 총 아이콘을 모두 같은 방향(총구가 오른쪽 위)으로 다시 그림.
    /// 메뉴: Pelican / 총 아이콘 다시 그리기 (오른쪽 위)
    /// 새 총을 추가하면(ShopItemData 의 kind 가 총, prefab 있음, icon 비어 있음) 에디터가 열릴 때 자동으로 아이콘을 만들어 넣음.
    /// 총 프리팹에 "Muzzle" 이 들어간 자식이 있으면 그 쪽을 총구로 봄 (없으면 가장 긴 방향)
    [InitializeOnLoad]
    public static class GunIconRenderer
    {
        public const int Size = 256;
        /// 총구 방향 (화면 기준, 오른쪽에서 위로 몇 도)
        public const float Angle = 40f;
        const int Layer = 31;

        static GunIconRenderer()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                foreach (var d in GunItems()) if (d.icon == null) RenderAndAssign(d, null);
            };
        }

        static IEnumerable<ShopItemData> GunItems()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Pelican.ShopItemData"))
            {
                var d = AssetDatabase.LoadAssetAtPath<ShopItemData>(AssetDatabase.GUIDToAssetPath(g));
                if (d != null && Names.IsGun(d.kind) && d.prefab != null) yield return d;
            }
        }

        [MenuItem("Pelican/총 아이콘 다시 그리기 (오른쪽 위)")]
        public static void RenderAll()
        {
            int n = 0;
            foreach (var d in GunItems()) { RenderAndAssign(d, null); n++; }
            Debug.Log("[Pelican] 총 아이콘 " + n + "개를 오른쪽 위 방향으로 다시 그림");
        }

        /// 아이콘 그려서 저장 (path 가 null 이면 원래 아이콘 파일에 덮어씀, 아이콘이 없으면 Art/Icons/Items/<이름>.png)
        public static string RenderAndAssign(ShopItemData d, string path)
        {
            if (path == null)
                path = d.icon != null ? AssetDatabase.GetAssetPath(d.icon) : "Assets/Pelican/Art/Icons/Items/" + d.name + ".png";
            var tex = Render(d.prefab);
            if (tex == null) return null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            if (d.icon == null)
            {
                d.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                EditorUtility.SetDirty(d); AssetDatabase.SaveAssets();
            }
            return path;
        }

        public static Texture2D Render(GameObject prefab)
        {
            var root = new GameObject("_GunIcon");
            root.hideFlags = HideFlags.HideAndDontSave;
            var far = new Vector3(5000f, 5000f, 5000f);
            root.transform.position = far;
            var gun = (GameObject)Object.Instantiate(prefab, root.transform);
            gun.transform.localPosition = Vector3.zero; gun.transform.localRotation = Quaternion.identity; gun.transform.localScale = Vector3.one;
            foreach (var t in gun.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var mb in gun.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            Camera cam = null; Light key = null, fill = null; RenderTexture rt = null;
            try
            {
                var rends = new List<Renderer>();
                foreach (var r in gun.GetComponentsInChildren<Renderer>()) if (r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) rends.Add(r);
                if (rends.Count == 0) return null;

                // 정점들 (월드)
                var pts = new List<Vector3>();
                foreach (var r in rends)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    Mesh m = mf != null ? mf.sharedMesh : null;
                    var sk = r as SkinnedMeshRenderer; if (sk != null) m = sk.sharedMesh;
                    if (m == null || !m.isReadable) { var b = r.bounds; for (int i = 0; i < 8; i++) pts.Add(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))); continue; }
                    var vs = m.vertices; var tr = r.transform;
                    for (int i = 0; i < vs.Length; i += Mathf.Max(1, vs.Length / 4000)) pts.Add(tr.TransformPoint(vs[i]));
                }
                Vector3 c = Vector3.zero; foreach (var p in pts) c += p; c /= pts.Count;

                // 총의 납작한 방향(두께) = 공분산이 가장 작은 축, 총 길이 = 가장 큰 축
                var cov = new float[3, 3];
                foreach (var p in pts) { var q = p - c; for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) cov[a, b] += q[a] * q[b]; }
                Vector3 thin = SmallestEigen(cov);

                // 총구 방향
                Transform muzzle = null;
                foreach (var t in gun.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("Muzzle")) { muzzle = t; break; }
                Vector3 dir;
                if (muzzle != null) dir = Vector3.Dot(muzzle.forward, muzzle.position - c) > 0f ? muzzle.forward : -muzzle.forward; // 총열 방향
                else dir = LargestEigen(cov);
                dir = Vector3.ProjectOnPlane(dir, thin).normalized;
                Vector3 perp = Vector3.Cross(thin, dir).normalized;
                // 손잡이·개머리판이 있는 쪽 = 아래 (총구 줄 기준으로 더 멀리 튀어나온 쪽)
                Vector3 mpos = muzzle != null ? muzzle.position : c + dir;
                float pos = 0f, neg = 0f;
                foreach (var p in pts) { float s = Vector3.Dot(p - mpos, perp); if (s > 0) pos += s; else neg -= s; }
                Vector3 down = pos > neg ? perp : -perp;

                // 화면: 총구가 오른쪽 위 Angle 도, 아래쪽이 그와 수직(오른쪽 아래)
                float ar = Angle * Mathf.Deg2Rad;
                Vector3 R = new Vector3(Mathf.Cos(ar), Mathf.Sin(ar), 0f);
                Vector3 D = new Vector3(Mathf.Sin(ar), -Mathf.Cos(ar), 0f);
                Quaternion from = Quaternion.LookRotation(dir, -down);
                Quaternion to = Quaternion.LookRotation(R, -D);
                Quaternion rot = to * Quaternion.Inverse(from);
                // 살짝 위에서 내려다보게 (입체감)
                rot = Quaternion.AngleAxis(12f, R) * rot;
                root.transform.rotation = rot;

                var bounds = new Bounds(); bool first = true;
                foreach (var r in rends) { if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds); }

                var camGo = new GameObject("_IconCam"); camGo.hideFlags = HideFlags.HideAndDontSave;
                cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = 1 << Layer;
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 100f;
                cam.transform.position = new Vector3(bounds.center.x, bounds.center.y, bounds.center.z - 20f);
                cam.transform.rotation = Quaternion.identity;
                float half = Mathf.Max(bounds.extents.x, bounds.extents.y);
                cam.orthographicSize = half * 1.08f;

                var kGo = new GameObject("_IconKey"); kGo.hideFlags = HideFlags.HideAndDontSave;
                key = kGo.AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.25f; key.color = new Color(1f, 0.97f, 0.92f);
                key.cullingMask = 1 << Layer; key.shadows = LightShadows.None;
                kGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
                var fGo = new GameObject("_IconFill"); fGo.hideFlags = HideFlags.HideAndDontSave;
                fill = fGo.AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.45f; fill.color = new Color(0.85f, 0.9f, 1f);
                fill.cullingMask = 1 << Layer; fill.shadows = LightShadows.None;
                fGo.transform.rotation = Quaternion.Euler(-20f, 150f, 0f);

                rt = RenderTexture.GetTemporary(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var big = new Texture2D(Size * 2, Size * 2, TextureFormat.RGBA32, false);
                big.ReadPixels(new Rect(0, 0, Size * 2, Size * 2), 0, 0); big.Apply();
                RenderTexture.active = prev;
                // 2배로 그려서 반으로 줄임 (계단 줄이기)
                var outTex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                var src = big.GetPixels32(); var dst = new Color32[Size * Size];
                for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                    {
                        var p = src[(y * 2 + dy) * Size * 2 + x * 2 + dx];
                        r += p.r * p.a; g += p.g * p.a; b += p.b * p.a; a += p.a;
                    }
                    dst[y * Size + x] = a > 0 ? new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / 4)) : new Color32(0, 0, 0, 0);
                }
                outTex.SetPixels32(dst); outTex.Apply();
                Object.DestroyImmediate(big);
                return outTex;
            }
            finally
            {
                if (cam != null) { cam.targetTexture = null; Object.DestroyImmediate(cam.gameObject); }
                if (key != null) Object.DestroyImmediate(key.gameObject);
                if (fill != null) Object.DestroyImmediate(fill.gameObject);
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(root);
            }
        }

        // 3x3 대칭 행렬 고유벡터 (거듭제곱법)
        static Vector3 LargestEigen(float[,] m)
        {
            Vector3 v = new Vector3(0.6f, 0.7f, 0.4f);
            for (int i = 0; i < 60; i++) { v = Mul(m, v); float l = v.magnitude; if (l < 1e-12f) break; v /= l; }
            return v.normalized;
        }

        static Vector3 SmallestEigen(float[,] m)
        {
            var a = LargestEigen(m);
            float la = Vector3.Dot(a, Mul(m, a));
            // m' = la*I - m 의 가장 큰 고유벡터 = m 의 가장 작은 고유벡터
            var s = new float[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) s[i, j] = (i == j ? la : 0f) - m[i, j];
            return LargestEigen(s);
        }

        static Vector3 Mul(float[,] m, Vector3 v)
        {
            return new Vector3(m[0, 0] * v.x + m[0, 1] * v.y + m[0, 2] * v.z, m[1, 0] * v.x + m[1, 1] * v.y + m[1, 2] * v.z, m[2, 0] * v.x + m[2, 1] * v.y + m[2, 2] * v.z);
        }
    }
}
