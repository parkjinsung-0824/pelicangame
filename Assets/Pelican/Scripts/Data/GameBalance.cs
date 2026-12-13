using UnityEngine;

namespace Pelican
{
    /// 기획서 엑셀(펠리컨_밸런스_초안)의 수치. 이 에셋만 고치면 게임 전체에 반영됩니다.
    [CreateAssetMenu(menuName = "Pelican/Game Balance", fileName = "GameBalance")]
    public class GameBalance : ScriptableObject
    {
        /// 체력·데미지 숫자 배율: 모든 체력(생물·보스·펠리컨)과 모든 데미지(흔들기·크리티컬·총·폭탄·굶주림)에 똑같이 곱함.
        /// 둘 다 같은 배율이라 난이도는 그대로이고 화면에 뜨는 숫자만 커짐. 아래 표의 체력·데미지 값은 이 배율을 곱하기 전 값.
        public const float NumberScale = 10f;

        [Header("등급 기준값 (일반, 희귀, 레어, 에픽, 전설, 신화)")]
        public float[] gradePrice = { 40, 100, 250, 700, 2500, 10000 };
        public float[] gradeHunger = { 8, 15, 25, 40, 70, 120 };
        public float[] gradeHp = { 20, 45, 90, 250, 700, 1000 };

        [Header("종 크기 분류 배율 (S, M, L)")]
        public float[] sizeClassMult = { 0.7f, 1f, 1.4f };

        [Header("크기 빛깔 (보통, 보라, 황금, 네온)")]
        public float[] tierChance = { 0f, 0.08f, 0.02f, 0.002f };
        public float rainTierMultiplier = 2f;
        public float[] tierPriceMult = { 1f, 1.5f, 3f, 10f };
        public float[] tierHpMult = { 1f, 1.3f, 1.6f, 2f };
        public Vector2[] tierSizeRange = { new Vector2(0.8f, 1.2f), new Vector2(1.3f, 1.6f), new Vector2(1.7f, 2.2f), new Vector2(2.5f, 3f) };

        [Header("사냥")]
        public float retryPenalty = 0.1f;
        [Tooltip("여러 번 놓쳐도 가격이 이 비율 밑으로는 안 떨어짐 (0.5 = 최소 절반)")] public float retryPenaltyFloor = 0.5f;
        public float gunPenalty = 0.4f;
        public float cookBonus = 0.3f;
        public float vomitPenalty = 0.1f;
        public float cookTime = 5f;
        public float holdTime = 3f;
        [Tooltip("(사용 안 함) 예전: 이 횟수만큼 놓치면 완전히 도망")] public int maxAttempts = 5;
        [Header("물린 생물의 반항 (몸부림쳐서 빠져나감)")]
        [Tooltip("물자마자 이 시간(초) 동안은 안 빠져나감")] public float struggleGrace = 0.5f;
        [Tooltip("초당 빠져나갈 기본 확률 (내 공격력으로 기준 시간 안에 잡을 수 있는 생물일 때)")] public float struggleBaseRate = 0.05f;
        [Tooltip("기준 시간(초): 생물 남은 체력 ÷ 내 흔들기 공격력이 이 시간보다 길수록(나한테 너무 센 생물일수록) 비례해서 자주 빠져나감")] public float struggleRefKillTime = 3f;
        [Tooltip("공격력 대비 배율의 최소·최대 (너무 약한 생물도 이 이상, 너무 센 생물도 이 이하)")] public Vector2 struggleToughnessClamp = new Vector2(0.3f, 2f);
        [Tooltip("몸 길이 1m당 추가되는 초당 빠져나갈 확률 (클수록 자주 빠져나감)")] public float struggleRatePerMeter = 0.02f;

        [Header("놓친 생물 도주 (시간이 지나 놓쳤을 때)")]
        [Tooltip("평소 속도의 몇 배로 도망가는지")] public float escapeSpeedMult = 2.2f;
        [Tooltip("도주 시간 (초). 이 시간 안에 다시 못 잡으면 완전히 놓침")] public float escapeDuration = 7f;
        [Tooltip("도주 속도 상한: 펠리컨 헤엄 속도의 몇 배까지 (1보다 작아야 쫓아가서 다시 잡을 수 있음)")] public float escapeMaxVsPelican = 0.75f;

        [Header("펠리컨 (1~5배 단계별)")]
        public float[] pelicanHp = { 100, 250, 400, 550, 700 };
        public float[] pelicanHunger = { 100, 150, 200, 300, 400 };
        public float[] shakeDps = { 20, 50, 90, 140, 200 };
        public float[] growthToNext = { 300, 800, 2000, 5000 };
        public int baseInventory = 5;
        public float hungerDecay = 1f;
        [Tooltip("먹었을 때 배고픔이 차는 배율 (1 = 원래 양, 1.5 = 1.5배)")] public float eatHungerMult = 1.5f;
        public float starveDamage = 2f;
        [Tooltip("배고픔이 100%일 때 초당 체력 회복 (최대 체력의 %)")] public float fullRegen = 2f;
        [Tooltip("배고픔이 꽉 찬(100%) 순간부터 이 시간(초) 동안은 배고픔이 줄지 않음")] public float fullHungerHoldTime = 20f;
        [Tooltip("배고픔이 50% 이상이면 초당 체력 회복 (최대 체력의 %, 100%일 때는 fullRegen)")] public float halfHungerRegen = 1f;

