using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 슬롯머신: 돈을 [Q]로 던져 넣으면(기계 둘레 트리거에 돈이 닿으면) 알아서 돌아감 → 레버가 당겨지고, 머리 위 랜턴이 번쩍이며 릴 3개가 돌다가 하나씩 멈춤 → 결과만큼 돈(또는 생물·아이템)이 앞으로 뿅 튀어나옴.
    /// 결과 확률은 GameBalance 의 gambleMultipliers / gambleChances (0 = 꽝, 0.5 = 절반, -1 = 건 돈에 맞는 생물이나 아이템)
    public class SlotMachine : Interactable
    {
        [Tooltip("레버 (자식 'Lever', 아래쪽이 회전 중심)")] public Transform lever;
        [Tooltip("릴 3개 (자식 'Reel_1~3', 가운데가 회전 중심)")] public Transform[] reels;
        [Tooltip("머리 위 랜턴 (자식 'Lamp')")] public Renderer lamp;
        [Tooltip("결과가 튀어나오는 곳 (비우면 앞쪽 아래 돈 받는 곳)")] public Transform outlet;
        [Tooltip("레버를 당기는 각도")] public float leverAngle = 55f;
        [Tooltip("릴이 도는 시간 (첫 릴이 멈출 때까지, 초). 나머지는 조금씩 늦게 멈춤")] public float spinTime = 1.6f;
        [Tooltip("릴 그림 한 칸 각도 (위·아래 그림이 가운데로 오는 회전)")] public float symbolStep = 38f;
        [Tooltip("랜턴 불빛 색")] public Color lampColor = new Color(1f, 0.15f, 0.1f);

        bool busy;
        Light lampLight;
        Material lampMat;
        readonly List<Material> bulbs = new List<Material>(); readonly List<Color> bulbCols = new List<Color>(); // 머리 쪽 전구들 (같이 번쩍임)
        Quaternion leverRest;
        Quaternion[] reelRest;

        GameManager GM { get { return GameManager.I; } }

        void Start()
        {
            if (lever == null) lever = transform.Find("Lever") ?? FindDeep("Lever");
            if (reels == null || reels.Length == 0) reels = new[] { FindDeep("Reel_1"), FindDeep("Reel_2"), FindDeep("Reel_3") };
            if (lamp == null) { var l = FindDeep("Lamp"); if (l != null) lamp = l.GetComponent<Renderer>(); }
            if (lever != null) leverRest = lever.localRotation;
            reelRest = new Quaternion[reels.Length];
            for (int i = 0; i < reels.Length; i++) if (reels[i] != null) reelRest[i] = reels[i].localRotation;
            if (lamp != null)
            {
                lampMat = lamp.material; // 이 기계만의 재질 (불 켤 때 빛나게)
                lampMat.EnableKeyword("_EMISSION");
                lampMat.SetColor("_EmissionColor", Color.black);
                var lg = new GameObject("랜턴 불빛");
                lg.transform.SetParent(lamp.transform, false);
                lg.transform.localPosition = Vector3.up * 0.15f;
                lampLight = lg.AddComponent<Light>();
                lampLight.type = LightType.Point; lampLight.color = lampColor; lampLight.range = 10f; lampLight.intensity = 0f; lampLight.shadows = LightShadows.None;
            }
            // 머리 쪽 전구 재질 (Light·LightBlue)도 이 기계만의 것으로 바꿔서 같이 켬
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r == lamp) continue;
                var mats = r.sharedMaterials; bool any = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith("Light")) { mats[i] = new Material(mats[i]); mats[i].EnableKeyword("_EMISSION"); bulbs.Add(mats[i]); bulbCols.Add(mats[i].GetColor("_BaseColor")); mats[i].SetColor("_EmissionColor", Color.black); any = true; }
                if (any) r.materials = mats;
            }
        }

        Transform FindDeep(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        WorldItem HeldCoin(PelicanInteractor who)
        {
            if (who == null || who.heldItem == null || who.handGrab) return null;
            return who.heldItem.kind == ItemKind.Coin ? who.heldItem : null;
        }

        public override string Prompt { get { return busy ? "" : "Bring coins and toss them in with [Q]"; } }

        /// 펠리컨이 돈을 물고 이 근처에 있으면 (돈 안내 글자를 '던져 넣기'로 바꿀 때 씀)
        public static SlotMachine Near(Vector3 p, float size)
        {
            foreach (var it in All) { var sm = it as SlotMachine; if (sm == null || !sm.isActiveAndEnabled) continue; Vector3 d = sm.transform.position - p; d.y = 0f; if (d.magnitude < sm.range * Mathf.Max(1f, size)) return sm; }
            return null;
        }

        // ---------- 돈 받기: 던진 돈이 기계에 닿으면 먹음 ----------
        readonly Dictionary<WorldItem, float> ignore = new Dictionary<WorldItem, float>(); // 기계가 뱉은 건 잠깐 무시

        void OnTriggerEnter(Collider other) { Take(other); }
        void OnTriggerStay(Collider other) { Take(other); }

        void Take(Collider other)
        {
            var w = other.GetComponentInParent<WorldItem>();
            if (w == null || w.kind != ItemKind.Coin || !w.OnGround || w.coinAmount <= 0) return;
            float until; if (ignore.TryGetValue(w, out until) && Time.time < until) return;
            if (busy) { Spit(w); return; } // 도는 중엔 다시 뱉음
            int bet = w.coinAmount;
            w.held = true; // 같은 프레임 중복 방지
            Destroy(w.gameObject);
            StartCoroutine(Play(bet));
        }

        void Spit(WorldItem w)
        {
            Vector3 vel; w.transform.position = OutPos(out vel);
            if (w.rb != null) w.rb.linearVelocity = vel;
            ignore[w] = Time.time + 2.5f;
        }

        public override void Interact(PelicanInteractor who) { if (!busy) GM.Toast("돈을 부리로 물고 와서 [Q]로 슬롯머신에 던져 넣으세요"); }

        IEnumerator Play(int bet)
        {
            busy = true;
            float mult = GM.balance.RollGamble();
            // 멈출 그림: 꽝·0.5배면 가운데 줄이 안 맞게(릴마다 위·가운데·아래 그림 중 하나, 셋 다 7 은 안 됨), 아니면 7·7·7
            var stopAt = new float[reels.Length];
            if (mult >= 0f && mult < 1f) // 꽝·0.5배 (돈을 잃는 결과)
            {
                bool any = false;
                while (!any) { for (int i = 0; i < stopAt.Length; i++) { int k = Random.Range(-1, 2); stopAt[i] = k * symbolStep; if (k != 0) any = true; } }
            }
            // 레버 당기기
            yield return Lever(0f, leverAngle, 0.18f);
            StartCoroutine(Lever(leverAngle, 0f, 0.35f));
            // 랜턴 켜고 릴 돌리기 (왼쪽부터 하나씩 멈춤)
            float t = 0f, total = spinTime + 0.45f * (reels.Length - 1) + 0.3f;
            var spin = new float[reels.Length];
            while (t < total)
            {
                t += Time.deltaTime;
                for (int i = 0; i < reels.Length; i++)
                {
                    if (reels[i] == null) continue;
                    float stop = spinTime + 0.45f * i;
                    float speed = t < stop ? 1440f : 0f;
                    if (t >= stop && spin[i] > 0f) { spin[i] = 0f; reels[i].localRotation = reelRest[i] * Quaternion.Euler(stopAt[i], 0f, 0f); continue; } // 딱 멈춤 (정해진 그림이 가운데로)
                    if (speed > 0f) { spin[i] += speed * Time.deltaTime; reels[i].localRotation = reelRest[i] * Quaternion.Euler(spin[i], 0f, 0f); }
                }
                Lamp(0.5f + 0.5f * Mathf.Sin(t * 22f));
                yield return null;
            }
            // 결과
            bool good = mult < 0f || mult >= 1f;
            for (float k = 0f; k < 0.9f; k += Time.deltaTime) { Lamp(good ? (Mathf.Repeat(k * 6f, 1f) < 0.5f ? 1f : 0.2f) : 1f - k / 0.9f); yield return null; }
            Payout(bet, mult);
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) { Lamp(good ? 1f - k / 0.6f : 0f); yield return null; }
            busy = false;
            Lamp(0f); // 전구까지 전부 끔
            for (int i = 0; i < reels.Length; i++) if (reels[i] != null) reels[i].localRotation = reelRest[i] * Quaternion.Euler(stopAt[i], 0f, 0f); // 다음 판 전까지 그 그림 그대로
        }

        IEnumerator Lever(float from, float to, float time)
        {
            if (lever == null) yield break;
            for (float k = 0f; k < time; k += Time.deltaTime) { lever.localRotation = leverRest * Quaternion.Euler(Mathf.Lerp(from, to, k / time), 0f, 0f); yield return null; }
            lever.localRotation = leverRest * Quaternion.Euler(to, 0f, 0f);
        }

        void Lamp(float k)
        {
            if (lampMat != null) lampMat.SetColor("_EmissionColor", lampColor * (14f * k));
            if (lampLight != null) lampLight.intensity = 9f * k;
            for (int i = 0; i < bulbs.Count; i++) bulbs[i].SetColor("_EmissionColor", bulbCols[i] * (3f * (i % 2 == 0 ? k : 1f - k) * (k > 0.001f || busy ? 1f : 0f)));
        }

        Vector3 OutPos(out Vector3 vel)
        {
            Vector3 p = outlet != null ? outlet.position : transform.TransformPoint(new Vector3(0f, 0.5f, 1.3f));
            Vector3 dir = transform.forward;
            var pl = GM.player;
            if (pl != null) { var d = pl.transform.position - p; d.y = 0f; if (d.sqrMagnitude > 0.01f) dir = Vector3.Slerp(dir, d.normalized, 0.5f).normalized; }
            vel = dir * 2.2f + Vector3.up * 3f;
            return p;
        }

        void Say(string s, Color col) { DamagePopup.SpawnText(transform.position + Vector3.up * 2.4f * Mathf.Max(1f, transform.lossyScale.y), s, col, 2.4f, 3f); }

        void Payout(int bet, float mult)
        {
            Vector3 vel; Vector3 pos = OutPos(out vel);
            if (mult < 0f) { Prize(bet, pos, vel); return; }
            int win = Mathf.RoundToInt(bet * mult);
            string head = "×" + mult.ToString("0.#") + "  " + bet.ToString("N0") + " → " + win.ToString("N0") + " coins";
            if (win <= 0) { Say("Miss!\n-" + bet.ToString("N0") + " coins", new Color(1f, 0.35f, 0.3f)); GM.Toast("꽝! " + bet.ToString("N0") + "원이 사라졌다"); return; }
            var w = GM.SpawnCoins(pos, win); if (w.rb != null) w.rb.linearVelocity = vel; ignore[w] = Time.time + 2.5f;
            Say(head, mult >= 1f ? new Color(0.45f, 1f, 0.45f) : Color.white);
            GM.Toast("슬롯머신 " + head);
        }

        /// 건 돈에 맞는 생물(시체)이나 아이템이 나옴 (반반)
        void Prize(int bet, Vector3 pos, Vector3 vel)
        {
            var items = new List<ShopItemData>();
            foreach (var d in GM.database.shopItems)
            {
                if (d == null || d.kind == ItemKind.IslandUpgrade || d.kind == ItemKind.Boat || d.kind == ItemKind.Map || d.kind == ItemKind.Bait) continue;
                int price = d.fixedPrice > 0 ? d.fixedPrice : Mathf.RoundToInt(d.priceRareUnits * GM.balance.RareUnit);
                if (price <= bet) items.Add(d);
            }
            bool giveItem = items.Count > 0 && Random.value < 0.5f;
            if (!giveItem)
            {
                var c = PrizeCreature(bet, pos);
                if (c != null)
                {
                    var w = c.GetComponent<WorldItem>(); if (w != null && w.rb != null) w.rb.linearVelocity = vel;
                    Say(c.data.displayName + " (" + c.Price.ToString("N0") + " coins)", new Color(0.5f, 0.85f, 1f));
                    GM.Toast("슬롯머신에서 " + c.data.displayName + "이(가) 나왔다!");
                    return;
                }
                if (items.Count == 0) { var m = GM.SpawnCoins(pos, bet); if (m.rb != null) m.rb.linearVelocity = vel; ignore[m] = Time.time + 2.5f; Say("Break even " + bet.ToString("N0") + " coins", Color.white); return; }
            }
            var it = items[Random.Range(0, items.Count)];
            var wi = GM.SpawnShopItem(it, pos); if (wi != null && wi.rb != null) wi.rb.linearVelocity = vel;
            Say(it.displayName + "!", new Color(0.5f, 0.85f, 1f));
            GM.Toast("슬롯머신에서 " + it.displayName + "이(가) 나왔다!");
        }

        /// 값이 건 돈에 가장 가까운 생물을 골라 시체로 내보냄 (크기로 값을 맞춤)
        Creature PrizeCreature(int bet, Vector3 pos)
        {
            var B = GM.balance; var sp = Spawner.I;
            if (sp == null) return null;
            var fit = new List<KeyValuePair<CreatureData, float>>();
            CreatureData best = null; float bestSize = 1f, bestErr = float.MaxValue;
            foreach (var d in GM.database.creatures)
            {
                if (d == null || d.habitat == Habitat.Sky) continue;
                float unit = B.gradePrice[(int)d.grade] * B.sizeClassMult[(int)d.sizeClass];
                if (unit <= 0f) continue;
                float size = bet / unit;
                if (size >= 0.8f && size <= 3f) fit.Add(new KeyValuePair<CreatureData, float>(d, size));
                float cs = Mathf.Clamp(size, 0.8f, 3f), err = Mathf.Abs(unit * cs - bet);
                if (err < bestErr) { bestErr = err; best = d; bestSize = cs; }
            }
            if (fit.Count > 0) { var k = fit[Random.Range(0, fit.Count)]; best = k.Key; bestSize = k.Value; }
            if (best == null) return null;
            var tier = bestSize >= 2.5f ? SizeTier.Neon : bestSize >= 1.7f ? SizeTier.Gold : bestSize >= 1.3f ? SizeTier.Purple : SizeTier.Normal;
            var c = sp.Spawn(best, pos, bestSize, tier);
            c.MakeCorpse(false);
            return c;
        }

        void OnDrawGizmosSelected()
        {
            Vector3 v; Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(outlet != null ? outlet.position : transform.TransformPoint(new Vector3(0f, 0.5f, 0.75f)), 0.15f);
        }
    }
}
