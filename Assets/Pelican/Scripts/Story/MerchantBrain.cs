using UnityEngine;

namespace Pelican
{
    /// 배 상인: 배 앞 물가에 서 있음. 맞으면 배로 도망 (배를 타고 떠남). 죽이면 배를 빼앗음
    public class MerchantBrain : QuestBrain
    {
        public MerchantShip ship;
        public Vector3 stand;
        public bool fleeing;
        float fleeT;

        public override void Tick(float dt)
        {
            var p = Player;
            if (!fleeing)
            {
                if (Flat(stand, transform.position) > 0.4f) C.Walk(stand, 2f, dt);
                else if (p != null) C.FaceTo(p.transform.position, dt);
                return;
            }
            fleeT -= dt;
            if (ship != null && ship.shipVisual != null) C.Walk(ship.shipVisual.position, 5f, dt);
            if (fleeT <= 0f && !C.grabbed && ship != null) { ship.MerchantBoarded(); Destroy(gameObject); }
        }

        public override void OnDamaged(float amount)
        {
            if (fleeing) return;
            fleeing = true; fleeT = 1.5f;
            if (ship != null) ship.OnMerchantHurt();
        }

        /// 배 상인은 예전처럼 언제든 때릴 수 있음 (퀘스트 섬 NPC 가 아님)
        public override bool Invulnerable { get { return false; } }

        public override void OnKilled() { if (ship != null) ship.OnMerchantKilled(); }
    }
}
