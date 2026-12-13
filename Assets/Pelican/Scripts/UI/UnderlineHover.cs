using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pelican
{
    /// 글씨 버튼: 마우스를 올리면 밑줄이 왼쪽에서 오른쪽으로 쓱 그어지고, 떼면 오른쪽으로 쓱 빠져나감. 글씨도 살짝 밝아짐
    public class UnderlineHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("밑줄 (글씨 너비만큼, 아래쪽)")] public RectTransform line;
        [Tooltip("글씨")] public Graphic label;
        [Tooltip("그어지는 시간 (초)")] public float duration = 0.32f;
        [Tooltip("평소 글씨 투명도")] [Range(0f, 1f)] public float idleAlpha = 0.78f;

        bool over;
        float p; // 0~1 밑줄 진행

        void OnEnable() { over = false; p = 0f; Apply(); }

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            if (p <= 0.001f && line != null) SetPivot(0f); // 왼쪽에서부터 그어짐
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = false;
            if (line != null) SetPivot(1f); // 오른쪽으로 빠져나감
        }

        void SetPivot(float x)
        {
            var r = line.rect; var old = line.pivot;
            line.pivot = new Vector2(x, old.y);
            line.anchoredPosition += new Vector2((x - old.x) * r.width, 0f); // 자리는 그대로
        }

        void Update()
        {
            float target = over ? 1f : 0f;
            if (Mathf.Approximately(p, target)) return;
            p = Mathf.MoveTowards(p, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, duration));
            Apply();
        }

        void Apply()
        {
            float e = 1f - Mathf.Pow(1f - p, 3f); // 빠르게 시작해서 부드럽게 멈춤
            if (line != null) line.localScale = new Vector3(e, 1f, 1f);
            if (label != null) { var c = label.color; c.a = Mathf.Lerp(idleAlpha, 1f, e); label.color = c; }
        }
    }
}
