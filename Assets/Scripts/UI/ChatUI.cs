using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 오른쪽 위 도구 줄의 [광장 채팅] 버튼과 그 아래에 열리는 채팅창
// (접속한 모두에게 보이는 채팅, 친구와의 1:1 채팅은 FriendUI)
//   광장에 있을 때만 버튼과 창이 보인다. 내 마을·친구 마을에 가면 숨고, 그동안 온 메시지 수는 다시 광장에 오면 버튼에 보인다
public class ChatUI : MonoBehaviour
{
    [SerializeField] private ChatClient chatClient;
    [SerializeField] private Button chatButton;
    [SerializeField] private Text chatButtonText;
    [SerializeField] private GameObject chatPanel;
    [SerializeField] private GameObject friendPanel; // 친구 창 (같은 자리에 뜨므로 채팅창을 열면 닫음)
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Text messagesText;
    [SerializeField] private InputField messageInput;
    [SerializeField] private Button sendButton;
    [SerializeField] private int maxLines = 50;

    private readonly Queue<string> lines = new Queue<string>();
    private int unread;
    private bool loggedIn;

    void Awake()
    {
        chatButton.gameObject.SetActive(false); // 로그인 후에 표시
        chatPanel.SetActive(false);
        messagesText.text = "";
        messageInput.characterLimit = ChatMessage.MaxTextLength;

        chatButton.onClick.AddListener(TogglePanel);
        UpdateButtonText(); // 씬에 저장된 버튼 글자가 예전 이름이어도 '광장 채팅'으로 맞춘다
        sendButton.onClick.AddListener(Send);
        messageInput.onSubmit.AddListener(_ => Send()); // Enter로 전송
    }

    void OnEnable()
    {
        LoginUI.LoggedIn += ShowButton;
        chatClient.MessageReceived += OnMessage;
        chatClient.Notice += AddLine;
    }

    void OnDisable()
    {
        LoginUI.LoggedIn -= ShowButton;
        chatClient.MessageReceived -= OnMessage;
        chatClient.Notice -= AddLine;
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

    // 광장에 있을 때만 [광장 채팅] 버튼을 보이고, 광장을 떠나면 열려 있던 채팅창도 닫는다
    void RefreshVisibility()
    {
        WorldSync world = WorldSync.Instance;
        bool inPlaza = world != null && world.Entered && world.InMultiverse;
        bool show = loggedIn && inPlaza;

        if (chatButton.gameObject.activeSelf != show)
            chatButton.gameObject.SetActive(show);

        if (!show && chatPanel.activeSelf)
            chatPanel.SetActive(false);
    }

    void TogglePanel()
    {
        bool open = !chatPanel.activeSelf;
        chatPanel.SetActive(open);
        if (!open) return;

        if (friendPanel != null) friendPanel.SetActive(false);
        unread = 0;
        UpdateButtonText();
        ScrollToBottom();
        messageInput.ActivateInputField();
    }

    void Send()
    {
        string text = messageInput.text.Trim();
        if (text.Length == 0) return;

        if (chatClient.Send(text))
            StartCoroutine(ClearInputNextFrame());
        else
            AddLine("채팅 서버에 연결되어 있지 않습니다.");
    }

    // 한글 입력(IME) 조합 중에 Enter를 누르면 조합 중이던 글자가 다시 들어올 수 있어 한 프레임 뒤에 비움
    IEnumerator ClearInputNextFrame()
    {
        yield return null;
        messageInput.text = "";
        messageInput.ActivateInputField();
    }

    void OnMessage(ChatMessage m)
    {
        AddLine(m.name + ": " + m.text);
        if (!chatPanel.activeSelf)
        {
            unread++;
            UpdateButtonText();
        }
    }

    void AddLine(string line)
    {
        lines.Enqueue(line);
        while (lines.Count > maxLines) lines.Dequeue();
        messagesText.text = string.Join("\n", lines);
        ScrollToBottom();
    }

    void ScrollToBottom()
    {
        if (!chatPanel.activeInHierarchy) return;
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;
    }

    void UpdateButtonText()
    {
        chatButtonText.text = unread > 0 ? $"광장 채팅 ({unread})" : "광장 채팅";
    }
}
