using UnityEngine;

namespace Pelican
{
    /// 고래섬 고래: 섬 주위를 빙빙 헤엄침. 맞으면 잠깐 빨라짐
    public class WhaleBrain : QuestBrain
    {
        public Vector3 center;
        public float radius = 50f, angle, dir = 1f;
        float panic;

        public override void Tick(float dt)
        {
            panic -= dt;
            float spd = panic > 0f ? 9f : 4f;
            angle += dir * spd / Mathf.Max(5f, radius) * dt;
            Vector3 tgt = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            tgt.y = (Spawner.I != null ? Spawner.I.WaterY : Sea.Level) - 1.5f;
            C.Walk(tgt, spd, dt);
        }

        bool engaged; // 한 번 맞으면 보스전 시작
        public override void OnDamaged(float amount) { panic = 4f; engaged = true; }
        public override bool BossFighting { get { return engaged; } }
        public override void OnKilled() { StoryManager.I.OnWhaleKilled(); }
        public override bool ExplodeOnDeath { get { return true; } } // 보스: 죽으면 몸이 터짐
    }
}
