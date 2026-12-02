using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 잡화점 창. 마을의 잡화점(market_shop) 건물을 클릭하면 뜬다 (MousePathfinding 이 연다).
//   ┌ 잡화점                    다음 갱신까지 5:12:08    [×] ┐
//   │ [그림] 작은 나무 ×1  ● 80   [구매]   [그림] 나무 ×50 ● 80 [구매] … (4칸 × 2줄 = 8가지)
//   └──────────────────────────────────────────┘
//   진열 물건(치장품·자원 8가지)과 가격은 서버가 정한다 (Server/data/shop.json): 8시간마다 무작위로 바뀌고, 한 칸은 회차마다 한 번만 살 수 있다
//   [구매] 를 누르면 서버가 골드를 쓰고 물건을 넣어 준 뒤, 바뀐 진열(품절 표시)과 재화를 다시 보낸다
//   닫기: [×], 우클릭, 창 밖 클릭, 인벤토리·건설 창 열기
//   처음 열 때 스스로 만들어진다 (씬에 따로 놓지 않아도 됨)
public class ShopUI : MonoBehaviour
{
    private const string ShopBuildingId = "market_shop";
    private const int Columns = 4;
    private const float CardWidth = 132f;
    private const float CardHeight = 74f;
    private const float Gap = 6f;
    private const float Top = 42f;

    private static readonly Color Green = new Color32(0x3F, 0x7A, 0x2E, 0xFF);
    private static readonly Color Coin = new Color32(0xB8, 0x86, 0x2B, 0xFF);

    private static ShopUI instance;

    private class Card
    {
        public GameObject root;
        public Image icon;
        public TMP_Text name;
        public TMP_Text price;
        public Button button;
        public Image buttonImage;
        public TMP_Text buttonText;
        public ShopItem item;
    }

    private RectTransform window;
    private TMP_Text timerText;
    private TMP_Text statusText;
    private readonly List<Card> cards = new List<Card>();
    private ChatClient chatClient;
    private PlayerResources resources;
    private InventoryUI inventoryUI;
    private ShopMessage shop;
    private float shopReceivedAt;
    private float openedAt;
    private int pendingIdx = -1;     // 서버의 답을 기다리는 칸 (중복 구매 방지)
    private float pendingSince;
    private float lastRequest = -10f;

    public static bool IsOpen => instance != null && instance.window != null && instance.window.gameObject.activeSelf;

    // 잡화점 건물인지 (클릭하면 상점이 열린다)
    public static bool IsShop(Building building)
    {
        return building != null && building.Data != null && building.Data.buildingID == ShopBuildingId;
    }

    public static void Open()
    {
        if (instance == null)
        {
            RectTransform canvas = CozyRuntimeUI.CreateCanvas("ShopUI", 240);
            instance = canvas.gameObject.AddComponent<ShopUI>();
            instance.Build(canvas);
        }

        instance.Show();
    }

    public static void Close()
    {
        if (IsOpen)
            instance.window.gameObject.SetActive(false);
    }

    private void Build(RectTransform canvas)
    {
        float width = Columns * CardWidth + (Columns - 1) * Gap + 24f;
        float height = Top + 2 * CardHeight + Gap + 12f;

        Image background = CozyRuntimeUI.Image(canvas, "Window", "window", CozyRuntimeUI.Cream, true);
        window = background.rectTransform;
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(width, height);

        Image titleChip = CozyRuntimeUI.Image(window, "Title", "pill_cream", CozyRuntimeUI.Cream);
        CozyRuntimeUI.TopLeft(titleChip.rectTransform, 12f, 9f, 84f, 24f);
        TMP_Text title = CozyRuntimeUI.Text(titleChip.transform, "Label", "잡화점", 13f, CozyRuntimeUI.Ink, TextAlignmentOptions.Center, true);
        CozyRuntimeUI.Stretch(title.rectTransform, 4f, 0f, 4f, 0f);

        statusText = CozyRuntimeUI.Text(window, "Status", "", 10.5f, CozyRuntimeUI.Muted, TextAlignmentOptions.MidlineLeft, false);
        CozyRuntimeUI.TopLeft(statusText.rectTransform, 104f, 9f, 200f, 24f);

        timerText = CozyRuntimeUI.Text(window, "Timer", "", 11f, CozyRuntimeUI.Ink, TextAlignmentOptions.MidlineRight, false);
        RectTransform timerRect = timerText.rectTransform;
        timerRect.anchorMin = timerRect.anchorMax = new Vector2(1f, 1f);
        timerRect.pivot = new Vector2(1f, 1f);
        timerRect.anchoredPosition = new Vector2(-48f, -9f);
        timerRect.sizeDelta = new Vector2(200f, 24f);

        Button close = CozyRuntimeUI.Button(window, "Close", "btn_secondary", "×", CozyRuntimeUI.Wood, 16f, Close, CozyRuntimeUI.Cream);
        RectTransform closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-12f, -9f);
        closeRect.sizeDelta = new Vector2(28f, 24f);

