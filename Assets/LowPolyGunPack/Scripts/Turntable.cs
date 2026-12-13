using UnityEngine;

namespace LivingSkies.LowPolyGunPack
{
    /// <summary>Turns its object steadily about the world's up axis. Used by the demo scenes.</summary>
    public class Turntable : MonoBehaviour
    {
        [Tooltip("Degrees per second; negative turns the other way.")]
        public float degreesPerSecond = 25f;

        [Tooltip("Pauses the turning without disabling the component.")]
        public bool paused;

        void Update()
        {
            if (!paused) transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
        }
    }
}
