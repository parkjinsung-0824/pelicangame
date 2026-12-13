using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pelican
{
    /// 버튼·칸 모양 (uGUI, 로비처럼 단순하게).
    /// textOnly: 바탕 없이 글씨만 (마우스를 올리면 글씨가 진해지고 밑줄은 UnderlineHover 가 그음)
    /// 칸(카드): 옅은 흰빛 칸, 마우스를 올리면 조금 밝아짐 · 골라지면(selected) 얇은 흰 테두리 · 못 누르면 흐려짐
    public class GlassButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("바탕 (옅은 칸)")] public Image fill;
        [Tooltip("골라졌을 때만 보이는 얇은 흰 테두리")] public Image edge;
        [Tooltip("(안 씀) 예전 꺾쇠 모서리")] public Image corners;
        [Tooltip("골라진 칸 (흰 테두리)")] public bool selected;
        [Tooltip("바탕 없이 글씨만 있는 버튼")] public bool textOnly;
        Button btn;
        bool over, down;

        void Awake()
        {
            btn = GetComponent<Button>();
            if (fill == null) fill = GetComponent<Image>();
        }

        void OnEnable() { over = down = false; Apply(); }

        public void OnPointerEnter(PointerEventData e) { over = true; Apply(); }
        public void OnPointerExit(PointerEventData e) { over = false; down = false; Apply(); }
        public void OnPointerDown(PointerEventData e) { down = true; Apply(); }
        public void OnPointerUp(PointerEventData e) { down = false; Apply(); }

        void LateUpdate() { Apply(); } // 살 수 있는지 등이 바뀌면 바로 반영

        void Apply()
        {
            bool on = btn == null || btn.interactable;
            if (corners != null) corners.enabled = false;
            if (textOnly)
            {
                if (fill != null) fill.color = new Color(1f, 1f, 1f, 0f); // 바탕 없음 (눌리는 영역만)
                if (edge != null) edge.enabled = false;
                return;
            }
            if (fill != null) fill.color = !on ? UITheme.GlassOff : down ? UITheme.GlassPress : over || selected ? UITheme.GlassHover : UITheme.Card;
            if (edge != null) { edge.enabled = on && selected; edge.color = UITheme.EdgeHover; }
        }
    }
}
