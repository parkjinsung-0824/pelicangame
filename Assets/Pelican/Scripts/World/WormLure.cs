using UnityEngine;

namespace Pelican
{
    /// 던진 버섯(예전엔 지렁이 미끼): 물에 닿으면 사라지면서 1분 동안 희귀하고 큰 물고기들이 모여듦
    public class WormLure : MonoBehaviour
    {
        float t;
        void Update()
        {
            t += Time.deltaTime;
            if (t < 0.1f) return;
            if (transform.position.y < Sea.Level + 0.1f && Spawner.I != null)
            {
                var B = GameManager.I.balance;
                Vector3 c = new Vector3(transform.position.x, Sea.Level, transform.position.z);
                Spawner.I.SpawnLured(c, B.wormFishCount, B.wormZoneBonus, B.wormTierMult, B.wormDuration);
                var wi = GetComponent<WorldItem>();
                string what = wi != null && wi.kind == ItemKind.Mushroom ? "버섯" : "미끼";
                GameManager.I.Toast(what + " 냄새에 물고기들이 몰려든다! (" + Mathf.RoundToInt(B.wormDuration) + "초)");
                Destroy(gameObject);
            }
            else if (t > 8f && GetComponent<WorldItem>() != null && GetComponent<WorldItem>().OnGround)
            {
                // 땅에 떨어지면 다시 주울 수 있게 미끼 상태 해제
                Destroy(this);
            }
        }
    }
}
