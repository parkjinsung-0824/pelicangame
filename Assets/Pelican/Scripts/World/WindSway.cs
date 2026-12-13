using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 바람: 풀·덤불·꽃이 밑동(피벗)을 축으로 살랑살랑 흔들림 (플레이 중에만)
    /// 바람이 지나가는 것처럼 위치마다 박자가 조금씩 다르게 흔들리고, 가끔 센 바람(돌풍)이 지나감
    /// 대상: 지정한 부모들의 자식 + 씬 맨 위에 직접 놓은 풀·덤불·꽃(이름으로 찾음)
    public class WindSway : MonoBehaviour
    {
        [Tooltip("이 오브젝트들의 자식이 흔들림 (예: Grass (풀), Undergrowth (덤불·꽃))")] public List<Transform> groups = new List<Transform>();
        [Tooltip("씬 맨 위에 직접 놓은 것 중 이름이 이걸로 시작하면 같이 흔들림")] public string[] rootNamePrefixes = { "Grass", "Plant", "Bush", "Flowers" };

        [Header("바람")]
        [Tooltip("바람 방향 (월드, 수평)")] public Vector3 windDirection = new Vector3(1f, 0f, 0.4f);
        [Tooltip("흔들리는 빠르기")] public float speed = 1.6f;
        [Tooltip("바람이 지나가는 물결 크기 (작을수록 넓은 물결)")] public float waveScale = 0.12f;
        [Tooltip("돌풍 세기 (0 = 없음)")] public float gust = 0.6f;

        [Header("흔들리는 각도 (도)")]
        public float grassAngle = 7f;
        public float flowerAngle = 8f;
        public float plantAngle = 5f;
        public float bushAngle = 2.5f;

        struct Item { public Transform t; public Quaternion rest; public float amp; public float phase; public float rate; }
        readonly List<Item> items = new List<Item>();

        void Start()
        {
            foreach (var g in groups) if (g != null) foreach (Transform ch in g) Add(ch);
            foreach (var r in gameObject.scene.GetRootGameObjects())
                foreach (var p in rootNamePrefixes)
                    if (r.name.StartsWith(p)) { Add(r.transform); break; }
        }

        float AngleFor(string n)
        {
            if (n.StartsWith("Grass")) return grassAngle;
            if (n.StartsWith("Flower")) return flowerAngle;
            if (n.StartsWith("Plant")) return plantAngle;
            if (n.StartsWith("Bush")) return bushAngle;
            return plantAngle;
        }

        void Add(Transform t)
        {
            var it = new Item();
            it.t = t; it.rest = t.localRotation; it.amp = AngleFor(t.name);
            it.phase = Random.value * 6.2832f;
            it.rate = Random.Range(0.85f, 1.15f);
            items.Add(it);
        }

        void Update()
        {
            Vector3 wd = windDirection; wd.y = 0f;
            if (wd.sqrMagnitude < 1e-4f) wd = Vector3.right;
            wd.Normalize();
            Vector3 axis = Vector3.Cross(Vector3.up, wd); // 이 축으로 기울면 바람 방향으로 눕음
            float t = Time.time * speed;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.t == null) continue;
                Vector3 p = it.t.position;
                float along = Vector3.Dot(p, wd) * waveScale;
                float g = gust > 0f ? gust * Mathf.Max(0f, Mathf.Sin(t * 0.23f - along * 0.35f)) : 0f; // 천천히 지나가는 돌풍
                float sway = Mathf.Sin(t * it.rate - along + it.phase * 0.3f) * 0.7f + Mathf.Sin(t * 2.3f * it.rate + it.phase) * 0.3f;
                float ang = it.amp * (0.35f + sway * 0.65f + g); // 바람 쪽으로 살짝 기운 채 흔들림
                Quaternion world = Quaternion.AngleAxis(ang, axis);
                // 부모 회전을 고려해서 월드 기준으로 기울임
                Quaternion parentRot = it.t.parent != null ? it.t.parent.rotation : Quaternion.identity;
                it.t.localRotation = Quaternion.Inverse(parentRot) * world * parentRot * it.rest;
            }
        }

        void OnDisable()
        {
            foreach (var it in items) if (it.t != null) it.t.localRotation = it.rest;
        }
    }
}
