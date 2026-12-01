using UnityEngine;
using UnityEngine.UI;

// 화면 오른쪽 위 톱니바퀴 버튼과 계정 메뉴: 로그인한 유저명, [로그아웃], [회원 탈퇴]
//   두 버튼이 하는 일은 LogoutUI, WithdrawUI 가 맡고, 여기서는 메뉴를 여닫고 유저명을 보여 주기만 한다
//   채팅창, 친구 창과 같은 자리에 뜨므로 셋 중 하나만 열려 있게 한다
public class AccountMenuUI : MonoBehaviour
{
    [SerializeField] private Button gearButton;
    [SerializeField] private GameObject menu;
    [SerializeField] private Text nameText;             // 로그인한 유저명
    [SerializeField] private GameObject[] otherPanels;  // 같은 자리에 뜨는 창 (채팅창, 친구 창)

    void Awake()
    {
        gearButton.gameObject.SetActive(false); // 로그인 후에 표시
        menu.SetActive(false);
        gearButton.onClick.AddListener(Toggle);
        AddQuitButton();

        // 메뉴의 버튼을 누르면 확인 창이 뜨므로 메뉴는 닫는다
        foreach (Button button in menu.GetComponentsInChildren<Button>(true))
            button.onClick.AddListener(Close);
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
        nameText.text = LoginUI.Username;
    }

    void Toggle()
    {
        bool open = !menu.activeSelf;
        menu.SetActive(open);
        if (!open) return;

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