        [Header("등장 확률")]
        public int[] gradeOnePercentLevel = { 0, 0, 3, 7, 20, 40 };
        public float[] gradeTargetAt100 = { 0.10f, 0.13f, 0.22f, 0.18f, 0.12f, 0.25f };
        public float[] gradeCurveExp = { 1f, 1f, 1.5f, 1.5f, 1.7f, 2f };
        public float commonShareAt1 = 0.7f;

        [Header("섬 업그레이드 (희귀 물고기 몇 마리 값)")]
        public float upgradeAt1 = 20f;
        public float upgradeAt50 = 50f;
        public float upgradeAt99 = 300f;
        public float earlyCurveExp = 0.8f;
        public int maxIslandLevel = 100;

        [Header("타이머 (초)")]
        public float eagleInterval = 300f;
        public float rainInterval = 1800f;
        public float rainDuration = 60f;
        public float shipInterval = 600f;
        public float shipStay = 300f;

        [Header("독수리")]
        public float eagleHp = 120f;
        public float eagleFleeDamage = 40f;
        [Tooltip("물린 독수리가 위 데미지를 받을 때마다 도망칠 확률 (0~1). 낮을수록 잘 안 도망감")] [Range(0f, 1f)] public float eagleFleeChance = 0.3f;
        public float eaglePeckInterval = 2f;
        public int eaglePecksToKill1x = 6;

        [Header("상점 / 도박")]
        [Range(0, 1)] public float sniperListChance = 0.1f;
        public int shopSlots = 9;
        [Tooltip("도박 결과 배율 (0 = 사라짐, -1 = 넣은 돈으로 살 수 있는 상점 아이템 중 무작위 1개). 아래 확률과 순서대로 짝")] public float[] gambleMultipliers = { 0f, 2f, 3f, 4f, 5f, 10f };
        [Tooltip("도박 결과 확률(%). 위 배율과 순서대로 짝, 합계 100")] public float[] gambleChances = { 30f, 35f, 20f, 10f, 4f, 1f };

        /// 도박 배율 하나 뽑기
        public float RollGamble()
        {
            float total = 0f;
            int n = Mathf.Min(gambleMultipliers.Length, gambleChances.Length);
            for (int i = 0; i < n; i++) total += Mathf.Max(0f, gambleChances[i]);
            if (total <= 0f) return 0f;
            float r = Random.value * total;
            for (int i = 0; i < n; i++) { r -= Mathf.Max(0f, gambleChances[i]); if (r <= 0f) return gambleMultipliers[i]; }
            return gambleMultipliers[n - 1];
        }

        [Header("바다 확장")]
        [Tooltip("보트 속도 (m/s)")] public float boatSpeed = 15f;
        [Tooltip("집 섬에서 퀘스트 섬 1~5번까지 거리 (m)")] public float[] questIslandDistance = { 450f, 790f, 1130f, 1460f, 1800f };
        [Tooltip("등급별 기본 가중치. 구역에서 허용된 등급까지만 나옴 (집 근처 1~2등급, 1번 섬 근처 3등급까지 ... 5번 섬 근처 6등급까지)")] public float[] zoneGradeWeights = { 60f, 25f, 9f, 4f, 1.5f, 0.5f };
        [Tooltip("그 구역에서 새로 나오는 가장 높은 등급의 가중치 배율 (멀리 갈수록 희귀한 게 많음)")] public float zoneTopGradeBoost = 3f;
        [Tooltip("집 섬에서 이 거리(m) 넘게 멀어지면 집 방향 표시")] public float boatHomeNavDistance = 100f;

        [Header("보물상자 (한 번 열면 끝)")]
        public float[] chestMoneyMin = { 1000f, 2000f, 4000f, 7000f };
        public float[] chestMoneyMax = { 2000f, 4000f, 7000f, 10000f };
        [Tooltip("위 금액 구간별 확률(%)")] public float[] chestChances = { 60f, 25f, 12f, 3f };

        [Header("새 아이템")]
        [Tooltip("스테로이드: 현재 몸 크기의 몇 % 커지는지")] public float steroidGrowth = 0.08f;
        [Tooltip("미끼(바다에 던진 버섯): 효과 시간(초)")] public float wormDuration = 20f;
        [Tooltip("미끼(바다에 던진 버섯): 모여드는 물고기 수")] public int wormFishCount = 3;
        [Tooltip("미끼(바다에 던진 버섯): 구역보다 몇 단계 희귀하게")] public int wormZoneBonus = 0;
        [Tooltip("미끼(바다에 던진 버섯): 크기 등급(보라·금색·네온) 확률 배율")] public float wormTierMult = 1.2f;
        [Tooltip("폭탄: 폭발 반경 (m)")] public float bombRadius = 6f;
        [Tooltip("폭탄: 데미지 (이보다 체력이 많은 보스·큰 생물은 데미지만 입음)")] public float bombDamage = 300f;
        [Tooltip("폭탄: 던진 뒤 터지기까지 (초) — 그 전에 물에 닿으면 바로 터짐")] public float bombFuse = 2f;

