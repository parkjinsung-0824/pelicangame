using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LivingSkies.LowPolyGunPack
{
    /// <summary>
    /// The demo scenes' picture keys: H hides or shows the on-screen names and controls, F12 saves a picture of the view
    /// at twice the screen's size into a Screenshots folder (beside Assets in the Editor, in the player's data folder in a
    /// build). Keys are read through the immediate-mode GUI, so they work with either input system.
    /// </summary>
    public class PictureKeys : MonoBehaviour
    {
        [Tooltip("The picture's size as a multiple of the screen's.")]
        [Range(1, 4)] public int superSize = 2;
        [Tooltip("What H hides (either may be empty).")]
        public GunViewer viewer;
        public GalleryLabels labels;

        void OnGUI()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.H)
            {
                if (viewer != null) viewer.showControls = !viewer.showControls;
                if (labels != null) labels.enabled = !labels.enabled;
                e.Use();
            }
            else if (e.keyCode == KeyCode.F12)
            {
                string root = Application.isEditor ? Path.GetDirectoryName(Application.dataPath) : Application.persistentDataPath;
                string dir = Path.Combine(root, "Screenshots");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, $"{SceneManager.GetActiveScene().name}_{System.DateTime.Now:yyyyMMdd_HHmmss}.png");
                ScreenCapture.CaptureScreenshot(file, superSize);
                Debug.Log("Picture saved: " + file);
                e.Use();
            }
        }
    }
}
