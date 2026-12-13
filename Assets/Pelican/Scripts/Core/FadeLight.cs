using UnityEngine;

namespace Pelican
{
    /// 잠깐 켜졌다 서서히 꺼지는 빛
    public class FadeLight : MonoBehaviour
    {
        public float time = 0.6f;
        Light l; float i0, t;
        void Start() { l = GetComponent<Light>(); if (l != null) i0 = l.intensity; }
        void Update() { t += Time.deltaTime; if (l != null) l.intensity = i0 * Mathf.Clamp01(1f - t / time); }
    }
}
