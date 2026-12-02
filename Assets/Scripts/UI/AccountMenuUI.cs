using UnityEngine;
using UnityEngine.UI;

// 화면 오른쪽 위 톱니바퀴 버튼과 설정·계정 메뉴: 로그인한 유저명, [화면 끝 이동: 켜짐/꺼짐], [게임 종료], [로그아웃], [회원 탈퇴]
//   두 버튼이 하는 일은 LogoutUI, WithdrawUI 가 맡고, 여기서는 메뉴를 여닫고 유저명을 보여 주기만 한다
//   채팅창, 친구 창과 같은 자리에 뜨므로 셋 중 하나만 열려 있게 한다
public class AccountMenuUI : MonoBehaviour
{
    [SerializeField] private Button gearButton;
    [SerializeField] private GameObject menu;
    [SerializeField] private Text nameText;             // 로그인한 유저명
    [SerializeField] private GameObject[] otherPanels;  // 같은 자리에 뜨는 창 (채팅창, 친구 창)

    // 로그인해야 쓸 수 있는 버튼 ([로그아웃], [회원 탈퇴]): 로그인하지 않았으면 숨긴다
    private Button[] accountButtons = new Button[0];

    void Awake()
    {
        // 톱니바퀴(설정) 버튼은 로그인하지 않아도 보인다: [화면 끝 이동] 설정과 [게임 종료]는 언제든 쓸 수 있어야 한다
        gearButton.gameObject.SetActive(true);
        menu.SetActive(false);
        gearButton.onClick.AddListener(Toggle);
        accountButtons = menu.GetComponentsInChildren<Button>(true); // 여기서 버튼을 더 만들기 전에 있던 것 = 계정 버튼
        AddQuitButton();

        // 메뉴의 버튼을 누르면 확인 창이 뜨므로 메뉴는 닫는다
        foreach (Button button in menu.GetComponentsInChildren<Button>(true))
            button.onClick.AddListener(Close);

        // 설정 켜고 끄기 버튼은 눌러도 메뉴를 닫지 않는다 (바뀐 상태를 바로 보이게)
        AddEdgePanToggle();
    }

    private Text edgePanLabel;

    // [화면 끝 이동: 켜짐/꺼짐]: 마우스를 게임 창 왼쪽·오른쪽 끝에 대면 화면이 움직이는 기능을 켜고 끈다 (GameSettings.EdgePan)
    //   끄면 화면 끝에 대도 움직이지 않고, 좌클릭으로 끌어서 둘러본다. 고른 값은 저장되어 다음 실행에도 유지된다
    //   [게임 종료] 줄 바로 위에 메뉴 폭만큼 놓는다
    void AddEdgePanToggle()
    {
        Button template = menu.GetComponentInChildren<Button>(true);
        if (template == null) return;

        RectTransform menuRect = (RectTransform)menu.transform;
        RectTransform templateRect = (RectTransform)template.transform;
        float buttonHeight = templateRect.sizeDelta.y;
        float pad = templateRect.anchoredPosition.x;
        float rowBottom = templateRect.anchoredPosition.y;
        const float gap = 8f;
        float bottom = rowBottom + (buttonHeight + gap) * 2f; // [로그아웃]·[회원 탈퇴] 줄, [게임 종료] 줄 위

        Button toggle = Instantiate(template, menu.transform);
        toggle.name = "EdgePanToggle";
        toggle.onClick.RemoveAllListeners();
        toggle.onClick.AddListener(() =>
        {
            GameSettings.EdgePan = !GameSettings.EdgePan;
            RefreshEdgePanLabel();
            Toast.Show(GameSettings.EdgePan
                ? "화면 끝 이동을 켰어요. 마우스를 화면 왼쪽·오른쪽 끝에 대면 화면이 움직여요."
                : "화면 끝 이동을 껐어요. 좌클릭으로 끌어서 화면을 둘러볼 수 있어요.");
        });

        edgePanLabel = toggle.GetComponentInChildren<Text>(true);
        RefreshEdgePanLabel();

        RectTransform rect = (RectTransform)toggle.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(pad, bottom);
        rect.offsetMax = new Vector2(-pad, bottom + buttonHeight);

        menuRect.sizeDelta = new Vector2(menuRect.sizeDelta.x, menuRect.sizeDelta.y + buttonHeight + gap);
    }

    void RefreshEdgePanLabel()
    {
        if (edgePanLabel != null)
            edgePanLabel.text = "화면 끝 이동: " + (GameSettings.EdgePan ? "켜짐" : "꺼짐");
    }

    // [게임 종료]: 창에 제목 표시줄(닫기 버튼)이 없으므로 게임 안에서 끌 수 있게 메뉴에 넣는다 (DesktopWindowLayout, NativeWindow)
    //   [로그아웃] 버튼을 복제해 같은 모양으로 만들고, [로그아웃] [회원 탈퇴] 줄 바로 위에 메뉴 폭만큼 놓는다
    void AddQuitButton()
    {
        Button template = menu.GetComponentInChildren<Button>(true);
        if (template == null) return;

        RectTransform menuRect = (RectTransform)menu.transform;
        RectTransform templateRect = (RectTransform)template.transform;
        float buttonHeight = templateRect.sizeDelta.y;
        float pad = templateRect.anchoredPosition.x;
        float rowBottom = templateRect.anchoredPosition.y;
        const float gap = 8f;

        Button quit = Instantiate(template, menu.transform);
        quit.name = "QuitButton";
        quit.onClick.RemoveAllListeners();
        quit.onClick.AddListener(Quit);

        Text label = quit.GetComponentInChildren<Text>(true);
        if (label != null) label.text = "게임 종료";

        RectTransform rect = (RectTransform)quit.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(pad, rowBottom + buttonHeight + gap);
        rect.offsetMax = new Vector2(-pad, rowBottom + buttonHeight + gap + buttonHeight);

        // 메뉴 창을 버튼 한 줄만큼 늘린다 (위쪽 기준이라 아래로 늘어나고, 아래쪽 기준인 버튼들도 함께 내려간다)
        menuRect.sizeDelta = new Vector2(menuRect.sizeDelta.x, menuRect.sizeDelta.y + buttonHeight + gap);
    }

    void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    void OnEnable()
    {
        LoginUI.LoggedIn += ShowButton;
    }

    void OnDisable()
    {
        LoginUI.LoggedIn -= ShowButton;
    }

    void ShowButton()
    {
        gearButton.gameObject.SetActive(true);
        RefreshAccountRow();
    }

    // 로그인 상태에 맞춰 유저명과 계정 버튼을 보인다
    void RefreshAccountRow()
    {
        bool loggedIn = !string.IsNullOrEmpty(LoginUI.Username);
        nameText.text = loggedIn ? LoginUI.Username : "로그인하지 않음";

        foreach (Button button in accountButtons)
        {
            if (button != null)
                button.gameObject.SetActive(loggedIn);
        }
    }

    void Toggle()
    {
        bool open = !menu.activeSelf;
        menu.SetActive(open);
        if (!open) return;

        RefreshAccountRow();
        RefreshEdgePanLabel();

        foreach (GameObject panel in otherPanels)
            panel.SetActive(false);
    }

    void Close()
    {
        menu.SetActive(false);
    }

    void Update()
    {
        if (!menu.activeSelf) return;

        // 채팅창이나 친구 창이 열리면 메뉴는 닫는다
        foreach (GameObject panel in otherPanels)
        {
            if (panel.activeSelf)
            {
                Close();
                return;
            }
        }
    }
}
