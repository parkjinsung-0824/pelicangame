using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 드론 날개 돌리기: 이름이 Rotor 로 시작하는 자식들을 위쪽 축으로 돌림 (옆 날개끼리 반대 방향). speed 0 이면 멈춤
    public class DroneRotors : MonoBehaviour
    {
        [Tooltip("돌아가는 빠르기 (도/초)")] public float speed;
        Transform[] rotors;

        void Awake()
        {
            var l = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Rotor")) l.Add(t);
            rotors = l.ToArray();
        }

        void Update()
        {
            if (rotors == null || Mathf.Abs(speed) < 0.01f) return;
            float a = speed * Time.deltaTime;
            for (int i = 0; i < rotors.Length; i++) rotors[i].Rotate(0f, 0f, (i % 2 == 0 ? a : -a), Space.Self);
        }
    }
}
