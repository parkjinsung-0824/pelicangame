using UnityEngine;

namespace Pelican
{
    /// 연못: 생물(시체)·버섯·코인을 넣으면 그 돈이 바로 내 지갑에 들어옴 (섬 업그레이드 미끼는 게임에서 삭제됨)
    [RequireComponent(typeof(Collider))]
    public class Pond : MonoBehaviour
    {
        [Tooltip("코인이 튀어나오는 거리 (플레이어가 없을 때 연못 중심 기준)")] public float exitRadius = 2.3f;
        [Tooltip("연못 바깥 가장자리에서 몇 m 더 나가서 떨어지는지")] public float outsideMargin = 0.8f;
        [Tooltip("날버섯을 넣으면 나오는 돈")] public int mushroomPrice = 30;
        [Tooltip("구운 버섯을 넣으면 나오는 돈")] public int cookedMushroomPrice = 90;

        float outerRadius = -1f;

        void OnTriggerStay(Collider other)
        {
            var w = other.GetComponentInParent<WorldItem>();
            if (w == null || !w.OnGround) return;
            var gm = GameManager.I;
            if (w.kind == ItemKind.Corpse && w.creature != null)
            {
                int v = w.creature.Price;
                string n = w.creature.data.displayName;
                Consume(w);
                Pop(v);
                gm.Toast(n + " → 코인 " + v);
                Say(n + "\n+" + v.ToString("N0") + " coins", new Color(1f, 0.85f, 0.25f));
            }
            else if (w.kind == ItemKind.Mushroom)
            {
                // 버섯: 날것 30, 구운 것 90
                int v = w.cookedItem ? cookedMushroomPrice : mushroomPrice;
                string n = w.DisplayName;
                Consume(w);
                Pop(v);
                gm.Toast(n + " → 코인 " + v);
                Say(n + "\n+" + v.ToString("N0") + " coins", new Color(1f, 0.85f, 0.25f));
            }
            else if (w.kind == ItemKind.Coin)
            {
                // 코인 덩어리: 바로 내 지갑으로
                int v = w.coinAmount;
                Consume(w);
                Pop(v);
                gm.Toast("+" + v + " 코인");
                Say("+" + v.ToString("N0") + " coins", new Color(1f, 0.85f, 0.25f));
            }
        }

        static void Consume(WorldItem w)
        {
            w.held = true; // 같은 프레임 중복 처리 방지
            Destroy(w.gameObject);
        }

        /// 연못 위에 결과 글자 띄우기
        void Say(string s, Color col)
        {
            DamagePopup.SpawnText(transform.position + Vector3.up * 3f, s, col, 2.6f, 3f);
        }

        /// 튀어나올 자리: 내 위치에서 가장 가까운 연못 바깥 (돌 테두리 밖)
        Vector3 ExitPos(out Vector3 vel)
        {
            if (outerRadius < 0f)
            {
                outerRadius = exitRadius;
                var par = transform.parent != null ? transform.parent : transform;
                foreach (var c in par.GetComponentsInChildren<Collider>())
                    if (!c.isTrigger) outerRadius = Mathf.Max(outerRadius, Mathf.Max(c.bounds.extents.x, c.bounds.extents.z));
            }
            Vector3 center = transform.position;
            Vector3 dir = Vector3.forward;
            var gm = GameManager.I;
            if (gm != null && gm.player != null)
            {
                Vector3 d = gm.player.transform.position - center; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) dir = d.normalized;
            }
            Vector3 p = center + dir * (outerRadius + outsideMargin);
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out hit, 40f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + 0.6f;
            else p.y = center.y + 1f;
            vel = dir * 1.5f + Vector3.up * 2.5f; // 바깥쪽으로 살짝 뿅
            return p;
        }

        /// 연못에서 쓸 수 없는 건 밖으로 다시 튕겨냄
        void Eject(WorldItem w)
        {
            Vector3 vel;
            w.transform.position = ExitPos(out vel);
            if (w.rb != null) w.rb.linearVelocity = vel;
        }

        /// 돈을 바로 내 지갑에 넣음 (코인이 튀어나오지 않음)
        void Pop(int amount)
        {
            if (amount <= 0) return;
            GameManager.I.AddCoinsAt(amount, transform.position);
        }
    }
}
