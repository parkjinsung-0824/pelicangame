using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 집을 수 있는 모든 물건 (생물 시체, 코인, 상점 아이템)
    [RequireComponent(typeof(Rigidbody))]
    public class WorldItem : MonoBehaviour
    {
        public ItemKind kind;
        public int coinAmount;
        public ShopItemData shopData;
        public Creature creature;

        [Header("런타임")]
        public bool held;
        public bool stored;
        [Tooltip("죽어서 떨어뜨린 물건 (수달이 특히 노림)")] public bool deathDrop;

        public static readonly List<WorldItem> All = new List<WorldItem>();

        [System.NonSerialized] public Rigidbody rb;
        [Tooltip("지도: 안내할 퀘스트 섬 번호 (0 = 1번 섬)")] public int mapIndex;
        [Tooltip("섬 업그레이드 미끼: 몇 번 섬에서 받은 건지 (-1 = 상점 등)")] public int baitIsland = -1;
        [Tooltip("모닥불에 구운 물건 (버섯 등, 생물은 creature.cooked)")] public bool cookedItem;
        [System.NonSerialized] public float cookTimer;
        [Tooltip("총: 지금 장전돼 있는 탄 수 (-1 = 처음, 가득 찬 채로 시작)")] public int ammo = -1;
        Collider[] cols;

        public bool OnGround { get { return !held && !stored; } }

        public string DisplayName
        {
            get
            {
                switch (kind)
                {
                    case ItemKind.Corpse: return creature != null ? (creature.killedByGun ? "너덜너덜한 " : "") + creature.data.displayName + (creature.cooked ? " (구움)" : "") : "시체";
                    case ItemKind.Coin: return "코인 " + coinAmount;
                case ItemKind.Map: return StoryManager.MapName(mapIndex);
                case ItemKind.Prince: return "왕자 (기절)";
                    default: return (shopData != null ? shopData.displayName : kind.ToString()) + (cookedItem ? " (구움)" : "");
                }
            }
        }

        public static WorldItem Setup(GameObject go, ItemKind kind, Vector3 colliderSize)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (go.GetComponent<Collider>() == null)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.size = colliderSize;
            }
            var w = go.AddComponent<WorldItem>();
            w.kind = kind;
            return w;
        }

        void Awake() { CacheRefs(); if (rb != null) rb.maxDepenetrationVelocity = 1.5f; }

        // ---------- 펠리컨 발·몸에 차였을 때 너무 멀리 날아가지 않게 ----------
        /// 펠리컨 몸에 차인 물건의 최대 속도 (m/s)
        public static float maxKickSpeed = 4f;
        float kickedUntil;

        void OnCollisionEnter(Collision c) { CheckKick(c.collider); }
        void OnCollisionStay(Collision c) { CheckKick(c.collider); }

        void CheckKick(Collider other)
        {
            if (other == null) return;
            if (PelicanRagdoll.IsOwnPart(other) || other is CharacterController) kickedUntil = Time.time + 0.3f;
        }
        void CacheRefs() { rb = GetComponent<Rigidbody>(); cols = GetComponentsInChildren<Collider>(true); } // 자식 콜라이더까지 (물고 있을 때 꺼야 펠리컨과 안 부딪힘)
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Attach(Transform holder)
        {
            held = true; stored = false; customHold = false;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (rb == null) CacheRefs();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;
            SetColliders(false);
            if (creature != null && holder != null && transform.parent != holder) creature.ComputeGrip(holder.position); // 물린 채로 죽으면 문 곳·흔들림 그대로 이어감 // 시체: 부리가 닿은 곳(머리·몸통·꼬리)의 겉면을 묾
            transform.SetParent(holder, true);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            if (creature != null) creature.HoldAtGrip();
        }

        public void Drop(Vector3 velocity)
        {
            held = false; stored = false; customHold = false;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (rb == null) CacheRefs();
            transform.SetParent(null, true);
            SetColliders(true);
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.maxDepenetrationVelocity = 1.5f; // 겹쳐 있어도 튕겨 나가는 속도 제한
            rb.angularVelocity = Vector3.zero;
            rb.linearVelocity = velocity;
            splashArmed = !deathDrop; // 던지거나 놓은 것 (죽어서 흩어진 건 제외)
            // 부리에서 놓는 순간 펠리컨 몸과 겹쳐 있으면 물리가 강하게 밀어내서 멀리 날아감 → 몸에서 빠져나올 때까지 펠리컨과 충돌 무시
            IgnorePelican(true);
            ignoreTimer = 0.4f;
        }

        public void Store()
        {
            held = false; stored = true; customHold = false;
            transform.SetParent(null, true);
            gameObject.SetActive(false);
        }

        /// 부리에 무는 자세를 따로 정함 (술 마실 때 뚜껑 쪽을 무는 등). false 면 기본 자세
        [System.NonSerialized] public bool customHold;
        [System.NonSerialized] public Vector3 holdPos;
        [System.NonSerialized] public Quaternion holdRot = Quaternion.Euler(0f, 90f, 0f);

        // 물려 있는 동안 매 프레임 부리 끝에 고정
        void LateUpdate()
        {
            if (held && transform.parent != null)
            {
                if (!customHold && creature != null) { creature.HoldAtGrip(true); return; } // 시체: 문 곳이 부리 끝에 딱
                transform.localPosition = customHold ? holdPos : Vector3.zero;
                transform.localRotation = customHold ? holdRot : Quaternion.Euler(0f, 90f, 0f);
            }
        }

        float ignoreTimer;
        bool ignoringPelican;

        void IgnorePelican(bool on)
        {
            if (cols == null) CacheRefs();
            var pl = GameManager.I != null ? GameManager.I.player : null;
            var cc = pl != null ? pl.GetComponent<CharacterController>() : null;
            foreach (var c in cols)
            {
                if (c == null) continue;
                foreach (var own in PelicanRagdoll.OwnColliders) if (own != null) Physics.IgnoreCollision(c, own, on);
                if (cc != null) Physics.IgnoreCollision(c, cc, on);
            }
            ignoringPelican = on;
        }

        bool OverlapsPelican()
        {
            Vector3 dir; float dist;
            foreach (var c in cols)
            {
                if (c == null || !c.enabled) continue;
                foreach (var own in PelicanRagdoll.OwnColliders)
                    if (own != null && own.enabled && Physics.ComputePenetration(c, c.transform.position, c.transform.rotation, own, own.transform.position, own.transform.rotation, out dir, out dist)) return true;
            }
            return false;
        }

        void SetColliders(bool on)
        {
            if (cols == null) CacheRefs();
            foreach (var c in cols) if (c != null) c.enabled = on;
        }

        float lastFixedY = float.MaxValue, lastSplash = -10f;
        /// 펠리컨이 던지거나 놓은 물건만 물보라 (상점·생성 버튼으로 생긴 물건, 처음부터 있던 물건은 안 튐)
        [System.NonSerialized] public bool splashArmed;

        // 섬 밖 수면에서는 떠 있음
        void FixedUpdate()
        {
            if (rb == null || rb.isKinematic) return;
            if (Time.time < kickedUntil)
            {
                // 펠리컨 몸(움직이는 키네마틱)은 질량이 무한대라 그대로 두면 물건이 엄청 멀리 날아감 → 속도 제한
                float s = maxKickSpeed * Mathf.Max(1f, GameManager.I != null && GameManager.I.player != null ? Mathf.Sqrt(GameManager.I.player.size) : 1f);
                if (rb.linearVelocity.magnitude > s) rb.linearVelocity = rb.linearVelocity.normalized * s;
                if (rb.angularVelocity.magnitude > 10f) rb.angularVelocity = rb.angularVelocity.normalized * 10f;
            }
            if (ignoringPelican)
            {
                ignoreTimer -= Time.fixedDeltaTime;
                if (ignoreTimer <= 0f && !OverlapsPelican()) IgnorePelican(false); // 몸에서 빠져나오면 다시 부딪힘
            }
            var sp = Spawner.I;
            float islandR = sp != null ? sp.islandRadius : 12f;
            Vector3 p = transform.position;
            // 땅속으로 빠졌으면 지면 위로 꺼냄
            if (sp != null)
            {
                float g = sp.GroundY(p);
                if (g > -50f && p.y < g - 0.15f)
                {
                    rb.position = new Vector3(p.x, g + 0.3f, p.z);
                    rb.linearVelocity = Vector3.zero;
                    p = rb.position;
                }
            }
            float sea = Sea.Level;
            // 던지거나 떨어뜨린 물건이 물에 빠지는 순간 물보라 (세게 떨어질수록, 클수록 크게)
            if (splashArmed && lastFixedY >= sea && p.y < sea && rb.linearVelocity.y < -1.5f && Time.time - lastSplash > 0.4f && (sp == null || sp.GroundY(p) < sea - 0.2f))
            {
                lastSplash = Time.time; splashArmed = false;
                float sz = 0.5f;
                if (cols != null) foreach (var c in cols) if (c != null) sz = Mathf.Max(sz, c.bounds.extents.magnitude);
                float k = Mathf.Clamp(sz * 0.9f, 0.35f, 2f) * Mathf.Clamp(-rb.linearVelocity.y / 6f, 0.6f, 1.4f);
                if (k > 1.3f) WaterFX.Big(p, k * 0.35f); else WaterFX.Small(p, k * 1.4f);
            }
            lastFixedY = p.y;
            if (p.y < sea + 0.05f) // 해수면 아래면 뜸
            {
                rb.AddForce(Vector3.up * (9.81f + (sea - p.y) * 25f), ForceMode.Acceleration);
                rb.linearDamping = 3f; rb.angularDamping = 3f;
            }
            else { rb.linearDamping = 0.1f; rb.angularDamping = 0.5f; }
        }
    }
}
