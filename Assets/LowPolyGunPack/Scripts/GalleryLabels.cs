using UnityEngine;

namespace LivingSkies.LowPolyGunPack
{
    /// <summary>Draws a name under each gun in the Gallery scene, in screen space (no font assets needed).</summary>
    public class GalleryLabels : MonoBehaviour
    {
        [System.Serializable]
        public class Label
        {
            public string text;
            public Transform anchor;
        }

        public Camera viewCamera;
        public Label[] labels = new Label[0];
        public Color color = new Color(0.92f, 0.93f, 0.95f);

        GUIStyle style;

        void OnGUI()
        {
            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
                style.normal.textColor = color;
            }
            style.fontSize = Mathf.Max(11, Screen.height / 60);
            foreach (var l in labels)
            {
                if (l == null || l.anchor == null) continue;
                var p = cam.WorldToScreenPoint(l.anchor.position);
                if (p.z <= 0f) continue;
                GUI.Label(new Rect(p.x - 120f, Screen.height - p.y, 240f, style.fontSize * 2f), l.text, style);
            }
        }
    }
}
