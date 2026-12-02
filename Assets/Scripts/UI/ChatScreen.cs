using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 게임 창 전체를 덮는 반투명한 채팅 화면. 광장 채팅(ChatUI)과 친구와의 1:1 채팅(FriendUI)이 같은 모양의 화면을 하나씩 만들어 쓴다
//   뒤의 게임 화면이 비쳐 보이고, 글자는 검은 테두리를 둘러 어떤 배경 위에서도 읽힌다
//     위: 안내 (어떤 채팅인지, 이름 메뉴와 닫는 법). 도구 줄의 왼쪽 빈 자리에 한 줄로, 그 자리가 좁은 창에서는 두 줄로 나온다
//     가운데: 지금까지의 대화. 한 줄에 [시:분] 이름: 내용 (새 줄이 아래에 붙고, 휠이나 끌기로 올려 본다)
//     아래: 입력 칸, [보내기], [닫기]. Enter 로 보내고 Esc 로 닫는다
//   다른 사람의 이름을 우클릭하면 그 사람에 대한 메뉴가 뜬다 (ChatNameLabel -> PlayerContextMenu: 친구 추가 / 1:1 채팅 / 마을 방문 / 친구 삭제 ...)
//   채팅 화면은 한 번에 하나만 열린다: 하나를 열면 열려 있던 다른 채팅 화면은 닫힌다
//   같은 캔버스의 도구 줄, 친구 창, 알림보다 아래에 그려지므로 채팅 중에도 그것들은 그대로 보인다
//   Tab 창(인벤토리 등), 제작 창, 잡화점 창, 건설 모드는 이 화면과 자리가 겹치므로 함께 열어 두지 않는다: 이 화면을 열 때 닫고, 그것이 열리면 이 화면이 닫힌다
//   오른쪽 아래의 둥근 버튼들(QuickMenuHUD)은 입력 줄의 [보내기], [닫기]와 같은 자리라서 채팅 화면이 열려 있는 동안 숨는다
//   무엇을 보내고 어떤 줄을 보여 줄지는 화면을 만든 쪽이 정한다 (Submitted, AddLine)
public class ChatScreen : MonoBehaviour
{
    // 배치 (이 캔버스 단위)
    private const float SideMargin = 24f;
    private const float TopMargin = 72f;     // 위쪽은 도구 줄이 있는 높이만큼 비운다
    private const float BottomMargin = 14f;
    private const float InputHeight = 44f;
    private const float SendWidth = 120f;
    private const float CloseWidth = 96f;
    private const float ButtonGap = 8f;
    private const int FontSize = 24;
    private const float BottomSlack = 6f;    // 이만큼 안쪽으로 올려 본 것까지는 맨 아래를 보고 있는 것으로 친다

    // 위쪽 안내: 도구 줄과 같은 높이의 왼쪽 빈 자리에 쓴다
    private const float HintTop = 16f;
    private const float HintHeight = TopMargin - 8f - HintTop;
    private const float HintGap = 12f;       // 안내와 그 오른쪽 도구 줄 사이
    private const int HintFontSize = FontSize - 4;
    private const int MinHintFontSize = 12;
    private const string HintSeparator = "   ·   ";
    private const string HintTips = "이름을 우클릭하면 친구 메뉴가 열려요" + HintSeparator + "Esc: 닫기";

    public static readonly Color TextColor = Color.white;
    public static readonly Color DimColor = new Color(1f, 1f, 1f, 0.55f);                 // 시각, 날짜 같은 덜 중요한 글자
    public static readonly Color NoticeColor = new Color32(0xFF, 0xD7, 0x5A, 0xFF);       // 연결 상태, 보내지 못한 이유 같은 안내

    // 화면 전체를 덮는 반투명한 바탕. 이 프로젝트는 선형(Linear) 색 공간이라 같은 알파라도 눈에는 훨씬 옅게 보인다
    //   (알파 0.8 이 눈으로는 절반쯤 어두워지는 정도: 뒤의 게임 화면은 비쳐 보이고 글자는 또렷하다)
    private static readonly Color BackgroundColor = new Color(0f, 0f, 0f, 0.8f);
    private static readonly Color InputColor = new Color(0f, 0f, 0f, 0.5f);
    private static readonly Color ButtonColor = new Color(1f, 1f, 1f, 0.16f);
    private static readonly Color NameColor = new Color32(0xFF, 0xE0, 0x8A, 0xFF);   // 다른 사람의 이름
    private static readonly Color MyNameColor = new Color32(0xA8, 0xF0, 0x9A, 0xFF); // 내 이름
    private static readonly Color OutlineColor = new Color(0f, 0f, 0f, 0.85f);

