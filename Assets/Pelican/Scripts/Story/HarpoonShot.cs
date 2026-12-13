using UnityEngine;

namespace Pelican
{
    /// 고래용 작살: 맞은 자리에 박혀 있다가 1초 뒤 폭발 (고래는 5방이면 죽음). 고래가 아닌 생물에겐 데미지 없음
    public class HarpoonShot : MonoBehaviour
    {
        Creature target;
        float t, damage;

        public static void Hit(Creature c, Vector3 point)
        {
            var g = Placeholder.Part(PrimitiveType.Cylinder, null, point, new Vector3(0.12f, 0.6f, 0.12f), new Color(0.45f, 0.3f, 0.18f));
            g.name = "박힌 작살";
            g.transform.rotation = Quaternion.LookRotation(Vector3.up) * Quaternion.Euler(Random.Range(-30f, 30f), Random.Range(-30f, 30f), 0f);
            g.transform.SetParent(c.transform, true);
            var h = g.AddComponent<HarpoonShot>();
            h.target = c;
            bool whale = c.brain is WhaleBrain;
            h.damage = whale ? c.maxHp * 0.2f + 1f : 0f;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t < 1f) return;
            if (damage > 0f && target != null && !target.dead) target.Damage(damage, false);
            QuestFx.Boom(transform.position, 3f);
            Destroy(gameObject);
        }
    }
}
