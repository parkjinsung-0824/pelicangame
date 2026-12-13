using UnityEngine;

namespace Pelican
{
    /// 왕자: 약하고 공격 안 함. 수락 루트에선 계속 도망 다니고, 체력 1에서 기절 → 잡아서 인어에게
    public class PrinceBrain : QuestBrain
    {
        public Vector3 home;
        public bool runAway;
        public override bool AllowDeath { get { return false; } }

        public override void Tick(float dt)
        {
            var p = Player;
            if (p == null) return;
            float d = Flat(p.transform.position, transform.position);
            if (runAway && d < 12f)
            {
                Vector3 away = transform.position - p.transform.position; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                Vector3 tgt = KeepOnIsland(transform.position + away.normalized * 4f, home);
                C.Walk(tgt, StoryManager.I.princeSpeed, dt);
            }
            else C.FaceTo(p.transform.position, dt);
        }

        public override void OnDamaged(float amount) { runAway = runAway || StoryManager.I.mermaidRoute == StoryManager.MermaidRoute.Accepted; }

        public override void OnFaint()
        {
            var npc = GetComponent<QuestNPC>(); if (npc != null) npc.enabled = false;
            C.MakeCarryable(ItemKind.Prince);
            GM.Toast("왕자가 기절했다! 잡아서 인어에게 데려가세요");
        }
    }
}
