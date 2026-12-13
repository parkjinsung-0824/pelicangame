using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pelican
{
    /// ESC 메뉴: 컬렉션 / 옵션 / 게임종료. 싱글은 일시정지, 멀티는 계속 진행.
    public class PauseMenu : MonoBehaviour
    {
        /// 다른 창(ATM·도박·대화)이 이번 프레임에 ESC 로 닫혔으면 그 프레임 번호 (같은 ESC 로 메뉴가 같이 열리지 않게)
        public static int EscUsedFrame = -1;
        public static PauseMenu I { get; private set; }
        void Awake() { I = this; }

        /// 죽었을 때 등: ESC 메뉴·옵션·컬렉션·상점을 모두 닫음
        public void CloseAll()
        {
            if (root.activeSelf || optionsRoot.activeSelf) { root.SetActive(false); optionsRoot.SetActive(false); GameManager.I.SetUI(false, false); }
            if (collection != null && collection.IsOpen) collection.Close();
            if (shop != null && shop.IsOpen) shop.Close();
        }

        public GameObject root;
        public GameObject optionsRoot;
        public Button collectionButton, optionsButton, quitButton, optionsCloseButton;
        public CollectionUI collection;
        public ShopUI shop;
        public string mainMenuScene = "MainMenu";

        void Start()
        {
            root.SetActive(false);
            optionsRoot.SetActive(false);
            collectionButton.onClick.AddListener(() => { root.SetActive(false); collection.Open(); });
            optionsButton.onClick.AddListener(() => { root.SetActive(false); optionsRoot.SetActive(true); });
            optionsCloseButton.onClick.AddListener(() => { optionsRoot.SetActive(false); root.SetActive(true); });
            quitButton.onClick.AddListener(() => { SaveGame.SaveNow(); Time.timeScale = 1f; SceneManager.LoadScene(mainMenuScene); }); // 나갈 때 저장 (로비에서 continue 로 이어함)
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || !k.escapeKey.wasPressedThisFrame) return;
            if (EscUsedFrame == Time.frameCount) return; // 방금 이 ESC 로 다른 창을 닫았음
            if (DialogUI.I != null && DialogUI.I.IsOpen && !DialogUI.I.BubbleNow) return; // 대화창 중 ESC 는 대화 나가기 (말풍선은 상관없음)
            if (GambleMachine.Active != null) return; if (ATM.Active != null) return; // ATM 창 보는 중 ESC 는 창 닫기 // 도박기계 보는 중 ESC 는 기계에서 나가기
            if (collection != null && collection.IsOpen) { collection.Close(); return; }
            if (shop != null && shop.IsOpen) { shop.Close(); return; }
            if (optionsRoot.activeSelf) { optionsRoot.SetActive(false); root.SetActive(true); return; }
            bool open = !root.activeSelf;
            root.SetActive(open);
            GameManager.I.SetUI(open, true);
        }
    }
}
