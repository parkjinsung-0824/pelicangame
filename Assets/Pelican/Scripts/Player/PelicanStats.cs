using UnityEngine;

namespace Pelican
{
    /// 체력 / 배고픔 / 성장(1~2.5). 배고픔 최대치를 넘친 만큼 성장해서 체력·배고픔 최대치·흔드는 힘이 늘어남.
    /// 몸 크기(size)는 늘 1 (성장해도 몸은 안 커짐)
    public class PelicanStats : MonoBehaviour
    {
        public Transform spawnPoint;

        [Header("런타임")]
        [Tooltip("몸 크기 (늘 1, 성장해도 안 커짐)")] public float size = 1f;
        [Tooltip("성장 (1~2.5): 체력·배고픔 최대치·흔드는 힘")] public float growth = 1f;
        public float hp = 100f;
        public float hunger = 100f;
        public float growthXP;

        /// 맞았을 때 (최대 체력 대비 비율) - 래그돌이 휘청/쓰러짐에 사용
        public event System.Action<float> OnDamaged;
        /// 조금씩 계속 깎이는 데미지(배고픔 등) → 화면 경고만 (몸은 휘청이지 않음). 약 0.9초마다 그동안 깎인 양(최대 체력 비율)
        public event System.Action<float> OnSmallDamage;
        float smallDmg, nextSmallWarn;
        public event System.Action OnRespawn;

        GameBalance B { get { return GameManager.I.balance; } }
        PelicanController ctrl;
        PelicanInventory inv;
        PelicanInteractor inter;
        float fullHoldTimer;
        bool wasFull;

        /// 죽어서 흑백 화면으로 기다리는 중 (좌클릭/스페이스를 꾹 누르면 부활)
        public bool IsDead { get; private set; }

        /// 배고픔이 꽉 차서 줄지 않는 남은 시간(초)
        public float FullHoldRemaining { get { return Mathf.Max(0f, fullHoldTimer); } }

        public bool InWater { get { return ctrl != null && ctrl.InWater; } }
        public int Stage { get { return Mathf.Clamp(Mathf.FloorToInt(growth + 0.0001f), 1, 5); } }
        public float MaxHp { get { return B.Interp(B.pelicanHp, growth) * GameBalance.NumberScale; } }
        public float MaxHunger { get { return B.Interp(B.pelicanHunger, growth); } }
        public float ShakeDps { get { return B.Interp(B.shakeDps, growth) * GameBalance.NumberScale; } }
        /// 최대 성장 (배)
        public const float MaxSize = 2.5f; // 최대 성장 2.5배 (체력 325)
        public int InventoryCapacity { get { return 5; } } // 인벤토리는 5칸 고정 (커져도 안 늘어남)

        void Awake()
        {
            ctrl = GetComponent<PelicanController>();
            inv = GetComponent<PelicanInventory>();
            inter = GetComponent<PelicanInteractor>();
        }

        void Start()
        {
            GameManager.I.player = this;
            hp = MaxHp;
            hunger = MaxHunger;
            Apply();
        }

        void Update()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;
            // 배고픔이 꽉 찬 순간부터 일정 시간 동안은 줄지 않음
            bool full = hunger >= MaxHunger - 0.01f;
            if (full && !wasFull) fullHoldTimer = B.fullHungerHoldTime;
            wasFull = full;
            if (fullHoldTimer > 0f) fullHoldTimer -= dt;
            else hunger -= B.hungerDecay * dt;
            if (hunger <= 0f) { hunger = 0f; TakeDamage(B.starveDamage * GameBalance.NumberScale * dt); }
            else if (hunger >= MaxHunger - 0.01f) hp = Mathf.Min(MaxHp, hp + MaxHp * B.fullRegen * 0.01f * dt); // 최대 체력의 %
            else if (hunger >= MaxHunger * 0.5f) hp = Mathf.Min(MaxHp, hp + MaxHp * B.halfHungerRegen * 0.01f * dt); // 50% 이상이면 천천히 회복
        }

        /// 먹기. (실제로 채운 배고픔, 성장에 쓰인 양) 을 돌려줌 → 토하기 때 되돌림
        public void Eat(float amount, out float hungerGiven, out float growthGiven)
        {
            float space = Mathf.Max(0f, MaxHunger - hunger);
            float mult = Mathf.Max(0.01f, B.eatHungerMult); // 먹으면 배고픔이 이 배율만큼 더 참
            hungerGiven = Mathf.Min(space, amount * mult);
            hunger += hungerGiven;
            if (hunger >= MaxHunger - 0.01f) { fullHoldTimer = B.fullHungerHoldTime; wasFull = true; } // 꽉 채우면(넘치게 먹어도) 다시 10초
            growthGiven = Mathf.Max(0f, amount - hungerGiven / mult); // 배고픔을 채우고 남은 만큼 성장
            AddGrowth(growthGiven);
        }

        public void Eat(float amount) { float a, b; Eat(amount, out a, out b); }

        public void AddGrowth(float x)
        {
            if (x <= 0f) return;
            float oldMax = MaxHp;
            growthXP += x;
            Recompute();
            hp += MaxHp - oldMax;
        }

        /// 지금 성장의 p 만큼 더 성장 (스테로이드)
        public void GrowPercent(float p)
        {
            float target = Mathf.Min(MaxSize, growth * (1f + p));
            float xp = 0f, s = 1f;
            for (int i = 0; i < B.growthToNext.Length && s < target; i++)
            {
                float need = B.growthToNext[i];
                if (target >= i + 2) { xp += need; s = i + 2; }
                else { xp += need * (target - (i + 1)); s = target; }
            }
            if (xp > growthXP) AddGrowth(xp - growthXP);
        }

