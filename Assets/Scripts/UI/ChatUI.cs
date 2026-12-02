using System;
using UnityEngine;
using UnityEngine.UI;

// 오른쪽 위 도구 줄의 [광장 채팅] 버튼과, 그 버튼으로 여닫는 채팅 화면
// (접속한 모두에게 보이는 채팅, 친구와의 1:1 채팅은 FriendUI)
//   광장에 있을 때만 버튼과 채팅 화면이 보인다. 내 마을·친구 마을에 가면 숨고, 그동안 온 메시지 수는 다시 광장에 오면 버튼에 보인다
//   채팅 화면은 게임 창 전체를 덮는 반투명한 화면이다 (ChatScreen: 1:1 채팅도 같은 모양의 화면을 쓴다)
//     한 줄에 [시:분] 이름: 내용. Enter 로 보내고 Esc 로 닫는다. 이름을 우클릭하면 그 사람에 대한 메뉴가 뜬다
//   씬의 ChatPanel 을 그 화면으로 만들어 쓴다 (예전 작은 창의 내용물은 숨기고 글꼴만 가져다 쓴다)
//   누가 말하면 그 사람의 캐릭터 머리 위에도 말풍선이 잠깐 뜬다 (ChatBubbles: 그 캐릭터가 내 화면에 있을 때만)
public class ChatUI : MonoBehaviour
{
    [SerializeField] private ChatClient chatClient;
    [SerializeField] private Button chatButton;
    [SerializeField] private Text chatButtonText;
    [SerializeField] private GameObject chatPanel;   // 채팅 화면 (씬에서는 작은 창이지만 시작할 때 화면 전체로 넓힌다)
    [SerializeField] private GameObject friendPanel; // 친구 창 (채팅 화면을 열면 닫음)
    // 예전 작은 창의 내용물: 지금은 숨기고 글꼴만 가져다 쓴다 (화면 전체용 내용물은 ChatScreen 이 만든다)
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Text messagesText;
    [SerializeField] private InputField messageInput;
    [SerializeField] private Button sendButton;
    [SerializeField] private int maxLines = 50;

    private ChatScreen screen;
    private Font font;
    private int unread;
    private bool loggedIn;

    void Awake()
    {
        chatButton.gameObject.SetActive(false); // 로그인 후에 표시
        chatPanel.SetActive(false);

        font = messagesText != null ? messagesText.font : null;
        screen = ChatScreen.Build(chatPanel, font, maxLines, ChatMessage.MaxTextLength);
        screen.SetTitle("광장 채팅");
        screen.Submitted += Send;

        chatButton.onClick.AddListener(TogglePanel);
        UpdateButtonText(); // 씬에 저장된 버튼 글자가 예전 이름이어도 '광장 채팅'으로 맞춘다
    }

    void OnEnable()
    {
        LoginUI.LoggedIn += ShowButton;
        chatClient.MessageReceived += OnMessage;
        chatClient.Notice += AddNotice;
    }

    void OnDisable()
    {
        LoginUI.LoggedIn -= ShowButton;
        chatClient.MessageReceived -= OnMessage;
        chatClient.Notice -= AddNotice;
    }

    void ShowButton()
    {
        loggedIn = true;
        RefreshVisibility();
    }

    void Update()
    {
        RefreshVisibility();
    }

    // 광장에 있을 때만 [광장 채팅] 버튼을 보이고, 광장을 떠나면 열려 있던 채팅 화면도 닫는다
    void RefreshVisibility()
    {
        WorldSync world = WorldSync.Instance;
        bool inPlaza = world != null && world.Entered && world.InMultiverse;
        bool show = loggedIn && inPlaza;

        if (chatButton.gameObject.activeSelf != show)
            chatButton.gameObject.SetActive(show);

        if (!show) screen.Close();
    }

    void TogglePanel()
    {
        if (screen.IsOpen)
        {
            screen.Close();
            return;
        }

        if (friendPanel != null) friendPanel.SetActive(false);
        unread = 0;
        UpdateButtonText();
        screen.Open(); // 1:1 채팅 화면이 열려 있었으면 닫힌다
    }

    void Send(string text)
    {
        if (chatClient.Send(text)) screen.ClearInputNextFrame();
        else AddNotice("채팅 서버에 연결되어 있지 않습니다.");
    }

    void OnMessage(ChatMessage m)
    {
        bool mine = !string.IsNullOrEmpty(m.name) && m.name == LoginUI.Username;
        screen.AddLine(ChatScreen.TimeText(DateTime.Now), m.name, mine, m.text, ChatScreen.TextColor);
        ChatBubbles.Show(m.name, m.text, font); // 말한 사람의 캐릭터가 내 화면에 있으면 그 머리 위에도 띄운다

        if (!screen.IsOpen)
        {
            unread++;
            UpdateButtonText();
        }
    }

    // 연결 상태 같은 안내 (이름 없이 노란 글자로)
    void AddNotice(string line)
    {
        screen.AddNotice(ChatScreen.TimeText(DateTime.Now), line, ChatScreen.NoticeColor);
    }

    void UpdateButtonText()
    {
        chatButtonText.text = unread > 0 ? $"광장 채팅 ({unread})" : "광장 채팅";
    }
}
