using UnityEngine;

namespace Pelican
{
    /// 비: rainInterval(30분)마다 rainDuration(1분) 동안. 비 오는 동안 큰 개체 확률 증가.
    public class WeatherSystem : MonoBehaviour
    {
        public Light sun;
        [Range(0, 1)] public float rainLightFactor = 0.45f;
        [Tooltip("비 효과 (파티클 등) - 비 올 때만 켜짐")] public GameObject rainEffect;

        float timer, baseIntensity;
        bool raining;

        void Start()
        {
            timer = GameManager.I.balance.rainInterval;
            if (sun != null) baseIntensity = sun.intensity;
            if (rainEffect != null) rainEffect.SetActive(false);
        }

        void Update()
        {
            var gm = GameManager.I;
            timer -= Time.deltaTime;
            if (timer <= 0)
            {
                raining = !raining;
                timer = raining ? gm.balance.rainDuration : gm.balance.rainInterval;
                gm.isRaining = raining;
                if (rainEffect != null) rainEffect.SetActive(raining);
                gm.Toast(raining ? "비가 내린다! 큰 개체가 나올 확률이 올라가요" : "비가 그쳤다");
            }
            if (sun != null) sun.intensity = Mathf.Lerp(sun.intensity, raining ? baseIntensity * rainLightFactor : baseIntensity, Time.deltaTime);
        }

        [ContextMenu("지금 비 내리기 (테스트)")]
        public void RainNow() { if (!raining) timer = 0f; }
    }
}
