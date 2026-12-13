using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Pelican
{
    /// 로비: play / option / exit (글씨만, 마우스를 올리면 밑줄이 왼쪽에서 오른쪽으로 그어짐)
    /// play → create room (방 만들기: 방 코드가 생김) / join room (친구 방 코드를 쳐서 들어가기)
    /// 지금은 화면만: 실제 네트워크 접속은 아직 없음 (방 만들기 → start 는 혼자 게임 시작)
    public class MainMenu : MonoBehaviour
    {
        [Header("화면")]
        public GameObject mainPanel;
        public GameObject playPanel;
        public GameObject createPanel;
        public GameObject joinPanel;
        public GameObject optionPanel;

        [Header("첫 화면")]
        public Button playButton, optionButton, exitButton;
        [Header("play")]
        public Button createButton, joinButton, playBackButton;
        [Tooltip("이어하기 (저장된 방이 있을 때만 보임, create room 위)")] public Button continueButton;
        [Tooltip("이어하기 버튼 글씨")] public Text continueText;
        [Header("create room")]
        public Text roomCodeText;
        public Button startButton, createBackButton;
        [Tooltip("방 코드 복사 아이콘 버튼")] public Button copyCodeButton;
        [Tooltip("\"Share this code with your friends\" 글씨 (복사하면 잠깐 Copied! 로 바뀜)")] public Text shareHintText;
        [Header("join room")]
        public InputField codeInput;
        public Button joinConfirmButton, joinBackButton;
        [Header("option")]
        public Button optionBackButton;

        public Text noticeText;

        // 예전 로비(싱글/멀티) 필드: 에디터의 프로젝트 빌더(PelicanProjectBuilder)가 아직 참조해서 남겨 둠. 지금 로비에선 안 씀
        [HideInInspector] public Button singleButton, multiButton, settingsButton, quitButton, settingsCloseButton;
        [HideInInspector] public GameObject settingsPanel;
        public string gameScene = "Game";

        /// 방 코드 (만든 방). 친구는 이 코드를 쳐서 들어옴
        public static string RoomCode { get; private set; }
        SaveGame.Data latestSave;
        GameObject continuePanel; // 이어하기 → 저장된 방 목록
        [Tooltip("이어하기 목록에 보이는 방 개수 (최근 저장 순)")] public int continueListMax = 4;

        const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 헷갈리는 0·O·1·I 는 뺌

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            Show(mainPanel);
            Bind(playButton, () => Show(playPanel));
            Bind(optionButton, () => Show(optionPanel));
            Bind(exitButton, Quit);
            Bind(createButton, CreateRoom);
            Bind(joinButton, () => { if (codeInput != null) codeInput.text = ""; Show(joinPanel); });
            Bind(playBackButton, () => Show(mainPanel));
            Bind(startButton, () => { SaveGame.Pending = null; SceneManager.LoadScene(gameScene); }); // 새 방: 처음부터
            Bind(continueButton, Continue);
            SetupContinue();
            Bind(createBackButton, () => Show(playPanel));
            Bind(copyCodeButton, CopyCode);
            if (shareHintText != null) shareHint = shareHintText.text;
            Bind(joinConfirmButton, JoinRoom);
            Bind(joinBackButton, () => Show(playPanel));
            Bind(optionBackButton, () => Show(mainPanel));
            if (codeInput != null)
            {
                codeInput.characterLimit = 6;
                codeInput.onValidateInput += (text, index, c) => { c = char.ToUpperInvariant(c); return CodeChars.IndexOf(c) >= 0 ? c : '\0'; };
            }
        }

        static void Bind(Button b, UnityEngine.Events.UnityAction a) { if (b != null) b.onClick.AddListener(a); }

        void Show(GameObject panel)
        {
            foreach (var p in new[] { mainPanel, playPanel, createPanel, joinPanel, optionPanel, continuePanel })
                if (p != null) p.SetActive(p == panel);
            Say("");
        }

        void CreateRoom()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 6; i++) sb.Append(CodeChars[Random.Range(0, CodeChars.Length)]);
            RoomCode = sb.ToString();
            if (roomCodeText != null) roomCodeText.text = RoomCode;
            Show(createPanel);
        }

        /// 저장된 방이 있으면 play 화면 맨 위에 continue (나머지 버튼은 한 칸씩 아래로)
        void SetupContinue()
        {
            latestSave = SaveGame.Latest();
            if (continueButton == null) return;
            bool has = latestSave != null;
            continueButton.gameObject.SetActive(has);
            if (!has) return;
            if (continueText != null) continueText.text = "Continue"; // 누르면 저장된 방 목록
            float step = 100f; // 버튼 줄 간격 (씬의 버튼 간격과 같게)
            foreach (var b in new[] { createButton, joinButton, playBackButton })
            {
                if (b == null) continue;
                var rt = (RectTransform)b.transform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y - step);
            }
        }

        /// 이어하기: 저장된 방 목록 (최근 저장 순). 방을 누르면 그 방으로 이어서 시작
        void Continue()
        {
            var saves = SaveGame.All();
            if (saves.Count == 0) return;
            if (saves.Count == 1) { Load(saves[0]); return; } // 방이 하나면 바로
            if (continuePanel != null) Destroy(continuePanel);
            continuePanel = new GameObject("Continue list (이어하기 방 목록)", typeof(RectTransform));
            var prt = (RectTransform)continuePanel.transform; var src = (RectTransform)playPanel.transform;
            prt.SetParent(src.parent, false);
            prt.anchorMin = src.anchorMin; prt.anchorMax = src.anchorMax; prt.pivot = src.pivot;
            prt.anchoredPosition = src.anchoredPosition; prt.sizeDelta = src.sizeDelta;
            prt.localScale = src.localScale;
            var first = (RectTransform)continueButton.transform;
            Vector2 at = first.anchoredPosition;
            float step = 100f; // 버튼 줄 간격
            int n = Mathf.Min(saves.Count, Mathf.Max(1, continueListMax));
            for (int i = 0; i < n; i++)
            {
                var d = saves[i];
                var date = new System.DateTime(d.savedTicks); // 저장할 때 이 컴퓨터 시간으로 기록됨
                MakeListButton(continueButton, prt, at, d.room + "  <size=36>" + date.ToString("MM/dd HH:mm") + "</size>", () => Load(d));
                at.y -= step;
            }
            MakeListButton(playBackButton, prt, at, null, () => Show(playPanel));
            Show(continuePanel);
        }

        /// 기존 버튼을 복사해서 목록 한 줄 만들기 (글씨·밑줄 모양 그대로)
        void MakeListButton(Button template, RectTransform parent, Vector2 pos, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = Instantiate(template.gameObject, parent);
            go.SetActive(true);
            var rt = (RectTransform)go.transform; rt.anchoredPosition = pos;
            var b = go.GetComponent<Button>(); b.onClick.RemoveAllListeners(); b.onClick.AddListener(onClick);
            var t = go.GetComponent<Text>();
            if (t != null && label != null)
            {
                t.supportRichText = true; t.text = label;
                float w = t.preferredWidth;
                rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
                foreach (RectTransform c in rt) if (c.name == "Underline") c.sizeDelta = new Vector2(w + 46f, c.sizeDelta.y);
            }
        }

        /// 저장된 방 코드로 게임 씬을 열고 저장 상태를 불러옴
        void Load(SaveGame.Data d)
        {
            if (d == null) return;
            RoomCode = d.room;
            SaveGame.Pending = d;
            SceneManager.LoadScene(gameScene);
        }

        string shareHint;
        float copiedUntil;

        /// 방 코드를 클립보드에 복사 (친구에게 붙여넣기)
        void CopyCode()
        {
            if (string.IsNullOrEmpty(RoomCode)) return;
            GUIUtility.systemCopyBuffer = RoomCode;
            if (shareHintText != null) shareHintText.text = "Copied!";
            copiedUntil = Time.unscaledTime + 1.6f;
        }

        void Update()
        {
            if (copiedUntil > 0f && Time.unscaledTime >= copiedUntil)
            {
                copiedUntil = 0f;
                if (shareHintText != null && shareHint != null) shareHintText.text = shareHint;
            }
        }

        void JoinRoom()
        {
            string code = codeInput != null ? codeInput.text.Trim().ToUpperInvariant() : "";
            if (code.Length != 6) { Say("Enter the 6-character room code"); return; }
            Say("Online play is coming soon");
        }

        void Say(string s) { if (noticeText != null) noticeText.text = s; }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