        /// 집 섬에서 거리 → 구역 (0 = 집 근처, 1 = 1번 섬 근처 ... 5 = 5번 섬 근처)
        public int ZoneOf(float distFromHome)
        {
            int z = 0;
            for (int i = 0; i < questIslandDistance.Length; i++)
            {
                float prev = i == 0 ? 0f : questIslandDistance[i - 1];
                float edge = i == 0 ? questIslandDistance[0] * 0.6f : (prev + questIslandDistance[i]) * 0.5f;
                if (distFromHome >= edge) z = i + 1;
            }
            return z;
        }

        /// 구역별 등급 확률 (구역 z 이면 z+2 등급까지)
        public float[] ZoneGradeProbabilities(int zone)
        {
            var p = new float[6];
            int top = Mathf.Clamp(zone + 1, 1, 5);
            float total = 0f;
            for (int g = 0; g <= top; g++)
            {
                p[g] = zoneGradeWeights[g] * (g == top && zone > 0 ? zoneTopGradeBoost : 1f);
                total += p[g];
            }
            for (int g = 0; g < 6; g++) p[g] /= Mathf.Max(0.0001f, total);
            return p;
        }

        [Header("보물상자 거리 보정 (집 섬에서 멀수록 많이)")]
        [Tooltip("집 섬에서 이 거리(m) 이상 떨어지면 최대 배율")] public float chestFarDistance = 3000f;
        [Tooltip("집 섬 바로 옆 상자 금액 배율")] public float chestNearMult = 0.25f;
        [Tooltip("가장 먼 상자 금액 배율")] public float chestFarMult = 2.5f;

        /// 그 위치 상자의 금액: 확률로 뽑은 금액 × 집 섬(원점)에서의 거리 배율
        public int ChestMoneyAt(Vector3 pos)
        {
            float d = new Vector2(pos.x, pos.z).magnitude;
            float m = Mathf.Lerp(chestNearMult, chestFarMult, Mathf.Clamp01(d / Mathf.Max(1f, chestFarDistance)));
            return Mathf.Max(10, Mathf.RoundToInt(RollChestMoney() * m / 10f) * 10);
        }

        public int RollChestMoney()
        {
            float total = 0f;
            for (int i = 0; i < chestChances.Length; i++) total += chestChances[i];
            float r = Random.value * total;
            for (int i = 0; i < chestChances.Length; i++)
            {
                r -= chestChances[i];
                if (r <= 0f || i == chestChances.Length - 1) return Mathf.RoundToInt(Random.Range(chestMoneyMin[i], chestMoneyMax[i]) / 10f) * 10;
            }
            return 1000;
        }

        public float RareUnit { get { return gradePrice[1]; } }

        public float UpgradePriceRare(int level)
        {
            level = Mathf.Clamp(level, 1, 99);
            if (level <= 50) return upgradeAt1 + (upgradeAt50 - upgradeAt1) * Mathf.Pow((level - 1) / 49f, earlyCurveExp);
            return upgradeAt50 * Mathf.Pow(upgradeAt99 / upgradeAt50, (level - 50) / 49f);
        }

        public int UpgradePriceCoins(int level) { return Mathf.RoundToInt(UpgradePriceRare(level) * RareUnit); }
        public float ShopMultiplier(int level) { return UpgradePriceRare(level) / UpgradePriceRare(1); }

        public float[] GradeProbabilities(int level)
        {
            var p = new float[6];
            float high = 0f;
            for (int g = 2; g < 6; g++)
            {
                float t = Mathf.Max(1, gradeOnePercentLevel[g]);
                float v = level < t
                    ? 0.01f * Mathf.Pow(level / t, 4f)
                    : 0.01f + (gradeTargetAt100[g] - 0.01f) * Mathf.Pow((level - t) / Mathf.Max(1f, 100f - t), gradeCurveExp[g]);
                p[g] = v; high += v;
            }
            float rest = Mathf.Max(0f, 1f - high);
            float c100 = gradeTargetAt100[0] / Mathf.Max(0.0001f, gradeTargetAt100[0] + gradeTargetAt100[1]);
            float share = commonShareAt1 + (c100 - commonShareAt1) * (level - 1) / 99f;
            p[0] = rest * share;
            p[1] = rest - p[0];
            return p;
        }

        public float Interp(float[] arr, float size)
        {
            float s = Mathf.Clamp(size, 1f, 5f) - 1f;
            int i = Mathf.Min(Mathf.FloorToInt(s), arr.Length - 2);
            return Mathf.Lerp(arr[i], arr[i + 1], s - i);
        }
    }
}
