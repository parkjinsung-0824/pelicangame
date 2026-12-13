using UnityEngine;

namespace Pelican
{
    /// 버섯이 자라는 자리: 땅에 박혀 있는 버섯을 부리로 뽑아서 먹을 수 있음 (배고픔 조금).
    /// 뽑아 가면 그 자리에 respawnTime(초) 뒤 다시 자람
    public class MushroomSpot : MonoBehaviour
    {
        /// 버섯을 먹으면 차는 배고픔 (최대치 비율)
        public const float HungerPct = 0.1f;

        [Tooltip("여기서 자라는 버섯 (Data/Mushrooms 의 버섯 아이템)")] public ShopItemData item;
        [Tooltip("뽑아 간 뒤 다시 자라기까지 (초)")] public float respawnTime = 300f;

        WorldItem current;
        float timer;

        void Start() { Grow(); }

        void Update()
        {
            if (current != null && !current.held && !current.stored && (current.transform.position - transform.position).sqrMagnitude < 0.25f) return; // 아직 그 자리에 있음
            if (current != null) { Release(); timer = respawnTime; } // 뽑아 감 (물었거나 넣었거나 굴러감)
            timer -= Time.deltaTime;
            if (timer <= 0f) Grow();
        }

        /// 뽑힌 버섯은 이제 평범한 물건 (떨어뜨리면 굴러다님)
        void Release()
        {
            if (current.rb != null && !current.held) current.rb.isKinematic = false;
            current = null;
        }

        void Grow()
        {
            if (item == null || GameManager.I == null) return;
            current = GameManager.I.SpawnShopItem(item, transform.position);
            current.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            if (current.rb != null) { current.rb.isKinematic = true; current.rb.interpolation = RigidbodyInterpolation.None; } // 땅에 박혀 있음 (부리로 물면 뽑힘)
            var box = current.GetComponent<BoxCollider>();
            if (box != null) box.center = new Vector3(0f, box.size.y * 0.5f, 0f); // 버섯 모델은 밑동이 중심 → 상자를 위로
            timer = respawnTime;
        }

        void OnDrawGizmos() { Gizmos.color = new Color(0.9f, 0.4f, 0.3f, 0.8f); Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.2f, 0.25f); }
    }
}
