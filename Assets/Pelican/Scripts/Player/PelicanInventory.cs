using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 인벤토리 (5칸). 한 칸에 같은 물건을 개수 제한 없이 쌓을 수 있음
    /// (생물은 같은 종 + 같은 상태(구움/날것)끼리, 지도는 같은 섬끼리). 돈은 넣을 수 없음
    public class PelicanInventory : MonoBehaviour
    {
        public const int Max = 9;
        /// 칸마다 맨 위(대표) 물건. 비면 null
        [System.NonSerialized] public WorldItem[] slots = new WorldItem[Max];
        /// 같은 칸에 더 쌓여 있는 물건들 (대표 물건 아래)
        readonly List<WorldItem>[] extra = new List<WorldItem>[Max];

        PelicanStats stats;
        void Awake()
        {
            stats = GetComponent<PelicanStats>();
            for (int i = 0; i < Max; i++) extra[i] = new List<WorldItem>();
        }

        List<WorldItem> Extra(int i) { if (extra[i] == null) extra[i] = new List<WorldItem>(); return extra[i]; }

        public int Capacity { get { return stats != null ? stats.InventoryCapacity : 5; } }

        /// i번 칸에 쌓인 개수
        public int Count(int i)
        {
            if (i < 0 || i >= Max || slots[i] == null) return 0;
            var e = Extra(i); e.RemoveAll(x => x == null);
            return 1 + e.Count;
        }

        /// 칸에 넣을 수 없는 물건 (돈, 생물). 탄약은 칸에 보관만 됨 (장전엔 안 쓰임, 꺼내서 E 로 총알 주머니에 넣어야 씀)
        public static bool CanStore(WorldItem w) { return w != null && w.kind != ItemKind.Coin && w.kind != ItemKind.Corpse; }

        // ---------- 총알 주머니 (화면에 칸은 없음, 총을 들면 오른쪽 아래에 가진 총알 수가 보임) ----------
        readonly Dictionary<ItemKind, int> rounds = new Dictionary<ItemKind, int>();

        /// 이 총 총알이 몇 발 있는지
        public int Rounds(ItemKind gun) { int n; return rounds.TryGetValue(gun, out n) ? n : 0; }

        /// 총알 n 발 넣기
        public void AddRounds(ItemKind gun, int n) { if (n > 0) rounds[gun] = Rounds(gun) + n; }

        /// 총알을 최대 n 발 꺼냄 (꺼낸 수를 돌려줌)
        public int TakeRounds(ItemKind gun, int n)
        {
            int got = Mathf.Clamp(n, 0, Rounds(gun));
            rounds[gun] = Rounds(gun) - got;
            return got;
        }

        /// 같은 칸에 쌓을 수 있는지
        public static bool SameStack(WorldItem a, WorldItem b)
        {
            if (a == null || b == null || a.kind != b.kind) return false;
            switch (a.kind)
            {
                case ItemKind.Coin:
                case ItemKind.Prince: return false;
                case ItemKind.Corpse:
                    return a.creature != null && b.creature != null && a.creature.data == b.creature.data && a.creature.cooked == b.creature.cooked;
                case ItemKind.Map: return a.mapIndex == b.mapIndex;
                case ItemKind.Bait: return a.baitIsland == b.baitIsland;
            }
            if (a.cookedItem != b.cookedItem) return false; // 구운 버섯과 날버섯은 따로
            return a.shopData == b.shopData;
        }

        /// i번 칸에 넣기 (비었거나 같은 물건이면 쌓음). 넣었으면 true
        public bool Add(int i, WorldItem w)
        {
            if (!CanStore(w) || i < 0 || i >= Max) return false;
            if (slots[i] == null) slots[i] = w;
            else if (SameStack(slots[i], w)) Extra(i).Add(w);
            else return false;
            w.Store();
            return true;
        }

        /// 넣을 칸 찾기: 같은 물건이 있는 칸 먼저, 없으면 빈 칸. 없으면 -1
        public int FindSlotFor(WorldItem w)
        {
            if (!CanStore(w)) return -1;
            for (int i = 0; i < Capacity; i++) if (slots[i] != null && SameStack(slots[i], w)) return i;
            for (int i = 0; i < Capacity; i++) if (slots[i] == null) return i;
            return -1;
        }

        /// i번 칸에서 하나 꺼냄 (없으면 null)
        public WorldItem TakeOne(int i)
        {
            if (i < 0 || i >= Max || slots[i] == null) return null;
            var e = Extra(i); e.RemoveAll(x => x == null);
            if (e.Count > 0) { var w = e[e.Count - 1]; e.RemoveAt(e.Count - 1); return w; }
            var top = slots[i]; slots[i] = null;
            return top;
        }

        /// 칸에서 이 물건을 뺌 (맨 위면 아래 쌓인 게 올라옴). 있었으면 true
        public bool Remove(WorldItem w)
        {
            if (w == null) return false;
            for (int i = 0; i < Max; i++)
            {
                var e = Extra(i);
                if (slots[i] == w)
                {
                    e.RemoveAll(x => x == null);
                    if (e.Count > 0) { slots[i] = e[e.Count - 1]; e.RemoveAt(e.Count - 1); }
                    else slots[i] = null;
                    return true;
                }
                if (e.Remove(w)) return true;
            }
            return false;
        }

        /// 칸에 남아 있으면 안 되는 것 정리: 없어진 것(먹기·사용·팔기), 바닥에 떨어진 것(던지기·놓기).
        /// 부리에 물고 있는 선택 칸 물건(equipped)은 그대로 둠
        public void Cleanup(WorldItem equipped)
        {
            for (int i = 0; i < Max; i++)
            {
                var e = Extra(i);
                e.RemoveAll(x => x == null || (!x.stored && x != equipped));
                var w = slots[i];
                if (w == null || (!w.stored && w != equipped))
                {
                    if (e.Count > 0) { slots[i] = e[e.Count - 1]; e.RemoveAt(e.Count - 1); }
                    else slots[i] = null;
                }
            }
        }

        /// 이 물건이 들어 있는 칸 (-1 = 없음)
        public int SlotOf(WorldItem w)
        {
            if (w == null) return -1;
            for (int i = 0; i < Max; i++) if (slots[i] == w || Extra(i).Contains(w)) return i;
            return -1;
        }

        /// 이 종류 물건 하나를 없앰 (퀘스트에서 가져갈 때). 있었으면 true
        public bool RemoveOneOfKind(ItemKind kind)
        {
            for (int i = 0; i < Max; i++)
                if (slots[i] != null && slots[i].kind == kind) { var w = TakeOne(i); if (w != null) Destroy(w.gameObject); return true; }
            return false;
        }

        public void DropAll(Vector3 pos)
        {
            for (int i = 0; i < Max; i++)
            {
                WorldItem w;
                while ((w = TakeOne(i)) != null)
                {
                    w.transform.position = pos + new Vector3(Random.Range(-1f, 1f), 0.5f, Random.Range(-1f, 1f));
                    w.deathDrop = true;
                    w.Drop(new Vector3(Random.Range(-2f, 2f), 3f, Random.Range(-2f, 2f)));
                }
            }
        }
    }
}