    private static readonly List<ChatScreen> openScreens = new List<ChatScreen>(); // 지금 열려 있는 채팅 화면
    private static readonly Vector3[] corners = new Vector3[4];
    private static bool quitting;

    // 입력 칸의 글을 보내려 함 (Enter 나 [보내기]). 앞뒤 공백을 뗀 글이고, 빈 글이면 오지 않는다
    //   보냈으면 ClearInputNextFrame 으로 입력 칸을 비운다 (보내지 못했으면 그대로 두어 다시 보낼 수 있게)
    public event Action<string> Submitted;

    // 화면이 닫힘 (버튼, Esc 뿐 아니라 다른 채팅 화면이 열리거나 Tab 창이 열려서 닫힌 경우도)
    public event Action Closed;

    private readonly Queue<GameObject> rows = new Queue<GameObject>();
    private Font font;
    private int maxLines;
    private Text hint;
    private string title = "";     // 안내에 쓸 이 화면의 이름 (광장 채팅, 누구와의 1:1 채팅)
    private float hintWidth = -1f; // 안내를 마지막으로 맞춘 폭 (음수면 다시 맞춰야 함)
    private ScrollRect logScroll;
    private RectTransform logContent;
    private InputField input;
    private RectTransform inputBar;
    private int sentFrame = -1; // 글을 보낸 프레임 (그 Enter 로 입력 칸을 다시 켜지 않게)
    private bool clearPending;  // 다음 프레임에 입력 칸을 비우기로 함
    private InventoryUI inventoryUI;
    private BuildingModeManager buildingModeManager;

    // 채팅 화면이 하나라도 열려 있는지 (열려 있는 동안 오른쪽 아래의 둥근 버튼들이 숨는다: QuickMenuHUD)
    public static bool AnyOpen => Current != null;

    // 열려 있는 채팅 화면의 입력 줄 (열린 화면이 없으면 null). 화면 아래에 뜨는 알림이 이 줄을 가리지 않게 피하는 데 쓴다
    public static RectTransform OpenInputBar
    {
        get
        {
            ChatScreen screen = Current;
            return screen != null ? screen.inputBar : null;
        }
    }

    static ChatScreen Current
    {
        get
        {
            for (int i = openScreens.Count - 1; i >= 0; i--)
            {
                if (openScreens[i] != null) return openScreens[i];
                openScreens.RemoveAt(i); // 사라진 화면
            }
            return null;
        }
    }

    public bool IsOpen => gameObject.activeInHierarchy;

    // 입력 칸에 적혀 있는 글
    public string InputText
    {
        get => input.text;
        set => input.text = value;
    }

    // 지금 시각을 줄 앞에 붙이는 모양으로: [14:03]
    public static string TimeText(DateTime time) => time.ToString("[HH:mm]");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        openScreens.Clear();
        quitting = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    static void OnQuitting()
    {
        quitting = true;
    }

    // panel 을 채팅 화면으로 만든다 (꺼 둔 panel 이어도 된다). panel 에 이미 들어 있던 것은 숨긴다
    //   font: 글자에 쓸 글꼴, maxLines: 이보다 오래된 줄은 지운다, characterLimit: 한 번에 보낼 수 있는 글자 수
    public static ChatScreen Build(GameObject panel, Font font, int maxLines, int characterLimit)
    {
        ChatScreen screen = panel.AddComponent<ChatScreen>();
        screen.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        screen.maxLines = Mathf.Max(1, maxLines);
        screen.BuildContents(characterLimit);
        if (screen.isActiveAndEnabled && !openScreens.Contains(screen)) openScreens.Add(screen); // 켜져 있는 panel 로 만든 경우
        return screen;
    }

    void OnEnable()
    {
        if (input == null) return; // 아직 만드는 중 (Build 가 끝나면서 챙긴다)
        if (!openScreens.Contains(this)) openScreens.Add(this);
    }

    void OnDisable()
    {
        openScreens.Remove(this);
        if (input == null || quitting || !gameObject.scene.isLoaded) return; // 게임을 끝내거나 씬을 내리는 중이면 정리할 것이 없다

        if (clearPending)
        {
            // 비우기 전에 닫힘: 보낸 글이 입력 칸에 남지 않게 지금 비운다
            clearPending = false;
            input.text = "";
        }

        PlayerContextMenu.Hide(); // 이름을 우클릭해 띄운 메뉴가 남지 않게

        // 입력 칸에 남아 있던 커서를 뺀다 (글자를 치는 중으로 남아 단축키가 막히지 않게)
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == input.gameObject)
            eventSystem.SetSelectedGameObject(null);