        for (int i = 0; i < Columns * 2; i++)
        {
            float x = 12f + (i % Columns) * (CardWidth + Gap);
            float y = Top + (i / Columns) * (CardHeight + Gap);
            cards.Add(CreateCard(window, i, x, y));
        }
    }

    private Card CreateCard(RectTransform parent, int index, float x, float y)
    {
        Card card = new Card();
        Image background = CozyRuntimeUI.Image(parent, "Item_" + index, "card", CozyRuntimeUI.Cream);
        CozyRuntimeUI.TopLeft(background.rectTransform, x, y, CardWidth, CardHeight);
        card.root = background.gameObject;
        RectTransform c = background.rectTransform;

        Image iconBox = CozyRuntimeUI.Image(c, "IconBox", "slot", new Color32(0xF3, 0xE3, 0xC8, 0xFF));
        CozyRuntimeUI.TopLeft(iconBox.rectTransform, 6f, 6f, 40f, 40f);
        RectTransform iconRect = CozyRuntimeUI.Rect(iconBox.transform, "Icon");
        CozyRuntimeUI.Stretch(iconRect, 5f, 5f, 5f, 5f);
        card.icon = iconRect.gameObject.AddComponent<Image>();
        card.icon.preserveAspect = true;
        card.icon.raycastTarget = false;

        card.name = CozyRuntimeUI.Text(c, "Name", "", 11f, CozyRuntimeUI.Ink, TextAlignmentOptions.TopLeft, true);
        card.name.textWrappingMode = TextWrappingModes.Normal;
        CozyRuntimeUI.TopLeft(card.name.rectTransform, 50f, 6f, CardWidth - 56f, 28f);

        card.price = CozyRuntimeUI.Text(c, "Price", "", 10.5f, Coin, TextAlignmentOptions.MidlineLeft, true);
        card.price.richText = true;
        CozyRuntimeUI.TopLeft(card.price.rectTransform, 50f, 32f, CardWidth - 56f, 16f);

        card.button = CozyRuntimeUI.Button(c, "Buy", "btn_primary", "구매", Color.white, 11.5f, () => OnBuy(card), Green);
        card.buttonImage = card.button.GetComponent<Image>();
        card.buttonText = card.button.GetComponentInChildren<TMP_Text>();
        CozyRuntimeUI.TopLeft((RectTransform)card.button.transform, 6f, 50f, CardWidth - 12f, 20f);

        card.root.SetActive(false);
        return card;
    }

    private void Show()
    {
        if (chatClient == null) chatClient = FindFirstObjectByType<ChatClient>(FindObjectsInactive.Include);
        if (resources == null) resources = FindFirstObjectByType<PlayerResources>(FindObjectsInactive.Include);
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);

        if (inventoryUI != null && inventoryUI.IsOpen)
            inventoryUI.CloseInventory();

        CraftingUI.Close();

        window.gameObject.SetActive(true);
        openedAt = Time.unscaledTime;
        pendingIdx = -1;
        Request();
        Refresh();
    }

    private void OnEnable()
    {
        if (chatClient == null) chatClient = FindFirstObjectByType<ChatClient>(FindObjectsInactive.Include);
        if (chatClient != null) chatClient.ShopReceived += OnShop;
    }

    private void OnDisable()
    {
        if (chatClient != null) chatClient.ShopReceived -= OnShop;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    // 서버에 진열 물건을 달라고 한다
    private void Request()
    {
        lastRequest = Time.unscaledTime;

        if (chatClient == null || !chatClient.SendShopOpen())
            statusText.text = "서버에 연결되어 있지 않아요.";
        else if (shop == null)
            statusText.text = "불러오는 중…";
    }

    private void OnShop(ShopMessage message)
    {
        shop = message;
        shopReceivedAt = Time.unscaledTime;
        pendingIdx = -1;
        statusText.text = "";
        Refresh();
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        // 서버 답이 오지 않으면 다시 누를 수 있게
        if (pendingIdx >= 0 && Time.unscaledTime - pendingSince > 3f)
        {
            pendingIdx = -1;
            statusText.text = "서버에서 답이 없어요. 서버가 최신 버전인지 확인해 주세요.";
        }

        // 열었는데 서버가 답하지 않으면 (서버가 예전 버전이거나 연결이 끊김) 알려 준다
        if (shop == null && Time.unscaledTime - lastRequest > 4f && statusText.text == "불러오는 중…")
            statusText.text = "서버에서 답이 없어요. 서버가 최신 버전인지 확인해 주세요.";

        // 갱신 시각이 지나면 새 진열을 받아 온다
        int remaining = Remaining();

        if (shop != null && remaining <= 0 && Time.unscaledTime - lastRequest > 2f)
            Request();

        timerText.text = shop != null ? "다음 갱신까지 " + FormatClock(Mathf.Max(0, remaining)) : "";
        RefreshButtons();

        if (Mouse.current == null || Time.unscaledTime - openedAt < 0.15f)
            return;

        bool outside = Mouse.current.leftButton.wasPressedThisFrame &&
                       !RectTransformUtility.RectangleContainsScreenPoint(window, Mouse.current.position.ReadValue(), null);

        if (Mouse.current.rightButton.wasPressedThisFrame || outside)
            Close();

        if (inventoryUI != null && inventoryUI.IsOpen)
            Close();
    }

    private int Remaining()
    {
        return shop == null ? 0 : Mathf.CeilToInt(shop.endsIn - (Time.unscaledTime - shopReceivedAt));
    }

    // 진열 물건을 칸에 채운다
    private void Refresh()
    {
        ShopItem[] items = shop != null && shop.items != null ? shop.items : new ShopItem[0];

        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];
            card.item = i < items.Length ? items[i] : null;
            card.root.SetActive(card.item != null);

            if (card.item == null)
                continue;

            card.icon.sprite = IconOf(card.item);
            card.icon.enabled = card.icon.sprite != null;
            card.name.text = NameOf(card.item) + " <color=#8A6F5A>×" + card.item.amount + "</color>";
            card.name.richText = true;
            card.price.text = "골드 " + card.item.price.ToString("N0");
        }

        RefreshButtons();
    }

    private void RefreshButtons()
    {
        int gold = resources != null ? resources.GetAmount(ResourceType.Gold) : 0;

        foreach (Card card in cards)
        {
            if (card.item == null)
                continue;

            if (card.item.sold)
                SetButton(card, "품절", false);
            else if (pendingIdx == card.item.idx)
                SetButton(card, "사는 중…", false);
            else if (gold < card.item.price)
                SetButton(card, "골드 부족", false);
            else
                SetButton(card, "구매", true);

            card.root.GetComponent<Image>().color = card.item.sold ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
            card.icon.color = card.item.sold ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }
    }

    private static void SetButton(Card card, string text, bool enabled)
    {
        if (card.buttonText.text == text && card.button.interactable == enabled)
            return;

        card.buttonText.text = text;
        card.button.interactable = enabled;
        Sprite sprite = CozyRuntimeUI.Sprite(enabled ? "btn_primary" : "btn_secondary");

        if (sprite != null)
            card.buttonImage.sprite = sprite;

        card.buttonText.color = enabled ? Color.white : CozyRuntimeUI.Muted;
    }

    private void OnBuy(Card card)
    {
        if (card.item == null || card.item.sold || pendingIdx >= 0)
            return;

        if (chatClient == null || !chatClient.SendShopBuy(card.item.idx))
        {
            Toast.Show("서버에 연결되어 있지 않아 살 수 없어요.");
            return;
        }

        pendingIdx = card.item.idx;
        pendingSince = Time.unscaledTime;
        RefreshButtons();
    }

    // ----- 물건의 이름과 그림 -----

    private static string NameOf(ShopItem item)
    {
        if (item.kind == "resource")
        {
            switch (item.id)
            {
                case "wood": return "나무";
                case "stone": return "돌";
                default: return item.id;
            }
        }

        BuildingData data = BuildingSync.Instance != null ? BuildingSync.Instance.FindData(item.id) : null;
        return data != null ? data.buildingName : item.id;
    }

    private static Sprite IconOf(ShopItem item)
    {
        if (item.kind == "resource")
            return Resources.Load<Sprite>("Shop/" + item.id);

        BuildingData data = BuildingSync.Instance != null ? BuildingSync.Instance.FindData(item.id) : null;
        return data != null ? data.buildingIcon : null;
    }

    private static string FormatClock(int seconds)
    {
        int h = seconds / 3600;
        int m = seconds % 3600 / 60;
        int s = seconds % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
    }
}
