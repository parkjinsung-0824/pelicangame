using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    /// 컬렉션 창: 등급별 섹션 + 세로 스크롤. 템플릿을 복제해서 채움 (템플릿 모양을 바꾸면 그대로 반영).
    public class CollectionUI : MonoBehaviour
    {
        static readonly System.Collections.Generic.Dictionary<Sprite, Sprite> silhouettes = new System.Collections.Generic.Dictionary<Sprite, Sprite>();

        /// 사진 모양 그대로, 색은 전부 흰색인 그림 (Image 색을 곱하면 그 색 한 가지 실루엣)
        static Sprite Silhouette(Sprite src)
        {
            if (src == null) return null;
            Sprite sil;
            if (silhouettes.TryGetValue(src, out sil) && sil != null) return sil;
            var r = src.rect; // 투명한 여백까지 원래 그림 칸 그대로 (textureRect 는 여백을 잘라내서 위치가 어긋남)
            int w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
            var tex = src.texture;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + "_실루엣", wrapMode = TextureWrapMode.Clamp };
            t.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++) { px[i].r = 255; px[i].g = 255; px[i].b = 255; }
            t.SetPixels32(px); t.Apply();
            sil = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
            silhouettes[src] = sil;
            return sil;
        }

        public GameObject root;
        public ScrollRect scroll;
        public RectTransform content;
        public Text progressText;
        public Button closeButton;

        [Header("템플릿 (복제용 원본)")]
        public Text sectionTemplate;
        public RectTransform gridTemplate;
        public GameObject cardTemplate;

        public bool IsOpen { get { return root.activeSelf; } }

        void Start()
        {
            root.SetActive(false);
            closeButton.onClick.AddListener(Close);
        }

        public void Open()
        {
            root.SetActive(true);
            GameManager.I.SetUI(true, true);
            Rebuild();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
        }

        public void Close()
        {
            root.SetActive(false);
            GameManager.I.SetUI(false, false);
        }

        void Rebuild()
        {
            var gm = GameManager.I;
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            progressText.text = gm.collection.Count + " / " + gm.database.creatures.Count + " Discovered";

            for (int g = 0; g < 6; g++)
            {
                var list = gm.database.creatures.FindAll(c => c != null && (int)c.grade == g);
                if (list.Count == 0) continue;
                int found = list.FindAll(c => gm.collection.ContainsKey(c)).Count;

                var h = Instantiate(sectionTemplate, content);
                h.gameObject.SetActive(true);
                // 등급 이름은 흰 글씨, 앞에 등급 색 점
                h.supportRichText = true;
                h.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Names.GradeColor((Grade)g)) + ">●</color> " + Names.GradeNames[g] + "   <size=" + Mathf.RoundToInt(h.fontSize * 0.75f) + ">" + found + " / " + list.Count + "</size>";
                h.color = UITheme.TextMain;

                var grid = Instantiate(gridTemplate, content);
                grid.gameObject.SetActive(true);

                foreach (var c in list)
                {
                    var card = Instantiate(cardTemplate, grid);
                    card.SetActive(true);
                    GameManager.CollectionEntry e;
                    bool has = gm.collection.TryGetValue(c, out e);
                    var texts = card.GetComponentsInChildren<Text>(true);
                    // 아직 못 잡은 건 글자 없이 실루엣만
                    if (texts.Length > 0) texts[0].text = has ? c.displayName : "";
                    if (texts.Length > 1) texts[1].text = has ? "Max ×" + e.bestSize.ToString("0.00") : "";
                    var img = card.GetComponent<Image>();
                    if (img != null) img.color = has ? UITheme.Card : UITheme.GlassOff; // 옅은 칸 (못 찾은 건 더 흐리게)
                    var edge = card.transform.Find("Border");
                    if (edge != null) { var ei = edge.GetComponent<Image>(); if (ei != null) ei.color = has ? UITheme.Edge : UITheme.EdgeOff; } // 테두리 없음
                    var ol = card.GetComponent<Outline>();
                    if (ol != null)
                    {
                        bool glow = has && e.bestTier != SizeTier.Normal;
                        ol.enabled = glow; // 테두리 없음 (특별한 크기로 잡은 것만 빛)
                        ol.effectColor = Names.TierColor(e.bestTier);
                        ol.effectDistance = glow ? new Vector2(5, -5) : new Vector2(3, -3);
                    }
                    var iconT = card.transform.Find("Icon");
                    if (iconT != null)
                    {
                        var im = iconT.GetComponent<Image>();
                        if (has && c.icon != null) { im.sprite = c.icon; im.color = Color.white; }
                        else if (c.icon != null) { im.sprite = Silhouette(c.icon); im.color = new Color(1f, 1f, 1f, 0.16f); } // 못 찾은 건 한 가지 색 실루엣만 (흐린 흰색)
                        else im.color = has ? Names.GradeColor(c.grade) : new Color(0.55f, 0.6f, 0.63f);
                    }
                }
            }
        }
    }
}
