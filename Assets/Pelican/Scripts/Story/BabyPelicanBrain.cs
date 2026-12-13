using UnityEngine;

namespace Pelican
{
    /// 작은 펠리컨: 둥지 근처를 돌아다니다가 가까이 오면 쫓아와서 부리로 쪼기
    public class BabyPelicanBrain : QuestBrain
    {
        public Vector3 home, center;
        Vector3 wander; float wanderT;

        public override void Tick(float dt)
        {
            var p = Player;
            if (p == null) return;
            float d = Flat(p.transform.position, transform.position);
            if (d < StoryManager.I.babyAggroRange)
            {
                if (d > 0.9f) C.Walk(KeepOnIsland(p.transform.position, center), StoryManager.I.babySpeed, dt);
                else C.FaceTo(p.transform.position, dt);
                TryAttackPlayer(1.0f, StoryManager.I.babyPeckPct, 1f, dt);
                return;
            }
            wanderT -= dt;
            if (wanderT <= 0f) { wanderT = Random.Range(2f, 5f); Vector2 r = Random.insideUnitCircle * 5f; wander = KeepOnIsland(home + new Vector3(r.x, 0f, r.y), center); }
            C.Walk(wander, StoryManager.I.babySpeed * 0.4f, dt);
        }
    }
}
