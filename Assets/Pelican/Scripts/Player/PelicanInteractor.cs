using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pelican
{
    /// 좌클릭(누르고 있기)으로 고개를 떨어뜨려 부리로 잡기 → 부리에 닿은 것만 잡힘
    /// 잡은 생물은 부리에 고정, 마우스를 흔들면 데미지 (고개도 따라 흔들림)
    /// E 상호작용(먹기 모션), G 토하기, Q 던지기, 1~9 인벤토리, 총 쏘기
    public class PelicanInteractor : MonoBehaviour
    {
        [Tooltip("부리 끝 (래그돌이 있으면 자동으로 물리 부리 끝으로 옮겨짐)")] public Transform beak;
        public Camera cam;

        [Header("잡기")]
        [Tooltip("부리 끝에서 이 반경 안에 닿으면 잡힘 (펠리컨 크기 배율 곱)")] public float beakRadius = 0.3f;
        [Tooltip("부리 끝에서 아래로 물속까지 닿는 길이 (크기 배율 곱)")] public float beakDip = 0.7f;
        [Tooltip("고개를 이만큼 숙였을 때부터 잡힘 (0~1)")] [Range(0, 1)] public float reachToGrab = 0.6f;
        [Tooltip("독수리처럼 머리 근처에 있는 하늘 생물을 잡는 거리")] public float skyGrabRange = 1.1f;

        [Header("흔들기 / 기타")]
        [Tooltip("물린 생물이 흔들리는 속도(펠리컨 몸 기준, m/s)가 이 값이면 흔들기 데미지 100%")] public float shakeFullMotion = 4f;
        [Tooltip("이 속도 이하로 흔들리면 데미지 없음")] public float shakeMinMotion = 0.6f;
        [Tooltip("데미지 곡선 (1 = 흔든 만큼 비례, 2 이상 = 약하게 흔들면 거의 안 들어가고 격하게 흔들수록 확 늘어남)")] public float shakeCurve = 2f;
        [Tooltip("물고 나서 이 시간(초) 동안은 데미지 없음 (무는 순간 튀는 움직임 무시)")] public float shakeSettleTime = 0.25f;
        [Tooltip("회전 흔들림 반영 비율 (초당 회전 각도 → m/s 환산)")] public float shakeAngularWeight = 0.008f;

        [Header("크리티컬 (육지에서 물고 흔들다 바닥에 세게 내리치기)")]
        [Tooltip("크리티컬 데미지 = 흔들기 1초 데미지 × 이 값")] public float critMultiplier = 3f;
        [Tooltip("바닥에 닿는 순간 아래로 이 속도(m/s) 이상이면 크리티컬")] public float critImpactSpeed = 3f;
        [Tooltip("크리티컬 후 생물이 바닥에서 이만큼(m) 떴다가 다시 부딪혀야 또 들어감")] public float critRearmHeight = 0.2f;
        [Tooltip("크리티컬에 필요한 내리치는 속도 배율 (critImpactSpeed × 이 값). 클수록 더 세게 내리쳐야 함")] public float critHardMult = 1.5f;
        [Tooltip("총: 물 위로 뛰어오른 생물을 맞히면 데미지 배율 (크리티컬)")] public float gunJumpCritMult = 3f;
        [Tooltip("크리티컬 최소 간격(초)")] public float critMinInterval = 0.4f;
        [Tooltip("더 세게 내리칠수록 데미지 증가: 부딪힌 속도가 기준 속도의 몇 배까지 데미지에 반영할지")] public float critMaxSpeedMult = 3f;
        [Header("물기 콤보 (내리치기 크리티컬을 연달아)")]
        [Tooltip("이 시간(초) 안에 다음 내리치기가 없으면 콤보가 끊김")] public float comboWindow = 2f;
        [Tooltip("콤보 1 늘 때마다 데미지 증가 (0.1 = +10%)")] public float comboStep = 0.1f;
        [Tooltip("콤보 데미지 최대 배율")] public float comboMaxMult = 2f;
        [Tooltip("(안 씀) 예전: 토할 수 있는 최근 먹은 개수. 지금은 제한 없음")] public int vomitMemory = 3;
        public float throwSpeed = 8f;

        [Header("런타임")]
        public WorldItem heldItem;
        public Creature heldCreature;
        [Tooltip("좌클릭으로 물고 있는 중 (떼면 놓음)")] public bool handGrab;
        public readonly List<EatenRecord> eaten = new List<EatenRecord>();

        PelicanStats stats;
        PelicanController ctrl;
        PelicanInventory inv;
        PelicanWobble wobble;
        float gunCooldown, bloodTimer, harpoonCd;
        bool needRelease;
        bool wasHolding;
        GameManager GM { get { return GameManager.I; } }

        public bool HoldingSniper { get { return heldItem != null && heldItem.kind == ItemKind.Sniper; } }
        /// 스나이퍼를 들고 우클릭으로 조준경을 켠 중 (정확하게 쏨)
        public bool Aiming { get; private set; }
        /// 총을 들고 쏠 수 있는 상태 (권총·라이플은 들고 있으면 바로 조준점이 뜨고 쏨, TPS 처럼)
        public bool GunReady { get; private set; }
        /// 장전 중인지 (장전 중엔 못 쏨)
        public bool Reloading { get { return reloadingItem != null; } }
        WorldItem reloadingItem;
        float reloadTimer;
        bool sniperToggle;
        WorldItem aimGun;
        /// 선택한 인벤토리 칸 (-1 = 없음). 그 칸 물건을 부리에 물고 있음 (칸에는 그대로 남아 있음)
        public int SelectedSlot { get { return selected; } }
        int selected = -1;
        public bool Shaking { get { return heldCreature != null; } }
        /// 좌클릭을 누르고 빈 부리로 고개를 숙이는 중
        public bool Reaching { get; private set; }

        void Awake()
        {
            stats = GetComponent<PelicanStats>();
            ctrl = GetComponent<PelicanController>();
            inv = GetComponent<PelicanInventory>();
            wobble = GetComponent<PelicanWobble>();
            if (cam == null) cam = Camera.main;
            // 참조가 끊겨도 자동으로 찾음
            if (beak == null) { var b = GameObject.Find("BeakPoint (무는 위치)"); if (b != null) beak = b.transform; }
            if (beak == null)
            {
                var m = PelicanWobble.FindModel(transform);
                if (m != null) foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (t.name == "BeakTip") { beak = t; break; }
            }
        }

        void Update()
        {
            gunCooldown -= Time.deltaTime;
            harpoonCd -= Time.deltaTime;
            UpdateReload();

            if (heldCreature != null)
            {
                if (heldCreature.dead)
                {
                    heldItem = heldCreature.GetComponent<WorldItem>(); heldCreature = null;
                }
                else if (!heldCreature.grabbed) { heldCreature = null; needRelease = true; } // 놓쳤으면 좌클릭을 한 번 떼야 다시 잡을 수 있음
            }
            if (heldItem != null && !heldItem.held) heldItem = null;
            if (heldItem == null && heldCreature == null) handGrab = false;
            // 인벤토리 정리: 먹거나 쓰거나 던져서 없어진 건 칸에서 빼고, 선택한 칸에 같은 게 더 있으면 바로 다음 것을 물음
            var equipped = selected >= 0 && heldItem != null && inv.SlotOf(heldItem) == selected ? heldItem : null;
            inv.Cleanup(equipped);
            if (selected >= inv.Capacity) selected = -1;
            if (selected >= 0 && heldItem == null && heldCreature == null && inv.slots[selected] != null) Equip(selected);
            // 부리에 있던 게 사라지면(먹기·사용·넣기·던지기·놓침 등) 좌클릭을 한 번 떼야 다시 집을 수 있음
            bool holding = heldItem != null || heldCreature != null;
            if (wasHolding && !holding) needRelease = true;
            wasHolding = holding;

            Reaching = false;
            Aiming = false;
            GunReady = false;
            if (GM.inputBlocked) return;
            if (drinking != null) return; // 술 마시는 1초 동안은 다른 행동 안 함
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null) return;
            var rag = GetComponent<PelicanRagdoll>();
            bool down = (rag != null && rag.IsDown) || Drunk.PassedOut;

            // 보트 타는 중: 이동·화면 돌리기 + 인벤토리 바꾸기·총 쏘기·장전만. 잡기·던지기 등은 불가, E 로 내리기
            bool riding = ctrl != null && ctrl.RidingBoat;
            if (riding && k.eKey.wasPressedThisFrame && heldItem != null && !handGrab && UsableOnBoat(heldItem.kind)) Interact(); // 배 위에서 E: 들고 있는 물건 사용 (안 내림)
            else if (riding && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) { ctrl.ExitBoat(); riding = false; } // E 또는 스페이스로 내림

            // 총: 들고 있으면 3인칭 그대로 화면 가운데 조준점을 보고 쏨 (TPS 처럼, 줌 없음)
            // 스나이퍼만 우클릭 한 번 = 조준경 켜기, 다시 누르면 끄기 (토글). 조준경 없이 쏘면 많이 빗나감. 총을 바꾸면 해제
            bool gunReady = !down && heldItem != null && !handGrab && Names.IsGun(heldItem.kind) && ctrl != null && (riding || !ctrl.InWater);
            GunReady = gunReady;
            bool sniperReady = gunReady && (heldItem.kind == ItemKind.Sniper || heldItem.kind == ItemKind.Rifle || heldItem.kind == ItemKind.Shotgun); // 스나이퍼: 조준경, 라이플·샷건: 눈앞 조준 (우클릭 토글)
            if (!sniperReady || heldItem != aimGun) sniperToggle = false;
            aimGun = sniperReady ? heldItem : null;
            if (sniperReady && m.rightButton.wasPressedThisFrame) sniperToggle = !sniperToggle;
            Aiming = sniperReady && sniperToggle;

            if (!m.leftButton.isPressed) needRelease = false;
            bool lmb = m.leftButton.isPressed && !down;
            if (m.leftButton.wasPressedThisFrame && heldItem != null && !handGrab && heldItem.kind == ItemKind.Harpoon) FireHarpoon(); // 물에서도 쏠 수 있음
            else if (heldItem != null && !handGrab && !needRelease && Names.IsGun(heldItem.kind) && (m.leftButton.wasPressedThisFrame || (heldItem.kind == ItemKind.Rifle && m.leftButton.isPressed))) // 라이플은 누르고 있으면 연사
            {
                if (gunReady) Fire(heldItem.kind); // 들고 있으면 바로 쏨 (물에서는 안 나감, 안내 글자 없음). 총을 막 주웠으면 좌클릭을 한 번 떼야 쏨
            }

            if (riding)
            {
                if (k.rKey.wasPressedThisFrame) StartReload();
                for (int i = 0; i < PelicanInventory.Max; i++)
                    if (k[Key.Digit1 + i].wasPressedThisFrame) Slot(i);
                return;
            }

            Reaching = lmb && !needRelease && heldItem == null && heldCreature == null;
            if (Reaching && (wobble == null || wobble.Reach >= reachToGrab)) TryGrabAtBeak();
            if (handGrab && !lmb) LetGo(); // 땅에서 문 것(생물·물건·배)은 좌클릭을 꾹 누르고 있는 동안만 물고 있음

            if (heldCreature != null) Shake(m);

            if (k.eKey.wasPressedThisFrame) Interact();
            if (k.rKey.wasPressedThisFrame) StartReload(); // R: 장전
            if (k.gKey.wasPressedThisFrame) Vomit();
            if (k.qKey.wasPressedThisFrame)
            {
                if (heldItem != null && heldItem.kind == ItemKind.Bomb) DropBomb(); // 폭탄: Q 는 안 터지게 앞에 내려놓기 (던져서 터뜨리는 건 E)
                else Throw();
            }
            for (int i = 0; i < PelicanInventory.Max; i++)
                if (k[Key.Digit1 + i].wasPressedThisFrame) Slot(i);
        }

        // ---------- 잡기: 부리에 닿은 것만 ----------
        void TryGrabAtBeak()
        {
            if (beak == null) return;
            float s = stats.size;
            Vector3 tip = beak.position;
            var hits = new List<Collider>(Physics.OverlapCapsule(tip, tip + Vector3.down * (beakDip * s), beakRadius * s, ~0, QueryTriggerInteraction.Collide));

            float best = float.MaxValue;
            Creature bestC = null;
            WorldItem bestW = null;
            foreach (var h in hits)
            {
                if (h == null || h.transform.IsChildOf(transform) || PelicanRagdoll.IsOwnPart(h)) continue;
                var c = h.GetComponentInParent<Creature>();
                if (c != null && c.brain != null && c.brain.Invulnerable) continue; // 퀘스트를 수락한 인어 등은 못 묾
                if (c != null && !c.dead && !c.grabbed && !c.gone)
                {
                    float d = (c.transform.position - tip).sqrMagnitude;
                    if (d < best) { best = d; bestC = c; bestW = null; }
                    continue;
                }
                var w = h.GetComponentInParent<WorldItem>();
                if (w != null && w.OnGround)
                {
                    float d = (w.transform.position - tip).sqrMagnitude;
                    if (d < best) { best = d; bestW = w; bestC = null; }
                }
            }
            // 엄청 큰 생물(고래·상어 등): 몸이 커서 몸통 가운데가 깊이 있어도, 부리 바로 아래에 등이 있으면 물 수 있게 넉넉하게
            if (bestC == null && bestW == null)
            {
                float bestBig = float.MaxValue;
                foreach (var c in Creature.Alive)
                {
                    if (c == null || c.dead || c.grabbed || c.gone || !c.IsBig) continue;
                    if (c.brain != null && c.brain.Invulnerable) continue;
                    var box = c.GetComponent<BoxCollider>(); if (box == null) continue;
                    Vector3 cp = box.ClosestPoint(new Vector3(tip.x, c.TopY, tip.z)); // 등 위에서 부리 바로 아래 지점
                    Vector3 dh = cp - tip; float flat = new Vector2(dh.x, dh.z).magnitude;
                    float down = tip.y - c.TopY; // 부리 끝에서 등까지 아래로 거리
                    if (flat > beakRadius * s + 0.6f) continue;
                    if (down > beakDip * s + 1.2f || down < -1.5f * s) continue;
                    float score = flat + Mathf.Abs(down) * 0.5f;
                    if (score < bestBig) { bestBig = score; bestC = c; }
                }
            }
            // 빈 배: 부리가 배에 닿으면 배를 통째로 물음 (좌클릭을 떼도 계속 물고 있음 → [1~9] 넣기, [E]/[Q] 다시 물에 놓기)
            if (bestC == null && bestW == null)
            {
                foreach (var it in Interactable.All)
                {
                    var bo = it as Boat;
                    if (bo == null || bo.rider != null || bo.data == null) continue;
                    var bc = bo.GetComponent<Collider>();
                    if (bc == null) continue;
                    var bb = bc.bounds; bb.Expand(0.8f * s);
                    if (!bb.Contains(tip)) continue;
                    var bw = bo.ToItem();
                    if (bw != null) { heldItem = bw; bw.Attach(beak); handGrab = true; } // 좌클릭을 꾹 누르고 있는 동안만 물고 있음 (떼면 작은 배 아이템으로 떨어져 물에 둥둥 뜸, 배로 놓으려면 E)
                    return;
                }
            }
            // 하늘 생물(독수리)은 머리 근처에 있으면 잡힘
            if (bestC == null && bestW == null)
            {
                Vector3 headPos = transform.position + Vector3.up * (1.6f * s);
                foreach (var c in Creature.Alive)
                {
                    if (c == null || c.dead || c.grabbed || c.data == null || c.data.habitat != Habitat.Sky) continue;
                    if ((c.transform.position - headPos).magnitude < skyGrabRange * s) { bestC = c; break; }
                }
            }
            if (bestC != null) { heldCreature = bestC; bestC.OnGrabbed(beak); handGrab = true; }
            else if (bestW != null)
            {
                // 총만 집자마자 인벤토리 칸으로 (꽉 차 있으면 좌클릭을 떼도 계속 물고 있음 → 번호를 누르면 그 칸 물건과 교체)
                if (bestW.kind == ItemKind.Ammo && bestW.shopData != null)
                {
                    // 탄약: 물자마자 바로 총알 주머니에 들어감 (E 안 눌러도 됨)
                    PocketAmmo(bestW);
                    needRelease = true;
                }
                else if (Names.IsGun(bestW.kind))
                {
                    if (!AutoStore(bestW)) { heldItem = bestW; bestW.Attach(beak); handGrab = false; needRelease = true; }
                }
                else if (!StackIntoInventory(bestW)) { heldItem = bestW; bestW.Attach(beak); handGrab = true; } // 인벤토리에 같은 물건이 있으면 물자마자 그 칸으로
                if (bestW.kind == ItemKind.Mushroom) CatchPopup.ShowInfo("Mushroom", "Eat it, or throw it into the sea to lure fish"); // 버섯 주우면 쓰는 법 안내
            }
        }

        /// 주운 총을 인벤토리에 자동으로 넣음: 같은 총이 있는 칸에 쌓고, 없으면 가장 앞의 빈 칸.
        /// 넣은 칸을 선택해서 부리에 물고 있음. 넣을 수 없으면(돈·탄약·칸이 꽉 참) false
        bool AutoStore(WorldItem w)
        {
            if (w == null || inv == null || !PelicanInventory.CanStore(w)) return false;
            int i = inv.FindSlotFor(w);
            if (i < 0) return false;
            if (heldItem == w) { heldItem = null; handGrab = false; }
            Unequip();
            if (!inv.Add(i, w)) return false;
            selected = i;
            Equip(i);
            needRelease = true; // 좌클릭을 떼기 전엔 쏘거나 다시 집지 않음
            return true;
        }

        /// 좌클릭을 떼면 놓음 (살아 있는 생물은 도망, 물건은 그 자리에 떨어짐)
        void LetGo()
        {
            handGrab = false;
            if (heldCreature != null) { heldCreature.Release(false); heldCreature = null; }
            if (heldItem != null) { var w = heldItem; heldItem = null; w.Drop(transform.forward * 1f); }
        }

        Creature shakeTracked;
        Vector3 lastHeldLocal;
        Quaternion lastHeldRot;
        float shakeSettle;

        Vector3 critLastPos;
        bool critArmed = true;
        float critTimer, critLowY;
        int comboCount; float comboLast = -99f; // 물기 콤보: 연달아 내리친 횟수, 마지막 내리친 시각

        /// 생물 몸 크기 (가장 긴 변, m)
        static float BodySize(Creature c)
        {
            var rs = c.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return 1f;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        }

        /// 물고 있는 생물이 바닥이나 수면에 세게 부딪히면 크리티컬 한 방. 다시 떴다가 부딪히면 또 들어감
        void CheckCrit(Creature c, float dt)
        {
            Vector3 p = beak.position; // 부리 끝(문 곳)의 속도: 몸이 혼자 흔들리는 것은 빼고 펠리컨이 내리친 속도만
            float vy = (p.y - critLastPos.y) / dt;
            critLastPos = p;
            critTimer -= dt;
            float bottom, ground;
            if (!CreatureGround(c, out bottom, out ground)) return;
            float gap = bottom - ground;
            // 다시 들어 올렸으면 재장전: 바닥에서 떠 있거나, (큰 생물처럼 늘 바닥에 닿아 있어도) 가장 낮았던 곳보다 충분히 들어 올렸으면
            if (!critArmed) critLowY = Mathf.Min(critLowY, p.y);
            float liftNeed = critArmed ? 0f : critRearmHeight + 0.03f * BodySize(c);
            if (gap > critRearmHeight || p.y > critLowY + liftNeed) critArmed = true;
            float needSpeed = critImpactSpeed * Mathf.Max(1f, critHardMult); // 세게 내리쳐야만 크리티컬
            if (critArmed && critTimer <= 0f && gap <= 0.15f && -vy >= needSpeed) // 땅에 닿음 (매달린 몸은 땅 위 살짝 떠 있으므로 여유 0.15m)
            {
                critArmed = false; critLowY = p.y;
                critTimer = critMinInterval;
                float speedMult = Mathf.Clamp(-vy / Mathf.Max(0.01f, needSpeed), 1f, Mathf.Max(1f, critMaxSpeedMult));
                float critDmg = stats.ShakeDps * critMultiplier * speedMult; // 세게 부딪힐수록 더 큰 데미지
                // 물기 콤보: 2초 안에 또 내리치면 이어짐. 콤보가 오를수록 데미지 조금씩 (+10%씩, 최대 x2)
                if (Time.time - comboLast > comboWindow) comboCount = 0;
                comboCount++; comboLast = Time.time;
                float comboMult = Mathf.Min(comboMaxMult, 1f + comboStep * (comboCount - 1));
                critDmg *= comboMult;
                var rr = c.GetComponentsInChildren<Renderer>();
                Vector3 top = p + Vector3.up * 0.5f;
                if (rr.Length > 0) { var bb = rr[0].bounds; foreach (var r in rr) bb.Encapsulate(r.bounds); top = new Vector3(bb.center.x, bb.max.y + 0.2f, bb.center.z); }
                DamagePopup.Spawn(top, critDmg, DamagePopup.critColor, 1.4f); // 크리티컬은 생물 위에 빨간 큰 숫자 (원래대로)
                CatchPopup.ShowCrit(c, critMultiplier * speedMult, critDmg, comboCount, comboMult); // 펠리컨과 인벤토리 사이에 "CRITICAL!" + 데미지 + x배율 (+ 콤보)
                c.Damage(critDmg, false, false);
                SpawnBlood(p);
                BloodDecal.Squirt(p + Vector3.up * 0.2f, 45f); // 세게 내려치면 피 조각이 확 튐
            }
        }

        /// 물린 생물 몸 맨 아래 높이와 그 밑 바닥 높이 (자기 몸·생물·굴러다니는 물건 제외)
        bool CreatureGround(Creature c, out float bottom, out float ground)
        {
            bottom = ground = 0f;
            var rs = c.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return false;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            bottom = b.min.y;
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 1f, b.center.z), Vector3.down, b.size.y + 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                var col = h.collider;
                if (PelicanRagdoll.IsOwnPart(col) || col.transform.IsChildOf(transform) || col.transform.IsChildOf(c.transform)) continue;
                var rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.point.y <= b.max.y && h.point.y > best) best = h.point.y;
            }
            // 바다 위에서는 수면도 바닥으로 침 → 물고 있는 생물을 수면에 세게 내리쳐도 크리티컬
            best = best == float.MinValue ? Sea.Level : Mathf.Max(best, Sea.Level);
            ground = best;
            return true;
        }

        /// 데미지 = 물린 생물이 실제로 흔들린 만큼 (걸어서 이동한 건 빼고, 몸·고개를 돌려 휘두른 건 포함)
        void Shake(Mouse m)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var target = heldCreature;
            float s = Mathf.Max(0.5f, stats.size);
            // 펠리컨 위치 기준(이동은 빼고), 회전은 포함 → 몸을 돌려 고개를 휘둘러도 데미지
            // 물린 몸은 진자처럼 혼자 흔들리므로, 펠리컨이 실제로 휘두른 부리 끝의 움직임으로만 잼
            Vector3 local = (beak.position - transform.position) / s;
            Quaternion rot = beak.rotation;
            if (shakeTracked != target) { if (!target.dead) CatchPopup.ShowInfo("SHAKE IT!", null); shakeTracked = target; lastHeldLocal = local; lastHeldRot = rot; shakeSettle = shakeSettleTime; critLastPos = beak.position; critArmed = false; critLowY = beak.position.y; critTimer = 0f; return; } // 물자마자는 크리티컬 안 됨: 한 번 들어 올렸다가 내리쳐야 함
            float lin = (local - lastHeldLocal).magnitude / dt;
            float ang = Quaternion.Angle(rot, lastHeldRot) / dt;
            lastHeldLocal = local; lastHeldRot = rot;
            shakeSettle -= dt;
            if (shakeSettle > 0f) { critLastPos = beak.position; return; }
            CheckCrit(target, dt);
            if (target.dead) return;
            float motion = lin + ang * shakeAngularWeight;
            float factor = Mathf.Pow(Mathf.Clamp01((motion - shakeMinMotion) / Mathf.Max(0.01f, shakeFullMotion - shakeMinMotion)), Mathf.Max(0.1f, shakeCurve));
            if (factor <= 0f) return;
            target.Damage(stats.ShakeDps * factor * Time.deltaTime * (target.artCatch ? Creature.artDamageMult : 1f), false); // 공중에서 낚아챘으면 예술 점수 (데미지 2배)
            // 피 조각은 생물이 다칠 때 Creature.Damage 에서 터짐. 바닥 핏자국은 바닥에 부딪혔을 때만 (CheckCrit)
        }

        void SpawnBlood(Vector3 p)
        {
            BloodDecal.Spawn(p); // 바닥에 피 자국 (최대 20개, 넘으면 오래된 것부터 사라짐)
        }

        // ---------- E ----------
        /// 배 위에서 E 로 바로 쓰는 물건 (먹기·회복·지도·탄약 등)
        static bool UsableOnBoat(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Corpse: case ItemKind.Coin: case ItemKind.Medkit: case ItemKind.Bandage: case ItemKind.Canned:
                case ItemKind.Mushroom: case ItemKind.Steroid: case ItemKind.Map: case ItemKind.Ammo:
                case ItemKind.Soju: case ItemKind.Beer: case ItemKind.Compass: return true;
            }
            return false;
        }

        void Interact()
        {
            // 총을 물고 있어도 E 는 주변 상호작용 (상점·NPC 등)
            if (heldItem != null && !Names.IsGun(heldItem.kind))
            {
                var w = heldItem;
                switch (w.kind)
                {
                    case ItemKind.Corpse: EatCorpse(w); break;
                    case ItemKind.Coin: GM.AddCoinsAt(w.coinAmount, w.transform.position); GM.Toast("+" + w.coinAmount + " 코인"); Consume(w); break;
                    case ItemKind.Medkit: stats.HealPct(0.7f); Consume(w); break;
                    case ItemKind.Bandage: stats.HealPct(0.1f); Consume(w); break;
                    case ItemKind.Canned: stats.Eat(stats.MaxHunger * 0.5f); if (wobble != null) wobble.PlayEat(); Consume(w); break;
                    case ItemKind.Mushroom: stats.Eat(stats.MaxHunger * MushroomSpot.HungerPct); if (wobble != null) wobble.PlayEat(); Consume(w); break; // 버섯: 배고픔 조금
                    case ItemKind.Steroid: stats.GrowPercent(GM.balance.steroidGrowth); if (wobble != null) wobble.PlayEat(); GM.Toast("더 강해졌다! (+" + Mathf.RoundToInt(GM.balance.steroidGrowth * 100f) + "%)"); Consume(w); break;
                    case ItemKind.Map:
                        if (w.mapIndex == StoryManager.PrinceMap) GM.Toast("왕자가 있는 섬으로 가는 길이 표시된다");
                        else
                        {
                            GM.navTarget = w.mapIndex;
                            var qi = QuestIsland.Get(w.mapIndex);
                            GM.Toast((w.mapIndex + 1) + "번 섬" + (qi != null ? " (" + qi.displayName + ")" : "") + "으로 가는 길이 표시된다");
                        }
                        int usedMap = w.mapIndex;
                        Consume(w);
                        if (StoryManager.I != null) StoryManager.I.OnMapUsed(usedMap);
                        break;
                    case ItemKind.Harpoon: if (!StoreFromGround(w)) GM.Toast("인벤토리에 넣었다가 꺼내서 좌클릭으로 쏴요"); break;
                    case ItemKind.Boat: // 배를 들고 E: 앞쪽 바다에 놓기
                        {
                            Vector3 fd = cam != null ? cam.transform.forward : transform.forward;
                            if (Boat.PlaceFromItem(w, transform.position, fd) != null) { heldItem = null; handGrab = false; }
                            else GM.Toast("물 위에만 놓을 수 있어요");
                        }
                        break;
                    case ItemKind.Prince:
                        var npcNear = Interactable.Nearest(transform.position, stats.size);
                        if (npcNear is QuestNPC) npcNear.Interact(this);
                        else if (!StoreFromGround(w)) GM.Toast("인어에게 데려가세요"); // 인어 근처가 아니면 E: 인벤토리에 넣기
                        break;
                    case ItemKind.Bait: if (!StoreFromGround(w)) GM.Toast("집 섬 연못에 넣으면 섬이 업그레이드돼요"); break;
                    case ItemKind.Worm: if (!StoreFromGround(w)) GM.Toast("[Q]로 물에 던지면 물고기들이 몰려와요"); break;
                    case ItemKind.Bomb: Throw(); break; // 폭탄: E (또는 Q) 로 던짐
                    case ItemKind.Key: // 열쇠: 잠긴 상자 앞이면 열고, 아니면 인벤토리에 넣기
                        {
                            var chest = Interactable.Nearest(transform.position, stats.size) as ChestToggle;
                            if (chest != null && chest.needsKey) chest.Interact(this);
                            else if (!StoreFromGround(w)) GM.Toast("잠긴 상자 앞에서 E 로 열어요");
                        }
                        break;
                    case ItemKind.Soju: case ItemKind.Beer: StartCoroutine(DrinkRoutine(w)); break; // 뚜껑 쪽을 물고 고개를 젖혀 1초 마신 뒤 취함
                    case ItemKind.Compass: // 나침반: 펠리컨 섬 방향 표시 켜기/끄기 (나침반은 그대로)
                        if (GM.navTarget == 4) { GM.navTarget = -1; GM.Toast("나침반을 접었다"); }
                        else { GM.navTarget = 4; GM.Toast("나침반이 펠리컨 섬을 가리킨다... 엔딩을 향해!"); }
                        break;
                    case ItemKind.Drone: // 드론: 지금 자리에 놓으면 위로 날아올라 떠 있음
                        if (DroneUnit.Deploy(w, transform.position)) { heldItem = null; handGrab = false; }
                        break;
                    case ItemKind.Ammo: // 탄약: 총알 주머니에 넣음 (아래 인벤토리 칸이 아님, 총을 들면 오른쪽 아래 숫자가 늘어남)
                        if (w.shopData != null) PocketAmmo(w);
                        break;
                    default: StoreFromGround(w); break; // E 로 쓰는 게 없는 물건: 주운 거면 인벤토리에 넣기
                }
                return;
            }
            var near = Interactable.Nearest(transform.position, stats.size);
            if (near != null) { near.Interact(this); return; }
            if (MerchantShip.I != null && MerchantShip.I.CanShop(transform.position) && ShopUI.I != null) ShopUI.I.Open();
        }

        // ---------- 술 마시기 ----------
        [Header("술 마시기")]
        [Tooltip("마시는 모션 시간 (초)")] public float drinkSeconds = 1f;
        WorldItem drinking;
        /// 지금 술 마시는 중 (워블이 고개를 젖힘)
        public bool Drinking { get { return drinking != null; } }

        /// 병 뚜껑 쪽(모델 위쪽)을 부리에 물고, 병 몸통은 부리 앞쪽으로 뻗게 → 고개를 젖히면 병이 하늘로 들림
        System.Collections.IEnumerator DrinkRoutine(WorldItem w)
        {
            drinking = w; handGrab = false; // 좌클릭을 떼도 떨어뜨리지 않음
            Transform holder = w.transform.parent;
            // 병 위쪽 끝(뚜껑)과 아래쪽 끝 (병 자신의 좌표)
            Vector3 capLocal = Vector3.zero, bottomLocal = Vector3.zero; bool any = false;
            foreach (var mf in w.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var lp = w.transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { capLocal = bottomLocal = lp; any = true; }
                    capLocal.y = Mathf.Max(capLocal.y, lp.y); bottomLocal.y = Mathf.Min(bottomLocal.y, lp.y);
                }
            }
            capLocal.x = capLocal.z = 0f;
            Quaternion fromR = Quaternion.Euler(0f, 90f, 0f); Vector3 fromP = Vector3.zero; // 기본으로 무는 자세
            Quaternion toR = fromR; Vector3 toP = fromP;
            // 부리 뿌리 쪽 (부리 끝과 같은 자리에 있는 부모는 건너뜀)
            Transform root = holder != null ? holder.parent : null;
            while (root != null && (root.position - holder.position).sqrMagnitude < 0.03f * 0.03f) root = root.parent;
            if (holder != null && root != null)
            {
                // 부리 방향 (부리 뿌리 → 끝), 부리 끝 기준 좌표
                Vector3 dir = holder.InverseTransformDirection(holder.position - root.position);
                if (dir.sqrMagnitude < 1e-8f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 side = Vector3.Cross(dir, Vector3.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                toR = Quaternion.LookRotation(side, dir); // 병 위쪽(뚜껑)이 부리 끝 방향 → 병 몸통이 부리 앞쪽으로
                toR = toR * Quaternion.Euler(180f, 0f, 0f); // 뚜껑이 부리 뿌리 쪽을 보게 뒤집음
                Vector3 capScaled = Vector3.Scale(capLocal, w.transform.localScale);
                toP = -(toR * capScaled) - dir * 0.02f; // 뚜껑 끝이 부리 끝 살짝 안쪽에 물림
            }
            if (wobble != null) wobble.PlayDrink(drinkSeconds);
            float t = 0f;
            while (t < drinkSeconds)
            {
                if (w == null || !w.held || heldItem != w) { if (w != null) w.customHold = false; drinking = null; yield break; } // 도중에 없어짐
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.15f)); // 0.15초 동안 병을 고쳐 물음
                w.customHold = true;
                w.holdRot = Quaternion.Slerp(fromR, toR, k);
                w.holdPos = Vector3.Lerp(fromP, toP, k);
                yield return null;
            }
            drinking = null;
            if (w == null) yield break;
            if (w.kind == ItemKind.Soju) { Drunk.Drink(1f); GM.Toast("기분이 좋다~"); } // 소주 한 병 = 취기 1
            else { Drunk.Drink(0.5f); GM.Toast("캬~ 맥주!"); } // 맥주는 소주 반 병만큼
            if (heldItem == w) Consume(w); else Destroy(w.gameObject);
        }

        /// 문 물건과 같은 물건이 이미 인벤토리 칸에 있으면 그 칸에 바로 쌓음 (부리는 비움)
        bool StackIntoInventory(WorldItem w)
        {
            if (w == null || inv == null || !PelicanInventory.CanStore(w) || inv.SlotOf(w) >= 0) return false;
            int slot = -1;
            for (int i = 0; i < inv.Capacity; i++) if (inv.slots[i] != null && PelicanInventory.SameStack(inv.slots[i], w)) { slot = i; break; }
            if (slot < 0) return false;
            if (!inv.Add(slot, w)) return false;
            needRelease = true; // 좌클릭을 떼기 전엔 다시 집지 않음
            return true;
        }

        void Consume(WorldItem w) { heldItem = null; handGrab = false; Destroy(w.gameObject); }

        /// 열쇠를 물고 있거나 인벤토리에 있는지
        public bool HasKey()
        {
            if (heldItem != null && heldItem.kind == ItemKind.Key) return true;
            if (inv != null) for (int i = 0; i < PelicanInventory.Max; i++) if (inv.slots[i] != null && inv.slots[i].kind == ItemKind.Key) return true;
            return false;
        }

        /// 열쇠 하나를 씀 (물고 있는 것 먼저, 없으면 인벤토리에서). 썼으면 true
        public bool UseKey()
        {
            if (heldItem != null && heldItem.kind == ItemKind.Key)
            {
                var k = heldItem;
                if (inv != null) inv.Remove(k);
                Consume(k);
                return true;
            }
            if (inv != null)
                for (int i = 0; i < PelicanInventory.Max; i++)
                    if (inv.slots[i] != null && inv.slots[i].kind == ItemKind.Key)
                    {
                        var k = inv.TakeOne(i);
                        if (k != null) { if (heldItem == k) { heldItem = null; handGrab = false; } Destroy(k.gameObject); return true; }
                    }
            return false;
        }

        /// 해적 권총 10발을 다 씀 → 손과 인벤토리에서 사라짐
        void UseUpPiratePistol(WorldItem w)
        {
            if (w == null) return;
            if (inv != null) inv.Remove(w);
            if (reloadingItem == w) reloadingItem = null;
            CatchPopup.ShowInfo("Pirate Pistol", "Out of shots");
            Consume(w);
        }

        /// 탄약 상자 → 총알 주머니 (총 탄창 하나만큼). 크리티컬 글자 자리에 "+몇 발" 안내
        void PocketAmmo(WorldItem w)
        {
            int n = Names.MagSize(w.shopData.ammoFor);
            inv.AddRounds(w.shopData.ammoFor, n);
            CatchPopup.ShowInfo("+" + n + " " + AmmoLabel(w.shopData.ammoFor), "Total " + inv.Rounds(w.shopData.ammoFor));
            if (heldItem == w) { heldItem = null; handGrab = false; }
            Destroy(w.gameObject);
        }

        static string AmmoLabel(ItemKind gun)
        {
            switch (gun)
            {
                case ItemKind.Shotgun: return "12GA";
                case ItemKind.Sniper: return "Sniper rounds";
                case ItemKind.Rifle: return "Rifle rounds";
                default: return "Pistol rounds";
            }
        }

        /// 땅에서 주워 문 물건을 E 로 인벤토리에 넣음 (같은 물건 칸에 쌓거나 앞의 빈 칸, 넣은 칸을 선택해서 그대로 묾).
        /// 이미 인벤토리 칸 물건이거나 넣을 칸이 없으면 false
        bool StoreFromGround(WorldItem w)
        {
            if (!CanStoreFromGround(w)) return false;
            return AutoStore(w);
        }

        /// 주워 문 물건이고 넣을 칸이 있는지
        bool CanStoreFromGround(WorldItem w)
        {
            return w != null && inv != null && inv.SlotOf(w) < 0 && PelicanInventory.CanStore(w) && inv.FindSlotFor(w) >= 0;
        }

        void EatCorpse(WorldItem w)
        {
            var c = w.creature;
            float h, g;
            stats.Eat(c.HungerValue, out h, out g);
            var rec = new EatenRecord(c, h, g);
            eaten.Add(rec);
            // 토하기는 개수 제한 없음: 먹은 건 전부 순서대로 토할 수 있음
            if (wobble != null) wobble.PlayEat();
            if (w.GetComponent<RagdollCorpse>() != null)
            {
                // 내 래그돌 시체: 없애지 않고 숨겨 둠 → 토하면 같은 몸(같은 모델·뼈·흐느적임, 구웠으면 구운 색)이 그대로 나옴
                if (rec.visual != null) { Destroy(rec.visual); rec.visual = null; }
                rec.ragdollItem = w;
                heldItem = null; handGrab = false;
                w.Store();
            }
            else Consume(w);
        }

        // ---------- G 토하기 ----------
        void Vomit()
        {
            if (eaten.Count == 0) { GM.Toast("토할 게 없어요"); return; }
            var r = VomitOne(Vector3.zero);
            GM.Toast(r.data.displayName + "을(를) 토했다");
        }

        /// 마지막에 먹은 생물 하나를 부리 앞에 토함 (offset: 옆으로 흩어지게)
        EatenRecord VomitOne(Vector3 offset)
        {
            var r = eaten[eaten.Count - 1];
            eaten.RemoveAt(eaten.Count - 1);
            stats.hunger = Mathf.Max(0f, stats.hunger - r.hunger);
            stats.Ungrow(r.growth);
            Vector3 at = beak.position + transform.forward * 0.6f + offset;
            if (r.ragdollItem != null) VomitRagdoll(r.ragdollItem, at);
            else Spawner.I.SpawnCorpse(r, at);
            return r;
        }

        /// 숨겨 둔 내 래그돌 시체를 부리 앞에 다시 꺼냄 (먹기 전 시체와 똑같은 몸)
        void VomitRagdoll(WorldItem w, Vector3 at)
        {
            w.transform.SetParent(null, true);
            w.transform.position = at;
            w.Drop(Vector3.zero);
            foreach (var rb in w.GetComponentsInChildren<Rigidbody>())
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

        // ---------- 술에 취해 쓰러질 때 토하기 ----------
        [Tooltip("쓰러질 때 토하는 생물 수 (최소~최대, 먹은 게 그보다 적으면 있는 만큼)")] public Vector2Int passOutVomit = new Vector2Int(1, 2);
        void OnEnable() { Drunk.OnPassOut += PassOutVomit; }
        void OnDisable() { Drunk.OnPassOut -= PassOutVomit; }
        void PassOutVomit() { if (isActiveAndEnabled) StartCoroutine(PassOutVomitRoutine()); }

        System.Collections.IEnumerator PassOutVomitRoutine()
        {
            int n = Mathf.Min(eaten.Count, Random.Range(passOutVomit.x, passOutVomit.y + 1));
            if (n <= 0) yield break;
            yield return new WaitForSeconds(0.5f); // 옆으로 픽 쓰러진 다음
            for (int i = 0; i < n && eaten.Count > 0; i++)
            {
                if (stats != null && stats.IsDead) yield break;
                var side = transform.right * Random.Range(-0.5f, 0.5f) * stats.size;
                var r = VomitOne(side);
                GM.Toast(r.data.displayName + "을(를) 토했다");
                if (wobble != null) wobble.PlayEat();
                yield return new WaitForSeconds(0.6f);
            }
        }

        // ---------- Q 던지기 ----------
        void Throw()
        {
            if (heldCreature != null) { heldCreature.Release(false); heldCreature = null; handGrab = false; return; }
            if (heldItem == null) return;
            if (heldItem.kind == ItemKind.Boat && heldItem.shopData != null)
            {
                // 작은 배 → 앞쪽 물 위에 진짜 배로 놓기
                Vector3 fd = cam != null ? cam.transform.forward : transform.forward;
                var placed = Boat.PlaceFromItem(heldItem, transform.position, fd);
                if (placed != null) { heldItem = null; handGrab = false; }
                else GM.Toast("물 위에만 놓을 수 있어요");
                return;
            }
            var w = heldItem;
            heldItem = null;
            handGrab = false;
            Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
            w.Drop(dir * throwSpeed + Vector3.up * 2f);
            if (w.kind == ItemKind.Bomb && w.GetComponent<Bomb>() == null) w.gameObject.AddComponent<Bomb>();
            if ((w.kind == ItemKind.Worm || w.kind == ItemKind.Mushroom) && w.GetComponent<WormLure>() == null) w.gameObject.AddComponent<WormLure>(); // 버섯을 바다에 던지면 물고기가 모여듦 (지렁이 미끼 대신)
        }

        /// 폭탄 버리기 (Q): 심지에 불 안 붙이고 발 앞에 살짝 내려놓음 → 나중에 다시 줍거나 다른 폭발로 연쇄 폭발
        void DropBomb()
        {
            var w = heldItem;
            if (w == null) return;
            heldItem = null;
            handGrab = false;
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            w.Drop(fwd * 1.2f + Vector3.up * 1.5f);
        }

        // ---------- 1~9 인벤토리 ----------
        /// 번호를 누르면 그 칸을 선택해서 그 칸 물건을 부리에 묾 (칸에는 그대로 남아 있음, 마인크래프트처럼).
        /// 다른 번호를 누르면 바로 그 칸 물건으로 바뀜. 같은 번호를 또 누르면 부리를 비움.
        /// 바닥에서 주워 문 물건을 들고 번호를 누르면 그 칸에 넣고 선택 (빈 칸이거나 같은 물건 칸일 때)
        void Slot(int i)
        {
            if (i >= inv.Capacity || heldCreature != null) return;
            bool fromSlot = heldItem != null && inv.SlotOf(heldItem) >= 0;
            if (heldItem != null && !fromSlot)
            {
                if (heldItem.kind == ItemKind.Coin) { GM.Toast("돈은 인벤토리에 넣을 수 없어요"); return; }
                if (!PelicanInventory.CanStore(heldItem)) return; // 생물은 인벤토리에 안 들어감
                var w = heldItem;
                if (!inv.Add(i, w))
                {
                    // 칸이 꽉 차 있으면: 그 칸 물건(쌓인 것 전부)을 발 앞에 떨어뜨리고 들고 있던 걸 넣음
                    if (inv.FindSlotFor(w) >= 0) { GM.Toast("이미 다른 물건이 있는 칸이에요"); return; }
                    if (selected == i) { Unequip(); selected = -1; }
                    WorldItem old;
                    Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
                    while ((old = inv.TakeOne(i)) != null)
                    {
                        old.transform.position = transform.position + fwd * (0.9f * stats.size) + Vector3.up * (0.6f * stats.size);
                        old.Drop(fwd * 1.2f + Vector3.up * 1.5f + Random.insideUnitSphere * 0.4f);
                    }
                    if (!inv.Add(i, w)) return;
                }
                heldItem = null; handGrab = false;
                Unequip();
                selected = -1; // 넣으면 부리는 빈 채로 (다시 꺼내려면 그 번호를 누름)
                return;
            }
            if (selected == i) { Unequip(); selected = -1; return; }
            Unequip();
            selected = i;
            if (inv.slots[i] != null) Equip(i);
        }

        /// i번 칸 맨 위 물건을 부리에 묾
        void Equip(int i)
        {
            var w = inv.slots[i];
            if (w == null) return;
            w.Attach(beak);
            heldItem = w;
            handGrab = false; // 인벤토리 물건은 좌클릭 없이 물고 있음
        }

        /// 지금 물고 있는 인벤토리 물건을 칸으로 돌려놓음 (부리 비움)
        void Unequip()
        {
            if (heldItem != null && inv.SlotOf(heldItem) >= 0) { heldItem.Store(); heldItem = null; handGrab = false; }
        }

        /// 물고 있던 생물이 이것이면 놓기만 함 (물건은 그대로)
        public void LetGoCreature(Creature c)
        {
            if (c == null || heldCreature != c) return;
            heldCreature.Release(false); heldCreature = null;
        }

        public void DropHeld()
        {
            handGrab = false;
            selected = -1;
            if (heldCreature != null) { heldCreature.Release(false); heldCreature = null; }
            if (heldItem != null) { heldItem.deathDrop = true; heldItem.Drop(Vector3.up * 2f); heldItem = null; }
        }

        // ---------- 고래용 작살 ----------
        void FireHarpoon()
        {
            if (cam == null) return;
            if (harpoonCd > 0f) { GM.Toast("작살 재장전 중... " + Mathf.CeilToInt(harpoonCd) + "초"); return; }
            harpoonCd = StoryManager.I != null ? StoryManager.I.harpoonCooldown : 10f;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var hits = Physics.RaycastAll(ray, 200f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.transform.IsChildOf(transform) || PelicanRagdoll.IsOwnPart(h.collider)) continue;
                var c = h.collider.GetComponentInParent<Creature>();
                if (h.collider.isTrigger && c == null) continue;
                if (c != null && c.brain != null && c.brain.Invulnerable) return; // 퀘스트를 수락한 인어 등: 작살도 안 박힘
                if (c != null && !c.dead) { HarpoonShot.Hit(c, h.point); GM.Toast(c.brain is WhaleBrain ? "작살 명중! 1초 뒤 폭발" : "작살은 고래에게만 통한다"); }
                return;
            }
        }

        // ---------- 탄약·장전 ----------
        /// 총알 주머니에 있는 이 총 총알 (발 수)
        public int ReserveRounds(ItemKind gun) { return inv.Rounds(gun); }

        /// 들고 있는 총에 지금 장전된 탄 수 (처음엔 가득)
        public int LoadedRounds(WorldItem gun)
        {
            if (gun == null || !Names.IsGun(gun.kind)) return 0;
            if (gun.ammo < 0) gun.ammo = PiratePistol.Is(gun) ? PiratePistol.Rounds : Names.MagSize(gun.kind);
            return gun.ammo;
        }

        /// 장전 시작 (총알 주머니에서 빈 만큼만 채움). 다 끝나야 주머니 총알이 줄어듦
        void StartReload()
        {
            var gun = heldItem;
            if (gun == null || handGrab || !Names.IsGun(gun.kind) || reloadingItem != null) return;
            if (PiratePistol.Is(gun)) return; // 해적 권총: 장전 없음 (딱 10발)
            if (LoadedRounds(gun) >= Names.MagSize(gun.kind)) return;
            if (inv.Rounds(gun.kind) <= 0) { GM.Toast("탄약이 없어요"); return; }
            reloadingItem = gun;
            reloadTimer = Names.ReloadTime(gun.kind);
            GunFX.Reload(gun, reloadTimer); // 탄창 빠졌다 끼워짐
        }

        void UpdateReload()
        {
            if (reloadingItem == null) return;
            if (heldItem != reloadingItem) { reloadingItem = null; return; } // 총을 바꾸거나 넣으면 장전 취소 (총알은 그대로)
            reloadTimer -= Time.deltaTime;
            if (reloadTimer > 0f) return;
            int need = Names.MagSize(reloadingItem.kind) - LoadedRounds(reloadingItem);
            int got = inv.TakeRounds(reloadingItem.kind, need);
            reloadingItem.ammo += got;
            reloadingItem = null;
        }

        // ---------- 총 ----------
        void Fire(ItemKind kind)
        {
            if (gunCooldown > 0f || cam == null || heldItem == null) return;
            if (reloadingItem != null) return; // 장전 중
            var gun = heldItem;
            bool boom = PiratePistol.Is(gun); // 해적 권총: 맞은 자리에서 폭발
            if (LoadedRounds(gun) <= 0) { if (boom) UseUpPiratePistol(gun); else StartReload(); return; } // 다 쓰면 장전해야 쏠 수 있음
            gun.ammo--;
            bool boomHit = false; Vector3 boomAt = Vector3.zero;
            GunFX.Fire(gun, kind); // 총구 불빛·총 반동·철컥·탄피
            // 반동: 스나이퍼 조준경이면 화면이 위로 올라갔다 내려옴, 그냥 쏘면 화면은 그대로 두고 목만 휘청
            if (Aiming) ThirdPersonCamera.Recoil(kind == ItemKind.Rifle ? 0.7f : 4f); // 조준 중: 화면이 올라갔다 내려옴 (라이플은 연사라 살짝)
            else if (wobble != null) wobble.GunKick(kind == ItemKind.Sniper ? 34f : kind == ItemKind.Shotgun ? 30f : kind == ItemKind.Rifle ? 3f : 26f); // 격하게 휘청
            float dmg; int pellets = 1; float spread = 0f; float knock;
            switch (kind)
            {
                case ItemKind.Pistol: dmg = 30f; gunCooldown = 0.5f; knock = 12f; break;
                case ItemKind.Rifle: dmg = 22f; gunCooldown = 0.11f; knock = 6f; spread = 0.008f; break;
                case ItemKind.Shotgun: dmg = shotgunPelletDamage; pellets = shotgunPellets; spread = Aiming ? shotgunSpreadAim : shotgunSpreadHip; gunCooldown = 1.0f; knock = 4f; break; // 산탄: 한 알 데미지는 거리에 따라 줄어듦
                default: dmg = Mathf.Max(150f, GM.balance.eagleHp * 1.05f); gunCooldown = 1.5f; knock = 25f; if (!Aiming) spread = 0.09f; break; // 스나이퍼: 독수리 한 방 (독수리 체력보다 조금 큼). 조준경 없이 쏘면 많이 빗나감
            }
            dmg *= gunDamageMult; // 총 데미지 전체 배율
            dmg *= GameBalance.NumberScale; // 숫자 배율 (체력도 같은 배율)
            for (int p = 0; p < pellets; p++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(0.5f + Random.Range(-spread, spread), 0.5f + Random.Range(-spread, spread), 0f));
                var hits = Physics.RaycastAll(ray, 150f, ~0, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                // 바다 수면을 지나가면 물보라 (총알은 그대로 물속으로 들어가서 물고기도 맞음)
                float seaT = ray.direction.y < -1e-3f && ray.origin.y > Sea.Level ? (ray.origin.y - Sea.Level) / -ray.direction.y : float.MaxValue;
                bool hitSomething = false;
                RaycastHit pick = default(RaycastHit); bool found = false;
                foreach (var h in hits)
                {
                    if (h.transform.IsChildOf(transform) || PelicanRagdoll.IsOwnPart(h.collider)) continue;
                    if (h.collider.isTrigger && h.collider.GetComponentInParent<Creature>() == null) continue;
                    pick = h; found = true;
                    break;
                }
                // 총알 판정 굵게: 바로 맞은 게 생물이 아니면, 총알 둘레(bulletRadius) 안을 스친 생물을 맞힘. 벽·땅 뒤에 있는 건 안 맞음
                if (!found || pick.collider.GetComponentInParent<Creature>() == null)
                {
                    float limit = found ? pick.distance : 150f;
                    float rad = bulletRadius * Mathf.Max(0.6f, stats.size);
                    float bestOff = float.MaxValue;
                    foreach (var h in Physics.SphereCastAll(ray, rad, limit, ~0, QueryTriggerInteraction.Collide))
                    {
                        if (h.distance <= 0f || h.transform.IsChildOf(transform) || PelicanRagdoll.IsOwnPart(h.collider)) continue;
                        var sc = h.collider.GetComponentInParent<Creature>();
                        if (sc == null || sc.gone || sc == heldCreature || (sc.brain != null && sc.brain.Invulnerable)) continue;
                        float off = Vector3.Cross(ray.direction, h.point - ray.origin).magnitude; // 총알 줄기에서 떨어진 정도
                        if (off < bestOff) { bestOff = off; pick = h; found = true; }
                    }
                }
                // 머리가 몸 판정 상자 밖으로 나와 있어도(서 있는 선원 등) 총알 줄기가 그 앞에서 머리를 먼저 지나가면 머리를 맞힘
                Creature headC; float headT;
                bool headFirst = HeadHit.Raycast(ray, found ? pick.distance : 150f, heldCreature, out headC, out headT);
                if (found || headFirst)
                {
                    var h = pick;
                    var c = headFirst ? headC : h.collider.GetComponentInParent<Creature>();
                    float hDist = headFirst ? headT : h.distance;
                    if (seaT < hDist) BulletImpact.Water(ray.GetPoint(seaT), stats.size * FarSplash(seaT));
                    if (c != null && c.brain != null && c.brain.Invulnerable) { } // 퀘스트를 수락한 인어 등: 맞아도 아무 일 없음 (피·밀림 없음)
                    else if (c != null && !c.dead)
                    {
                        float d1 = kind == ItemKind.Shotgun ? dmg * ShotgunFalloff(hDist) : dmg;
                        bool headshot = headFirst || HeadHit.Test(c, ray, hDist + 30f); // 머리 뼈 있는 생물만
                        if (c.Jumping || headshot)
                        {
                            // 물 위로 뛰어오른 생물을 맞힘 → 크리티컬, 머리를 맞힘 → 헤드샷 (둘 다면 곱함)
                            float mult = (c.Jumping ? gunJumpCritMult : 1f) * (headshot ? headshotMult : 1f);
                            d1 *= mult;
                            if (headshot) CatchPopup.ShowHeadshot(c, mult, d1); else CatchPopup.ShowCrit(c, mult, d1);
                            var crr = c.GetComponentsInChildren<Renderer>();
                            Vector3 ctop = ray.GetPoint(hDist) + Vector3.up * 0.5f;
                            if (crr.Length > 0) { var cb = crr[0].bounds; foreach (var r in crr) cb.Encapsulate(r.bounds); ctop = new Vector3(cb.center.x, cb.max.y + 0.2f, cb.center.z); }
                            DamagePopup.Spawn(ctop, d1, DamagePopup.critColor, 1.4f); // 생물 위에 빨간 크리티컬 숫자
                            c.Damage(d1, true, false);
                        }
                        else c.Damage(d1, true);
                        c.Knockback(ray.direction * knock); // 맞으면 총알 방향으로 날아감 (죽으면 시체가 날아감)
                    }
                    else if (c != null) { BloodDecal.Squirt(h.point, 40f); BloodDecal.SpawnOnLand(h.point, 0.9f); } // 시체: 피만 터짐
                    else if (IsNpc(h.collider)) { } // 사람 NPC: 피·자국 없음
                    else BulletImpact.Hit(h.point, h.normal, h.collider, stats.size); // 땅·바위·나무·벽: 총알 자국만
                    hitSomething = true;
                    if (!boomHit) { boomHit = true; boomAt = ray.GetPoint(hDist); }
                }
                else if (boom && !boomHit && seaT < 150f) { boomHit = true; boomAt = ray.GetPoint(seaT); } // 물에 떨어진 자리
                // 수평선 쪽으로 쏴도 (멀리 150m 넘어도) 물에 떨어진 자리에 물보라. 멀수록 크게 해서 화면에서 보이게
                if (!hitSomething && seaT < 600f) BulletImpact.Water(ray.GetPoint(seaT), stats.size * FarSplash(seaT));
            }
            if (boom && boomHit)
            {
                int killed, hurt;
                Explosion.At(boomAt, PiratePistol.Radius, PiratePistol.Damage, PiratePistol.playerHitPct, out killed, out hurt);
            }
            if (gun.ammo <= 0) { if (boom) UseUpPiratePistol(gun); else StartReload(); } // 마지막 한 발을 쏘면 바로 장전 (해적 권총은 사라짐)
        }

        [Header("샷건")]
        [Tooltip("산탄 수")] public int shotgunPellets = 10;
        [Tooltip("가까이서 맞은 산탄 한 알 데미지 (10알 다 맞으면 이 값 x10)")] public float shotgunPelletDamage = 14f;
        [Tooltip("모든 총 데미지 배율 (3 = 예전의 3배)")] public float gunDamageMult = 3f;
        [Tooltip("총 헤드샷 데미지 배율 (머리 뼈 있는 생물만)")] public float headshotMult = 2f;
        [Tooltip("이 거리(m)까지는 데미지 그대로")] public float shotgunFullRange = 6f;
        [Tooltip("이 거리(m)부터는 가장 약함")] public float shotgunFarRange = 30f;
        [Tooltip("가장 멀 때 데미지 비율")] public float shotgunFarMult = 0.3f;
        [Tooltip("조준(우클릭) 안 했을 때 퍼짐")] public float shotgunSpreadHip = 0.06f;
        [Tooltip("조준했을 때 퍼짐 (에임에 맞추면 대부분 맞음)")] public float shotgunSpreadAim = 0.032f;

        /// 산탄 한 알 데미지 거리 배율 (가까우면 1, 멀면 shotgunFarMult)
        float ShotgunFalloff(float dist) { return Mathf.Lerp(1f, shotgunFarMult, Mathf.InverseLerp(shotgunFullRange, shotgunFarRange, dist)); }

        /// 총알 판정 굵기 (m, 펠리컨 크기 1 기준). 조준점이 생물 가장자리를 이만큼 벗어나도 맞음
        public static float bulletRadius = 0.3f;

        /// 멀리 떨어진 물보라는 그만큼 크게 (20m 까지는 그대로, 그 뒤로 거리에 비례, 최대 6배)
        static float FarSplash(float dist) { return Mathf.Clamp(dist / 20f, 1f, 6f); }

        /// 사람·동물 모양 NPC (상인·퀘스트 NPC 등)인지
        static bool IsNpc(Collider col)
        {
            if (col == null) return false;
            if (col.GetComponentInParent<QuestNPC>() != null || col.GetComponentInParent<NPCIdle>() != null
                || col.GetComponentInParent<NPCRagdoll>() != null || col.GetComponentInParent<QuestBrain>() != null) return true;
            for (var t = col.transform; t != null; t = t.parent) if (t.name.StartsWith("NPC_")) return true; // 집 섬 상인 (NPC_Merchant) 등 ("NPC 섬" 같은 섬 이름은 제외)
            return false;
        }

        /// 물고 있는 물건의 조작 안내 (이름 빼고)
        string HeldItemPrompt()
        {
            string store = CanStoreFromGround(heldItem) ? "[E] Store   " : ""; // 주워 문 물건: E 로 인벤토리에 넣기
            switch (heldItem.kind)
            {
                case ItemKind.Corpse: return "[E] Eat   [1~9] Store   [Q] Throw";
                case ItemKind.Coin: return SlotMachine.Near(transform.position, stats != null ? stats.size : 1f) != null
                    ? "[Q] Toss into slot machine (" + heldItem.coinAmount.ToString("N0") + " coins)   [E] Pocket"
                    : "[E] Pocket (" + heldItem.coinAmount.ToString("N0") + " coins)   [Q] Throw"; // 집은 돈이 얼마인지 보임
                case ItemKind.Medkit:
                case ItemKind.Bandage: return "[E] Use   [1~9] Store";
                case ItemKind.Canned: return "[E] Eat   [1~9] Store";
                case ItemKind.Mushroom: return "[E] Eat   [1~9] Store   [Q] Throw into the sea to lure fish";
                case ItemKind.Steroid: return "[E] Use   [1~9] Store";
                case ItemKind.Soju: case ItemKind.Beer: return "[E] Drink   [1~9] Store";
                case ItemKind.Compass: return (GM != null && GM.navTarget == 4 ? "[E] Fold compass" : "[E] Use compass") + "   [1~9] Store";
                case ItemKind.Drone: return "[E] Deploy drone   [1~9] Store";
                case ItemKind.Map: return "[E] Open map   [1~9] Store";
                case ItemKind.Bait: return store + "Drop into the home pond   [1~9] Store   [Q] Throw";
                case ItemKind.Worm: return store + "[Q] Throw into water   [1~9] Store";
                case ItemKind.Bomb: return "[E] Throw (boom!)   [Q] Drop   [1~9] Store";
                case ItemKind.Key:
                    {
                        var ch = Interactable.Nearest(transform.position, stats != null ? stats.size : 1f) as ChestToggle;
                        return ch != null && ch.needsKey ? "[E] Unlock chest" : "Opens a locked chest (used up)"; // 열쇠는 설명만
                    }
                case ItemKind.GoldKey: return "Opens the secret room";
                case ItemKind.Harpoon: return handGrab ? store + "[1~9] Store → take out to fire" : "[LMB] Fire harpoon (" + (harpoonCd > 0f ? Mathf.CeilToInt(harpoonCd) + "s" : "ready") + ")   [Q] Throw";
                case ItemKind.Prince:
                    if (store.Length > 0 && !(Interactable.Nearest(transform.position, stats != null ? stats.size : 1f) is QuestNPC)) return store + "Bring to the mermaid";
                    return "Bring to the mermaid   [1~9] Store";
                case ItemKind.Boat: return "[E] Place   [1~9] Store";
                case ItemKind.Ammo: return "[E] Pocket";
                default:
                    if (handGrab) return store + "[1~9] Store → take out to fire";
                    if (Names.IsGun(heldItem.kind))
                    {
                        var nearG = Interactable.Nearest(transform.position, stats != null ? stats.size : 1f);
                        if (nearG != null) return nearG.Prompt; // 총을 물고 있어도 주변 상호작용 안내
                    }
                    if (!Names.IsGun(heldItem.kind)) return store.Length > 0 ? store + "[1~9] Store" : ""; // 총이 아닌 물건에 Shoot 안내 안 나오게
                    if (ctrl != null && ctrl.InWater) return "";
                    return "[LMB] Shoot";
            }
        }

        /// 물고 있는 물건의 영어 이름 (화면 안내용). 시체는 이름 없음
        public static string ItemNameEn(WorldItem w)
        {
            if (w == null) return "";
            if (PiratePistol.Is(w)) return "Pirate Pistol";
            switch (w.kind)
            {
                case ItemKind.Corpse: return "";
                case ItemKind.Coin: return "Coins";
                case ItemKind.Medkit: return "Medkit";
                case ItemKind.Bandage: return "Bandage";
                case ItemKind.Canned: return "Canned Food";
                case ItemKind.Pistol: return "Pistol";
                case ItemKind.Shotgun: return "Shotgun";
                case ItemKind.Sniper: return "Sniper Rifle";
                case ItemKind.Rifle: return "Rifle";
                case ItemKind.IslandUpgrade: return "Island Upgrade";
                case ItemKind.Bait: return "Bait";
                case ItemKind.Steroid: return "Steroid";
                case ItemKind.Worm: return "Worm";
                case ItemKind.Map: return "Map";
                case ItemKind.Boat: return "Boat";
                case ItemKind.Bomb: return "Bomb";
                case ItemKind.Treasure: return "Treasure";
                case ItemKind.Harpoon: return "Harpoon";
                case ItemKind.Prince: return "Prince";
                case ItemKind.Mushroom: return w.cookedItem ? "Grilled Mushroom" : "Mushroom";
                case ItemKind.Ammo: return w.shopData != null ? AmmoLabel(w.shopData.ammoFor) : "Ammo";
                case ItemKind.Compass: return "Compass";
                case ItemKind.Drone: return "Drone";
                case ItemKind.Soju: return "Soju";
                case ItemKind.Beer: return "Beer";
                case ItemKind.Firewood: return "Coal"; // 땔감 → 석탄으로 바뀜
                case ItemKind.Key: return "Key";
                case ItemKind.GoldKey: return "Golden Key";
                default: return w.kind.ToString();
            }
        }

        // ---------- HUD 안내 ----------
        public string Prompt
        {
            get
            {
                if (ctrl != null && ctrl.RidingBoat) return ""; // 배 타는 중엔 안내 글자 없음
                if (heldCreature != null) return ""; // 생물을 물고 있을 땐 안내 글씨 없음
                if (heldItem != null)
                {
                    return HeldItemPrompt(); // 물건 이름은 인벤토리 위에 잠깐 뜸 (HUD)
                }
                var nearI = Interactable.Nearest(transform.position, stats != null ? stats.size : 1f);
                if (nearI != null) return nearI.Prompt;
                if (MerchantShip.I != null && MerchantShip.I.CanShop(transform.position)) return "[E] Shop";
                return "";
            }
        }
    }

    /// 특수 아이템 "해적 권총" (해적섬 선장 클리어 보상): 딱 10발, 장전·보충 없음, 다 쓰면 사라짐.
    /// 총알이 맞은 자리(생물·땅·물)에서 폭탄보다 센 폭발. 가까이 있으면 펠리컨도 다침.
    /// 데이터: Resources/Items/PiratePistol (상점 목록에는 없음)
    public static class PiratePistol
    {
        public const string DataName = "PiratePistol";
        public const int Rounds = 10;
        /// 폭탄 대비 폭발 세기 (범위·데미지 배율)
        public static float bombMult = 1.5f;
        /// 폭발 한가운데 있을 때 펠리컨이 잃는 체력 (최대 체력 비율)
        public static float playerHitPct = 0.3f;

        static ShopItemData data;
        public static ShopItemData Data { get { if (data == null) data = Resources.Load<ShopItemData>("Items/" + DataName); return data; } }

        public static bool Is(WorldItem w) { return w != null && w.shopData != null && w.shopData.name == DataName; }

        public static float Radius { get { var g = GameManager.I; return (g != null ? g.balance.bombRadius : 6f) * bombMult; } }
        public static float Damage { get { var g = GameManager.I; return (g != null ? g.balance.bombDamage : 300f) * bombMult * GameBalance.NumberScale; } }

        /// 선물로 땅에 놓음 (10발 장전)
        public static WorldItem Spawn(Vector3 pos)
        {
            var d = Data;
            if (d == null || GameManager.I == null) { Debug.LogWarning("[Pelican] 해적 권총 데이터(Resources/Items/PiratePistol)가 없음"); return null; }
            var w = GameManager.I.SpawnShopItem(d, pos);
            if (w != null) w.ammo = Rounds;
            return w;
        }
    }
}
