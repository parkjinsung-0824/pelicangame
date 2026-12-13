using UnityEngine;

namespace Pelican
{
    /// 어미 펠리컨: 섬 꼭대기에 가만히. 펠리컨 게임이 시작되면 쫓아와서 물기 (패턴은 나중에 추가)
    public class MotherPelicanBrain : QuestBrain
    {
        public Vector3 home, center;
        public bool fighting;

        public void StartFight()
        {
            fighting = true;
            var p = Player;
            float s = p != null ? p.size : 1f;
            StoryManager.I.ScaleMother(C, s * StoryManager.I.motherScale);
            float hp = Mathf.Max(300f * GameBalance.NumberScale, StoryManager.I.IslandDps(4) * StoryManager.I.motherHpShakeSeconds); // 펠리컨 섬 난이도로 고정
            C.maxHp = hp; C.hp = hp;
        }

        public override void Tick(float dt)
        {
            var p = Player;
            if (p == null) return;
            if (!fighting)
            {
                if (Flat(home, transform.position) > 0.5f) C.Walk(home, 2f, dt); // 싸우기 전엔 펠리컨 쪽으로 몸을 돌리지 않음
                return;
            }
            float reach = 1.2f * Mathf.Max(1f, p.size) * Mathf.Max(1f, StoryManager.I.motherScale); // 몸이 큰 만큼 부리도 멀리 닿음
            float d = Flat(p.transform.position, transform.position);
            if (d > reach * 0.8f) C.Walk(KeepOnIsland(p.transform.position, center), StoryManager.I.motherSpeed * Mathf.Sqrt(Mathf.Max(1f, p.size)), dt);
            else C.FaceTo(p.transform.position, dt);
            TryAttackPlayer(reach, StoryManager.I.motherBitePct, 1.5f, dt);
        }

        public override bool BossFighting { get { return fighting; } }
        public override bool ExplodeOnDeath { get { return true; } } // 보스: 죽으면 몸이 터짐

        /// 말 걸기 전엔 무적 (펠리컨 게임이 시작되면 맞음)
        public override bool Invulnerable { get { return !talked && !fighting; } }

        public override void OnKilled()
        {
            var npc = GetComponent<QuestNPC>(); if (npc != null) npc.enabled = false;
            StoryManager.I.OnMotherKilled(transform.position);
        }
    }
}
