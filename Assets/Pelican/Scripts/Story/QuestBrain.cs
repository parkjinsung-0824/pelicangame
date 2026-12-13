using UnityEngine;

namespace Pelican
{
    /// 퀘스트 생물(인어·왕자·해적·고래·펠리컨·상인)의 행동. Creature 의 기본 AI 대신 이걸 매 프레임 실행함
    public abstract class QuestBrain : MonoBehaviour
    {
        [System.NonSerialized] public Creature C;
        /// false 면 체력 1에서 기절 (죽지 않음)
        public virtual bool AllowDeath { get { return true; } }
        /// 펠리컨이 이 NPC 에게 한 번이라도 말을 걸었는지 (QuestNPC 가 말 걸 때 켬)
        [System.NonSerialized] public bool talked;
        /// true 면 아무 데미지도 안 받음 (물기·총·작살·밀림 전부 안 통함).
        /// 대화할 수 있는 퀘스트 NPC 는 말을 걸기 전까지 무적 (대화만 됨)
        public virtual bool Invulnerable { get { return !talked && GetComponent<QuestNPC>() != null; } }
        public abstract void Tick(float dt);
        public virtual void OnDamaged(float amount) { }
        public virtual void OnFaint() { }
        public virtual void OnKilled() { }
        /// 보스전 중이면 true → 화면 위 체력바 (BossHealthBar)
        public virtual bool BossFighting { get { return false; } }
        /// true 면 죽을 때 몸이 터짐 (살덩이 조각·피, 시체 안 남고 시체값은 바로 지갑으로)
        public virtual bool ExplodeOnDeath { get { return false; } }
        /// true 면 피가 안 나옴 (해골 등)
        public virtual bool NoBlood { get { return false; } }
        /// true 면 죽을 때 시체를 만들지 않고 OnKilled 에서 직접 처리 (해골: 무너지는 모션 → 사라짐)
        public virtual bool CustomDeath { get { return false; } }
        /// 보스가 아닌 퀘스트 생물(해골 등)은 총 데미지를 줄이지 않음
        public virtual bool IsBoss { get { return true; } }

        protected GameManager GM { get { return GameManager.I; } }
        protected PelicanStats Player { get { return GameManager.I != null ? GameManager.I.player : null; } }

        protected static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        /// 펠리컨을 무는 공격 (가까우면 cooldown 마다 데미지)
        protected float attackCd;
        protected bool TryAttackPlayer(float reach, float damagePctOfMaxHp, float cooldown, float dt)
        {
            attackCd -= dt;
            var p = Player;
            if (p == null || attackCd > 0f) return false;
            if (Flat(p.transform.position, transform.position) > reach + 0.5f * p.size) return false;
            attackCd = cooldown;
            p.TakeDamage(p.MaxHp * damagePctOfMaxHp);
            return true;
        }

        /// 섬 위에서만 다니도록: 목표 지점이 물이면 섬 중심 쪽으로 당김
        protected Vector3 KeepOnIsland(Vector3 target, Vector3 islandCenter)
        {
            var s = Spawner.I;
            if (s == null) return target;
            for (int i = 0; i < 12; i++)
            {
                float g = s.GroundY(target);
                if (g > Sea.Level + 0.3f) { target.y = g; return target; }
                target = Vector3.Lerp(target, islandCenter, 0.25f);
            }
            target = islandCenter; float gg = s.GroundY(target); if (gg > -50f) target.y = gg;
            return target;
        }
    }
}
