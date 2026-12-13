using UnityEngine;

namespace Pelican
{
    /// 모닥불 불꽃 일렁임 + 불빛 깜빡임
    public class CampfireFlicker : MonoBehaviour
    {
        public Light fireLight;
        public Transform flame;
        public float speed = 3f;

        float baseIntensity;
        Vector3 baseScale;
        Campfire fire;
        [Tooltip("장작 하나당 불꽃이 커지는 비율")] public float scalePerLog = 0.18f;
        [Tooltip("장작 하나당 불빛이 세지는 비율")] public float lightPerLog = 0.35f;

        void Start()
        {
            if (fireLight != null) baseIntensity = fireLight.intensity;
            if (flame != null) baseScale = flame.localScale;
            fire = GetComponent<Campfire>();
            if (fire == null) fire = GetComponentInParent<Campfire>();
        }

        void Update()
        {
            float t = Time.time * speed;
            float n = Mathf.PerlinNoise(t, 0.3f);
            float b = fire != null ? fire.VisualBoost : 0f; // 장작을 넣으면 불이 커짐
            if (fireLight != null) fireLight.intensity = baseIntensity * (0.75f + n * 0.5f) * (1f + lightPerLog * b);
            if (flame != null)
            {
                float h = Mathf.PerlinNoise(0.7f, t * 1.3f);
                float k = 1f + scalePerLog * b;
                flame.localScale = new Vector3(baseScale.x * (0.9f + n * 0.2f), baseScale.y * (0.8f + h * 0.4f), baseScale.z * (0.9f + n * 0.2f)) * k;
                flame.localRotation = Quaternion.Euler(0f, t * 40f, 0f);
            }
        }
    }
}
