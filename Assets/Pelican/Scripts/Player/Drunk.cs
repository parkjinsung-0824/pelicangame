using UnityEngine;

namespace Pelican
{
    /// 술 취함 (소주·맥주): 펠리컨이 헤롱헤롱(몸이 흔들리고 걷는 방향이 휘청), 화면도 어지러움.
    /// 소주 1병 = 취기 1, 맥주 1캔 = 0.5. 10초마다 1씩 깸.
    /// 취기가 5 이상이면 쓰러졌다가 5초 뒤 일어나고 술이 다 깸
    public class Drunk : MonoBehaviour
    {
        /// 지금 취기 (소주 병 수)
        public static float Level { get; private set; }
        /// 취기 1이 깨는 데 걸리는 시간 (초)
        public static float soberSeconds = 10f;
        /// 이만큼 마시면 쓰러짐
        public static float passOutLevel = 5f;
        /// 쓰러져 있는 시간 (초)
        public static float passOutSeconds = 5f;
        /// 이 취기에서 흔들림이 가장 셈
        public static float fullLevel = 4f;

        static Drunk inst;
        static float passOutUntil = -1f;
        static float vis; // 화면·몸에 보이는 세기 (0~1, 부드럽게 따라감)
        static float collapse; // 쓰러진 정도 (0 서 있음 ~ 1 옆으로 누움)

        /// 술에 취해 쓰러져 있는 중 (움직이기·물기 등 못 함)
        public static bool PassedOut { get { return passOutUntil >= 0f; } }
        /// 쓰러진 정도 (몸 기울이기용, 0~1)
        public static float Collapse { get { return collapse; } }

        /// 새 게임·이어하기·씬이 바뀔 때 취기를 0으로 (전 판 취기가 넘어오지 않게)
        public static void ResetAll()
        {
            Level = 0f; passOutUntil = -1f; vis = 0f; collapse = 0f;
        }

        /// 술에 취해 쓰러지는 순간 (펠리컨이 먹었던 생물을 토함)
        public static event System.Action OnPassOut;

        public static void Drink(float units)
        {
            if (inst == null) inst = new GameObject("Drunk (취기)").AddComponent<Drunk>();
            Level += units;
            if (Level >= passOutLevel && passOutUntil < 0f)
            {
                var gm = GameManager.I;
                passOutUntil = Time.time + passOutSeconds; // 옆으로 픽 쓰러짐 (움직이지 못함)
                if (gm != null) gm.Toast("필름이 끊겼다...");
                if (OnPassOut != null) OnPassOut();
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var gm = GameManager.I;
            if (gm != null && gm.player != null && gm.player.IsDead) { Level = 0f; passOutUntil = -1f; }
            if (passOutUntil >= 0f) { if (Time.time >= passOutUntil) { passOutUntil = -1f; Level = 0f; } } // 일어나면 술이 다 깸
            else Level = Mathf.Max(0f, Level - dt / soberSeconds);
            vis = Mathf.MoveTowards(vis, Mathf.Clamp01(Level / fullLevel), dt * 0.6f);
            collapse = Mathf.MoveTowards(collapse, PassedOut ? 1f : 0f, dt * (PassedOut ? 2.5f : 1.2f)); // 픽 쓰러지고, 천천히 일어남
        }

        /// 화면 어지러움 (위아래·좌우·기울기, 도)
        public static Vector3 CameraSway
        {
            get
            {
                float a = vis; if (a <= 0.001f) return Vector3.zero;
                float t = Time.time;
                return new Vector3(Mathf.Sin(t * 0.7f) * 3f * a, Mathf.Sin(t * 0.53f + 1f) * 5f * a, Mathf.Sin(t * 0.9f) * 9f * a + Mathf.Sin(t * 2.1f) * 2f * a);
            }
        }

        /// 펠리컨 몸 좌우 흔들림 (도)
        public static float BodyRoll { get { float a = vis; if (a <= 0.001f) return 0f; float t = Time.time; return Mathf.Sin(t * 1.3f) * 16f * a + Mathf.Sin(t * 3.1f) * 4f * a; } }

        /// 걷는 방향이 이리저리 휘청
        public static Vector3 Steer(Vector3 dir)
        {
            float a = vis; if (a <= 0.001f || dir.sqrMagnitude < 1e-4f) return dir;
            float t = Time.time;
            return Quaternion.Euler(0f, Mathf.Sin(t * 0.8f) * 40f * a + Mathf.Sin(t * 2.2f) * 12f * a, 0f) * dir;
        }
    }
}
