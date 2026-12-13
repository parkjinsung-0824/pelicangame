using UnityEngine;

namespace LivingSkies.LowPolyGunPack
{
    /// <summary>
    /// The Viewer scene: one gun at a time on a turntable, with on-screen controls to step through the guns and their
    /// colorways, pull the moving parts apart, drag to turn and scroll to zoom. The controls use Unity's immediate-mode
    /// GUI, so they work with either input system. Keys: Left/Right step guns, Up/Down step colorways, P parts apart,
    /// Space turning on or off. The public methods also work in edit mode (the pack's store pictures are taken with them).
    /// </summary>
    public class GunViewer : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public string name;
            [Tooltip("The gun's prefab in each colorway; the first is its default.")]
            public GameObject[] colorways = new GameObject[0];
            public string[] colorwayNames = new string[0];
            [Tooltip("Where each moving part goes when the parts are pulled apart (gun space: barrel +Z, up +Y). Parts not " +
                     "listed stay; an empty list uses a rough guess by part name.")]
            public PartMove[] apart = new PartMove[0];
        }

        [System.Serializable]
        public struct PartMove
        {
            [Tooltip("The name of the gun's child object.")]
            public string part;
            public Vector3 offset;
        }

        public Entry[] entries = new Entry[0];
        [Tooltip("What turns: the gun is placed under it, centered on it.")]
        public Turntable turntable;
        [Tooltip("Sized to each gun and placed under it.")]
        public Transform pedestal;
        public Camera viewCamera;
        [Tooltip("The camera looks at the turntable from this direction (from the gun to the camera).")]
        public Vector3 viewDirection = new Vector3(0f, 0.22f, -1f);
        public float zoom = 1f;
        [Tooltip("Show the on-screen controls.")]
        public bool showControls = true;

        public int Current { get; private set; }
        public int Colorway { get; private set; }
        public GameObject Shown { get; private set; }
        public float Radius { get; private set; } = 0.5f;
        public bool PartsApart { get; private set; }

        float apart; // 0 together, 1 apart: eases toward PartsApart in play
        Vector3[] restPositions = new Vector3[0];
        Vector3[] travel = new Vector3[0];
        Transform[] parts = new Transform[0];
        Bounds together, apartBounds; // the gun's bounds in its own space, parts together and apart
        bool framedOn;
        GUIStyle title, button, selected;

        // A rough guess for a gun without its own moves (gun space: barrel +Z, up +Y).
        static Vector3 Guess(string part)
        {
            switch (part)
            {
                case "Magazine": return new Vector3(0f, -0.07f, 0.01f);
                case "Slide": return new Vector3(0f, 0f, -0.03f);
                case "ChargingHandle": return new Vector3(0f, 0f, -0.05f);
                case "Bolt": return new Vector3(0f, 0f, -0.07f);
                case "Pump": return new Vector3(0f, 0f, -0.08f);
                case "Bullet": return new Vector3(0f, 0f, 0.03f);
                default: return Vector3.zero;
            }
        }

        void Start() => Show(0, 0);

        /// <summary>Shows entry `index` (wrapping) in colorway `way`.</summary>
        public void Show(int index, int way)
        {
            if (entries.Length == 0 || turntable == null) return;
            Current = (index % entries.Length + entries.Length) % entries.Length;
            var e = entries[Current];
            Colorway = e.colorways.Length == 0 ? 0 : (way % e.colorways.Length + e.colorways.Length) % e.colorways.Length;
            if (Shown != null) { if (Application.isPlaying) Destroy(Shown); else DestroyImmediate(Shown); }
            if (e.colorways.Length == 0 || e.colorways[Colorway] == null) return;
            Shown = Instantiate(e.colorways[Colorway], turntable.transform);
            Shown.name = e.colorways[Colorway].name;
            Shown.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // barrel to the right, right side to the view
            Shown.transform.localPosition = Vector3.zero;
            // the moving parts, at rest, and where each goes apart
            parts = new Transform[Shown.transform.childCount];
            restPositions = new Vector3[parts.Length];
            travel = new Vector3[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = Shown.transform.GetChild(i); restPositions[i] = parts[i].localPosition;
                travel[i] = Guess(parts[i].name);
                if (e.apart.Length > 0)
                {
                    travel[i] = Vector3.zero;
                    foreach (var m in e.apart) if (m.part == parts[i].name) travel[i] = m.offset;
                }
            }
            // the gun's size together and apart: the gun is centered on the turntable's axis and the pedestal put under
            // it, easing between the two as the parts move
            apart = 1f; ApplyParts(); apartBounds = LocalBounds();
            apart = 0f; ApplyParts(); together = LocalBounds();
            apart = PartsApart ? 1f : 0f;
            ApplyParts();
            framedOn = false;
            Frame();
        }

        Bounds LocalBounds()
        {
            var b = new Bounds(); bool first = true;
            var toGun = Shown.transform.worldToLocalMatrix;
            foreach (var mf in Shown.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var m = toGun * mf.transform.localToWorldMatrix; var mb = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1) * 2f - Vector3.one));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        void Place()
        {
            if (Shown == null) return;
            float k = Mathf.SmoothStep(0f, 1f, apart);
            var middle = Vector3.Lerp(together.center, apartBounds.center, k);
            var extents = Vector3.Lerp(together.extents, apartBounds.extents, k);
            Shown.transform.localPosition = -(Shown.transform.localRotation * middle);
            Radius = Mathf.Max(0.02f, extents.magnitude);
            if (pedestal != null)
            {
                pedestal.localScale = new Vector3(Radius * 1.3f, Radius * 0.03f, Radius * 1.3f);
                pedestal.position = turntable.transform.position - Vector3.up * (extents.y + Radius * 0.12f);
            }
        }

        /// <summary>Pulls the moving parts apart (or puts them back); instantly outside play.</summary>
        public void SetPartsApart(bool on)
        {
            PartsApart = on;
            if (!Application.isPlaying) { apart = on ? 1f : 0f; ApplyParts(); }
        }

        /// <summary>Turns the turntable to an angle (degrees about up; 0 shows the gun's right side to the default view).</summary>
        public void SetAngle(float degrees)
        {
            if (turntable != null) turntable.transform.rotation = Quaternion.Euler(0f, degrees, 0f);
        }

        /// <summary>Frames the whole gun from viewDirection.</summary>
        public void Frame()
        {
            if (viewCamera == null || turntable == null) return;
            float half = Mathf.Deg2Rad * Mathf.Min(viewCamera.fieldOfView, Camera.VerticalToHorizontalFieldOfView(viewCamera.fieldOfView, viewCamera.aspect)) / 2f;
            float distance = Radius / Mathf.Sin(half) * 1.05f * zoom;
            // a little low of the gun's middle, so the pedestal under it shows too
            Place(turntable.transform.position - Vector3.up * Radius * 0.12f, viewDirection, distance);
        }

        /// <summary>Points the camera at a world point from a direction, `size` meters either side in view (a close-up).
        /// Stays until the next Show.</summary>
        public void FrameOn(Vector3 point, Vector3 fromDirection, float size)
        {
            if (viewCamera == null) return;
            framedOn = true;
            float half = Mathf.Deg2Rad * viewCamera.fieldOfView / 2f;
            Place(point, fromDirection, size / Mathf.Tan(half));
        }

        void Place(Vector3 target, Vector3 fromDirection, float distance)
        {
            var dir = fromDirection.normalized;
            viewCamera.transform.position = target + dir * distance;
            viewCamera.transform.rotation = Quaternion.LookRotation(-dir);
            viewCamera.nearClipPlane = Mathf.Max(0.003f, distance * 0.02f);
            viewCamera.farClipPlane = distance * 4f + 10f;
        }

        void ApplyParts()
        {
            float k = Mathf.SmoothStep(0f, 1f, apart);
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].localPosition = restPositions[i] + travel[i] * k;
            Place();
        }

        void Update()
        {
            float target = PartsApart ? 1f : 0f;
            if (!Mathf.Approximately(apart, target)) { apart = Mathf.MoveTowards(apart, target, Time.deltaTime * 4f); ApplyParts(); }
        }

        void LateUpdate() { if (!framedOn) Frame(); }

        void OnGUI()
        {
            if (entries.Length == 0) return;
            if (showControls) DrawControls();
            HandleInput();
        }

        void DrawControls()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                title.normal.textColor = Color.white;
                button = new GUIStyle(GUI.skin.button);
                selected = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
                selected.normal.textColor = selected.hover.textColor = new Color(1f, 0.85f, 0.4f);
            }
            int u = Mathf.Max(18, Screen.height / 30); // a unit of size, so the controls scale with the screen
            title.fontSize = u; button.fontSize = selected.fontSize = Mathf.RoundToInt(u * 0.65f);

            var e = entries[Current];
            float w = Screen.width;
            if (GUI.Button(new Rect(u, Screen.height - u * 2.6f, u * 2.2f, u * 1.6f), "<", button)) Show(Current - 1, 0);
            if (GUI.Button(new Rect(w - u * 3.2f, Screen.height - u * 2.6f, u * 2.2f, u * 1.6f), ">", button)) Show(Current + 1, 0);
            GUI.Label(new Rect(0, Screen.height - u * 2.6f, w, u * 1.6f), $"{e.name}   ({Current + 1}/{entries.Length})", title);

            // colorways, centered above the name
            if (e.colorwayNames.Length > 1)
            {
                float bw = u * 4f, gap = u * 0.3f, total = e.colorwayNames.Length * bw + (e.colorwayNames.Length - 1) * gap;
                for (int i = 0; i < e.colorwayNames.Length; i++)
                {
                    var r = new Rect((w - total) / 2f + i * (bw + gap), Screen.height - u * 4.3f, bw, u * 1.3f);
                    if (GUI.Button(r, e.colorwayNames[i], i == Colorway ? selected : button)) Show(Current, i);
                }
            }
            if (turntable != null && GUI.Button(new Rect(u, u, u * 6f, u * 1.3f), turntable.paused ? "Turn: off" : "Turn: on", button))
                turntable.paused = !turntable.paused;
            if (GUI.Button(new Rect(u * 7.4f, u, u * 7f, u * 1.3f), PartsApart ? "Parts: apart" : "Parts: together", button))
                SetPartsApart(!PartsApart);
        }

        // drag to turn, scroll to zoom, keys to step (also while the controls are hidden)
        void HandleInput()
        {
            var ev = Event.current;
            if (ev.type == EventType.MouseDrag && ev.button == 0 && turntable != null)
            {
                turntable.transform.Rotate(0f, -ev.delta.x * 0.4f, 0f, Space.World);
                ev.Use();
            }
            else if (ev.type == EventType.ScrollWheel)
            {
                zoom = Mathf.Clamp(zoom * (1f + ev.delta.y * 0.05f), 0.35f, 3f);
                ev.Use();
            }
            else if (ev.type == EventType.KeyDown)
            {
                if (ev.keyCode == KeyCode.RightArrow) Show(Current + 1, 0);
                else if (ev.keyCode == KeyCode.LeftArrow) Show(Current - 1, 0);
                else if (ev.keyCode == KeyCode.UpArrow) Show(Current, Colorway + 1);
                else if (ev.keyCode == KeyCode.DownArrow) Show(Current, Colorway - 1);
                else if (ev.keyCode == KeyCode.P) SetPartsApart(!PartsApart);
                else if (ev.keyCode == KeyCode.Space && turntable != null) turntable.paused = !turntable.paused;
                else return;
                ev.Use();
            }
        }
    }
}
