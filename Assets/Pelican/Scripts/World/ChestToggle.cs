using UnityEngine;

namespace Pelican
{
    /// 열고 닫을 수 있는 상자: E로 열기/닫기 (뚜껑이 경첩을 축으로 천천히 돌아감)
    /// 처음에는 닫혀 있고, 처음 열 때 한 번만 코인과 아이템 하나가 튀어나옴 (그 뒤로는 열고 닫기만 됨)
    /// 뚜껑은 씬에 놓인 '열린 모양'을 기준으로, 경첩 점을 축으로 X 방향으로 돌려서 닫음
    [ExecuteAlways]
    public class ChestToggle : Interactable
    {
        [Tooltip("뚜껑 오브젝트")] public Transform lid;
        [Tooltip("경첩 위치 (상자 로컬 좌표)")] public Vector3 hingePoint = new Vector3(0f, 2.88f, -5.07f);
        [Tooltip("닫을 때 뚜껑을 돌리는 각도 (X축, 도)")] public float closedAngle = 83.5f;
        [Tooltip("뚜껑 여닫는 빠르기")] public float speed = 6f;
        [Tooltip("고정 금액 (0이면 GameBalance 보물상자 확률로 무작위, 집 섬에서 멀수록 많이)")] public int fixedMoney;
        [Tooltip("코인이 나오는 높이 (상자 위치 기준, m)")] public float coinHeight = 0.8f;
        [Tooltip("처음 열 때 황금 열쇠도 나옴 (해적선 가장 안쪽 상자, 게임 전체에서 한 번만)")] public bool goldKeyInside;

        [Tooltip("지금 열려 있는지 (처음엔 닫힘)")] public bool open;
        [Tooltip("이미 돈을 줬는지 (처음 한 번만)")] public bool paid;

        [SerializeField, HideInInspector] Vector3 lidOpenPos;
        [SerializeField, HideInInspector] Quaternion lidOpenRot = Quaternion.identity;
        [SerializeField, HideInInspector] bool captured;
        float angle = -1f;

        /// 지금 뚜껑 모양(열린 모양)을 기준으로 저장
        public void CaptureOpenPose()
        {
            if (lid == null) return;
            lidOpenPos = lid.localPosition; lidOpenRot = lid.localRotation; captured = true;
        }

        protected override void OnEnable()
        {
            base.OnEnable(); // E 상호작용 목록에 등록
            if (!captured) CaptureOpenPose();
            angle = open ? 0f : closedAngle;
            Apply();
        }

        /// 열쇠가 있어야 처음 열 수 있음 (1번 NPC 섬 상자: StoryManager 가 게임 시작 때 잠금). 열쇠로 열면 열쇠는 사라지고 그 뒤론 자유롭게 여닫음
        [System.NonSerialized] public bool needsKey;
        /// 열쇠로 연 상자 보상: 돈 배율, 나오는 물건 수
        public static float keyMoneyMult = 2f;
        public static int keyLootCount = 3;
        bool openedWithKey;

        public override float MaxHeightDiff { get { return 1.8f; } } // 상자보다 한참 위(위층 갑판 등)에선 안 열림

        public override string Prompt
        {
            get
            {
                if (needsKey)
                {
                    var gm = GameManager.I;
                    var who = gm != null && gm.player != null ? gm.player.GetComponent<PelicanInteractor>() : null;
                    return who != null && who.HasKey() ? "[E] Unlock with key" : "Locked (needs a key)";
                }
                return open ? "[E] Close chest" : "[E] Open chest";
            }
        }

        public override void Interact(PelicanInteractor who)
        {
            if (needsKey)
            {
                if (who == null || !who.UseKey()) return; // 열쇠 없으면 안 열림 (안내 글자만)
                needsKey = false; openedWithKey = true;
                if (StoryManager.I != null) StoryManager.I.OnChestUnlocked(this);
                open = false; // 아래에서 열림
            }
            open = !open;
            if (open && !paid)
            {
                paid = true;
                var gm = GameManager.I;
                int money = fixedMoney > 0 ? fixedMoney : gm.balance.ChestMoneyAt(transform.position); // 집 섬에서 멀수록 많이
                if (openedWithKey) money = Mathf.RoundToInt(money * keyMoneyMult); // 열쇠로 연 상자: 돈 2배
                Vector3 pos = transform.position + Vector3.up * coinHeight;
                var w = gm.SpawnCoins(pos, money);
                if (w != null && w.rb != null) w.rb.linearVelocity = Vector3.up * 4f + Random.insideUnitSphere;
                gm.Toast("상자에서 코인 " + money + " 이(가) 나왔다!");
                int loot = openedWithKey ? keyLootCount : 1; // 열쇠로 연 상자: 물건 여러 개
                for (int k = 0; k < loot; k++) TreasureChest.DropLoot(pos + Random.insideUnitSphere * 0.3f); // 아이템 (비쌀수록 드묾)
                if (goldKeyInside && StoryManager.I != null) StoryManager.I.GiveShipGoldKey(pos + Vector3.up * 0.3f);
            }
        }

        void Update()
        {
            float target = open ? 0f : closedAngle;
            if (!Application.isPlaying) angle = target; // 에디터에선 바로 그 모양으로
            else angle = Mathf.Lerp(angle, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
            Apply();
        }

        void Apply()
        {
            if (lid == null || !captured) return;
            var r = Quaternion.Euler(angle, 0f, 0f);
            lid.localPosition = hingePoint + r * (lidOpenPos - hingePoint);
            lid.localRotation = r * lidOpenRot;
        }
    }
}