        public void Ungrow(float x)
        {
            growthXP = Mathf.Max(0f, growthXP - x);
            Recompute();
            hp = Mathf.Min(hp, MaxHp);
            hunger = Mathf.Min(hunger, MaxHunger);
        }

        void Recompute()
        {
            float xp = growthXP, s = 1f;
            for (int i = 0; i < B.growthToNext.Length; i++)
            {
                float need = B.growthToNext[i];
                if (xp >= need) { xp -= need; s = i + 2; }
                else { s = i + 1 + xp / need; break; }
            }
            growth = Mathf.Min(MaxSize, s);
            size = 1f; // 몸은 안 커짐
            Apply();
        }

        void Apply() { transform.localScale = Vector3.one * size; }

        /// 성장 바로 바꾸기 (테스트용 F4). 체력·배고픔은 비율 유지
        public void SetSize(float s)
        {
            float hpR = MaxHp > 0f ? hp / MaxHp : 1f, huR = MaxHunger > 0f ? hunger / MaxHunger : 1f;
            float target = Mathf.Clamp(s, 1f, MaxSize);
            // 성장 경험치도 그 크기에 맞춰서 바꿈 (안 그러면 먹을 때 경험치로 크기를 다시 계산해서 원래대로 돌아감)
            float xp = 0f;
            for (int i = 0; i < B.growthToNext.Length; i++)
            {
                float need = B.growthToNext[i];
                if (target >= i + 2) xp += need;
                else { xp += need * Mathf.Max(0f, target - (i + 1)); break; }
            }
            growthXP = xp;
            Recompute();
            hp = MaxHp * hpR; hunger = MaxHunger * huR;
            if (GameManager.I != null) GameManager.I.Changed();
        }

        public void HealPct(float p) { hp = Mathf.Min(MaxHp, hp + MaxHp * p); }

        public void TakeDamage(float d)
        {
            if (hp <= 0f || IsDead) return;
            hp -= d;
            if (OnDamaged != null && d > 0.5f * GameBalance.NumberScale) OnDamaged(d / MaxHp);
            else if (d > 0f)
            {
                smallDmg += d;
                if (Time.time >= nextSmallWarn)
                {
                    nextSmallWarn = Time.time + 0.9f;
                    if (OnSmallDamage != null) OnSmallDamage(smallDmg / Mathf.Max(1f, MaxHp));
                    smallDmg = 0f;
                }
            }
            if (hp <= 0f) Die();
        }

        /// 죽으면 아이템을 그 자리에 떨어뜨리고 리스폰 (지갑 돈은 그대로). 몸 크기·컬렉션은 유지.
        void Die()
        {
            var gm = GameManager.I;
            if (ctrl != null) ctrl.DropFromBoat(); // 배 타다 죽으면 배에서 떨어짐 (안 그러면 부활해도 배 자리로 끌려감)
            Vector3 pos = transform.position + Vector3.up * 0.5f;
            if (inter != null) inter.DropHeld();
            if (inv != null) inv.DropAll(pos);
            // 지갑 돈은 죽어도 그대로 (떨어뜨리지 않음)
            hp = 0f;
            IsDead = true;
            // 내 몸이 그 자리에서 힘이 빠져 흐느적 쓰러짐 (부활할 때 그 자리에 시체로 남김)
            var rag = GetComponent<PelicanRagdoll>();
            if (rag != null) rag.SetDead(true);
            gm.inputBlocked = true;
            DeathScreen.Show(this);
            gm.Changed();
        }

        readonly System.Collections.Generic.List<Renderer> hiddenBody = new System.Collections.Generic.List<Renderer>();

        void SetBodyVisible(bool on)
        {
            if (!on)
            {
                hiddenBody.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenBody.Add(r); }
            }
            else
            {
                foreach (var r in hiddenBody) if (r != null) r.enabled = true;
                hiddenBody.Clear();
            }
        }

        /// 죽은 화면에서 꾹 눌러 다시 살아남: 집 섬에서 부활
        public void Revive()
        {
            if (!IsDead) return;
            var gm = GameManager.I;
            // 쓰러져 있던 자리에 먹을 수 있는 시체를 남기고, 내 몸은 집 섬에서 다시 시작
            var rag = GetComponent<PelicanRagdoll>();
            if (rag != null) rag.LeaveCorpse(); // 흐느적 쓰러진 몸이 그대로 시체로 남음
            IsDead = false;
            gm.inputBlocked = false;
            gm.Toast("다시 살아났다! 떨어뜨린 물건을 주우러 가세요 (수달 조심)");
            // 부활 자리: 보스전 중에 죽었으면 그 섬 (보스전은 처음으로 되돌아감), 그 외에는 무조건 집 섬
            Vector3 spawn = spawnPoint != null ? spawnPoint.position : new Vector3(0, 1f, 4f);
            Vector3 bossSpawn;
            if (StoryManager.I != null && StoryManager.I.ResetBossFight(out bossSpawn)) spawn = bossSpawn;
            if (ctrl != null) ctrl.Teleport(spawn); else transform.position = spawn;
            hp = MaxHp;
            hunger = MaxHunger * 0.5f;
            if (rag != null) rag.SetDead(false);
            if (OnRespawn != null) OnRespawn();
            gm.Changed();
        }
    }
}
