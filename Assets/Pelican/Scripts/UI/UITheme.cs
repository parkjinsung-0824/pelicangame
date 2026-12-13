using UnityEngine;

namespace Pelican
{
    /// 게임 UI 공통 스타일 (Peralta 폰트, 한글은 Orbit 대체, 색, 상자). IMGUI 창들도 이 폰트를 쓰게 함
    /// 색: Tropical Driftwood 팔레트 (크림 돛천 바탕 + 유목 테두리 + 남색 글씨, 강조는 청록·산호·노랑·초록)
    [DefaultExecutionOrder(-2000)]
    public class UITheme : MonoBehaviour
    {
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("UI/Peralta-Regular"); // 한글은 Orbit 으로 자동 대체 (폰트 설정의 대체 폰트)
                if (font == null) font = Resources.Load<Font>("UI/Orbit-Regular");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        static Color Hex(int rgb, float a = 1f) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a); }

        // ---- 팔레트 (Tropical Driftwood) ----
        /// 창·상자 바탕 (크림 돛천)
        public static readonly Color Sailcloth = Hex(0xFFF4DF);
        /// 칸·카드 바탕 (모래)
        public static readonly Color Sand = Hex(0xF2D8A7);
        /// 테두리·진한 글씨 (유목)
        public static readonly Color Driftwood = Hex(0x6B4A2E);
        /// 본문 글씨 (깊은 바다)
        public static readonly Color DeepSea = Hex(0x1E3A5F);
        /// 버튼·선택·밑줄 (석호 청록)
        public static readonly Color Lagoon = Hex(0x2FB3B0);
        /// 중요·경고·가격 (산호)
        public static readonly Color Coral = Hex(0xFF6F59);
        /// 코인·보상·강조 (햇살 노랑)
        public static readonly Color Sunshine = Hex(0xFFC845);
        /// 성공·완료 (야자 초록)
        public static readonly Color Palm = Hex(0x5DBB4E);

        // 예전 이름 (보스 체력바 등에서 씀)
        public static readonly Color Navy = new Color(0.04f, 0.06f, 0.09f, 0.62f);
        public static readonly Color Orange = new Color(1f, 0.55f, 0.25f, 1f);
        public static readonly Color Cream = Sailcloth;
        public static readonly Color Mango = new Color(1f, 0.66f, 0.2f, 1f);
        public static readonly Color Gold = Sunshine;

        // ---- 상자·창 (로비처럼 단순하게: 어두운 반투명 바탕 + 흰 글씨, 테두리·색 없음) ----
        /// 상자·창 바탕 (어두운 반투명)
        public static readonly Color Glass = new Color(0.03f, 0.05f, 0.08f, 0.8f);
        /// 큰 창 바탕
        public static readonly Color GlassStrong = new Color(0.03f, 0.05f, 0.08f, 0.86f);
        /// 칸·카드 바탕 (아주 옅은 흰빛)
        public static readonly Color Card = new Color(1f, 1f, 1f, 0.07f);
        /// 마우스를 올렸을 때 칸
        public static readonly Color GlassHover = new Color(1f, 1f, 1f, 0.15f);
        /// 눌렀을 때 칸
        public static readonly Color GlassPress = new Color(1f, 1f, 1f, 0.22f);
        /// 못 누르는 칸·빈 칸
        public static readonly Color GlassOff = new Color(1f, 1f, 1f, 0.03f);
        /// 테두리 (안 씀: 투명)
        public static readonly Color Edge = new Color(1f, 1f, 1f, 0f);
        /// 골라진 칸 테두리 (얇은 흰 선)
        public static readonly Color EdgeHover = new Color(1f, 1f, 1f, 0.85f);
        /// 흐린 테두리 (안 씀: 투명)
        public static readonly Color EdgeOff = new Color(1f, 1f, 1f, 0f);
        /// 기본 글씨 / 보조 글씨 (흰색 / 흐린 흰색)
        public static readonly Color TextMain = Color.white;
        public static readonly Color TextSub = new Color(1f, 1f, 1f, 0.6f);
        /// 3D 화면 위에 바로 뜨는 글씨 (흰색 + 남색 그림자)
        public static readonly Color OverlayText = Color.white;
        public static readonly Color OverlayShadow = Hex(0x1E3A5F, 0.9f);

        /// 어두운 반투명 상자 (IMGUI, 테두리 없음)
        public static void GlassBox(Rect r, float radius = 10f, bool hover = false, bool strong = false)
        {
            RoundRect(r, strong ? GlassStrong : Glass, radius);
        }

        /// (안 씀) 예전 그라데이션 덧칠. 지금은 아무것도 안 그림
        public static void Sheen(Rect r, float radius, float border = 0f, float strength = 1f) { }

        /// (안 씀) 예전 그림자. 지금은 아무것도 안 그림
        public static void DropShadow(Rect r, float radius, float drop = 4f) { }

        /// (안 씀) 예전 꺾쇠 모서리
        public static void Corners(Rect r, float len = 16f, float th = 2.5f) { }

        /// 글씨 버튼 (IMGUI, 로비처럼): 평소 살짝 흐린 흰 글씨, 마우스를 올리면 진한 흰 글씨 + 글씨 아래 흰 밑줄. 눌렀으면 true
        public static bool GlassButton(Rect r, string text, GUIStyle label)
        {
            bool on = GUI.enabled;
            bool hover = on && r.Contains(Event.current.mousePosition);
            var old = label.normal.textColor;
            label.normal.textColor = new Color(1f, 1f, 1f, !on ? 0.3f : hover ? 1f : 0.78f);
            GUI.Label(r, text, label);
            if (hover && Event.current.type == EventType.Repaint)
            {
                // 글씨 너비만큼 밑줄 (여러 줄이면 가장 긴 줄)
                float w = 0f, h = 0f;
                foreach (var line in text.Split('\n')) { var sz = label.CalcSize(new GUIContent(line)); w = Mathf.Max(w, sz.x); h += sz.y; }
                w = Mathf.Min(w, r.width);
                float x = label.alignment == TextAnchor.MiddleLeft || label.alignment == TextAnchor.UpperLeft || label.alignment == TextAnchor.LowerLeft ? r.x + label.padding.left : r.center.x - w * 0.5f;
                float y = Mathf.Min(r.yMax - 3f, r.center.y + h * 0.5f + 1f);
                GUI.DrawTexture(new Rect(x, y, w, 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, 0f);
            }
            label.normal.textColor = old;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// 가장 중요한 버튼 (IMGUI). 지금은 글씨 버튼과 같은 모양
        public static bool AccentButton(Rect r, string text, GUIStyle label) { return GlassButton(r, text, label); }

        /// 글씨 입력 칸 바탕 (옅은 흰빛 + 아래 흰 선, 로비 코드 입력칸처럼)
        public static void FieldBox(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            RoundRect(r, new Color(1f, 1f, 1f, 0.06f), 6f);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, 0.6f), 0f, 0f);
        }

        /// 입력 칸 글씨 스타일 (흰 글씨, 기본 입력칸 그림 없음)
        public static GUIStyle FieldStyle(GUIStyle baseStyle, int size, TextAnchor align)
        {
            var s = new GUIStyle { font = Font, fontSize = size, alignment = align, clipping = TextClipping.Clip };
            s.normal.textColor = s.hover.textColor = s.focused.textColor = s.active.textColor = Color.white;
            s.padding = new RectOffset(12, 12, 4, 4);
            return s;
        }

        /// 둥근 모서리 사각형 (IMGUI). 테두리는 선만 그리고 안쪽은 따로 채움 (반투명 배경이 테두리색에 물들지 않게)
        public static void RoundRect(Rect r, Color c, float radius, float border = 0f, Color borderColor = default(Color))
        {
            var inner = border > 0f ? new Rect(r.x + border, r.y + border, r.width - border * 2f, r.height - border * 2f) : r;
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, Mathf.Max(0f, radius - border));
            if (border > 0f) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, borderColor, border, radius);
        }

        void OnGUI() { GUI.skin.font = Font; } // 모든 IMGUI 창 기본 폰트
    }
}
