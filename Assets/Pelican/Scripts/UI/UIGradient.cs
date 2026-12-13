using UnityEngine;
using UnityEngine.UI;

namespace Pelican
{
    /// UI 위아래 그라데이션: 지금 색(마우스 올림·선택 등으로 바뀌는 색 포함)을 기준으로 위쪽은 살짝 밝게, 아래쪽은 살짝 어둡게.
    /// Image·Text 어디에 붙여도 됨 (9-slice 이미지도 됨)
    [DisallowMultipleComponent]
    public class UIGradient : BaseMeshEffect
    {
        [Tooltip("위쪽을 흰색 쪽으로 밝히는 정도")] [Range(0f, 1f)] public float topLight = 0.35f;
        [Tooltip("아래쪽을 어둡게 하는 정도")] [Range(0f, 1f)] public float bottomShade = 0.07f;
        [Tooltip("아래쪽을 물들이는 색 (기본: 어둡게만)")] public Color bottomTint = Color.black;

        static readonly System.Collections.Generic.List<UIVertex> verts = new System.Collections.Generic.List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            verts.Clear();
            vh.GetUIVertexStream(verts);
            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < verts.Count; i++) { float y = verts[i].position.y; if (y < yMin) yMin = y; if (y > yMax) yMax = y; }
            float h = Mathf.Max(0.0001f, yMax - yMin);
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                float t = (v.position.y - yMin) / h; // 0 = 아래, 1 = 위
                Color c = v.color;
                Color top = Color.Lerp(c, Color.white, topLight); top.a = c.a;
                Color bot = Color.Lerp(c, bottomTint, bottomShade); bot.a = c.a;
                v.color = Color.Lerp(bot, top, t);
                verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }
    }
}