        Closed?.Invoke();
    }

    void Update()
    {
        // Tab 창(인벤토리 등)이나 제작 창, 잡화점 창, 건설 모드는 이 화면과 자리가 겹치므로, 그것이 열리면 채팅 화면을 닫는다
        FindWindows();
        if ((inventoryUI != null && inventoryUI.IsOpen) || (buildingModeManager != null && buildingModeManager.IsBuildMode) ||
            CraftingUI.IsOpen || ShopUI.IsOpen)
        {
            Close();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        // Esc: 이름 메뉴가 떠 있으면 그 메뉴만 닫히고 (메뉴가 스스로 닫는다), 아니면 채팅 화면을 닫는다
        if (keyboard.escapeKey.wasPressedThisFrame && !PlayerContextMenu.IsOpen && PlayerContextMenu.ClosedFrame != Time.frameCount)
            Close();
        // 입력 칸 밖을 눌러 커서가 빠져 있으면 Enter 로 다시 글자를 칠 수 있게 한다 (다른 입력 칸에 치는 중이 아닐 때)
        else if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) &&
                 !TypingGuard.IsTyping() && Time.frameCount - sentFrame > 1)
            input.ActivateInputField();
    }

    void FindWindows()
    {
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<InventoryUI>();
        if (buildingModeManager == null) buildingModeManager = FindFirstObjectByType<BuildingModeManager>();
    }

    // 화면을 연다 (이미 열려 있으면 입력 칸에 커서만 다시 둔다). 맨 아래 줄이 보이고 바로 글자를 칠 수 있다
    public void Open()
    {
        // 채팅 화면은 한 번에 하나만: 열려 있던 다른 화면을 닫는다
        for (int i = openScreens.Count - 1; i >= 0; i--)
        {
            ChatScreen other = openScreens[i];
            if (other != null && other != this) other.Close();
        }

        // 이 화면과 자리가 겹치는 창은 닫아 둔다 (열어 둔 채로는 이 화면이 곧바로 다시 닫힌다: Update)
        FindWindows();
        if (inventoryUI != null && inventoryUI.IsOpen) inventoryUI.CloseInventory();
        if (CraftingUI.IsOpen) CraftingUI.Close();
        if (ShopUI.IsOpen) ShopUI.Close();
        if (buildingModeManager != null && buildingModeManager.IsBuildMode) buildingModeManager.ExitBuildMode();

        if (!gameObject.activeSelf) gameObject.SetActive(true);
        LayoutHint();
        ScrollToBottom();
        input.ActivateInputField();
    }

    public void Close()
    {
        if (gameObject.activeSelf) gameObject.SetActive(false); // 닫힌 뒤의 정리는 OnDisable 이 한다
    }

    // 이 화면의 이름 (광장 채팅, 누구와의 1:1 채팅). 화면 위쪽 안내의 맨 앞에 나온다
    public void SetTitle(string text)
    {
        title = text ?? "";
        hintWidth = -1f; // 다음 LayoutHint 에서 글을 다시 쓴다
    }

    void LateUpdate()
    {
        LayoutHint(); // 창 크기가 바뀌거나 도구 줄의 폭이 달라지면(버튼의 안 읽은 수) 안내가 쓸 자리도 달라진다
    }

    // 안내를 도구 줄의 왼쪽 빈 자리에 맞춘다
    //   "제목 · 도움말" 이 한 줄에 다 들어가면 한 줄로, 좁으면 제목과 도움말을 두 줄로, 그래도 넘치면 글자를 줄인다
    //   (가로로 긴 띠 모양 창에서는 한 줄, 16:9 같은 창에서는 도구 줄이 화면의 절반을 넘게 차지해 두 줄이 된다)
    void LayoutHint()
    {
        float width = HintWidth();
        if (Mathf.Abs(width - hintWidth) < 0.5f) return;
        hintWidth = width;

        hint.rectTransform.sizeDelta = new Vector2(width, HintHeight);
        hint.fontSize = HintFontSize;
        hint.text = title.Length > 0 ? title + HintSeparator + HintTips : HintTips;
        if (hint.preferredWidth <= width) return;

        if (title.Length > 0) hint.text = title + "\n" + HintTips;
        float widest = hint.preferredWidth;
        if (widest > width) hint.fontSize = Mathf.Max(MinHintFontSize, Mathf.FloorToInt(HintFontSize * width / widest));
    }

    // 안내가 쓸 수 있는 폭: 같은 높이에서 이 화면 위에 겹쳐 그려지는 것(같은 캔버스의 도구 줄)의 왼쪽 끝까지
    float HintWidth()
    {
        RectTransform root = (RectTransform)transform;
        Rect area = root.rect;
        float left = area.xMin + SideMargin;
        float right = area.xMax - SideMargin;
        float top = area.yMax - HintTop;
        float bottom = top - HintHeight;

        Transform parent = root.parent;
        for (int i = root.GetSiblingIndex() + 1; parent != null && i < parent.childCount; i++)
        {
            RectTransform other = parent.GetChild(i) as RectTransform;
            if (other == null || !other.gameObject.activeInHierarchy) continue;

            other.GetWorldCorners(corners);
            Vector3 min = root.InverseTransformPoint(corners[0]); // 왼쪽 아래
            Vector3 max = root.InverseTransformPoint(corners[2]); // 오른쪽 위
            if (min.y >= top || max.y <= bottom || max.x <= left) continue; // 안내와 겹치지 않는 높이, 자리
            right = Mathf.Min(right, min.x - HintGap);
        }

        return Mathf.Max(0f, right - left);
    }

    // 보낸 글을 입력 칸에서 지운다
    //   한글 입력(IME) 조합 중에 Enter를 누르면 조합 중이던 글자가 다시 들어올 수 있어 한 프레임 뒤에 비운다
    public void ClearInputNextFrame()
    {
        sentFrame = Time.frameCount;

        if (!isActiveAndEnabled)
        {
            input.text = "";
            return;
        }

        clearPending = true;
        StartCoroutine(ClearInput());
    }

    IEnumerator ClearInput()
    {
        yield return null;
        clearPending = false;
        input.text = "";
        input.ActivateInputField();
    }

    // 대화를 모두 지운다
    public void Clear()
    {
        while (rows.Count > 0) Remove(rows.Dequeue());
        ScrollToBottom();
    }

    // 이름 없는 안내 줄 (연결 상태, 보내지 못한 이유, 날짜 ...)
    public void AddNotice(string time, string text, Color color)
    {
        AddLine(time, null, false, text, color);
    }

    // 대화에 한 줄을 붙인다: [시:분] 이름: 내용
    //   time: 줄 앞에 붙일 시각 (없으면 붙이지 않는다), sender: 말한 사람 (없으면 이름 없는 안내 줄)
    //   mine: 내가 한 말인지 (이름 색이 다르고, 위로 올려 보던 중이어도 이 줄이 보이게 맨 아래로 내려간다)
    public void AddLine(string time, string sender, bool mine, string text, Color color)
    {
        // 맨 아래를 보고 있었으면 새 줄을 따라 내려간다 (올려 보고 있었으면 그대로 둔다)
        bool stick = mine || IsAtBottom();
        float heightBefore = logContent.rect.height;

        RectTransform row = CozyRuntimeUI.Rect(logContent, "Line");
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.spacing = 8f;

        if (!string.IsNullOrEmpty(time))
            NewText(row, "Time", time, FontSize, DimColor, TextAnchor.UpperLeft);

        if (!string.IsNullOrEmpty(sender))
        {
            Text nameText = NewText(row, "Name", sender + ":", FontSize, mine ? MyNameColor : NameColor, TextAnchor.UpperLeft);
            nameText.fontStyle = FontStyle.Bold;

            if (!mine)
            {
                // 다른 사람의 이름은 우클릭할 수 있다 (나에게는 띄울 메뉴가 없다)
                nameText.raycastTarget = true;
                nameText.gameObject.AddComponent<ChatNameLabel>().Init(sender, nameText);
            }
        }

        // 내용은 남은 폭을 다 쓰고, 길면 다음 줄로 넘어간다
        //   (원하는 폭을 0 으로 두어야 긴 내용이 시간과 이름의 자리를 밀어내지 않는다: 남는 폭만 받아 간다)
        Text message = NewText(row, "Text", text, FontSize, color, TextAnchor.UpperLeft);
        message.horizontalOverflow = HorizontalWrapMode.Wrap;
        LayoutElement messageLayout = message.gameObject.AddComponent<LayoutElement>();
        messageLayout.preferredWidth = 0f;
        messageLayout.flexibleWidth = 1f;

        rows.Enqueue(row.gameObject);

        if (stick) ScrollToBottom();
        else KeepView(heightBefore);

        // 오래된 줄은 지운다 (위에서 빠지므로 보고 있던 줄의 자리는 그대로다)
        while (rows.Count > maxLines) Remove(rows.Dequeue());
    }

    static void Remove(GameObject row)
    {
        row.SetActive(false); // 실제로 없어지는 것은 이 프레임의 끝이라, 그 전에 줄 배치에서 빠지게 꺼 둔다
        Destroy(row);
    }

    // 위로 올려 보는 중에 새 줄이 붙었을 때: 보던 줄이 제자리에 있게 한다
    //   (내용물은 아래쪽이 기준이라 그대로 두면 새 줄이 올 때마다 보던 줄이 한 줄씩 위로 밀린다. 늘어난 높이만큼 내용물을 내려 준다)
    void KeepView(float heightBefore)
    {
        if (!gameObject.activeInHierarchy) return;

        Canvas.ForceUpdateCanvases();
        float grown = logContent.rect.height - heightBefore;
        if (grown > 0f) logContent.anchoredPosition -= new Vector2(0f, grown);
    }

    // 맨 아래 줄을 보고 있는지 (내용물은 아래쪽이 기준이라, 위로 올려 볼수록 내용물이 아래로 내려가 있다)
    bool IsAtBottom()
    {
        return !gameObject.activeInHierarchy || logContent.anchoredPosition.y > -BottomSlack;
    }

    void ScrollToBottom()
    {
        logScroll.StopMovement();
        Vector2 position = logContent.anchoredPosition;
        position.y = 0f; // 내용물의 아래 끝이 보이는 자리
        logContent.anchoredPosition = position;
    }

    void Submit()
    {
        string text = input.text.Trim();
        if (text.Length > 0) Submitted?.Invoke(text);
    }

    // ---------- 화면 만들기 ----------

    // 이 오브젝트를 화면 전체를 덮는 반투명한 판으로 만들고, 그 안에 안내 줄, 대화 목록, 입력 줄을 만든다
    void BuildContents(int characterLimit)
    {
        foreach (Transform child in transform)
            child.gameObject.SetActive(false); // 이미 들어 있던 것 (씬에 만들어 둔 예전 작은 창의 내용물)

        RectTransform root = (RectTransform)transform;
        root.SetAsFirstSibling(); // 같은 캔버스의 도구 줄, 친구 창, 알림보다 먼저(아래에) 그려지게
        CozyRuntimeUI.Stretch(root, 0f, 0f, 0f, 0f);

        Image background = GetComponent<Image>();
        if (background == null) background = gameObject.AddComponent<Image>();
        background.sprite = null;
        background.color = BackgroundColor;
        background.raycastTarget = true; // 채팅 화면이 열려 있는 동안에는 뒤의 게임 화면을 누르지 않는다

        // 위쪽 안내 (도구 줄과 같은 높이의 왼쪽 빈 자리). 폭과 글은 LayoutHint 가 도구 줄에 맞춰 정한다
        hint = NewText(root, "Hint", "", HintFontSize, DimColor, TextAnchor.MiddleLeft);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(0f, 1f);
        hintRect.anchoredPosition = new Vector2(SideMargin, -HintTop);
        hintRect.sizeDelta = new Vector2(0f, HintHeight);

        // 대화 목록: 내용물을 아래에 붙여서, 줄이 적을 때도 입력 줄 바로 위에 모인다
        RectTransform scrollRoot = CozyRuntimeUI.Rect(root, "Log");
        CozyRuntimeUI.Stretch(scrollRoot, SideMargin, TopMargin, SideMargin, BottomMargin + InputHeight + 8f);
        Image scrollHit = scrollRoot.gameObject.AddComponent<Image>(); // 휠과 끌기를 받기 위한 보이지 않는 판
        scrollHit.color = Color.clear;

        RectTransform viewport = CozyRuntimeUI.Rect(scrollRoot, "Viewport");
        CozyRuntimeUI.Stretch(viewport, 0f, 0f, 0f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();

        logContent = CozyRuntimeUI.Rect(viewport, "Content");
        logContent.anchorMin = new Vector2(0f, 0f);
        logContent.anchorMax = new Vector2(1f, 0f);
        logContent.pivot = new Vector2(0.5f, 0f);
        logContent.offsetMin = logContent.offsetMax = Vector2.zero;

        VerticalLayoutGroup lines = logContent.gameObject.AddComponent<VerticalLayoutGroup>();
        lines.childControlWidth = true;
        lines.childControlHeight = true;
        lines.childForceExpandWidth = true;
        lines.childForceExpandHeight = false;
        lines.childAlignment = TextAnchor.LowerLeft;
        lines.spacing = 4f;
        logContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        logScroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        logScroll.viewport = viewport;
        logScroll.content = logContent;
        logScroll.horizontal = false;
        logScroll.vertical = true;
        logScroll.movementType = ScrollRect.MovementType.Clamped;
        logScroll.scrollSensitivity = 40f;

        // 입력 줄: [입력 칸][보내기][닫기]
        inputBar = CozyRuntimeUI.Rect(root, "InputBar");
        inputBar.anchorMin = new Vector2(0f, 0f);
        inputBar.anchorMax = new Vector2(1f, 0f);
        inputBar.pivot = new Vector2(0.5f, 0f);
        inputBar.offsetMin = new Vector2(SideMargin, BottomMargin);
        inputBar.offsetMax = new Vector2(-SideMargin, BottomMargin + InputHeight);

        RectTransform inputRect = CozyRuntimeUI.Rect(inputBar, "Input");
        CozyRuntimeUI.Stretch(inputRect, 0f, 0f, SendWidth + CloseWidth + ButtonGap * 2f, 0f);
        Image inputBackground = inputRect.gameObject.AddComponent<Image>();
        inputBackground.color = InputColor;

        Text placeholder = NewText(inputRect, "Placeholder", "메시지를 입력하세요 (Enter: 보내기)", FontSize, new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleLeft);
        CozyRuntimeUI.Stretch(placeholder.rectTransform, 12f, 2f, 12f, 2f);
        Text inputText = NewText(inputRect, "Text", "", FontSize, TextColor, TextAnchor.MiddleLeft);
        CozyRuntimeUI.Stretch(inputText.rectTransform, 12f, 2f, 12f, 2f);

        input = inputRect.gameObject.AddComponent<InputField>();
        input.targetGraphic = inputBackground;
        input.textComponent = inputText;
        input.placeholder = placeholder;
        input.lineType = InputField.LineType.SingleLine;
        input.characterLimit = characterLimit;
        input.customCaretColor = true;
        input.caretColor = Color.white;
        input.selectionColor = new Color(1f, 1f, 1f, 0.3f);
        input.onSubmit.AddListener(_ => Submit()); // Enter로 전송

        Button send = NewButton(inputBar, "SendButton", "보내기", Submit);
        RightEdge((RectTransform)send.transform, CloseWidth + ButtonGap, SendWidth);
        Button close = NewButton(inputBar, "CloseButton", "닫기", Close);
        RightEdge((RectTransform)close.transform, 0f, CloseWidth);
    }

    // 부모의 오른쪽 끝에서 fromRight 만큼 떨어진 곳에, 부모 높이를 다 쓰는 폭 width 의 칸
    static void RightEdge(RectTransform rect, float fromRight, float width)
    {
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.offsetMin = new Vector2(-fromRight - width, 0f);
        rect.offsetMax = new Vector2(-fromRight, 0f);
    }

    // 검은 테두리를 두른 글자 (반투명한 바탕 뒤로 밝은 풍경이 비쳐도 읽히게)
    Text NewText(Transform parent, string objectName, string value, int size, Color color, TextAnchor anchor)
    {
        RectTransform rect = CozyRuntimeUI.Rect(parent, objectName);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false; // 채팅에 적힌 <b> 같은 태그를 꾸밈으로 해석하지 않고 글자 그대로 보여 준다
        text.raycastTarget = false;
        text.text = value;

        Outline outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = OutlineColor;
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    Button NewButton(Transform parent, string objectName, string label, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform rect = CozyRuntimeUI.Rect(parent, objectName);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = ButtonColor;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.highlightedColor = new Color(1f, 1f, 1f, 1.8f); // 바탕이 옅어서 올렸을 때 더 밝게
        colors.pressedColor = new Color(1f, 1f, 1f, 2.6f);
        colors.selectedColor = Color.white;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        Text text = NewText(rect, "Label", label, FontSize - 2, TextColor, TextAnchor.MiddleCenter);
        CozyRuntimeUI.Stretch(text.rectTransform, 0f, 0f, 0f, 0f);
        return button;
    }
}
