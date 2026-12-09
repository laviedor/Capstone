using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 내 집 업그레이드 창. 내 마을에서 내 집을 클릭하면 뜨는 [업그레이드] 버튼으로 연다 (HouseMovePopup).
//   ┌ 내 집 업그레이드 ─────────────────────────── [×] ┐
//   │ [지금 집 그림]  →  [다음 집 그림]   2단계 아늑한 집          │
//   │  1단계 작은 오두막    2단계 아늑한 집   수확 골드 20 → 35 (10분) │
//   │                                   나무 300 · 돌 150 · 골드 200 │
//   │                                   [업그레이드]               │
//   └─────────────────────────────────────────────┘
//   [업그레이드] 를 누르면 서버가 자원을 쓰고 단계를 올린다. 결과는 재화 알림(내 집 단계)과 안내로 온다
//   닫기: [×], 우클릭, 창 밖 클릭, 인벤토리·건설 창 열기
public class HouseUpgradeUI : MonoBehaviour
{
    private static readonly Vector2 WindowSize = new Vector2(520f, 196f);
    private static readonly Color Green = new Color32(0x3F, 0x7A, 0x2E, 0xFF);

    private static HouseUpgradeUI instance;

    private RectTransform window;
    private Image currentImage;
    private Image nextImage;
    private TMP_Text currentName;
    private TMP_Text nextName;
    private TMP_Text arrow;
    private TMP_Text title;
    private TMP_Text benefit;
    private TMP_Text cost;
    private Button button;
    private Image buttonImage;
    private TMP_Text buttonText;
    private ChatClient chatClient;
    private PlayerResources resources;
    private InventoryUI inventoryUI;
    private float openedAt;
    private bool pending;
    private float pendingSince;

    public static bool IsOpen => instance != null && instance.window != null && instance.window.gameObject.activeSelf;

    public static void Open()
    {
        if (instance == null)
        {
            RectTransform canvas = CozyRuntimeUI.CreateCanvas("HouseUpgradeUI", 240);
            instance = canvas.gameObject.AddComponent<HouseUpgradeUI>();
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
        Image background = CozyRuntimeUI.Image(canvas, "Window", "window", CozyRuntimeUI.Cream, true);
        window = background.rectTransform;
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = WindowSize;

        Image titleChip = CozyRuntimeUI.Image(window, "Title", "pill_cream", CozyRuntimeUI.Cream);
        CozyRuntimeUI.TopLeft(titleChip.rectTransform, 12f, 9f, 130f, 24f);
        TMP_Text titleLabel = CozyRuntimeUI.Text(titleChip.transform, "Label", "내 집 업그레이드", 13f, CozyRuntimeUI.Ink,
            TextAlignmentOptions.Center, true);
        CozyRuntimeUI.Stretch(titleLabel.rectTransform, 4f, 0f, 4f, 0f);

        Button close = CozyRuntimeUI.Button(window, "Close", "btn_secondary", "×", CozyRuntimeUI.Wood, 16f, Close, CozyRuntimeUI.Cream);
        RectTransform closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-12f, -9f);
        closeRect.sizeDelta = new Vector2(28f, 24f);

        // 왼쪽: 지금 집 → 다음 집 그림
        Image stage = CozyRuntimeUI.Image(window, "Stage", "card", new Color32(0xE8, 0xF3, 0xD6, 0xFF));
        CozyRuntimeUI.TopLeft(stage.rectTransform, 12f, 40f, 270f, 146f);

        currentImage = HouseImage(stage.rectTransform, "Current", 14f);
        nextImage = HouseImage(stage.rectTransform, "Next", 158f);

        arrow = CozyRuntimeUI.Text(stage.rectTransform, "Arrow", "→", 22f, CozyRuntimeUI.Wood, TextAlignmentOptions.Center, true);
        CozyRuntimeUI.TopLeft(arrow.rectTransform, 112f, 46f, 46f, 30f);

        currentName = CozyRuntimeUI.Text(stage.rectTransform, "CurrentName", "", 10f, CozyRuntimeUI.Muted, TextAlignmentOptions.Center, false);
        CozyRuntimeUI.TopLeft(currentName.rectTransform, 4f, 124f, 118f, 18f);
        nextName = CozyRuntimeUI.Text(stage.rectTransform, "NextName", "", 10f, CozyRuntimeUI.Ink, TextAlignmentOptions.Center, true);
        CozyRuntimeUI.TopLeft(nextName.rectTransform, 148f, 124f, 118f, 18f);

        // 오른쪽: 다음 단계 이름, 좋아지는 점, 비용, 버튼
        float x = 294f;
        float w = WindowSize.x - x - 14f;

        title = CozyRuntimeUI.Text(window, "NextTitle", "", 14f, CozyRuntimeUI.Ink, TextAlignmentOptions.MidlineLeft, true);
        CozyRuntimeUI.TopLeft(title.rectTransform, x, 42f, w, 22f);

        benefit = CozyRuntimeUI.Text(window, "Benefit", "", 11f, CozyRuntimeUI.Muted, TextAlignmentOptions.TopLeft, false);
        benefit.textWrappingMode = TextWrappingModes.Normal;
        benefit.richText = true;
        CozyRuntimeUI.TopLeft(benefit.rectTransform, x, 66f, w, 40f);

        cost = CozyRuntimeUI.Text(window, "Cost", "", 11f, CozyRuntimeUI.Ink, TextAlignmentOptions.TopLeft, false);
        cost.textWrappingMode = TextWrappingModes.Normal;
        cost.richText = true;
        CozyRuntimeUI.TopLeft(cost.rectTransform, x, 108f, w, 36f);

        button = CozyRuntimeUI.Button(window, "Upgrade", "btn_primary", "업그레이드", Color.white, 13f, OnUpgrade, Green);
        buttonImage = button.GetComponent<Image>();
        buttonText = button.GetComponentInChildren<TMP_Text>();
        CozyRuntimeUI.TopLeft((RectTransform)button.transform, x, 150f, w, 32f);
    }

