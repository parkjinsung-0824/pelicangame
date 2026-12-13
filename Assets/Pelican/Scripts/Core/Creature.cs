using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 살아 있는 생물. 죽으면 같은 오브젝트에 WorldItem(시체)이 붙어서 집고/먹고/연못에 넣을 수 있게 됩니다.
    public class Creature : MonoBehaviour
    {
        public CreatureData data;
        public float size = 1f;
        public SizeTier tier;

        [Header("런타임")]
        public float maxHp;
        public float hp;
        public int escapes;
        public int vomitCount;
        public bool killedByGun, cooked, dead, gone, grabbed;
        public float cookTimer;
        [Tooltip("보스·퀘스트 생물: 멀어져도 사라지지 않음")] public bool persistent;
        /// 퀘스트 생물 행동 (있으면 기본 AI 대신 실행)
        [System.NonSerialized] public QuestBrain brain;
        /// 퀘스트 생물 (도감에 안 들어감)
        [System.NonSerialized] public bool questNPC;
        /// 데이터에 프리팹이 없고 자기 모델(Visual)을 직접 가진 생물 (퀘스트 NPC·그걸 토한 시체) → 먹었다 토해도 같은 모습으로
        [System.NonSerialized] public bool keepOwnVisual;

        /// 퀘스트 행동에서 쓰는 이동 (장애물 돌아가기 포함)
        public void Walk(Vector3 p, float speed, float dt) { MoveTo(p, speed, dt); }
        public void FaceTo(Vector3 p, float dt)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 8f * dt);
        }

        // 지렁이 미끼에 이끌림
        Vector3 lurePos;
        float lureUntil;
        public void SetLure(Vector3 pos, float duration) { lurePos = pos; lureUntil = Time.time + duration; retarget = 0f; }
        public bool Lured { get { return Time.time < lureUntil; } }
        bool wasLured; float scatterUntil; // 미끼 시간이 끝나면 미끼 자리에서 멀어지는 쪽으로 흩어짐

        // 무리 (피라냐 등): 따라다니는 대장과 대장 기준 내 자리
        [System.NonSerialized] public Creature schoolLeader;
        [System.NonSerialized] public Vector3 schoolOffset;

        public static readonly List<Creature> Alive = new List<Creature>();

        GameBalance B { get { return GameManager.I.balance; } }
        Spawner S { get { return Spawner.I; } }
        PelicanStats Player { get { return GameManager.I.player; } }

        Vector3 target;
        float retarget, biteCd, fleeTimer, grabTimer, grabDamage, stealCheck = 5f;
        WorldItem carrying, stealTarget;
        /// 훔친 물건을 들고 있는지 (수달 팔 자세용)
        public bool Carrying { get { return carrying != null; } }
        float popupAccum, popupTimer;
        float escapeTimer, vanishT;
        bool vanish;
        Vector3 escapeDir;

        void OnEnable() { if (!dead && !Alive.Contains(this)) Alive.Add(this); }
        void OnDisable() { Alive.Remove(this); if (nameTag != null) nameTag.gameObject.SetActive(false); if (hpBar != null) hpBar.gameObject.SetActive(false); }
        void OnDestroy() { if (nameTag != null) Destroy(nameTag.gameObject); if (hpBar != null) Destroy(hpBar.gameObject); if (hpFillMat != null) Destroy(hpFillMat); }

        // ---------- 이름표: 가까이 가면 이름과 크기 표시 ----------
        [Tooltip("펠리컨이 이 거리(m) 안에 오면 이름표가 보임")] public static float nameTagRange = 5f;
        [Tooltip("물속 생물은 이름표 거리 배율 (물고기는 다가가면 도망가므로 더 멀리서 보임)")] public static float waterTagRangeMult = 2.5f;
        TextMesh nameTag;
        static Font tagFont;
        static Material tagMat;

        void UpdateNameTag()
        {
            var pl = Player;
            // 물속 생물은 깊이와 상관없이 수평 거리로 판단 (펠리컨은 수면에 떠 있으므로)
            bool underwater = data != null && transform.position.y < Sea.Level;
            Vector3 dv = pl != null ? pl.transform.position - transform.position : Vector3.zero;
            if (underwater) dv.y = 0f;
            bool show = !dead && !gone && !vanish && !questNPC && data != null && pl != null // 퀘스트 NPC 는 이름표 없음 (보스는 화면 위 체력바)
                && dv.magnitude < nameTagRange * (underwater ? waterTagRangeMult : 1f) * Mathf.Max(1f, pl.size) + 0.5f * data.visualLength * size * VisualScale;
            if (!show) { if (nameTag != null && nameTag.gameObject.activeSelf) nameTag.gameObject.SetActive(false); return; }
            if (nameTag == null)
            {
                if (tagFont == null) tagFont = UITheme.Font;
                var go = new GameObject("이름표 " + name);
                nameTag = go.AddComponent<TextMesh>();
                nameTag.font = tagFont;
                nameTag.fontSize = 64;
                nameTag.characterSize = 0.04f;
                nameTag.anchor = TextAnchor.LowerCenter;
                nameTag.alignment = TextAlignment.Center;
                // 물(반투명, 같은 순서 3000)보다 나중에 그려야 물에 덮이지 않음
                if (tagMat == null) { tagMat = new Material(tagFont.material); tagMat.renderQueue = 3500; }
                go.GetComponent<MeshRenderer>().sharedMaterial = tagMat;
            }
            if (!nameTag.gameObject.activeSelf) nameTag.gameObject.SetActive(true);
            nameTag.text = name + "\n<size=42>Size ×" + size.ToString("0.00") + "</size>"; // 크기 줄은 조금 작게
            nameTag.color = tier != SizeTier.Normal ? Names.TierColor(tier) : Color.white;
            var rs = GetComponentsInChildren<Renderer>();
            Vector3 top = transform.position + Vector3.up * 0.5f;
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); top = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z); }
            if (underwater) top.y = Mathf.Max(top.y, Sea.Level + 0.35f); // 물속 생물은 이름표를 수면 위에 띄움 (물에 가려지지 않게)
            var t = nameTag.transform;
            t.position = top;
            var cam = Camera.main;
            if (cam != null) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);
        }

        // ---------- 체력바: 다친 생물 머리 위 (다 나으면·죽으면 사라짐) ----------
        [Tooltip("이 거리(m) 안에서만 체력바가 보임")] public static float hpBarRange = 60f;
        Transform hpBar, hpFill;
        Material hpFillMat;
        static Material hpBgMat;
        static Mesh hpQuad;

        void UpdateHpBar()
        {
            var cam = Camera.main;
            bool show = !dead && !gone && !vanish && !questNPC && data != null && hp > 0f && hp < maxHp - 0.01f && cam != null
                        && (cam.transform.position - transform.position).sqrMagnitude < hpBarRange * hpBarRange;
            if (!show) { if (hpBar != null && hpBar.gameObject.activeSelf) hpBar.gameObject.SetActive(false); return; }
            if (hpBar == null) BuildHpBar();
            if (!hpBar.gameObject.activeSelf) hpBar.gameObject.SetActive(true);
            var rs = GetComponentsInChildren<Renderer>();
            Vector3 top = transform.position + Vector3.up * 0.5f;
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); top = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z); }
            if (transform.position.y < Sea.Level) top.y = Mathf.Max(top.y, Sea.Level + 0.35f); // 물속 생물은 수면 위에 띄움
            bool tag = nameTag != null && nameTag.gameObject.activeSelf;
            float w = Mathf.Clamp(0.5f + (data.visualLength * size * VisualScale) * 0.35f, 0.6f, 2.4f);
            hpBar.position = top + Vector3.up * (tag ? 0.62f : 0.12f); // 이름표가 있으면 그 위에
            hpBar.rotation = Quaternion.LookRotation(hpBar.position - cam.transform.position);
            hpBar.localScale = new Vector3(w, w * 0.08f, 1f); // 위아래로 얇게
            float f = Mathf.Clamp01(hp / Mathf.Max(1f, maxHp));
            hpFill.localScale = new Vector3(0.94f * f, 0.62f, 1f);
            hpFill.localPosition = new Vector3(-0.47f + 0.47f * f, 0f, -0.01f);
            hpFillMat.color = f > 0.5f ? Color.Lerp(new Color(1f, 0.82f, 0.2f), new Color(0.35f, 0.85f, 0.3f), (f - 0.5f) * 2f)
                                       : Color.Lerp(new Color(0.92f, 0.22f, 0.18f), new Color(1f, 0.82f, 0.2f), f * 2f);
        }

        void BuildHpBar()
        {
            if (hpQuad == null)
            {
                hpQuad = new Mesh { name = "HpQuad" };
                hpQuad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                hpQuad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                hpQuad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                hpQuad.RecalculateBounds();
            }
            var sh = Shader.Find("Sprites/Default");
            if (hpBgMat == null) { hpBgMat = new Material(sh) { color = new Color(0.12f, 0.07f, 0.04f, 0.8f) }; hpBgMat.renderQueue = 3500; }
            hpFillMat = new Material(sh); hpFillMat.renderQueue = 3501; // 물·이름표에 안 가려지게
            var root = new GameObject("체력바 " + name).transform;
            hpBar = root;
            var bg = new GameObject("바탕", typeof(MeshFilter), typeof(MeshRenderer));
            bg.transform.SetParent(root, false);
            bg.GetComponent<MeshFilter>().sharedMesh = hpQuad; bg.GetComponent<MeshRenderer>().sharedMaterial = hpBgMat;
            var fill = new GameObject("체력", typeof(MeshFilter), typeof(MeshRenderer));
            fill.transform.SetParent(root, false);
            fill.GetComponent<MeshFilter>().sharedMesh = hpQuad; fill.GetComponent<MeshRenderer>().sharedMaterial = hpFillMat;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            hpFill = fill.transform;
        }

        public void Init(CreatureData d, float s, SizeTier t)
        {
            data = d; size = s; tier = t;
            maxHp = (d.habitat == Habitat.Sky ? B.eagleHp : B.gradeHp[(int)d.grade] * B.sizeClassMult[(int)d.sizeClass] * B.tierHpMult[(int)t]) * GameBalance.NumberScale;
            hp = maxHp;
            transform.localScale = Vector3.one * s * VisualScale;
            FitColliderToVisual();
            name = d.displayName; // 색 등급(보라·황금…)은 이름에 안 붙임 (이름표 글자색으로만 구분, 몸에 빛은 없음)
        }

        // ---------- 모양대로 콜라이더 / 장애물(돌·나무 등) 통과 금지 ----------
        /// 박스 콜라이더를 실제 모델 크기에 맞춤 (생물 로컬 기준)
        void FitColliderToVisual()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            bool any = false; Bounds lb = new Bounds();
            Matrix4x4 w2l = transform.worldToLocalMatrix;
            foreach (var mf in GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.name.StartsWith("Eye")) continue;
                var mb = mf.sharedMesh.bounds; Matrix4x4 m = w2l * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { lb = new Bounds(p, Vector3.zero); any = true; } else lb.Encapsulate(p);
                }
            }
            if (!any) return;
            box.center = lb.center;
            box.size = Vector3.Max(lb.size * 0.9f, Vector3.one * 0.02f);
        }

        bool IsObstacle(Collider c)
        {
            if (c == null || c.isTrigger || !c.enabled) return false;
            if (c is CharacterController || c is TerrainCollider) return false;
            if (S != null && S.IsIsland(c)) return false;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return false; // 굴러다니는 물건
            if (brain != null && !brain.talked && PelicanRagdoll.IsOwnPart(c)) return false; // NPC: 말 걸기 전엔 펠리컨 몸(날개 등)에 밀려 자리가 움직이지 않음
            if (c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<WorldItem>() != null || c.GetComponentInParent<PelicanStats>() != null) return false;
            return true;
        }

        static readonly Collider[] overlapBuf = new Collider[16];
        /// 돌·나무 같은 장애물 안으로 들어가 있으면 밖으로 밀어냄
        void PushOutOfObstacles()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Vector3 c = transform.TransformPoint(box.center);
            Vector3 half = Vector3.Scale(box.size * 0.5f, transform.lossyScale);
            int n = Physics.OverlapBoxNonAlloc(c, half, overlapBuf, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var o = overlapBuf[i];
                if (!IsObstacle(o)) continue;
                Vector3 dir; float dist;
                if (Physics.ComputePenetration(box, transform.position, transform.rotation, o, o.transform.position, o.transform.rotation, out dir, out dist))
                {
                    dir.y = Mathf.Max(0f, dir.y); // 아래로는 안 밀음 (땅속 방지)
                    transform.position += dir * dist;
                }
            }
        }

        /// 이동량이 장애물에 막히면 벽을 따라 미끄러지게
        Vector3 BlockMove(Vector3 delta)
        {
            float mag = delta.magnitude;
            if (mag < 1e-5f) return delta;
            var box = GetComponent<BoxCollider>();
            if (box == null) return delta;
            Vector3 c = transform.TransformPoint(box.center);
            Vector3 sz = Vector3.Scale(box.size, transform.lossyScale);
            float r = Mathf.Max(0.03f, Mathf.Min(sz.x, sz.y) * 0.45f);
            RaycastHit h;
            for (int it = 0; it < 2 && delta.sqrMagnitude > 1e-8f; it++)
            {
                if (!Physics.SphereCast(c, r, delta.normalized, out h, delta.magnitude + 0.02f, ~0, QueryTriggerInteraction.Ignore) || !IsObstacle(h.collider)) break;
                Vector3 nrm = h.normal; nrm.y = 0f;
                if (nrm.sqrMagnitude < 1e-4f) break;
                delta = Vector3.ProjectOnPlane(delta, nrm.normalized);
            }
            return delta;
        }

        // ---------- 장애물 돌아가기 (앞에 돌·나무가 있어도 멈추지 않게) ----------
        Vector3 detourDir; float detourT, detourAge, slowT, lastStep; Vector3 lastSteerPos;
        static readonly float[] detourAngles = { 40f, 75f, 110f, 145f, 180f };

        /// 그 방향으로 dist 만큼 가면 장애물에 막히는지
        bool Blocked(Vector3 dir, float dist)
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return false;
            Vector3 c = transform.TransformPoint(box.center);
            Vector3 sz = Vector3.Scale(box.size, transform.lossyScale);
            float r = Mathf.Max(0.03f, Mathf.Min(sz.x, sz.y) * 0.45f);
            RaycastHit h;
            return Physics.SphereCast(c, r, dir, out h, dist, ~0, QueryTriggerInteraction.Ignore) && IsObstacle(h.collider);
        }
        float ProbeDist { get { float fo = FootOffset; return 0.5f + halfLen; } }

        /// 막혔을 때 옆으로 돌아갈 방향 고르기 (좌우 번갈아 점점 크게 꺾어서 뚫린 쪽)
        void PickDetour(Vector3 fwd)
        {
            fwd.y = 0f; fwd = fwd.sqrMagnitude < 1e-6f ? transform.forward : fwd.normalized;
            float side = Random.value < 0.5f ? 1f : -1f;
            foreach (float a in detourAngles)
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? side : -side;
                    Vector3 dd = Quaternion.Euler(0f, a * s, 0f) * fwd;
                    if (!Blocked(dd, ProbeDist)) { detourDir = dd; detourT = Random.Range(0.7f, 1.2f); detourAge = 0f; return; }
                }
            detourDir = -fwd; detourT = 0.8f; detourAge = 0f;
        }

        /// 목표 쪽으로 이동하되, 막히면 옆으로 돌아감. 반환값 = 바라볼 방향
        Vector3 SteerMove(Vector3 want, float speed, float dt, Vector3 face)
        {
            Vector3 flat = new Vector3(want.x, 0f, want.z);
            float step = flat.magnitude;
            Vector3 fwd = step > 1e-5f ? flat / step : transform.forward;
            // 지난 프레임에 실제로 얼마나 갔는지 (장애물에 밀려 제자리면 진행이 거의 0)
            Vector3 moved = transform.position - lastSteerPos; moved.y = 0f;
            bool slow = lastStep > 1e-4f && moved.magnitude < 0.3f * lastStep && moved.magnitude < 1f;
            slowT = slow ? slowT + dt : 0f;
            lastSteerPos = transform.position; lastStep = Mathf.Max(step, detourT > 0f ? speed * dt * 0.8f : 0f);
            if (slowT > 0.25f) { slowT = 0f; PickDetour(detourT > 0f ? -detourDir : fwd); }
            if (detourT > 0f)
            {
                detourT -= dt; detourAge += dt;
                if (detourAge > 0.3f && step > 1e-5f && !Blocked(fwd, ProbeDist)) detourT = 0f; // 원래 길이 뚫리면 복귀
                else
                {
                    Vector3 dm = detourDir * Mathf.Max(step, speed * dt * 0.8f);
                    dm.y = want.y;
                    Vector3 g = BlockMove(dm);
                    transform.position += g;
                    if (new Vector2(g.x, g.z).magnitude < 0.3f * new Vector2(dm.x, dm.z).magnitude) PickDetour(fwd);
                    return detourDir;
                }
            }
            Vector3 got = BlockMove(want);
            transform.position += got;
            if (step > 1e-5f)
            {
                if (new Vector2(got.x, got.z).magnitude < 0.35f * step) { PickDetour(fwd); return detourDir; }
            }
            return face;
        }

        // ---------- 가치 ----------
        public float ValueMult
        {
            get
            {
                return Mathf.Max(B.retryPenaltyFloor, 1f - B.retryPenalty * escapes)
                    * (killedByGun ? 1f - B.gunPenalty : 1f)
                    * (cooked ? 1f + B.cookBonus : 1f); // 토해도 가격은 그대로 (토한 횟수로 깎지 않음)
            }
        }
        float BaseFactor { get { return B.sizeClassMult[(int)data.sizeClass] * B.tierPriceMult[(int)tier]; } }
        /// 0 이상이면 팔 때 이 값 그대로
        [System.NonSerialized] public int priceOverride = -1;
        public int Price
        {
            get
            {
                if (priceOverride >= 0) return priceOverride; // 퀘스트 생물 고정 값 (인어)
                float basePrice = data.habitat == Habitat.Sky
                    ? B.gradePrice[(int)Grade.Epic] * B.ShopMultiplier(GameManager.I.islandLevel)
                    : B.gradePrice[(int)data.grade] * B.sizeClassMult[(int)data.sizeClass] * size; // 크기에 비례 (1배 7000 → 2배 14000)
                return Mathf.RoundToInt(basePrice * ValueMult);
            }
        }
        public float HungerValue { get { return B.gradeHunger[(int)data.grade] * BaseFactor * ValueMult; } }

        // ---------- 잡기 ----------
        /// 마지막으로 펠리컨에게 물린 시각 (안 물렸으면 -999)
        [System.NonSerialized] public float lastBittenTime = -999f;
        public void OnGrabbed(Transform holder)
        {
            if (carrying != null)
            {
                if (InWater(transform.position)) Destroy(carrying.gameObject); // 물에서는 잠수해서 못 찾음
                else carrying.Drop(Vector3.up * 2f);
                carrying = null;
            }
            if (transform.position.y < Sea.Level + 0.2f && InWater(transform.position)) WaterFX.Small(transform.position, Mathf.Clamp(size * VisualScale * 0.9f, 0.5f, 2f)); // 물에서 끌려 나옴
            if (leapT >= 0f && !dead)
            {
                // 공중에서 낚아챔 → 예술 점수 (흔들기 데미지 2배)
                artCatch = true;
                DamagePopup.SpawnText(transform.position + Vector3.up * (0.5f + 0.3f * BodyLen), "ART! x" + artDamageMult.ToString("0.#"), new Color(1f, 0.82f, 0.2f), 1.7f, 1.3f);
            }
            leapT = -1f;
            lastBittenTime = Time.time; // 보스 체력바: 가장 최근에 문 선원
            grabbed = true; grabTimer = 0f; grabDamage = 0f; hopping = false; flopHop = false; // 팔딱 뛰던 중에 물리면 놓였을 때 예전 자리로 이어서 날아가는 것(순간이동) 방지
            // 부리가 닿은 곳(머리·몸통·꼬리)의 몸 겉면을 그대로 물음
            ComputeGrip(holder.position);
            transform.SetParent(holder, true);
            // 부리에 가로로 물림 (문 지점이 부리 끝)
            HoldAtGrip();
            // 보간을 끄지 않으면 물리 보간이 위치를 덮어써서 부리에서 밀려 보임
            var rbg = GetComponent<Rigidbody>();
            if (rbg != null) { rbg.isKinematic = true; rbg.interpolation = RigidbodyInterpolation.None; }
        }

        // 데미지 숫자 (0.25초마다 모아서 표시)
        /// 총에 맞았을 때 데미지 숫자 크기 배율
        public static float gunPopupSize = 1f;

        void FlushPopup()
        {
            if (popupAccum < 0.5f) return;
            var r = GetComponentInChildren<Renderer>();
            Vector3 pos = r != null ? new Vector3(r.bounds.center.x, r.bounds.max.y + 0.2f, r.bounds.center.z) : transform.position + Vector3.up * 0.5f;
            DamagePopup.Spawn(pos, popupAccum);
            popupAccum = 0f;
            popupTimer = 0.25f;
        }

        // 물려 있는 동안 매 프레임 부리 끝에 고정
        void LateUpdate()
        {
            popupTimer -= Time.deltaTime;
            UpdateNameTag();
            UpdateHpBar();
            if (popupTimer <= 0f && popupAccum >= 1f) FlushPopup();
            if (grabbed && !dead && transform.parent != null)
            {
                HoldAtGrip(true);
                // 물려 있는 동안 몸이 움직이는 빠르기 (놓쳤을 때 그 기세로 날아감)
                float hdt = Mathf.Max(Time.deltaTime, 1e-4f);
                Vector3 hv = (transform.position - heldPrevPos) / hdt;
                if (heldPrevOk) heldVel = Vector3.Lerp(heldVel, hv, 0.5f); else heldVel = Vector3.zero;
                heldPrevPos = transform.position; heldPrevOk = true;
            }
            else heldPrevOk = false;
        }

        /// 물린 지점 (몸 로컬 좌표, 몸 겉면 위의 점). z: + = 머리 쪽, - = 꼬리 쪽
        [System.NonSerialized] public Vector3 gripLocal;
        WorldItem gripItem;
        /// 지금 부리에 물려 있음 (살아 있을 때 + 시체일 때)
        public bool Gripped
        {
            get
            {
                if (transform.parent == null) return false;
                if (!dead) return grabbed;
                if (gripItem == null) gripItem = GetComponent<WorldItem>();
                return gripItem != null && gripItem.held && !gripItem.customHold;
            }
        }

        /// 물린 지점이 부리 끝에 오도록 몸을 놓음.
        /// step = true (매 프레임): 몸이 진자처럼 매달려 흔들림 — 부리가 움직이면 몸이 뒤처졌다가 흔들리며 따라옴
        [System.NonSerialized] public bool hangFishLike = false; // 생선처럼 제 무게로 매달리고, 땅에 걸려도 부리에서 안 떨어짐 (지금은 아무도 안 씀)
        [System.NonSerialized] public bool hangNoLift = false; // 인어: 땅에 걸려도 몸을 부리에서 떼어 올리지 않음 (허공을 물지 않게) — 대신 몸을 더 많이 돌려서 땅 위에 눕힘
        [System.NonSerialized] public bool hangGroundBelow = false; // 인어: 물렸을 때 땅 검사에서 머리 위 바위·아치 지붕은 땅으로 안 봄 (그 위로 날아가지 않게)
        [System.NonSerialized] public float hangVisualSmooth = 0f; // >0 이면 물렸을 때 몸 각도·들림을 부드럽게 따라감 (인어: 덜덜 떨지 않게)
        Quaternion hangShownRot; float hangShownLift; bool hangShownInit;
        public void HoldAtGrip(bool step = false)
        {
            var holder = transform.parent;
            if (holder == null) return;
            UpdateGripBone(step);
            Quaternion want = HangRotation(holder, step);
            float lift = hangLift;
            if (hangVisualSmooth > 0f)
            {
                // 문 곳은 부리에 그대로 붙어 있고, 몸 각도만 한 프레임에 확 꺾이지 않고 부드럽게 따라옴
                if (!step || !hangShownInit) { hangShownRot = want; hangShownLift = lift; hangShownInit = true; }
                else
                {
                    float k = 1f - Mathf.Exp(-hangVisualSmooth * Time.deltaTime);
                    hangShownRot = Quaternion.Slerp(hangShownRot, want, k);
                    hangShownLift = Mathf.Max(Mathf.Lerp(hangShownLift, lift, k), lift - 0.25f); // 땅에 크게 박힐 만큼은 바로 올림
                }
                want = hangShownRot; lift = hangShownLift;
            }
            else hangShownInit = false;
            transform.rotation = want;
            if (gripRig == null) gripRig = GetComponentInChildren<CreatureRig>();
            Vector3 def = gripRig != null ? gripRig.GripDeformWorld() : Vector3.zero; // 몸이 늘어진 만큼 되돌림
            transform.position = holder.position - transform.TransformVector(gripLocal) - def + Vector3.up * lift; // 땅에 걸리면 땅 위에 놓임
            if (step) SplashCheck();
        }

        /// 물린 곳이 지금 부리 끝에 오도록 위치만 다시 맞춤 (몸 각도·흔들림 계산은 그대로) — 부리가 늦게 움직인 프레임에 벌어지지 않게
        public void SnapGripToHolder()
        {
            var holder = transform.parent;
            if (holder == null) return;
            if (gripRig == null) gripRig = GetComponentInChildren<CreatureRig>();
            Vector3 def = gripRig != null ? gripRig.GripDeformWorld() : Vector3.zero;
            transform.position = holder.position - transform.TransformVector(gripLocal) - def + Vector3.up * hangLift;
        }

        // ---- 휘두르다 물에 닿으면 물보라 (닿은 크기만큼) ----
        Vector3[] splashPrev; float splashCd;
        [Tooltip("휘두르다 물에 이 속도(m/s) 이상으로 내려치면 물보라")] public float splashMinSpeed = 2f;
        void SplashCheck()
        {
            float dt = Time.deltaTime;
            splashCd -= dt;
            if (dt <= 0f) return;
            if (!bodyBoundsOk || hangProbe == null) CacheBodyBounds();
            if (hangProbe == null || hangProbe.Length == 0) return;
            if (splashPrev == null || splashPrev.Length != hangProbe.Length)
            {
                splashPrev = new Vector3[hangProbe.Length];
                for (int i = 0; i < hangProbe.Length; i++) splashPrev[i] = transform.TransformPoint(hangProbe[i]);
                return;
            }
            float sea = Sea.Level;
            int n = 0; Vector3 sum = Vector3.zero, mn = Vector3.one * float.MaxValue, mx = Vector3.one * float.MinValue; float maxV = 0f;
            for (int i = 0; i < hangProbe.Length; i++)
            {
                Vector3 q = transform.TransformPoint(hangProbe[i]);
                Vector3 pq = splashPrev[i]; splashPrev[i] = q;
                if (!(pq.y > sea && q.y <= sea)) continue; // 위에서 물속으로 들어간 점만
                float v = (pq.y - q.y) / dt;
                if (v < splashMinSpeed) continue;
                var S = Spawner.I;
                if (S != null && S.GroundY(q) > sea - 0.1f) continue; // 물이 아니라 땅
                float t = (pq.y - sea) / Mathf.Max(1e-4f, pq.y - q.y);
                Vector3 hit = Vector3.Lerp(pq, q, t);
                n++; sum += hit; mn = Vector3.Min(mn, hit); mx = Vector3.Max(mx, hit); maxV = Mathf.Max(maxV, v);
            }
            if (n == 0 || splashCd > 0f) return;
            splashCd = 0.2f;
            Vector3 c = sum / n;
            // 물에 닿은 크기: 닿은 점들이 퍼진 너비 (최소는 몸 굵기 정도)
            float sc = transform.TransformVector(Vector3.forward).magnitude;
            float thick = 0f;
            for (int i = 0; i < hangProbe.Length; i++) thick = Mathf.Max(thick, Mathf.Abs(hangProbe[i].x));
            float width = Mathf.Max(new Vector2(mx.x - mn.x, mx.z - mn.z).magnitude, thick * 2f * sc);
            float sp = Mathf.Clamp(maxV / 8f, 0.6f, 1.6f); // 세게 내려칠수록 더 크게
            float w = width * sp;
            if (w < 2.5f) WaterFX.Small(c, w * 1.6f, true); // 작은 물보라 (scale 1 ≈ 총알 물보라), 물 위 동그라미 없이
            else WaterFX.Big(c, w / 3f, true);           // 큰 물기둥 (scale 1 ≈ 지름 3m), 물 위 동그라미 없이
        }
        float hangLift;
        bool hangOnGround; // 물린 몸이 땅에 닿아 끌리는 중
        [Tooltip("물린 시체가 땅에 끌릴 때 마찰 (클수록 빨리 멈춤, 혼자 빙빙 도는 것 방지)")] public float hangGroundFriction = 8f;
        [Tooltip("물린 시체가 부리 둘레를 옆으로 도는 것을 줄이는 정도 (클수록 혼자 빙빙 안 돔)")] public float hangCorpseYawDamp = 5f;
        /// 물려서 땅 때문에 몸을 들어 올린 높이 (인어: 늘어진 꼬리·팔은 이걸 빼고 땅에 얹어서, 몸을 부리에서 떼어 올리지 않게)
        public float HangLiftNow { get { return hangLift; } }
        CreatureRig gripRig;

        [Header("물렸을 때 매달림 (진자)")]
        [Tooltip("흔들림이 줄어드는 정도 (작을수록 오래 흐느적)")] public float hangDamping = 1.2f;
        [Tooltip("아래에서 최대 이 각도(도)까지만 흔들림 (부리 위로 휙 넘어가 빙글빙글 도는 것 방지)")] public float hangMaxAngle = 80f;
        [Tooltip("흔들리는 최대 빠르기 (도/초). 작은 생물이 부리 주위를 미친 듯이 빙빙 도는 것 방지")] public float hangMaxSpin = 540f;
        [Tooltip("몸 앞뒤 방향이 부리 방향을 따라 도는 빠르기")] public float hangTurnSpeed = 4f;
        Vector3 hangPos, hangVel, hangDir; Quaternion hangRot = Quaternion.identity;
        bool hangInit;

        /// 매달린 방향: 문 곳에서 몸 가운데(무게 중심)로 가는 방향이 진자처럼 아래로 늘어지고,
        /// 몸 앞뒤 축은 부리와 직각인 수평 방향을 천천히 따라감 (방향이 갑자기 뒤집히지 않게 가까운 쪽을 고름)
        Quaternion HangRotation(Transform holder, bool step)
        {
            Vector3 anchor = holder.position;
            Vector3 gl = gripLocal - LocalCenter(); // 몸 가운데 → 문 곳 (로컬)
            float r = Mathf.Max(0.02f, transform.TransformVector(gl).magnitude);
            // 부리와 직각인 수평 방향 (몸 앞뒤가 이쪽으로 향함)
            Vector3 Ft = holder.right; Ft.y = 0f;
            if (Ft.sqrMagnitude < 0.04f) { Ft = Vector3.Cross(Vector3.up, holder.forward); Ft.y = 0f; }
            if (!hangInit)
            {
                hangInit = true;
                Vector3 cw = transform.TransformPoint(LocalCenter()), gw = transform.TransformPoint(gripLocal);
                Vector3 d0 = cw - gw; if (d0.sqrMagnitude < 1e-6f) d0 = Vector3.down;
                hangPos = anchor + d0.normalized * r; hangVel = Vector3.zero; hangDir = d0.normalized;
                hangRot = transform.rotation; // 지금 자세에서부터 이어서 (갑자기 휙 돌지 않게)
            }
            float sdt = step ? Mathf.Min(Time.deltaTime, 1f / 30f) : 0f;
            // 큰 생물(문 곳에서 몸 가운데까지 멀수록): 덜 무겁게 — 중력 덜 받고, 부리를 휘두르는 힘이 더 크게 전해져 머리 위로 360도 휘두를 수 있음
            float big = hangFishLike ? 0f : Mathf.Clamp01((r - 0.3f) / 1.2f); // 생선처럼: 몸이 커도 가볍게 휘둘리지 않고 제 무게로 축 처짐
            // 머리·꼬리 쪽을 물었으면 (몸 가운데에서 멀수록) 더 빠르게 휘둘림
            var gbx = GetComponent<BoxCollider>();
            float halfL = gbx != null ? Mathf.Max(0.01f, gbx.size.z * 0.5f) : 1f;
            float endness = Mathf.Clamp01((Mathf.Abs(gl.z) / halfL - 0.3f) / 0.4f);
            float spinLim = Mathf.Lerp(hangMaxSpin, hangBigMaxSpin, big * Mathf.Lerp(0.5f, 1f, endness));
            if (sdt > 0f)
            {
                Vector3 aa = Vector3.zero;
                if (!hangAnchorInit) { hangAnchorInit = true; hangAnchorVel = Vector3.zero; hangAnchorPrev = anchor; hangAnchorWarm = 0; }
                else
                {
                    Vector3 av = (anchor - hangAnchorPrev) / sdt;
                    if (hangAnchorWarm >= 2) aa = Vector3.ClampMagnitude((av - hangAnchorVel) / sdt, 120f); // 처음 몇 프레임은 속도를 모르므로 휘두름 없음
                    hangAnchorVel = av; hangAnchorWarm++;
                }
                hangVel += Physics.gravity * (1f - hangLightGravity * big) * sdt;
                hangVel -= aa * (hangFling * big * (1f + hangEndBoost * endness)) * sdt; // 부리를 휘두른 반대쪽으로 더 크게 휘둘림
                if (dead && hangOnGround) hangVel *= Mathf.Exp(-hangGroundFriction * sdt); // 시체가 땅에 끌리는 중: 모래에 마찰돼서 혼자 빙빙 돌지 않음
                if (dead)
                {
                    // 시체: 부리 둘레를 옆으로 빙빙 도는 힘은 금방 줄어듦 (위아래로 휘두르기·내리치기는 그대로)
                    Vector3 hd0 = hangPos - anchor; hd0.y = 0f;
                    if (hd0.sqrMagnitude > 1e-6f)
                    {
                        Vector3 yawT = Vector3.Cross(Vector3.up, hd0.normalized);
                        float vt = Vector3.Dot(hangVel, yawT);
                        hangVel -= yawT * vt * (1f - Mathf.Exp(-hangCorpseYawDamp * sdt));
                    }
                }
                hangVel *= Mathf.Exp(-hangDamping * sdt);
                hangPos += hangVel * sdt;
            }
            hangAnchorPrev = anchor;
            Vector3 dir = hangPos - anchor;
            if (dir.sqrMagnitude < 1e-8f) dir = Vector3.down;
            dir.Normalize();
            // 한 프레임에 돌 수 있는 각도 제한 (부리가 확 움직여도 몸이 휙 돌지 않고 끌려가듯 따라옴)
            if (sdt > 0f && hangDir.sqrMagnitude > 0.5f) dir = Vector3.RotateTowards(hangDir, dir, spinLim * Mathf.Deg2Rad * sdt, 0f).normalized;
            float ang = Vector3.Angle(Vector3.down, dir);
            if (big < 0.5f && ang > hangMaxAngle) // 작은 생물만 각도 제한 (큰 생물은 360도 휘두름)
            {
                Vector3 d0 = dir;
                dir = Vector3.Slerp(Vector3.down, d0, hangMaxAngle / ang).normalized;
                Vector3 outward = (Vector3.Slerp(Vector3.down, d0, Mathf.Min(1f, (hangMaxAngle + 1f) / ang)) - dir).normalized; // 더 올라가는 방향
                float vo = Vector3.Dot(hangVel, outward);
                if (vo > 0f) hangVel -= outward * vo;
            }
            hangPos = anchor + dir * r;
            hangDir = dir;
            hangVel -= Vector3.Project(hangVel, dir); // 줄 방향 속도는 없앰
            hangVel = Vector3.ClampMagnitude(hangVel, r * spinLim * Mathf.Deg2Rad);
            // 문 곳 방향(a1)이 위(-dir)를 향하도록 지난 자세에서 가장 짧게만 돌림 → 매 프레임 이어져서 절대 휙 뒤집히지 않음
            Vector3 a1 = gl.sqrMagnitude > 1e-8f ? gl.normalized : Vector3.up;
            Vector3 b1 = -dir;
            hangRot = Quaternion.FromToRotation(hangRot * a1, b1) * hangRot;
            // 몸 앞뒤 축은 부리와 직각인 방향을 천천히 따라감 (위아래 축 b1 으로만 비틂, 가까운 쪽으로)
            if (sdt > 0f && Ft.sqrMagnitude > 1e-4f)
            {
                Vector3 c2 = hangRot * Vector3.forward; c2 -= b1 * Vector3.Dot(c2, b1);
                Vector3 t2 = Ft.normalized; t2 -= b1 * Vector3.Dot(t2, b1);
                if (c2.sqrMagnitude > 0.04f && t2.sqrMagnitude > 0.04f)
                {
                    if (Vector3.Dot(c2, t2) < 0f) t2 = -t2;
                    float tw = Vector3.SignedAngle(c2, t2, b1) * (1f - Mathf.Exp(-hangTurnSpeed * sdt));
                    hangRot = Quaternion.AngleAxis(tw, b1) * hangRot;
                }
            }
            KeepHangAboveGround(anchor, r);
            return hangRot;
        }

        Vector3 hangAnchorPrev, hangAnchorVel; bool hangAnchorInit; int hangAnchorWarm;
        [Tooltip("큰 생물을 휘두를 때 부리 힘이 더 크게 전해지는 정도")] public float hangFling = 4f;
        [Tooltip("머리·꼬리를 물었을 때 휘두르는 힘 추가 배율")] public float hangEndBoost = 1f;
        [Tooltip("큰 생물을 머리·꼬리로 휘두를 때 최대 빠르기 (도/초)")] public float hangBigMaxSpin = 1440f;
        [Tooltip("큰 생물이 덜 무겁게 느껴지도록 중력을 줄이는 비율 (0~1)")] public float hangLightGravity = 0.6f;

        // 땅 파고들기 검사용 몸 겉면 점들 (몸 로컬): 여러 방향으로 가장 튀어나온 실제 정점 (지느러미 끝 등)
        Vector3[] hangProbe; bool bodyBoundsOk;
        static Mesh probeBake;

        // 뼈로 움직이는 모델(인어 등): 물려 있는 동안에도 꼬리·팔이 움직이므로 매 프레임 지금 모양에서 검사점을 다시 읽음
        SkinnedMeshRenderer skinProbeSmr; int[] skinProbeIdx; int skinProbeBase; // hangProbe 에서 뼈 모델 점이 시작하는 위치
        static readonly Dictionary<Mesh, int[]> skinProbeCache = new Dictionary<Mesh, int[]>();
        static readonly List<Vector3> skinProbeVerts = new List<Vector3>();

        /// 메쉬 정점 중 고르게 퍼진 n 개 (가장 낮은 점부터 차례로 가장 먼 점) — 메쉬마다 한 번만 계산
        static int[] SpreadIndices(Mesh key, List<Vector3> v, int n)
        {
            int[] idx;
            if (skinProbeCache.TryGetValue(key, out idx) && idx != null) return idx;
            int cnt = v.Count; if (cnt == 0) return new int[0];
            int k = Mathf.Min(n, cnt);
            idx = new int[k];
            var dist = new float[cnt];
            for (int i = 0; i < cnt; i++) dist[i] = float.MaxValue;
            int cur = 0; for (int i = 1; i < cnt; i++) if (v[i].y < v[cur].y) cur = i;
            for (int j = 0; j < k; j++)
            {
                idx[j] = cur;
                Vector3 c = v[cur]; int far = 0; float best = -1f;
                for (int i = 0; i < cnt; i++)
                {
                    float d = (v[i] - c).sqrMagnitude;
                    if (d < dist[i]) dist[i] = d;
                    if (dist[i] > best) { best = dist[i]; far = i; }
                }
                cur = far;
            }
            skinProbeCache[key] = idx;
            return idx;
        }

        /// 뼈 모델 검사점을 지금 자세 그대로 다시 계산 (몸 로컬)
        [System.NonSerialized] public bool hangSkinProbesOnly = false; // 인어: 땅 검사에 뼈 모델의 지금 모양 점만 씀
        [System.NonSerialized] public System.Func<Vector3, bool> hangProbeIgnore; // 인어: 이 점(월드)은 땅 검사에서 뺌 — 늘어진 팔·꼬리는 스스로 땅 위에 얹힘
        bool[] hangProbeSkip;
        void RefreshSkinProbes()
        {
            if (skinProbeSmr == null || skinProbeIdx == null || hangProbe == null) return;
            if (probeBake == null) probeBake = new Mesh();
            skinProbeSmr.BakeMesh(probeBake, true);
            probeBake.GetVertices(skinProbeVerts);
            Matrix4x4 M = transform.worldToLocalMatrix * skinProbeSmr.transform.localToWorldMatrix;
            for (int j = 0; j < skinProbeIdx.Length; j++)
            {
                int i = skinProbeIdx[j], at = skinProbeBase + j;
                if (i < skinProbeVerts.Count && at < hangProbe.Length) hangProbe[at] = M.MultiplyPoint3x4(skinProbeVerts[i]);
            }
        }
        void CacheBodyBounds()
        {
            bodyBoundsOk = true;
            var dirs = new List<Vector3>();
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                    if (x != 0 || y != 0 || z != 0) dirs.Add(new Vector3(x, y, z).normalized);
            // 앞뒤로 길쭉한 몸: 길이 방향 중간 지점들의 아래·위·옆도 따로 (몸통 배 쪽)
            var best = new Vector3[dirs.Count]; var bestD = new float[dirs.Count];
            for (int i = 0; i < bestD.Length; i++) bestD[i] = float.MinValue;
            var pts = new List<Vector3>();
            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null || r.name == "바탕" || r.name == "체력") continue;
                var mf = r.GetComponent<MeshFilter>(); var smr = r as SkinnedMeshRenderer;
                Vector3[] V; Matrix4x4 M;
                if (smr != null)
                {
                    // 뼈로 움직이는 모델(인어·펠리컨 등): 지금 자세 그대로 구운 모양으로 검사
                    // (원본 메쉬를 못 읽거나 뼈 크기가 달라도 실제 몸 크기와 같음)
                    if (smr.sharedMesh == null) continue;
                    if (probeBake == null) probeBake = new Mesh();
                    smr.BakeMesh(probeBake, true);
                    V = probeBake.vertices;
                    M = toLocal * smr.transform.localToWorldMatrix;
                }
                else
                {
                    Mesh m = mf != null ? mf.sharedMesh : null;
                    if (m == null || !m.isReadable) continue;
                    GripMesh gm;
                    if (!gripMeshes.TryGetValue(m, out gm)) { gm.v = m.vertices; gm.t = m.triangles; gripMeshes[m] = gm; }
                    M = toLocal * r.transform.localToWorldMatrix;
                    V = gm.v;
                }
                if (V == null || V.Length == 0) continue;
                int stride = Mathf.Max(1, V.Length / 6000);
                for (int k = 0; k < V.Length; k += stride)
                {
                    Vector3 p = M.MultiplyPoint3x4(V[k]); any = true; pts.Add(p);
                    for (int i = 0; i < dirs.Count; i++) { float d = Vector3.Dot(p, dirs[i]); if (d > bestD[i]) { bestD[i] = d; best[i] = p; } }
                }
            }
            if (!any)
            {
                var box = GetComponent<BoxCollider>();
                if (box == null) { hangProbe = new Vector3[0]; return; }
                for (int i = 0; i < dirs.Count; i++) best[i] = box.center + Vector3.Scale(box.size * 0.5f, dirs[i]);
            }
            // 길이 방향 6토막마다 위·아래·양옆 끝 점도 추가 (긴 몸의 배·등)
            var list = new List<Vector3>(best);
            if (any)
            {
                float z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var p in pts) { if (p.z < z0) z0 = p.z; if (p.z > z1) z1 = p.z; }
                const int NB = 6;
                var mnY = new Vector3[NB]; var mxY = new Vector3[NB]; var mnX = new Vector3[NB]; var mxX = new Vector3[NB]; var has = new bool[NB];
                foreach (var p in pts)
                {
                    int b = Mathf.Clamp((int)((p.z - z0) / Mathf.Max(1e-4f, z1 - z0) * NB), 0, NB - 1);
                    if (!has[b]) { has[b] = true; mnY[b] = mxY[b] = mnX[b] = mxX[b] = p; continue; }
                    if (p.y < mnY[b].y) mnY[b] = p; if (p.y > mxY[b].y) mxY[b] = p;
                    if (p.x < mnX[b].x) mnX[b] = p; if (p.x > mxX[b].x) mxX[b] = p;
                }
                for (int b = 0; b < NB; b++) if (has[b]) { list.Add(mnY[b]); list.Add(mxY[b]); list.Add(mnX[b]); list.Add(mxX[b]); }
            }
            // 뼈 모델: 고르게 퍼진 점들을 따로 붙여 두고, 물려 있는 동안 매 프레임 지금 모양으로 갱신
            skinProbeSmr = null; skinProbeIdx = null;
            if (any)
            {
                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (r == null || !r.enabled || r.sharedMesh == null) continue;
                    if (probeBake == null) probeBake = new Mesh();
                    r.BakeMesh(probeBake, true);
                    probeBake.GetVertices(skinProbeVerts);
                    skinProbeIdx = SpreadIndices(r.sharedMesh, skinProbeVerts, 120);
                    skinProbeSmr = r;
                    skinProbeBase = list.Count;
                    for (int j = 0; j < skinProbeIdx.Length; j++) list.Add(Vector3.zero);
                    break; // 몸 모델은 하나
                }
            }
            if (hangSkinProbesOnly && skinProbeSmr != null && skinProbeIdx != null && skinProbeIdx.Length > 0)
            {
                // 인어: 물린 순간 자세로 굳은 끝 점들은 빼고, 매 프레임 지금 모양으로 갱신되는 몸 점만 씀
                list = list.GetRange(skinProbeBase, skinProbeIdx.Length);
                skinProbeBase = 0;
            }
            hangProbe = list.ToArray();
            if (skinProbeSmr != null) RefreshSkinProbes();
            hangProbeSkip = null;
            if (hangProbeIgnore != null)
            {
                hangProbeSkip = new bool[hangProbe.Length];
                for (int i = 0; i < hangProbe.Length; i++) hangProbeSkip[i] = hangProbeIgnore(transform.TransformPoint(hangProbe[i]));
            }
            // 피가 나올 몸 겉면 점들 (골고루 128개)
            if (pts.Count > 0)
            {
                int m = Mathf.Min(128, pts.Count);
                bodySurf = new Vector3[m];
                for (int i = 0; i < m; i++) bodySurf[i] = pts[(int)((long)i * pts.Count / m)];
            }
            else bodySurf = null;
        }

        /// 매달린 몸이 땅속으로 파고들면 부리를 중심으로 몸을 돌려 땅 위로 올림 (물속은 상관없음)
        void KeepHangAboveGround(Vector3 anchor, float r)
        {
            var S = Spawner.I; if (S == null) return;
            if (!bodyBoundsOk || hangProbe == null) CacheBodyBounds();
            else if (skinProbeSmr != null) RefreshSkinProbes(); // 꼬리·팔이 움직인 지금 모양으로
            float sc = transform.TransformVector(Vector3.forward).magnitude; // 몸 크기 배율 (고르게 커짐)
            float anchorGround = S.GroundBelow(anchor, anchor.y + 0.3f); // 머리 위·벽 꼭대기는 땅으로 안 봄 (벽 앞에서 물린 몸이 벽 위로 올라가지 않게)
            if (anchorGround > -50f && anchor.y < anchorGround) { hangLift = 0f; return; } // 부리 자체가 땅속이면 어쩔 수 없음
            hangLift = 0f;
            bool noLift = hangFishLike || hangNoLift;
            int maxIt = noLift ? 24 : 8; // 인어: 부리에서 안 떼는 대신 몸을 충분히 돌려서 땅 위에 눕힘
            for (int it = 0; it <= maxIt; it++)
            {
                float worst = 0f; Vector3 wq = Vector3.zero;
                for (int i = 0; i < hangProbe.Length; i++)
                {
                    if (hangProbeSkip != null && i < hangProbeSkip.Length && hangProbeSkip[i]) continue;
                    Vector3 q = anchor + hangRot * ((hangProbe[i] - gripLocal) * sc);
                    float gy = S.GroundBelow(q, q.y + 1.5f); // 그 점 조금 위에서 내려다본 땅만 (벽 꼭대기·바위 지붕은 땅으로 안 봄)
                    if (gy < -50f) continue; // 바다
                    float pen = gy + 0.03f - q.y;
                    if (pen > worst) { worst = pen; wq = q; }
                }
                if (it == 0) hangOnGround = worst > 0f; // 몸이 땅에 닿아 끌리는 중
                if (worst <= 0f) break;
                // 몸을 돌려도 안 되면 (몸이 부리 높이보다 두꺼움): 몸을 땅 위로 올려 놓음 → 부리가 그만큼만 몸에 살짝 파묻힘
                if (it == maxIt) { hangLift = noLift ? 0f : worst; break; } // 생선처럼·인어: 부리에서 떼어 올리지 않음
                Vector3 v = wq - anchor;
                if (v.sqrMagnitude < 1e-6f) break;
                Vector3 up = v + Vector3.up * (worst + 0.02f);
                up = up.normalized * v.magnitude;
                if (v.y < -0.85f * v.magnitude)
                {
                    // 부리 바로 밑으로 늘어진 끝이 땅에 닿음 → 위로만 밀면 세워진 채 들려 올라가므로, 옆으로 눕힘 (몸이 땅에 눕듯)
                    Vector3 H = new Vector3(hangDir.x, 0f, hangDir.z);
                    if (H.sqrMagnitude < 1e-3f) { H = hangRot * Vector3.forward; H.y = 0f; }
                    if (H.sqrMagnitude < 1e-3f) H = Vector3.forward;
                    float step = Mathf.Asin(Mathf.Clamp01((worst + 0.02f) / v.magnitude)) + 0.05f;
                    up = Vector3.RotateTowards(v, H.normalized * v.magnitude, step, 0f);
                }
                Quaternion lift = Quaternion.FromToRotation(v, up);
                if (dead)
                {
                    // 시체: 땅에 밀려 올라갈 때 몸 방향의 위아래로만 세움 (옆 지느러미 등이 밀려서 몸이 옆으로 조금씩 돌다 빙빙 도는 것 방지)
                    Vector3 hh = new Vector3(hangDir.x, 0f, hangDir.z);
                    if (hh.sqrMagnitude > 1e-4f)
                    {
                        Vector3 A = Vector3.Cross(hh.normalized, Vector3.up);
                        Vector3 vp = v - A * Vector3.Dot(v, A);
                        float rp = vp.magnitude;
                        if (rp > 1e-3f)
                        {
                            float ang = (Mathf.Asin(Mathf.Clamp01((worst + 0.02f) / rp)) + 0.01f) * Mathf.Rad2Deg;
                            Quaternion qa = Quaternion.AngleAxis(ang, A), qb = Quaternion.AngleAxis(-ang, A);
                            lift = (qa * v).y >= (qb * v).y ? qa : qb;
                        }
                    }
                }
                Vector3 nd = (lift * hangDir).normalized;
                // 몸이 부리 위로 넘어가 뒤집히면서까지 피하지는 않음 → 그땐 땅 위에 올려 놓음
                if (nd.y > (noLift ? 0.5f : 0.2f)) { hangLift = noLift ? 0f : worst; break; }
                hangRot = lift * hangRot;
                hangDir = nd; hangPos = anchor + nd * r;
                if (hangVel.y < 0f) hangVel.y = 0f; // 땅에 부딪히면 아래로 가던 힘은 없어짐
                hangVel *= 0.7f;
            }
        }

        struct GripMesh { public Vector3[] v; public int[] t; }
        static readonly Dictionary<Mesh, GripMesh> gripMeshes = new Dictionary<Mesh, GripMesh>();

        /// 부리 끝(tip)에서 가장 가까운 몸 겉면의 점을 찾아 물린 지점으로 정함.
        /// 너무 멀면(인벤토리에서 꺼낼 때 등) 등 한가운데를 묾
        public void ComputeGrip(Vector3 tip)
        {
            Vector3 lp = transform.InverseTransformPoint(tip);
            Vector3 best; float bd;
            bool ok = NearestSurface(lp, out best, out bd);
            float far = Mathf.Max(1f, data != null ? 0.5f * BodyLen : 1f);
            if (!ok || bd > far * far)
            {
                Vector3 c = LocalCenter();
                ok = NearestSurface(c + Vector3.up * 1000f, out best, out bd);
                if (!ok) best = c;
            }
            gripLocal = best;
            bodyBoundsOk = false; hangAnchorInit = false;
            hangInit = false; // 새로 물면 지금 자세에서부터 흔들리며 늘어짐
            gripBone = null; gripBlend = 1f;
            if (gripEndPicker != null && !dead) gripEndPicker(tip); // 인어: 머리·꼬리 중 가까운 쪽 겉면을 물도록 바꿈
        }

        /// 물린 곳을 정해 주는 함수 (인어: 머리나 꼬리 끝만). 부리 끝(월드)을 받아서 SetGripBone 을 부름
        [System.NonSerialized] public System.Action<Vector3> gripEndPicker;
        [System.NonSerialized] public float gripBlendTime = 0.2f; // 처음 문 곳 → 머리·꼬리로 끌려오는 시간
        Transform gripBone; Vector3 gripBoneOff, gripFrom; float gripBlend = 1f;
        /// 물린 곳을 뼈(bone)에 붙은 몸 겉면 점(off: 뼈 로컬)으로 바꿈. 처음 문 곳에서 부드럽게 끌려옴
        public void SetGripBone(Transform bone, Vector3 off)
        {
            gripBone = bone; gripBoneOff = off; gripFrom = gripLocal; gripBlend = 0f;
        }
        /// 뼈에 붙은 물린 곳을 지금 자세에 맞게 갱신
        void UpdateGripBone(bool step)
        {
            if (gripBone == null) return;
            Vector3 tgt = transform.InverseTransformPoint(gripBone.TransformPoint(gripBoneOff));
            if (gripBlend < 1f)
            {
                if (step) gripBlend = Mathf.Min(1f, gripBlend + Time.deltaTime / Mathf.Max(0.01f, gripBlendTime));
                gripLocal = Vector3.Lerp(gripFrom, tgt, Mathf.SmoothStep(0f, 1f, gripBlend));
            }
            else gripLocal = tgt;
        }

        Vector3 LocalCenter()
        {
            var box = GetComponent<BoxCollider>();
            return box != null ? box.center : Vector3.zero;
        }

        /// 몸 모델(겉면)에서 lp(몸 로컬)에 가장 가까운 점. 모델을 못 읽으면 충돌 상자 겉면
        bool NearestSurface(Vector3 lp, out Vector3 best, out float bestSq)
        {
            best = Vector3.zero; bestSq = float.MaxValue;
            bool any = false;
            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.GetComponent<TextMesh>() != null || r.name == "바탕" || r.name == "체력") continue; // 이름표·체력바
                Mesh m = null;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) m = smr.sharedMesh;
                else { var mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
                if (m == null || !m.isReadable) continue;
                GripMesh gm;
                if (!gripMeshes.TryGetValue(m, out gm)) { gm.v = m.vertices; gm.t = m.triangles; gripMeshes[m] = gm; }
                if (gm.v == null || gm.t == null || gm.t.Length < 3) continue;
                Matrix4x4 M = toLocal * r.transform.localToWorldMatrix;
                Matrix4x4 Mi = M.inverse;
                // 모델 공간에서 찾고 (늘림·줄임 때문에 대략) 몸 로컬로 바꿔서 비교
                Vector3 q = Mi.MultiplyPoint3x4(lp);
                var V = gm.v; var T = gm.t;
                Vector3 mb = Vector3.zero; float mbd = float.MaxValue;
                for (int i = 0; i + 2 < T.Length; i += 3)
                {
                    Vector3 p = ClosestOnTri(q, V[T[i]], V[T[i + 1]], V[T[i + 2]]);
                    Vector3 wp = M.MultiplyPoint3x4(p);
                    float d = (wp - lp).sqrMagnitude;
                    if (d < mbd) { mbd = d; mb = wp; }
                }
                if (mbd < bestSq) { bestSq = mbd; best = mb; any = true; }
            }
            if (any) return true;
            var box = GetComponent<BoxCollider>();
            if (box == null) return false;
            Vector3 h = box.size * 0.5f, c = box.center, d0 = lp - c;
            Vector3 cl = new Vector3(Mathf.Clamp(d0.x, -h.x, h.x), Mathf.Clamp(d0.y, -h.y, h.y), Mathf.Clamp(d0.z, -h.z, h.z));
            if (cl == d0)
            {
                // 상자 안: 가장 가까운 면으로
                float ex = h.x - Mathf.Abs(d0.x), ey = h.y - Mathf.Abs(d0.y), ez = h.z - Mathf.Abs(d0.z);
                if (ex <= ey && ex <= ez) cl.x = Mathf.Sign(d0.x) * h.x;
                else if (ey <= ez) cl.y = Mathf.Sign(d0.y) * h.y;
                else cl.z = Mathf.Sign(d0.z) * h.z;
            }
            best = c + cl; bestSq = (best - lp).sqrMagnitude;
            return true;
        }

        static Vector3 ClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float den = 1f / (va + vb + vc);
            return a + ab * (vb * den) + ac * (vc * den);
        }

        public void Release(bool countEscape)
        {
            grabbed = false; artCatch = false; gripBone = null;
            pendingAirFall = !dead; airFallVel = Vector3.ClampMagnitude(heldVel, 14f); // 공중에서 놓치면 다음 프레임부터 중력으로 떨어짐
            if (data != null && data.aggressive && brain == null)
            {
                // 공격하는 생물: 놓여도(빠져나가도) 도망가지 않고 근처에 머물며 계속 공격
                transform.SetParent(null, true);
                flopHop = false; flopRest = Mathf.Max(flopRest, 0.15f);
                var rba = GetComponent<Rigidbody>(); if (rba != null) rba.interpolation = RigidbodyInterpolation.None;
                transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
                fleeTimer = 0f; escapeTimer = 0f;
                biteCd = Mathf.Max(biteCd, 1.2f); // 잠깐 숨 돌리고 다시 공격
                if (countEscape) GameManager.I.Toast(data.displayName + "이(가) 빠져나와 다시 덤벼든다!");
                return;
            }
            transform.SetParent(null, true);
            flopHop = false; flopRest = Mathf.Max(flopRest, 0.15f); // 놓인 그 자리에서 새로 파닥 시작
            var rbr = GetComponent<Rigidbody>();
            if (rbr != null) rbr.interpolation = RigidbodyInterpolation.None; // 스크립트로 움직이는 몸이라 보간을 켜면 물리 위치로 되돌려져 덜덜 떨리거나 튐
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            fleeTimer = 3f;
            if (!countEscape) return;
            escapes++;
            StartEscape();
            // 여러 번 놓쳐도 다시 잡을 수 있음 (도주 시간이 끝나면 그때 놓침)
            GameManager.I.Toast(data.displayName + "이(가) 도망간다! 놓치기 전에 다시 잡으세요");
        }

        public void Damage(float amount, bool byGun, bool showPopup = true)
        {
            if (dead) return;
            if (brain != null && brain.Invulnerable) return; // 퀘스트를 수락한 인어 등은 물어도 안 다침
            if (byGun && brain != null && brain.IsBoss) amount *= bossGunDamageMult; // 보스(퀘스트 생물)는 총에 거의 안 다침
            // 다치면 피가 터짐 (네모 피 조각). 한 번에 많이 다칠수록 많이, 물고 흔들 때처럼 조금씩 다치면 조금씩 계속
            if (amount > 0f && (brain == null || !brain.NoBlood)) // 해골 등은 피 안 남
            {
                float frac = amount / Mathf.Max(1f, maxHp);
                BloodBurst(frac * 140f + (frac > 0.04f ? 12f : 0f));
                // 육지에서 다치면 그 자리 땅에 핏자국 (너무 자주 생기지 않게 0.6초에 한 번)
                // 큰 생물일수록 핏자국이 크고, 몸 길이를 따라 여러 곳에 묻음
                if (Time.time - lastStainTime > 0.6f && transform.position.y > Sea.Level - 0.2f)
                {
                    float sL = data != null ? BodyLen : 1f;
                    float sk = Mathf.Clamp(sL / 1.2f, 1f, 8f); // 고등어(약 1.2m) = 1
                    float st = Mathf.Min((0.9f + Mathf.Min(1.2f, frac * 6f)) * Mathf.Pow(sk, 0.7f), Mathf.Max(2.1f, sL));
                    int sn = Mathf.Clamp(Mathf.RoundToInt(sk * 0.7f), 1, 4);
                    bool any = false;
                    for (int i = 0; i < sn; i++)
                        if (BloodDecal.SpawnOnLand(i == 0 ? transform.position : BloodSpot(false), i == 0 ? st : st * Random.Range(0.45f, 0.7f))) any = true;
                    if (any) lastStainTime = Time.time;
                }
            }
            if (showPopup)
            {
                if (byGun)
                {
                    // 총: 맞을 때마다 바로 크게 (멀리서 쏴도 보이게)
                    var r = GetComponentInChildren<Renderer>();
                    Vector3 pos = r != null ? new Vector3(r.bounds.center.x, r.bounds.max.y + 0.3f, r.bounds.center.z) : transform.position + Vector3.up * 0.6f;
                    DamagePopup.Spawn(pos, amount, DamagePopup.color, gunPopupSize);
                }
                else popupAccum += amount;
            }
            if (brain != null && !brain.AllowDeath && hp - amount <= 1f) { hp = 1f; FlushPopup(); brain.OnFaint(); return; } // 죽지 않고 기절
            hp -= amount;
            grabDamage += amount;
            if (hp <= 0f)
            {
                FlushPopup(); killedByGun |= byGun;
                if (brain != null && brain.CustomDeath)
                {
                    // 시체 없이 brain 이 직접 처리 (해골: 뼈가 무너지는 모션 → 사라짐)
                    dead = true; Alive.Remove(this);
                    brain.OnKilled();
                    return;
                }
                MakeCorpse(true);
                if (dead && brain != null && brain.ExplodeOnDeath) BodyBurst.Explode(this); // 보스: 몸이 터지고 시체값은 바로 지갑으로
                return;
            }
            if (brain != null) brain.OnDamaged(amount);
            if (byGun && !grabbed) fleeTimer = Mathf.Max(fleeTimer, 6f); // 총에 맞고 한 방에 안 죽으면 펠리컨 반대쪽으로 도망
            if (data.habitat == Habitat.Sky && grabbed && grabDamage >= B.eagleFleeDamage * GameBalance.NumberScale)
            {
                // 독수리: 일정 데미지마다 도망칠지 확률로 정함 (안 도망치면 계속 물려 있음)
                if (Random.value < B.eagleFleeChance) { Release(false); fleeTimer = 6f; }
                else grabDamage = 0f;
            }
        }

        /// 피가 몸 위치·크기에 맞게 터짐: 큰 생물일수록 피 조각이 크고 많고 멀리 튀며, 몸 여러 곳(물고 있으면 문 곳 먼저)에서 나옴
        void BloodBurst(float amount)
        {
            if (amount <= 0f) return;
            float L = data != null ? BodyLen : 1f;
            float k = Mathf.Clamp(L / 1.2f, 1f, 8f);          // 고등어(약 1.2m) = 1
            float sizeK = Mathf.Pow(k, 0.6f);
            amount *= Mathf.Sqrt(k);
            int spots = Mathf.Clamp(Mathf.RoundToInt(k * 0.8f), 1, 5);
            for (int i = 0; i < spots; i++) BloodDecal.Squirt(BloodSpot(i == 0), amount / spots, sizeK);
        }

        /// 피가 나올 자리: 몸 겉면의 한 점 (물고 있으면 첫 번째는 문 곳)
        Vector3 BloodSpot(bool first)
        {
            if (!bodyBoundsOk || hangProbe == null) CacheBodyBounds();
            if (gripRig == null) gripRig = GetComponentInChildren<CreatureRig>();
            Vector3 w;
            if (first && Gripped) w = transform.TransformPoint(gripLocal);
            else if (bodySurf != null && bodySurf.Length > 0) w = transform.TransformPoint(bodySurf[Random.Range(0, bodySurf.Length)]);
            else return transform.position + Vector3.up * 0.2f;
            return gripRig != null ? gripRig.DeformedWorld(w) : w; // 물려서 휜 몸에 맞게
        }
        Vector3[] bodySurf;

        Vector3 knockVel;
        /// 보스(퀘스트 생물)에게 총이 주는 데미지 배율
        public static float bossGunDamageMult = 0.12f;
        float lastStainTime = -10f;

        /// 총에 맞아 날아감: 살아 있으면 총알 방향으로 확 밀려나고, 죽었으면 시체가 물리로 날아감 (큰 생물일수록 덜 날아감)
        public void Knockback(Vector3 v)
        {
            if (brain != null && brain.Invulnerable) return; // 퀘스트를 수락한 인어 등은 맞아도 안 밀림
            float fo = FootOffset; // halfLen 계산 보장
            float heavy = Mathf.Max(1f, halfLen * 2f); // 몸길이 1m 넘으면 그만큼 덜 날아감
            v /= heavy;
            if (dead)
            {
                var rb = GetComponent<Rigidbody>();
                var w = GetComponent<WorldItem>();
                if (rb != null && !rb.isKinematic && (w == null || w.OnGround))
                {
                    rb.linearVelocity += v + Vector3.up * (v.magnitude * 0.5f);
                    rb.angularVelocity += Random.onUnitSphere * (v.magnitude * 1.5f);
                }
                return;
            }
            if (grabbed) return;
            knockVel += new Vector3(v.x, 0f, v.z);
        }

        public void MakeCorpse(bool register) { MakeCorpse(register, false); }

        /// keepPose = 지금 자세 그대로 시체로 (뒤집거나 눕히지 않음)
        public void MakeCorpse(bool register, bool keepPose)
        {
            if (dead) return;
            dead = true;
            Alive.Remove(this);
            if (carrying != null) { carrying.Drop(Vector3.up); carrying = null; }
            var col = GetComponent<BoxCollider>();
            if (col != null) col.isTrigger = false;
            // 물고기·장어·고래 시체: 충돌 상자를 옆으로 얇게 → 지느러미로 서 있을 수 없고 옆으로 눕는 게 유일하게 안정된 자세
            bool fishSide = data != null && (data.rig == RigGroup.StandardFish || data.rig == RigGroup.Eel || data.rig == RigGroup.Whale);
            if (col != null && fishSide) { var sz = col.size; sz.x = Mathf.Min(sz.x, sz.y * 0.44f); col.size = sz; }
            var rb = GetComponent<Rigidbody>();
            var w = gameObject.AddComponent<WorldItem>();
            w.kind = ItemKind.Corpse;
            w.creature = this;
            if (fishSide && GetComponent<CorpseLieDown>() == null) gameObject.AddComponent<CorpseLieDown>(); // 멈췄는데 서 있으면 옆으로 눕힘
            if (grabbed && transform.parent != null) w.Attach(transform.parent);
            else
            {
                rb.isKinematic = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate; // 시체는 물리로 움직이니 보간 켬
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                // 키가 큰(서 있는) 생물은 옆으로 쓰러지고, 나머지는 배를 뒤집음
                float fo = FootOffset;
                bool tall = fo + bodyTop > 2.2f * halfLen;
                // 물고기는 진짜 죽은 생선처럼 옆으로 눕힘 (배 뒤집어 세우면 지느러미로 서 있게 됨)
                if (!keepPose) transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, fishSide ? (Random.value < 0.5f ? 90f : -90f) : tall ? 90f : 180f);
            }
            if (register && !questNPC) GameManager.I.RegisterCatch(this);
            if (brain != null) brain.OnKilled();
        }

        /// 기절한 퀘스트 생물(왕자)을 들고 다닐 수 있는 물건으로 (먹을 수는 없음)
        public WorldItem MakeCarryable(ItemKind kind)
        {
            if (dead) return GetComponent<WorldItem>();
            dead = true;
            Alive.Remove(this);
            var col = GetComponent<BoxCollider>();
            if (col != null) col.isTrigger = false;
            var rb = GetComponent<Rigidbody>();
            var w = gameObject.AddComponent<WorldItem>();
            w.kind = kind;
            w.creature = this;
            if (grabbed && transform.parent != null) w.Attach(transform.parent);
            else
            {
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 90f);
            }
            return w;
        }

        // ---------- AI ----------
        void Update()
        {
            if (dead || data == null) return;
            float dt = Time.deltaTime;
            if (grabbed)
            {
                if (data.habitat != Habitat.Sky)
                {
                    grabTimer += dt;
                    if (grabTimer >= B.holdTime) Release(true);
                    else if (grabTimer > B.struggleGrace && Random.value < StruggleRate * dt)
                    {
                        GameManager.I.Toast(data.displayName + "이(가) 몸부림쳐서 빠져나갔다!");
                        Release(true);
                    }
                }
                return;
            }
            // 공중에서 놓침 → 중력으로 떨어져 물에 풍덩 (느리게 둥둥 내려가지 않게)
            if (pendingAirFall) { pendingAirFall = false; TryStartAirFall(); }
            if (airFall) { AirFallStep(dt); return; }
            // 총에 맞아 밀려나는 중
            if (knockVel.sqrMagnitude > 0.01f) { transform.position += knockVel * dt; knockVel *= Mathf.Exp(-4f * dt); }
            biteCd -= dt; fleeTimer -= dt;
            if (brain != null)
            {
                brain.Tick(dt);
                if (!dead && data.habitat != Habitat.Sky) { if (!Flopping && !brainOwnsHeight) KeepAboveGround(dt); PushOutOfObstacles(); } // 파닥이는 중엔 파닥 코드가 높이를 맞춤
                return;
            }
            if (leapT >= 0f) { LeapStep(dt); return; } // 물 위로 점프 중
            if (vanish) { Vanish(dt); return; }
            if (gone) { Leave(dt); if (data.habitat != Habitat.Sky) { if (UpdateSwim()) KeepSwimming(dt); else KeepAboveGround(dt); } return; }
            // 물 생물이 땅 위에 있으면 바로 물로 순간이동하지 않고 그 자리에서 파닥파닥 (다시 잡을 수 있음)
            if (leapStranded && StrandedOnLand() && !flopHop) { StrandedReturn(dt); return; }
            if (leapStranded && !StrandedOnLand()) leapStranded = false;
            if (flopHop || StrandedOnLand()) { FlopAI(dt); Vector3 afterFlop = transform.position; PushOutOfObstacles(); ClampFlopPush(afterFlop, dt); return; }
            switch (data.habitat)
            {
                case Habitat.Land: LandAI(dt); break;
                case Habitat.Sky: SkyAI(dt); break;
                default: WaterAI(dt); break;
            }
            if (data.habitat != Habitat.Sky) { if (UpdateSwim()) KeepSwimming(dt); else KeepAboveGround(dt); PushOutOfObstacles(); }
            if (data.showFin && data.habitat == Habitat.Water && InWater(transform.position))
            {
                // 상어: 먼 바다에서도 지느러미가 물 위로 보이는 높이로 (바닥 높이 맞추기가 안 되는 곳 포함)
                Vector3 q = transform.position; q.y = Mathf.MoveTowards(q.y, FinY, 2f * dt); transform.position = q;
            }
        }

        // ---------- 공중에서 놓쳤을 때 떨어지기 ----------
        Vector3 heldVel, heldPrevPos; bool heldPrevOk;
        bool pendingAirFall, airFall, airInWater;
        /// 놓쳐서 공중에서 떨어지는 중 (아직 땅에 안 닿음)
        public bool AirFalling { get { return pendingAirFall || airFall; } }
        /// 발이 땅에 닿는 높이보다 몸이 얼마나 떠 있는지 (m). 땅이 없으면 0
        public float HeightAboveGround()
        {
            Vector3 n;
            float g = GroundUnder(transform.position, out n);
            return g < -50f ? 0f : transform.position.y - (g + FootOffset);
        }
        Vector3 airFallVel; float airWaterT;
        /// 공중에서 놓쳤을 때 떨어지는 빠르기 (중력 배율)
        public static float airGravityMult = 2.6f;

        void TryStartAirFall()
        {
            if (dead || data == null || data.habitat == Habitat.Sky || brain != null) return;
            if (leapT >= 0f) return;
            float ground = S != null ? S.GroundY(transform.position) : -100f;
            float floor = Mathf.Max(ground, InWater(transform.position) ? Sea.Level : ground);
            float bottom = transform.position.y - FootOffset;
            if (bottom < floor + 0.05f) return; // 이미 물속·땅 위
            airFall = true; airInWater = false; airWaterT = 0f;
            hopping = false; flopHop = false;
        }

        void AirFallStep(float dt)
        {
            Vector3 p = transform.position;
            float ground = S != null ? S.GroundY(p) : -100f;
            bool overWater = ground < Sea.Level - 0.2f;
            if (!airInWater)
            {
                airFallVel += Physics.gravity * airGravityMult * dt; // 게임 속 크기에 맞게 진짜보다 빠르게
                airFallVel.x *= Mathf.Exp(-0.3f * dt); airFallVel.z *= Mathf.Exp(-0.3f * dt);
                Vector3 np = p + airFallVel * dt;
                if (overWater && np.y <= Sea.Level)
                {
                    // 수면에 닿음: 몸 크기·떨어진 빠르기만큼 물보라, 그 기세로 물속으로 쑥
                    float k = Mathf.Clamp(BodyLen * 0.5f, 0.3f, 3f) * Mathf.Clamp(-airFallVel.y / 7f, 0.5f, 1.5f);
                    Vector3 hit = new Vector3(np.x, Sea.Level, np.z);
                    if (k > 1.2f) WaterFX.Big(hit, k * 0.35f); else WaterFX.Small(hit, k * 1.5f);
                    airInWater = true; airWaterT = 0f;
                }
                else if (!overWater && np.y - FootOffset <= ground)
                {
                    // 땅에 떨어짐 → 거기서 파닥파닥 (물로 돌아가는 건 원래 코드가 함)
                    np.y = ground + FootOffset;
                    transform.position = np;
                    transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                    airFall = false;
                    return;
                }
                transform.position = np;
                // 떨어지는 쪽으로 머리가 기울어짐 (생선이 다이빙하듯)
                Vector3 hf = transform.forward; hf.y = 0f; if (hf.sqrMagnitude < 1e-4f) hf = Vector3.forward; hf.Normalize();
                float pitch = Mathf.Clamp(-airFallVel.y * 5f, 0f, 75f);
                Quaternion want = Quaternion.LookRotation(hf) * Quaternion.Euler(pitch, 0f, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-12f * dt));
                return;
            }
            // 물속: 물이 빠르게 기세를 줄이고, 몸을 다시 수평으로 → 원래 헤엄으로
            airWaterT += dt;
            airFallVel *= Mathf.Exp(-7f * dt);
            airFallVel.y += 4f * dt; // 떠오르려는 힘
            Vector3 q = p + airFallVel * dt;
            float minY = Mathf.Max(ground, DepthY - 1.5f);
            if (q.y < minY) { q.y = minY; airFallVel.y = 0f; }
            if (q.y > Sea.Level - 0.1f) q.y = Sea.Level - 0.1f;
            transform.position = q;
            Quaternion flat = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, flat, 1f - Mathf.Exp(-8f * dt));
            if (airWaterT > 0.4f || airFallVel.magnitude < 1f)
            {
                airFall = false;
                transform.rotation = Quaternion.Slerp(transform.rotation, flat, 0.5f);
            }
        }

        // ---------- 땅 위에서 파닥파닥 (물 생물) ----------
        bool flopHop;
        float flopT, flopDur, flopRest, flopHeight, flopRoll = 90f, flopYaw;
        float flopRollFrom, flopRollTo, flopYawFrom, flopYawTo, flopPitchKick;
        Vector3 flopFrom, flopTo;
        float lastFlopTime = -10f;
        /// 팔딱이는 세기 (1 = 일반 생선, 클수록 쉬지 않고 더 세게·자주 뜀)
        [System.NonSerialized] public float flopVigor = 1f;
        /// 땅 위에서 파닥거리는 중 (CreatureRig 가 꼬리를 세게 흔듦)
        public bool Flopping { get { return !dead && Time.time - lastFlopTime < 0.3f; } }

        /// 물에서만 사는 생물이 땅(섬) 위에 올라와 있는지
        bool StrandedOnLand()
        {
            if (data.habitat != Habitat.Water || data.isThief || data.amphibious) return false;
            // 몸 한가운데 아래가 땅일 때만 (고래처럼 큰 애는 몸 끝만 섬에 걸쳐도 땅으로 치면 물 위에서 파닥이며 붕 뜸)
            return S != null && S.GroundY(transform.position) > Sea.Level - 0.2f;
        }

        /// 파닥이다 장애물에 밀려날 때 한 번에 휙 날아가지 않게 (밀려나는 양만 제한)
        void ClampFlopPush(Vector3 before, float dt)
        {
            Vector3 d = transform.position - before;
            float max = 3f * Mathf.Max(dt, 0.01f) + 0.01f; // 장애물에 밀리는 건 천천히만
            if (d.magnitude > max) transform.position = before + d.normalized * max;
        }

        /// 그 자리에 바위·나무 같은 장애물이 있는지 (거기로 뛰면 밀려나면서 순간이동처럼 보임)
        bool FlopSpotBlocked(Vector3 pos)
        {
            var box = GetComponent<BoxCollider>();
            Vector3 half = box != null ? Vector3.Scale(box.size * 0.5f, transform.lossyScale) : Vector3.one * 0.2f;
            float r = Mathf.Max(half.x, Mathf.Max(half.y, half.z));
            int n = Physics.OverlapSphereNonAlloc(pos, r, overlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (IsObstacle(overlapBuf[i])) return true;
            return false;
        }

        Vector3 flopAway; bool flopUseAway, flopSeaOk;
        /// true 면 퀘스트 두뇌가 높이를 직접 맞춤 (물속 헤엄·공중 점프) → 지면 따라가기 안 함
        [System.NonSerialized] public bool brainOwnsHeight;
        /// 땅에서 생선처럼 파닥이며 to 쪽으로 (물속으로 들어가도 됨)
        public void FlopToward(float dt, Vector3 to)
        {
            flopUseAway = true; flopSeaOk = true; flopAway = transform.position * 2f - to;
            FlopAI(dt);
            flopUseAway = false; flopSeaOk = false;
        }
        /// 뛰던 팔딱을 끊음 (다음에 그 자리에서 새로 시작)
        public void StopFlop() { flopHop = false; }
        /// 퀘스트 생물(인어)이 땅에서 생선처럼 파닥이며 도망: 바다 쪽 대신 from 반대쪽으로, 물(섬 밖)로는 안 뜀. hop=false 면 누운 채로 꼬리만 떪
        public void FlopFlee(float dt, Vector3 from, bool hop)
        {
            flopUseAway = true; flopAway = from;
            if (!hop && !flopHop) flopRest = Mathf.Max(flopRest, 0.3f);
            FlopAI(dt);
            flopUseAway = false;
        }

        /// 모델 위치를 바꾼 뒤 몸 크기(바닥까지 거리 등)를 다시 계산
        public void RefitBody() { footOffset = -1f; FitColliderToVisual(); }
        /// 몸 중심(피벗)에서 발바닥까지 거리를 직접 정함 (뼈 모델은 렌더러 범위가 실제 몸보다 커서 떠 보일 때)
        public void SetFootOffset(float v) { float keep = FootOffset; footOffset = Mathf.Max(0.02f, v); }

        /// 진짜 생선처럼: 옆으로 누워 있다가 높이·방향·뒤집힘이 매번 다르게 팔딱 뜀. 대체로 바다 쪽으로 감
        void FlopAI(float dt)
        {
            Swimming = false;
            if (Time.time - lastFlopTime > 0.5f) { flopYaw = transform.eulerAngles.y; flopRest = Random.Range(0.1f, 0.3f); flopRoll = Random.value < 0.5f ? 90f : -90f; } // 막 땅에 올라옴: 지금 방향 그대로 눕기 시작
            lastFlopTime = Time.time;
            float fo = FootOffset; // halfWid 계산 보장
            // 물고기·장어·고래는 옆으로 눕고, 가오리·문어 같은 납작한 애들은 배를 깔고 엎드린 채 들썩임
            bool onSide = data.rig == RigGroup.StandardFish || data.rig == RigGroup.Eel || data.rig == RigGroup.Whale;
            float side = onSide ? Mathf.Max(0.03f, halfWid * 0.45f) : Mathf.Max(0.02f, fo); // 옆으로 누웠을 때 몸 두께 절반 (halfWid는 지느러미 포함이라 넉넉함)
            if (!onSide) flopRoll = 0f;
            float L = Mathf.Max(0.1f, data.visualLength * size * VisualScale);
            if (flopHop)
            {
                flopT += dt / flopDur;
                float s = Mathf.Clamp01(flopT);
                Vector3 pos = Vector3.Lerp(flopFrom, flopTo, s);
                pos.y += 4f * flopHeight * s * (1f - s);
                transform.position = pos;
                float arc = Mathf.Sin(s * Mathf.PI);
                float e = s * s * (3f - 2f * s); // 부드럽게
                float roll = onSide ? Mathf.Lerp(flopRollFrom, flopRollTo, e) : 0f; // 각도 그대로 보간 (한 바퀴 돌기도 되게)
                if (onSide && Mathf.Abs(flopRollFrom - flopRollTo) < 1f) roll += arc * (flopRoll > 0f ? -35f : 35f); // 안 뒤집을 땐 공중에서 몸만 비틂
                float pitch = (onSide ? Mathf.Sin(s * Mathf.PI * 2f) : -arc) * flopPitchKick; // 머리·꼬리를 번갈아 튕김
                float yaw = Mathf.LerpAngle(flopYawFrom, flopYawTo, e) + Mathf.Sin(s * Mathf.PI * 3f) * 18f;
                transform.rotation = Quaternion.Euler(pitch, yaw, roll);
                if (flopT >= 1f)
                {
                    flopHop = false;
                    flopRoll = Mathf.DeltaAngle(0f, flopRollTo); flopYaw = flopYawTo;
                    // 쉬는 시간도 제각각 (가끔 지쳐서 잠깐 멈춤)
                    flopRest = Random.value < 0.15f / flopVigor ? Random.Range(0.8f, 1.6f) / flopVigor : Random.Range(0.08f, 0.5f) / (flopVigor * flopVigor);
                }
                return;
            }
            Vector3 n;
            Vector3 p = transform.position;
            float g = GroundUnder(p, out n);
            if (g < -50f) g = p.y - side;
            p.y = Mathf.MoveTowards(p.y, g + side, 6f * dt);
            transform.position = p;
            // 바닥에서도 꼬리를 떪 (쉴 때 약하게, 뛰기 직전 세게)
            float strong = flopRest < 0.15f ? 1.6f : 1f;
            float wob = Mathf.Sin(Time.time * 26f * Mathf.Sqrt(flopVigor) + GetInstanceID()) * 15f * strong * flopVigor;
            transform.rotation = Quaternion.Slerp(transform.rotation, onSide ? Quaternion.Euler(0f, flopYaw + wob, flopRoll) : Quaternion.Euler(wob * 0.6f, flopYaw, 0f), 12f * dt);
            flopRest -= dt;
            if (flopRest > 0f) return;

            // 다음 팔딱: 종류를 섞음 (작은 뜀 / 보통 / 크게 튀어오름)
            float kind = Random.value;
            float hMul, lenMul;
            if (kind < 0.3f) { hMul = Random.Range(0.2f, 0.45f); lenMul = Random.Range(0.2f, 0.5f); flopDur = Random.Range(0.28f, 0.38f); }
            else if (kind < 0.8f) { hMul = Random.Range(0.55f, 1.0f); lenMul = Random.Range(0.5f, 1.0f); flopDur = Random.Range(0.42f, 0.55f); }
            else { hMul = Random.Range(1.1f, 1.6f); lenMul = Random.Range(0.8f, 1.4f); flopDur = Random.Range(0.6f, 0.75f); }
            // 큰 생물(고래·상어 등)은 몸길이가 수 m라 몸길이에 비례해 뛰면 한 번에 10m 넘게 날아가 순간이동처럼 보임 → 거리·높이는 상한, 무거울수록 느리게
            float Lc = Mathf.Clamp(L, 0.3f, 1.4f);
            flopHeight = hMul * Mathf.Clamp(L, 0.4f, 1.6f) + 0.15f;
            float len = lenMul * Lc + 0.15f;
            flopDur *= 1f + 0.15f * Mathf.Clamp(L - 1f, 0f, 6f);
            if (flopVigor > 1f) { flopHeight *= Mathf.Sqrt(flopVigor); flopDur /= Mathf.Sqrt(flopVigor); }

            // 방향: 대체로 바다 쪽, 가끔 엉뚱한 쪽. 바위·나무가 있는 곳으로는 안 뜀
            Vector3 here = transform.position;
            Vector3 toSea = flopUseAway ? here - flopAway : (S != null ? S.ClampToWater(here) - here : Vector3.zero); toSea.y = 0f;
            if (toSea.sqrMagnitude < 0.04f) toSea = new Vector3(here.x, 0f, here.z); // 모르면 섬 바깥쪽
            if (toSea.sqrMagnitude < 0.0001f) toSea = transform.forward;
            float spread = Random.value < 0.2f ? 120f : 45f;
            Vector3 dir = Vector3.zero;
            for (int tries = 0; tries < 6; tries++)
            {
                Vector3 d = Quaternion.Euler(0f, Random.Range(-spread, spread) * (1f + tries * 0.4f), 0f) * toSea.normalized;
                Vector3 cand = here + d * len;
                float gc = GroundUnder(cand, out n);
                cand.y = (gc > -50f ? Mathf.Max(gc, Sea.Level - 0.3f) : here.y - side) + side;
                if (flopUseAway && !flopSeaOk && gc < Sea.Level + 0.3f) continue; // 도망치는 퀘스트 생물은 섬 안에서만
                if (!FlopSpotBlocked(cand)) { dir = d; break; }
            }
            if (dir == Vector3.zero) len = 0f; // 사방이 막힘: 제자리에서 튀기만

            flopFrom = here;
            flopTo = here + dir * len;
            float g2 = GroundUnder(flopTo, out n);
            flopTo.y = (g2 > -50f ? Mathf.Max(g2, Sea.Level - 0.3f) : flopFrom.y - side) + side;

            // 몸 뒤집기: 그대로 / 반대쪽으로 뒤집힘(배·등 쪽으로 넘어감) / 공중에서 한 바퀴
            flopRollFrom = flopRoll;
            flopRollTo = flopRoll;
            if (onSide)
            {
                float f = Random.value;
                if (f < 0.4f) flopRollTo = -flopRoll;                              // 반대쪽으로 뒤집힘
                else if (f < 0.55f && hMul > 0.9f) flopRollTo = flopRoll + (Random.value < 0.5f ? 360f : -360f); // 크게 뛸 때 가끔 한 바퀴
            }
            flopYawFrom = flopYaw;
            flopYawTo = flopYaw + Random.Range(-1f, 1f) * (kind < 0.3f ? 40f : 110f);
            flopPitchKick = Random.Range(15f, 40f) * flopVigor;
            flopT = 0f; flopHop = true;
        }

        // ---------- 수달 수영 ----------
        /// 수달이 깊은 바다에 있으면 수면에 엎드려 헤엄침 (CreatureRig 가 몸을 눕힘)
        public bool Swimming { get; private set; }
        float swimAway;
        bool UpdateSwim()
        {
            Swimming = data.isThief && !grabbed && !dead && S.GroundY(transform.position) < Sea.Level - FootOffset * 0.8f;
            return Swimming;
        }
        void KeepSwimming(float dt)
        {
            Vector3 p = transform.position;
            float L = data.visualLength * size * VisualScale;
            p.y = Mathf.MoveTowards(p.y, Sea.Level - 0.03f - 0.04f * L, 3f * dt); // 머리·등이 물 위로 보이게 수면에 뜸
            transform.position = p;
            float yaw = transform.eulerAngles.y;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, yaw, 0f), 8f * dt);
        }

        public static bool InWater(Vector3 p)
        {
            var s = Spawner.I;
            if (s != null) return s.GroundY(p) < Sea.Level - 0.2f; // 발밑 지형이 해수면보다 낮으면 물
            return new Vector2(p.x, p.z).magnitude > 12f;
        }

        // ---------- 지형 따라가기 (울퉁불퉁한 땅 속으로 파고들지 않게) ----------
        float footOffset = -1f, halfLen = 0.3f, halfWid = 0.2f, bodyTop = 0.2f;
        /// 몸 중심(피벗)에서 몸 맨 아래까지 거리
        float FootOffset
        {
            get
            {
                if (footOffset < 0f)
                {
                    var rs = GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        Quaternion keep = transform.rotation;
                        transform.rotation = Quaternion.Euler(0f, keep.eulerAngles.y, 0f);
                        var b = rs[0].bounds;
                        foreach (var r in rs) b.Encapsulate(r.bounds);
                        footOffset = Mathf.Max(0.02f, transform.position.y - b.min.y);
                        bodyTop = Mathf.Max(0.02f, b.max.y - transform.position.y);
                        // 몸 길이·폭 (월드 기준 → 정면 방향 기준으로 변환)
                        Vector3 f0 = transform.forward; f0.y = 0f; f0.Normalize();
                        Vector3 ex = b.extents;
                        halfLen = Mathf.Abs(f0.x) * ex.x + Mathf.Abs(f0.z) * ex.z;
                        halfWid = Mathf.Abs(f0.z) * ex.x + Mathf.Abs(f0.x) * ex.z;
                        transform.rotation = keep;
                    }
                    else footOffset = 0.1f;
                }
                return footOffset;
            }
        }

        /// 몸이 덮는 바닥(3x3 격자)을 보고, 몸을 지면 기울기에 맞췄을 때 어느 점도 땅에 묻히지 않는 높이
        float GroundUnder(Vector3 p, out Vector3 normal)
        {
            float g = S.GroundY(p, out normal);
            if (data.habitat != Habitat.Land || Vector3.Angle(normal, Vector3.up) > 40f) normal = Vector3.up; // 절벽·물 생물은 안 기울임
            float fo = FootOffset; // halfLen/halfWid 계산 보장
            Vector3 f = transform.forward; f.y = 0f;
            f = f.sqrMagnitude < 0.0001f ? Vector3.forward : f.normalized;
            Vector3 r = new Vector3(f.z, 0f, -f.x);
            for (int i = -1; i <= 1; i++)
                for (int k = -1; k <= 1; k++)
                {
                    if (i == 0 && k == 0) continue;
                    Vector3 d = f * (halfLen * i) + r * (halfWid * k);
                    float gi = S.GroundY(p + d);
                    if (gi < -50f) continue;
                    float rise = -(normal.x * d.x + normal.z * d.z) / Mathf.Max(0.5f, normal.y); // 기울인 몸에서 그 점이 올라가는 높이
                    g = Mathf.Max(g, gi - rise);
                }
            return g;
        }

        /// 땅 위에서는 지면에 딱 붙어 걷고(경사에 맞게 기울임), 물속에서는 바닥 아래로 못 들어감
        void KeepAboveGround(float dt)
        {
            Vector3 p = transform.position;
            Vector3 n;
            float ground = GroundUnder(p, out n);
            if (ground < -50f) return; // 섬 밖 (먼 바다)
            float minY = ground + FootOffset;
            bool onLand = ground > Sea.Level - 0.2f;
            // 수달은 물건을 훔치러 땅에 올라옴
            bool walker = data.habitat == Habitat.Land || data.amphibious || (data.isThief && (stealTarget != null || carrying != null));
            if (onLand && walker)
            {
                // 땅 위: 지면 높이를 부드럽게 따라감 (내려갈 땐 조금 천천히)
                p.y = p.y < minY ? minY : (hopping ? p.y : Mathf.MoveTowards(p.y, minY, 6f * dt)); // 점프 중엔 끌어내리지 않음
                transform.position = p;
                float yaw = transform.eulerAngles.y;
                if (Vector3.Angle(n, Vector3.up) > 40f) n = Vector3.up; // 절벽에선 기울이지 않음
                Quaternion want = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yaw, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 8f * dt);
            }
            else if (!onLand || !walker)
            {
                KeepInWater(p, ground, dt);
            }
        }

        /// 물속: 몸 전체가 수면 아래(파도 포함)에 있고, 바닥 위에 있게. 너무 얕으면 위로 뜨지 않고 먼 바다 쪽으로 빠져나감
        void KeepInWater(Vector3 p, float ground, float dt)
        {
            float fo = FootOffset;
            // 물 생물 몸 한가운데가 섬 위에 있으면 (퀘스트 고래 등 AI가 따로 있는 애들) 가까운 물 쪽으로 천천히 밀어냄.
            // 예전엔 여기서 바로 물속 아무 곳(멀리)으로 옮겨서, 고래를 섬 근처에서 놓치면 바깥으로 순간이동했음
            if (data.habitat == Habitat.Water && !data.isThief && S.GroundY(p) > Sea.Level - 0.2f)
            {
                Vector3 w = S.ClampToWater(p);
                Vector3 d = w - p; d.y = 0f;
                p += Vector3.ClampMagnitude(d, Mathf.Max(Speed * 2f, 4f) * dt);
                p.y = Mathf.MoveTowards(p.y, Mathf.Min(DepthY, Sea.Level - 0.18f - bodyTop), 4f * dt);
                transform.position = p;
                retarget = 0f;
                return;
            }
            float maxY = data.showFin ? FinY : Sea.Level - 0.18f - bodyTop;      // 몸 꼭대기가 수면(파도 0.12m) 아래 (상어는 지느러미만 위로)
            float minY = ground > -50f ? ground + fo + 0.05f : -1000f; // 몸 바닥이 땅 위
            if (minY > maxY && (data.amphibious || data.isThief))
            {
                // 수륙양용: 얕은 곳에서는 바닥을 딛고 걸어 올라감
                p.y = minY;
                transform.position = p;
                return;
            }
            if (minY > maxY)
            {
                // 너무 얕음 → 섬 반대쪽(바깥)으로 밀어냄. 높이는 물속 유지
                Vector3 outDir = new Vector3(p.x, 0f, p.z);
                outDir = outDir.sqrMagnitude < 0.01f ? transform.forward : outDir.normalized;
                p += outDir * Mathf.Max(Speed * 1.5f, 3f) * dt;
                p.y = maxY;
                retarget = 0f; // 다음 프레임에 새 목적지
                if (outDir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(outDir), 6f * dt);
            }
            else if (p.y > maxY + 0.5f) p.y = Mathf.Max(Mathf.MoveTowards(p.y, maxY, 8f * dt), minY); // 물 위로 들렸다 놓이면 툭 떨어지지 않고 가라앉음
            else if (data.showFin) p.y = Mathf.Max(Mathf.MoveTowards(p.y, maxY, 2f * dt), minY); // 상어: 지느러미가 물 위로 보이는 높이로 붙어 다님
            else p.y = Mathf.Clamp(p.y, minY, maxY);
            transform.position = p;
        }

        /// 두 지점 사이를 물속으로만(섬을 가로지르지 않고) 갈 수 있는지
        bool WaterPathClear(Vector3 a, Vector3 b)
        {
            float limit = S.WaterY - 0.3f;
            Vector3 d = b - a; d.y = 0f;
            int steps = Mathf.Max(2, Mathf.CeilToInt(d.magnitude / 2f));
            for (int i = 1; i <= steps; i++)
                if (S.GroundY(a + d * (i / (float)steps)) > limit) return false;
            return true;
        }

        /// 지금 위치에서 물길로 갈 수 있는 목적지 (못 찾으면 바깥쪽으로)
        Vector3 PickWaterTarget()
        {
            Vector3 here = transform.position;
            for (int i = 0; i < 12; i++)
            {
                Vector3 c = S.RandomWaterPos();
                if (WaterPathClear(here, c)) return c;
            }
            Vector3 outDir = new Vector3(here.x, 0f, here.z);
            outDir = outDir.sqrMagnitude < 0.01f ? Vector3.forward : outDir.normalized;
            return S.ClampToWater(here + outDir * 10f);
        }

        /// 초당 입에서 빠져나갈 확률 (몸이 클수록 높음)
        float StruggleRate
        {
            get
            {
                // 내 공격력(흔들기 초당 데미지, 몸이 클수록 셈)으로 이 생물을 잡는 데 걸리는 시간 → 오래 걸리는 센 생물일수록 자주 빠져나감
                var pl = Player;
                float dps = pl != null ? Mathf.Max(0.1f, pl.ShakeDps) : 10f * GameBalance.NumberScale;
                float toughness = Mathf.Clamp((hp / dps) / Mathf.Max(0.1f, B.struggleRefKillTime), B.struggleToughnessClamp.x, B.struggleToughnessClamp.y);
                return B.struggleBaseRate * toughness + B.struggleRatePerMeter * data.visualLength * size;
            }
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
        float Speed { get { return (1.5f + (int)data.grade * 0.35f) * Mathf.Max(0.01f, data.speedMult); } }
        /// 보이는 크기 배율 (Spawner.creatureScale)
        public static float VisualScale { get { return Spawner.I != null ? Spawner.I.creatureScale : 1f; } }
        float DepthY { get { return data.showFin ? FinY : S.WaterY - 0.25f * data.visualLength * size * VisualScale; } }
        /// 상어: 몸 꼭대기(등지느러미)의 위쪽 finAbove 비율만 수면 위로
        public static float finAbove = 0.4f;
        float FinY { get { float fo = FootOffset; return Sea.Level - bodyTop * (1f - finAbove); } }

        // ---------- 개구리: 미끄러지지 않고 점프로만 이동 ----------
        bool hopping;
        float hopT, hopDur = 0.5f, hopRest, hopHeight;
        Vector3 hopFrom, hopTo;
        /// 점프 중이면 0~1 (공중 진행도), 아니면 -1
        public float HopPhase { get { return hopping ? hopT : -1f; } }

        void HopTo(Vector3 p, float speed, float dt)
        {
            float L = Mathf.Max(0.1f, data.visualLength * size * VisualScale);
            if (hopping)
            {
                hopT += dt / hopDur;
                float s = Mathf.Clamp01(hopT);
                Vector3 pos = Vector3.Lerp(hopFrom, hopTo, s);
                pos.y += 4f * hopHeight * s * (1f - s);
                transform.position = pos;
                if (hopT >= 1f)
                {
                    hopping = false;
                    hopRest = Random.Range(0.35f, 0.9f) * Mathf.Clamp(3f / Mathf.Max(0.5f, speed), 0.35f, 1.5f);
                }
                return;
            }
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 10f * dt);
            hopRest -= dt;
            if (hopRest > 0f || d.magnitude < 0.05f) return;
            float hopLen = Mathf.Min(d.magnitude, Mathf.Max(L * 1.5f, speed * 0.9f));
            hopFrom = transform.position;
            hopTo = hopFrom + d.normalized * hopLen;
            float g = S.GroundY(hopTo);
            hopTo.y = g > -50f ? g + FootOffset : hopFrom.y;
            hopDur = 0.45f + 0.1f * L;
            hopHeight = Mathf.Max(0.5f, 1.2f * L);
            hopT = 0f; hopping = true;
        }

        void MoveTo(Vector3 p, float speed, float dt)
        {
            if (data.rig == RigGroup.Frog && data.habitat == Habitat.Land && !InWater(transform.position)) { HopTo(p, speed, dt); return; }
            if (Swimming) p.y = transform.position.y; // 헤엄칠 땐 수면 높이 유지
            Vector3 d = p - transform.position;
            Vector3 np = Vector3.MoveTowards(transform.position, p, speed * dt);
            if (data.habitat == Habitat.Sky) transform.position = np;
            else d = SteerMove(np - transform.position, speed, dt, d);
            d.y = 0;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 6f * dt);
        }

        void Leave(float dt)
        {
            Vector3 p = transform.position;
            Vector3 dir = new Vector3(p.x, 0, p.z);
            dir = dir.sqrMagnitude < 0.01f ? Vector3.forward : dir.normalized;
            MoveTo(dir * (S.boundaryRadius + 8f) + Vector3.up * DepthY, Speed * 2f, dt);
            if (Flat(transform.position) > S.boundaryRadius + 5f) Destroy(gameObject);
        }

        /// 놓쳤을 때: 빠르게, 깊이, 지그재그로 먼 바다 쪽으로 도망
        void StartEscape()
        {
            if (data.habitat == Habitat.Sky) return; // 육지 생물도 물로 뛰어들어 잠수
            escapeTimer = B.escapeDuration * (IsBig ? Mathf.Clamp(1f + 0.15f * BodyLen, 1f, 2.5f) : 1f); // 큰 생물은 다시 잡을 시간을 더 줌
            var pl = Player;
            Vector3 away = pl != null ? transform.position - pl.transform.position : transform.position;
            away.y = 0f;
            Vector3 outward = new Vector3(transform.position.x, 0f, transform.position.z);
            escapeDir = (away.normalized + outward.normalized * 0.6f).normalized;
            if (escapeDir.sqrMagnitude < 0.01f) escapeDir = Vector3.forward;
        }

        /// 도주: 물 쪽으로 곧장 빠르게 (잠수하지 않아서 쫓아가 다시 잡을 수 있음). 도주 시간이 끝나면 완전히 놓침
        void EscapeAI(float dt)
        {
            escapeTimer -= dt;
            // 시간이 다 돼도 육지에서는 안 사라짐: 바다에 들어가야만 잠수해서 사라짐
            if (escapeTimer <= 0f)
            {
                // 큰 생물은 펠리컨이 바로 옆에서 쫓고 있으면 아직 안 사라짐 (다시 물 기회)
                var pn = Player;
                bool chased = IsBig && pn != null && Flat(pn.transform.position - transform.position) < 6f + 0.5f * BodyLen;
                if (InWater(transform.position) && !chased) { gone = true; vanish = true; return; }
                escapeTimer = 0.05f;
            }
            var pl = Player;
            Vector3 away = pl != null ? transform.position - pl.transform.position : escapeDir;
            away.y = 0f;
            Vector3 outward = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 want = (away.normalized + outward.normalized * 0.6f).normalized;
            if (want.sqrMagnitude > 0.01f) escapeDir = Vector3.Slerp(escapeDir, want, dt * 1.5f).normalized;
            Vector3 dest = S.ClampToWater(transform.position + escapeDir * 5f);
            dest.y = InWater(transform.position) ? (IsBig ? Mathf.Max(DepthY, Sea.Level - 0.25f - bodyTop) : DepthY) : S.GroundY(dest) + FootOffset; // 큰 생물은 도망칠 때 등이 수면 바로 아래로 (부리가 닿게)
            float escSpd = Speed * B.escapeSpeedMult;
            // 펠리컨보다 빠르면 절대 못 따라잡으므로, 펠리컨 헤엄 속도보다 살짝 느리게 상한
            var pc = pl != null ? pl.GetComponent<PelicanController>() : null;
            if (pc != null) escSpd = Mathf.Min(escSpd, pc.moveSpeed * Mathf.Sqrt(pl.size) * B.escapeMaxVsPelican);
            MoveTo(dest, escSpd, dt);
        }

        // 완전히 놓침: 가라앉으며 사라짐 (다시 못 잡음)
        void Vanish(float dt)
        {
            vanishT += dt;
            if (InWater(transform.position)) transform.position += Vector3.down * 3f * dt;
            else transform.localScale = Vector3.one * size * VisualScale * Mathf.Max(0f, 1f - vanishT / 1.2f);
            if (vanishT > 1.2f) Destroy(gameObject);
        }

        void WaterAI(float dt)
        {
            var pl = Player;
            if (escapeTimer > 0f) { EscapeAI(dt); return; }
            if (data.isThief && ThiefAI(dt)) return;
            if (fleeTimer > 0 && pl != null)
            {
                Vector3 away = transform.position - pl.transform.position; away.y = 0;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                Vector3 dest = S.ClampToWater(transform.position + away.normalized * 4f); dest.y = DepthY;
                MoveTo(dest, Speed * 1.8f, dt);
                return;
            }
            if (data.aggressive && pl != null)
            {
                // 공격하는 물고기: 펠리컨이 물속이거나 물가·배 위(물에서 attackShoreRange 안)면 다가와서 물 밖으로 뛰어올라 몸통박치기
                Vector3 pp = pl.transform.position;
                Vector3 wp = pl.InWater ? pp : S.ClampToWater(pp);
                bool reachable = pl.InWater || Flat(wp - pp) < attackShoreRange;
                float fd = Flat(pp - transform.position);
                if (reachable && fd < 8f + attackShoreRange)
                {
                    if (biteCd <= 0f && fd < attackLeapRange + 0.5f * pl.size && InWater(transform.position) && StartAttackLeap(pl)) return;
                    if (fd > 2.5f) MoveTo(new Vector3(wp.x, DepthY, wp.z), Speed * 1.4f, dt);
                    return;
                }
            }
            // 가끔 물 위로 뛰어오름 (펠리컨 근처에 있을 때만, 큰 물고기일수록 높이)
            if (jumpCd < 0f) jumpCd = Random.Range(jumpEvery.x, jumpEvery.y);
            jumpCd -= dt;
            if (jumpCd <= 0f)
            {
                jumpCd = Random.Range(jumpEvery.x, jumpEvery.y);
                if (pl != null && Flat(pl.transform.position - transform.position) < 30f && TryRandomLeap()) return;
            }
            // 무리: 대장이 살아서 헤엄치는 동안은 대장 옆 내 자리로 따라감 (공격은 위에서 각자 함)
            var ld = schoolLeader;
            if (ld != null && !ld.dead && !ld.gone && !ld.grabbed && !Lured && Time.time >= scatterUntil)
            {
                Vector3 sp = S.ClampToWater(ld.transform.position + ld.transform.rotation * schoolOffset); sp.y = DepthY;
                float sd = Flat(sp - transform.position);
                if (sd > 0.4f) MoveTo(sp, sd > 1.5f ? Speed * 1.6f : Speed * Mathf.Lerp(0.7f, 1.3f, sd / 1.5f), dt); // 뒤처지면 빠르게 따라붙음
                else FaceTo(sp + ld.transform.forward * 2f, dt);
                return;
            }
            retarget -= dt;
            bool lured = Lured;
            if (wasLured && !lured)
            {
                // 미끼 끝: 미끼 자리에서 바깥쪽으로 25~45m 빠르게 흩어짐
                Vector3 away = transform.position - lurePos; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) { Vector2 r2 = Random.insideUnitCircle.normalized; away = new Vector3(r2.x, 0f, r2.y); }
                away = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away.normalized;
                target = S.ClampToWater(transform.position + away * Random.Range(25f, 45f)); target.y = DepthY;
                retarget = Random.Range(6f, 9f); scatterUntil = Time.time + 3f;
            }
            wasLured = lured;
            if (retarget <= 0 || Flat(target - transform.position) < 0.5f)
            {
                bool toLand = false;
                if (Lured) { Vector2 o = Random.insideUnitCircle * 4f; target = S.ClampToWater(lurePos + new Vector3(o.x, 0f, o.y)); retarget = Random.Range(1.5f, 3f); }
                else if (data.amphibious && Random.value < 0.4f) { target = S.RandomLandPos(); toLand = true; } // 수륙양용: 가끔 섬 위로 올라와 돌아다님
                else target = PickWaterTarget();
                if (!toLand) target.y = DepthY;
                if (!Lured) retarget = Random.Range(4f, 10f);
            }
            MoveTo(target, Time.time < scatterUntil ? Speed * 1.6f : Speed, dt); // 흩어질 땐 잠깐 빠르게
        }

        // ---------- 물 위로 점프 ----------
        public static Vector2 jumpEvery = new Vector2(8f, 20f);
        /// 공격 물고기가 물가·배 위 펠리컨까지 공격하는 거리 (펠리컨에서 가장 가까운 물까지, m)
        public static float attackShoreRange = 6f;
        /// 공격 물고기가 뛰어오르는 거리 (m)
        public static float attackLeapRange = 6f;
        /// 공중에서 물어 잡으면 (예술 점수) 흔들기 데미지 배율
        public static float artDamageMult = 2f;
        /// 뛰어오른 물고기를 공중에서 물었음 → 흔들기 데미지 2배
        [System.NonSerialized] public bool artCatch;
        float leapT = -1f, leapDur, leapH, jumpCd = -1f;
        Vector3 leapA, leapB; bool leapAttack, leapHit;
        /// 지금 물 위로 점프 중
        public bool Jumping { get { return leapT >= 0f; } }
        float BodyLen { get { return data.visualLength * size * VisualScale; } }
        /// 몸 길이 (m, 화면에 보이는 크기)
        public float WorldLength { get { return data != null ? BodyLen : 1f; } }
        /// 엄청 큰 생물 (몸 길이 2.5m 이상): 다시 잡기 판정을 넉넉하게
        public bool IsBig { get { return data != null && BodyLen >= 2.5f; } }
        /// 몸 꼭대기 높이 (월드)
        public float TopY { get { float fo = FootOffset; return transform.position.y + bodyTop; } }

        void StartLeap(Vector3 to, float height, bool attack)
        {
            leapA = transform.position; leapB = to; leapH = height;
            leapDur = Mathf.Max(0.45f, 2f * Mathf.Sqrt(2f * Mathf.Max(0.3f, height) / 14f));
            leapT = 0f; leapAttack = attack; leapHit = false;
            Vector3 d = to - leapA; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d.normalized);
            WaterFX.Small(new Vector3(leapA.x, Sea.Level, leapA.z), Mathf.Clamp(BodyLen * 0.8f, 0.4f, 2.5f));
        }

        /// 그냥 점프: 앞쪽(안 되면 옆·뒤) 물로 포물선. 큰 물고기일수록 높고 멀리
        bool TryRandomLeap()
        {
            if (data.isThief || !data.canLeap || data.habitat != Habitat.Water || !InWater(transform.position)) return false;
            float L = BodyLen;
            float above = Mathf.Clamp(0.7f + 1.2f * L, 0.7f, 7f);     // 수면 위로 올라가는 높이
            float dist = Mathf.Clamp(1.2f + 2.2f * L, 1.2f, 12f);     // 앞으로 나아가는 거리
            Vector3 f = transform.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
            foreach (float ang in new[] { 0f, 50f, -50f, 120f, -120f, 180f })
            {
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * f;
                Vector3 to = transform.position + dir * dist;
                if (S.GroundY(to) > Sea.Level - 0.6f - 0.3f * L) continue; // 떨어질 곳이 물이 아니면 다른 방향
                to.y = DepthY;
                StartLeap(to, above + Mathf.Max(0f, Sea.Level - transform.position.y), false);
                return true;
            }
            return false;
        }

        /// 공격 점프: 펠리컨 가슴을 지나도록 포물선 → 넘어서 떨어짐 (땅에 떨어지면 팔딱이며 물로 돌아감)
        bool StartAttackLeap(PelicanStats pl)
        {
            if (!data.canLeap) return false; // 점프 안 하는 생물 (오징어·개복치 등)
            Vector3 a = transform.position;
            Vector3 chest = pl.transform.position + Vector3.up * (0.6f * pl.size);
            Vector3 d = chest - a; d.y = 0f; float dd = d.magnitude;
            if (dd < 0.3f) return false;
            Vector3 dir = d / dd;
            Vector3 b = chest + dir * (1.2f + BodyLen);
            float g = S.GroundY(b);
            b.y = g < Sea.Level - 0.5f ? DepthY : g + 0.2f;
            float f = Mathf.Clamp(dd / Mathf.Max(0.1f, Flat(b - a)), 0.2f, 0.8f);
            float lineY = Mathf.Lerp(a.y, b.y, f);
            float H = Mathf.Max(1f, (chest.y - lineY) / (4f * f * (1f - f)));
            biteCd = 2.5f;
            StartLeap(b, H, true);
            return true;
        }

        void LeapStep(float dt)
        {
            leapT += dt / leapDur;
            float s = Mathf.Clamp01(leapT);
            Vector3 prev = transform.position;
            Vector3 pos = Vector3.Lerp(leapA, leapB, s);
            pos.y += 4f * leapH * s * (1f - s);
            transform.position = pos;
            Vector3 v = pos - prev;
            if (v.sqrMagnitude > 1e-7f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v.normalized, Vector3.up), 14f * dt); // 머리가 나는 방향 (올라갈 땐 위로, 떨어질 땐 아래로)
            if (leapAttack && !leapHit)
            {
                var pl = Player;
                if (pl != null && !pl.IsDead)
                {
                    Vector3 chest = pl.transform.position + Vector3.up * (0.6f * pl.size);
                    if ((chest - pos).magnitude < 0.5f + 0.45f * pl.size + 0.35f * BodyLen)
                    {
                        leapHit = true;
                        pl.TakeDamage(B.pelicanHp[0] * GameBalance.NumberScale / Mathf.Max(1, data.hitsToKillAt1x));
                    }
                }
            }
            if (s >= 1f)
            {
                leapT = -1f;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                if (!InWater(pos)) { leapStranded = true; strandHops = 2; strandWait = Random.Range(0.5f, 0.8f); } // 땅에 떨어짐 → 잠깐 파닥이다 한두 번에 물로
                if (InWater(pos)) WaterFX.Small(new Vector3(pos.x, Sea.Level, pos.z), Mathf.Clamp(BodyLen, 0.5f, 3f)); // 떨어진 자리 물보라
            }
        }

        // ---------- 점프하다 땅에 떨어진 물고기: 인어처럼 잠깐 누워 파닥 → 크게 한두 번 뛰어 물로 ----------
        bool leapStranded; int strandHops; float strandWait;
        void StrandedReturn(float dt)
        {
            strandWait -= dt;
            if (strandWait > 0f)
            {
                flopRest = Mathf.Max(flopRest, strandWait + 0.1f); // 그 자리에서 누워 꼬리만 떪 (작은 팔딱 안 함)
                FlopAI(dt);
                return;
            }
            Vector3 p = transform.position;
            Vector3 w = S.ClampToWater(p);
            Vector3 dir = w - p; dir.y = 0f;
            float dist = dir.magnitude;
            dir = dist > 0.01f ? dir / dist : transform.forward;
            float L = BodyLen;
            float h = Mathf.Clamp(1.2f + 0.6f * L, 1.2f, 4f);
            if (dist > 8f && strandHops > 1)
            {
                Vector3 mid = p + dir * Mathf.Min(dist * 0.55f, 7f);
                mid.y = S.GroundY(mid) + (p.y - S.GroundY(p));
                StartLeap(mid, h, false);
                strandHops--; strandWait = Random.Range(0.35f, 0.55f);
            }
            else
            {
                Vector3 to = w + dir * (1.5f + L); to.y = DepthY;
                StartLeap(to, h + Mathf.Max(0f, p.y - to.y) * 0.3f, false);
                leapStranded = false;
            }
        }

        void LandAI(float dt)
        {
            if (escapeTimer > 0f) { EscapeAI(dt); return; }
            var pl = Player;
            Vector3 p = transform.position;
            if (fleeTimer > 0 && pl != null)
            {
                Vector3 away = p - pl.transform.position; away.y = 0;
                Vector3 dest = p + away.normalized * 3f;
                var h = new Vector2(dest.x, dest.z);
                if (h.magnitude > S.islandRadius - 1f) h = h.normalized * (S.islandRadius - 1f);
                MoveTo(new Vector3(h.x, S.GroundY(new Vector3(h.x, 0f, h.y)) + FootOffset, h.y), Speed * 1.6f, dt);
                return;
            }
            retarget -= dt;
            if (retarget <= 0 || Flat(target - p) < 0.3f) { target = S.RandomLandPos(); target.y += FootOffset - 0.1f; retarget = Random.Range(3f, 7f); }
            MoveTo(target, Speed * 0.6f, dt);
        }

        bool orbiting; float orbitAngle, orbitDir = 1f;
        /// 독수리가 펠리컨 바로 앞에서 쪼는 중인지 (쪼기 모션용)
        public bool Attacking { get; private set; }
        /// 쪼아서 데미지를 준 횟수 (늘어날 때마다 쪼기 모션 한 번)
        public int PeckCount { get; private set; }

        void SkyAI(float dt)
        {
            var pl = Player;
            if (pl == null) return;
            Vector3 head = pl.transform.position + Vector3.up * (1.7f * pl.size);
            if (fleeTimer > 0)
            {
                Attacking = false;
                // 도망: 멈춰 떠 있지 않고 펠리컨 주위 하늘을 크게 빙빙 돌며 활공하다가, 시간이 끝나면 다시 내려와 공격
                Vector3 rel = transform.position - head; rel.y = 0;
                if (!orbiting) { orbiting = true; orbitAngle = Mathf.Atan2(rel.z, rel.x); orbitDir = Random.value < 0.5f ? 1f : -1f; }
                float R = 12f + 2f * Mathf.Sin(Time.time * 0.7f);
                float spd = 9f * data.speedMult;
                orbitAngle += orbitDir * Mathf.Min(spd * 0.6f, 12f) / R * dt;
                Vector3 goal = head + new Vector3(Mathf.Cos(orbitAngle), 0f, Mathf.Sin(orbitAngle)) * R + Vector3.up * (7f + 1.5f * Mathf.Sin(Time.time * 1.1f));
                MoveTo(goal, spd, dt);
                return;
            }
            orbiting = false;
            // 공격 위치: 펠리컨 머리 높이, 부리가 머리에 닿도록 살짝 앞에서 (허공 쪼기 방지)
            Vector3 pp = pl.transform.position;
            Vector3 side = transform.position - pp; side.y = 0f;
            side = side.sqrMagnitude < 0.01f ? pl.transform.forward : side.normalized;
            Vector3 strike = pp + Vector3.up * (1.2f * pl.size) + side * (0.3f * pl.size + 0.35f);
            MoveTo(strike, 7f * data.speedMult, dt);
            // 가까우면 펠리컨 머리를 바라보며 쪼기
            Attacking = Vector3.Distance(transform.position, strike) < 1.2f + 0.4f * pl.size;
            if (Attacking)
            {
                Vector3 look = pp - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 10f * dt);
            }
            if (Vector3.Distance(transform.position, strike) < 0.35f + 0.15f * pl.size && biteCd <= 0) // 머리 바로 앞까지 와야 쫄 수 있음
            {
                biteCd = B.eaglePeckInterval;
                PeckCount++;
                pl.TakeDamage(B.pelicanHp[0] * GameBalance.NumberScale / Mathf.Max(1, B.eaglePecksToKill1x));
            }
        }

        // 수달: 바닥/상자/모닥불/수면의 아이템 하나를 노림
        bool ThiefAI(float dt)
        {
            if (carrying != null)
            {
                Vector3 p = transform.position;
                Vector3 dir = new Vector3(p.x, 0, p.z);
                dir = dir.sqrMagnitude < 0.01f ? Vector3.forward : dir.normalized;
                MoveTo(dir * (S.islandRadius + 12f) + Vector3.up * S.WaterY, Speed * 1.5f, dt);
                // 바다에 들어가면 수면에서 헤엄쳐 멀어지다가 잠수해서 사라짐
                if (InWater(transform.position)) swimAway += dt;
                if (swimAway > 3.5f)
                {
                    Destroy(carrying.gameObject);
                    carrying = null;
                    gone = true; vanish = true;
                }
                return true;
            }
            if (stealTarget != null && !stealTarget.OnGround) stealTarget = null;
            if (stealTarget == null)
            {
                stealCheck -= dt;
                if (stealCheck > 0) return false;
                stealCheck = Random.Range(6f, 12f);
                stealTarget = PickLoot();
                if (stealTarget == null) return false;
            }
            Vector3 tp = stealTarget.transform.position;
            MoveTo(tp, Speed * 1.5f, dt);
            if (Vector3.Distance(transform.position, tp) < 0.6f + 0.3f * data.visualLength * size * VisualScale)
            {
                var loot = stealTarget;
                stealTarget = null;
                if (InWater(tp))
                {
                    Destroy(loot.gameObject);
                    gone = true;
                    GameManager.I.Toast("수달이 물건을 물고 잠수했다!");
                }
                else
                {
                    carrying = loot;
                    var hands = FindDeep(transform, "Hands");
                    loot.Attach(hands != null ? hands : transform); // 손(앞발) 위에 올려서 들고 감
                    GameManager.I.Toast("수달이 물건을 훔쳐간다! 물에 들어가기 전에 잡으세요");
                }
            }
            return true;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r != null) return r; }
            return null;
        }

        WorldItem PickLoot()
        {
            WorldItem best = null;
            int bestScore = -1;
            foreach (var w in WorldItem.All)
            {
                if (w == null || !w.OnGround || w.gameObject == gameObject) continue;
                int score = Random.Range(0, 10) + (w.deathDrop ? 20 : 0);
                if (score > bestScore) { bestScore = score; best = w; }
            }
            return best;
        }
    }

    /// 토하기용 기록 (최근에 먹은 생물)
    [System.Serializable]
    public class EatenRecord
    {
        public CreatureData data;
        public float size;
        public SizeTier tier;
        public int escapes;
        public bool gun, cooked;
        public int vomitCount;
        public float hunger, growth;
        /// 자기 모델을 가진 생물(인어 등)의 모습 복사본 (토할 때 이걸로 다시 만듦, 숨겨 둠)
        [System.NonSerialized] public GameObject visual;
        [System.NonSerialized] public float rootScale = 1f;
        /// 먹은 게 내 래그돌 시체면: 없애지 않고 숨겨 둔 그 시체 (토하면 그대로 다시 꺼냄)
        [System.NonSerialized] public WorldItem ragdollItem;

        public EatenRecord(Creature c, float hunger, float growth)
        {
            data = c.data; size = c.size; tier = c.tier; escapes = c.escapes;
            gun = c.killedByGun; cooked = c.cooked; vomitCount = c.vomitCount;
            this.hunger = hunger; this.growth = growth;
            if ((c.questNPC || c.keepOwnVisual) && (c.data == null || c.data.prefab == null))
            {
                var v = c.transform.Find("Visual");
                if (v != null)
                {
                    visual = Object.Instantiate(v.gameObject);
                    visual.name = "(먹은 " + c.name + " 모습 보관)";
                    visual.SetActive(false);
                    rootScale = c.transform.lossyScale.x; // 부리에 물린 채로 먹으면 localScale 은 부리 기준이라 작게 나옴 → 실제 크기로 저장
                }
            }
            // 'Visual' 자식이 없는 시체(부활할 때 남긴 내 래그돌 시체 등): 먹는 순간의 몸 모양을 그대로 구워서 보관
            // → 토했을 때 임시 도형(공·네모)으로 나오지 않음
            if (visual == null && (c.data == null || c.data.prefab == null) && c.transform.Find("Visual (임시)") == null)
            {
                Transform body = c.gameObject.activeSelf || c.transform.parent == null ? c.transform : c.transform.parent;
                visual = BakeSnapshot(body, "(먹은 " + (c.data != null ? c.data.displayName : c.name) + " 모습 보관)");
                if (visual != null) rootScale = 1f;
            }
        }

        /// body 아래 보이는 메쉬들을 지금 모양 그대로 굳혀서 하나로 묶음 (가운데가 중심점, 숨겨 둠)
        static GameObject BakeSnapshot(Transform body, string name)
        {
            var smrs = body.GetComponentsInChildren<SkinnedMeshRenderer>();
            var mrs = body.GetComponentsInChildren<MeshRenderer>();
            bool any = false; Bounds b = new Bounds();
            foreach (var r in smrs) if (r.enabled && r.sharedMesh != null) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            foreach (var r in mrs) { var f = r.GetComponent<MeshFilter>(); if (r.enabled && f != null && f.sharedMesh != null) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } }
            if (!any) return null;
            Vector3 origin = b.center;
            var root = new GameObject(name);
            root.SetActive(false);
            foreach (var r in smrs)
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                var m = new Mesh(); m.name = r.sharedMesh.name + " (굳힘)";
                r.BakeMesh(m, true);
                var g = new GameObject(r.name);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = r.transform.position - origin;
                g.transform.localRotation = r.transform.rotation;
                g.AddComponent<MeshFilter>().sharedMesh = m;
                g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            foreach (var r in mrs)
            {
                var f = r.GetComponent<MeshFilter>();
                if (!r.enabled || f == null || f.sharedMesh == null) continue;
                var g = new GameObject(r.name);
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = r.transform.position - origin;
                g.transform.localRotation = r.transform.rotation;
                g.transform.localScale = r.transform.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            return root;
        }
    }
}