    private static Image HouseImage(RectTransform parent, string name, float x)
    {
        RectTransform rect = CozyRuntimeUI.Rect(parent, name);
        CozyRuntimeUI.TopLeft(rect, x, 4f, 98f, 120f);
        Image image = rect.gameObject.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private void Show()
    {
        if (chatClient == null) chatClient = FindFirstObjectByType<ChatClient>(FindObjectsInactive.Include);
        if (resources == null) resources = FindFirstObjectByType<PlayerResources>(FindObjectsInactive.Include);
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);

        if (inventoryUI != null && inventoryUI.IsOpen)
            inventoryUI.CloseInventory();

        CraftingUI.Close();
        ShopUI.Close();

        window.gameObject.SetActive(true);
        openedAt = Time.unscaledTime;
        pending = false;
        Refresh();
    }

    private void OnEnable() => HouseUpgrade.Changed += OnLevelChanged;

    private void OnDisable() => HouseUpgrade.Changed -= OnLevelChanged;

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void OnLevelChanged()
    {
        pending = false;

        if (IsOpen)
            Refresh();
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        if (pending && Time.unscaledTime - pendingSince > 3f)
        {
            pending = false;
            Toast.Show("서버에서 답이 없어요. 서버가 최신 버전인지 확인해 주세요.");
        }

        Refresh();

        if (Mouse.current == null || Time.unscaledTime - openedAt < 0.15f)
            return;

        bool outside = Mouse.current.leftButton.wasPressedThisFrame &&
                       !RectTransformUtility.RectangleContainsScreenPoint(window, Mouse.current.position.ReadValue(), null);

        if (Mouse.current.rightButton.wasPressedThisFrame || outside)
            Close();

        if (inventoryUI != null && inventoryUI.IsOpen)
            Close();
    }

    private void Refresh()
    {
        int level = HouseUpgrade.MyLevel;
        bool max = level >= HouseUpgrade.MaxLevel;
        HouseUpgrade.Level now = HouseUpgrade.Get(level);
        HouseUpgrade.Level next = HouseUpgrade.Get(max ? level : level + 1);

        SetSprite(currentImage, HouseUpgrade.SpriteFor(level));
        SetSprite(nextImage, max ? null : HouseUpgrade.SpriteFor(level + 1));
        arrow.gameObject.SetActive(!max);
        nextImage.gameObject.SetActive(!max);
        nextName.gameObject.SetActive(!max);

        // 최고 단계면 지금 집을 가운데에 크게
        RectTransform currentRect = currentImage.rectTransform;
        currentRect.anchoredPosition = new Vector2(max ? 86f : 14f, -4f);
        RectTransform currentNameRect = currentName.rectTransform;
        currentNameRect.anchoredPosition = new Vector2(max ? 76f : 4f, -124f);

        SetText(currentName, $"{now.level}단계 · {now.name}");
        SetText(nextName, $"{next.level}단계 · {next.name}");

        if (max)
        {
            SetText(title, "최고 단계예요");
            SetText(benefit, $"수확할 때마다 골드 <b>{now.harvestGold}</b> (10분마다)");
            SetText(cost, "");
            SetButton("최고 단계", false);
            return;
        }

        SetText(title, $"{next.level}단계 · {next.name}");
        SetText(benefit, $"수확 골드 {now.harvestGold} → <b><color=#3F7A2E>{next.harvestGold}</color></b> (10분마다)\n집 모양이 바뀌어요");

        bool enough = true;
        var parts = new List<string>();

        foreach (ResourceAmount amount in next.cost)
        {
            int have = resources != null ? resources.GetAmount(amount.resourceType) : 0;
            bool ok = have >= amount.amount;
            enough &= ok;
            string color = ok ? "#4A2F1F" : "#C04A32";
            parts.Add($"{ResourceName(amount.resourceType)} <color={color}>{amount.amount:N0}</color>");
        }

        SetText(cost, string.Join("  ·  ", parts));

        if (pending)
            SetButton("올리는 중…", false);
        else if (!enough)
            SetButton("자원이 부족해요", false);
        else
            SetButton("업그레이드", true);
    }

    private static void SetSprite(Image image, Sprite sprite)
    {
        if (image.sprite != sprite)
            image.sprite = sprite;

        image.enabled = sprite != null;
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text.text != value)
            text.text = value;
    }

    private void SetButton(string text, bool enabled)
    {
        if (buttonText.text == text && button.interactable == enabled)
            return;

        buttonText.text = text;
        button.interactable = enabled;
        Sprite sprite = CozyRuntimeUI.Sprite(enabled ? "btn_primary" : "btn_secondary");

        if (sprite != null)
            buttonImage.sprite = sprite;

        buttonText.color = enabled ? Color.white : CozyRuntimeUI.Muted;
    }

    private void OnUpgrade()
    {
        if (pending || HouseUpgrade.MyLevel >= HouseUpgrade.MaxLevel)
            return;

        if (chatClient == null || !chatClient.SendHouseUpgrade())
        {
            Toast.Show("서버에 연결되어 있지 않아 업그레이드할 수 없어요.");
            return;
        }

        pending = true;
        pendingSince = Time.unscaledTime;
        Refresh();
    }

    private static string ResourceName(ResourceType type)
    {
        switch (type)
        {
            case ResourceType.Wood: return "나무";
            case ResourceType.Stone: return "돌";
            default: return "골드";
        }
    }
}
