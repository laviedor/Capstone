using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
// 건설 목록에 등록할 건물 데이터와 프리팹을 한 쌍으로 저장한다.
public class ConstructionBuildingEntry
{
    public BuildingData buildingData;
    public GameObject buildingPrefab;
}

// 일반 건물 카드와 보유 중인 장식 카드를 건설 목록에 생성하고 갱신한다.
//   목록은 [실외] [실내] 로 크게 나누고, 그 안에서 분류 칩으로 다시 나눈다 (BuildCatalog)
//     실외: 전체 · 건물 · 환경물 · 울타리 · 장식품   /   실내: 전체 · 가구 · 장식품
//   카드는 작은 타일(그림 + 이름)로 여러 줄의 격자에 놓고 위아래로 스크롤한다 (마우스 휠). 한 화면에 10개가 보인다
//   타일을 누르면 오른쪽 상세 패널에 비용·생산량과 [건설하기] 가 나온다
//   창을 열면 지금 있는 곳(마을 / 집 안)에 맞는 쪽([실외] / [실내])이 먼저 보인다. 다른 쪽도 눌러서 구경할 수 있다
//   (이 배치는 게임이 시작될 때 코드로 만든다: 씬의 예전 분류 칩(전체·생산·특수·장식)과 가로 한 줄 목록을 대신한다)
public class ConstructionListUI : MonoBehaviour
{
    [Header("Building List")]
    [SerializeField]
    private ConstructionBuildingEntry[] availableBuildings;

    // 건설 목록에서 그 건물의 프리팹 (페인팅 탭의 건물 그림용). 없으면 null
    public GameObject FindPrefab(string buildingId)
    {
        if (availableBuildings == null)
            return null;

        foreach (ConstructionBuildingEntry entry in availableBuildings)
        {
            if (entry != null && entry.buildingData != null && entry.buildingPrefab != null &&
                entry.buildingData.buildingID == buildingId)
                return entry.buildingPrefab;
        }

        return null;
    }

    [Header("Decoration Database")]
    [SerializeField]
    private DecorationDatabase decorationDatabase;

    [Header("UI References")]
    [SerializeField] private Transform content;
    [SerializeField] private BuildingCardUI buildingCardPrefab;

    // 디자인 개편으로 추가된 상세 패널과 분류 칩 (없어도 동작한다)
    [Header("Cozy Style (optional)")]
    [SerializeField] private ConstructionDetailUI detailUI;
    [SerializeField] private ChipGroupUI categoryChips;

    [Header("System References")]
    [SerializeField] private BuildingPlacement buildingPlacement;
    [SerializeField] private InventoryUI inventoryUI;
    [SerializeField] private BuildingModeManager buildingModeManager;

    private readonly Dictionary<BuildingData, BuildingCardUI>
        decorationCards =
        new Dictionary<BuildingData, BuildingCardUI>();

    // 이벤트를 구독 중인 인벤토리를 기록해 중복 구독을 피한다.
    private DecorationInventory subscribedInventory;

    // 일반 건물 카드 목록 (분류 필터용)
    private readonly List<BuildingCardUI> buildingCards =
        new List<BuildingCardUI>();

    private bool chipsSubscribed;

    // ----- 분류와 격자 -----
    private const float GridTop = 60f;       // 격자 위쪽 (위에 장소 칩 줄, 분류 칩 줄)
    private const float FallbackHeight = 164f;
    private const int Columns = 5;
    private const float CellHeight = 48f;    // 두 줄(48 + 6 + 48)이 목록 높이(약 104) 안에 들어가게
    private const float CellSpacing = 6f;
    private const float ArtSize = 40f;

    private static readonly Color ChipOnColor = new Color32(0x7A, 0x4F, 0x33, 0xFF);
    private static readonly Color ChipOffColor = new Color32(0x7A, 0x4F, 0x33, 0x1E);

    private class Chip
    {
        public Image background;
        public TMP_Text label;
    }

    private BuildPlace place = BuildPlace.Outdoor;
    private BuildCategory group = BuildCategory.Auto;
    private bool? shownInHouse;   // 마지막으로 창을 열었을 때 집 안이었는지 (장소가 바뀌면 그쪽 탭으로)
    private bool catalogBuilt;
    private readonly Dictionary<BuildPlace, Chip> placeChips = new Dictionary<BuildPlace, Chip>();
    private readonly Dictionary<BuildPlace, GameObject> groupRows = new Dictionary<BuildPlace, GameObject>();
    private readonly Dictionary<(BuildPlace, BuildCategory), Chip> groupChips = new Dictionary<(BuildPlace, BuildCategory), Chip>();
    private TMP_Text countText;
    private TMP_Text emptyText;

    // 활성화될 때 장식 인벤토리 이벤트를 구독하고 장식 카드를 갱신한다.
    private void OnEnable()
    {
        if (categoryChips != null && !chipsSubscribed)
        {
            categoryChips.OnSelected += _ => ApplyFilter();
            chipsSubscribed = true;
        }

        SubscribeInventory();
        RefreshDecorationCards();

        // 지금 있는 곳(마을 / 집 안)이 바뀌었으면 그쪽 탭부터 보여 준다
        bool inHouse = BuildingRules.InHouse;

        if (shownInHouse != inHouse)
        {
            shownInHouse = inHouse;
            place = inHouse ? BuildPlace.Indoor : BuildPlace.Outdoor;
            group = BuildCategory.Auto;
        }

        ApplyFilter();
    }

    // 초기 일반 건물 목록을 만들고 장식 목록을 동기화한다.
    private void Start()
    {
        // 건물 카드 목록을 마우스로 끌 때 방향을 반대로 (오른쪽으로 끌면 목록이 왼쪽으로 지나간다)
        //   켜지는 도중에 컴포넌트를 바꾸지 않도록 Start 에서 한 번만 바꾼다
        if (content != null)
            ReversedDragScrollRect.Replace(content.GetComponentInParent<UnityEngine.UI.ScrollRect>(true));

        BuildCatalogLayout();
        CreateBuildingList();
        SubscribeInventory();
        RefreshDecorationCards();
    }

    // 비활성화 시 인벤토리 변경 이벤트 연결을 해제한다.
    private void OnDisable()
    {
        if (subscribedInventory != null)
        {
            subscribedInventory.OnInventoryChanged -= RefreshDecorationCards;
            subscribedInventory = null;
        }
    }

    // 현재 장식 인벤토리의 변경 이벤트를 중복 없이 구독한다.
    private void SubscribeInventory()
    {
        DecorationInventory inventory = DecorationInventory.Instance;

        if (inventory == null || subscribedInventory == inventory)
            return;

        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged -= RefreshDecorationCards;

        subscribedInventory = inventory;
        subscribedInventory.OnInventoryChanged += RefreshDecorationCards;
    }

    // 기존 카드를 비운 후 등록된 일반 건물 데이터로 새 카드를 생성한다.
    private void CreateBuildingList()
    {
        if (content == null ||
            buildingCardPrefab == null ||
            buildingPlacement == null ||
            inventoryUI == null ||
            buildingModeManager == null)
        {
            Debug.LogError("건물 목록 UI 연결이 누락되었습니다.");
            return;
        }

        // 기존 카드 초기화
        foreach (Transform child in content)
        {
            Destroy(child.gameObject);
        }

        decorationCards.Clear();
        buildingCards.Clear();

        if (availableBuildings == null)
            return;

        // 기존 건물 카드 생성
        foreach (ConstructionBuildingEntry entry in availableBuildings)
        {
            if (entry == null ||
                entry.buildingData == null ||
                entry.buildingPrefab == null)
                continue;

            Building building =
                entry.buildingPrefab.GetComponent<Building>();

            if (building == null ||
                building.Data != entry.buildingData)
            {
                Debug.LogWarning(
                    "건물 데이터와 Prefab이 일치하지 않습니다: " +
                    entry.buildingData.buildingName
                );
                continue;
            }

            BuildingCardUI card =
                Instantiate(buildingCardPrefab, content);

            card.Setup(
                entry.buildingData,
                entry.buildingPrefab,
                buildingPlacement,
                inventoryUI,
                buildingModeManager
            );

            card.SetDetailPanel(detailUI);
            if (catalogBuilt) card.ApplyCompactLayout(ArtSize);
            buildingCards.Add(card);
        }

        ApplyFilter();
    }

    // 현재 보유 장식과 카드 목록을 비교해 사라진 카드를 제거하고 새 카드를 추가한다.
    public void RefreshDecorationCards()
    {
        //
        Debug.Log("데코레이션 목록 갱신 호출됨");

        Debug.Log("Inventory: " + (DecorationInventory.Instance != null));
        Debug.Log("Database: " + (decorationDatabase != null));
        Debug.Log("Content: " + (content != null));
        Debug.Log("Card Prefab: " + (buildingCardPrefab != null));
        //

        if (DecorationInventory.Instance == null ||
            decorationDatabase == null ||
            content == null ||
            buildingCardPrefab == null)
            return;

        List<BuildingData> ownedDecorations =
            DecorationInventory.Instance.GetOwnedDecorations();

        //
        Debug.Log("보유 데코레이션 종류 수: " + ownedDecorations.Count);
        //

        HashSet<BuildingData> ownedSet =
            new HashSet<BuildingData>(ownedDecorations);

        // 보유 수량 0개인 카드 제거
        List<BuildingData> removeList =
            new List<BuildingData>();

        foreach (var pair in decorationCards)
        {
            if (!ownedSet.Contains(pair.Key))
            {
                Destroy(pair.Value.gameObject);
                removeList.Add(pair.Key);
            }
        }

        foreach (BuildingData data in removeList)
        {
            decorationCards.Remove(data);
        }

        // 새롭게 획득한 데코레이션 카드 생성
        foreach (BuildingData data in ownedDecorations)
        {
            if (decorationCards.ContainsKey(data))
                continue;

            GameObject prefab =
                decorationDatabase.GetPrefab(data);

            if (prefab == null)
            {
                Debug.LogWarning(
                    "데코레이션 Prefab을 찾을 수 없습니다: " +
                    data.buildingName
                );
                continue;
            }

            Building building = prefab.GetComponent<Building>();

            if (building == null || building.Data != data)
            {
                Debug.LogWarning(
                    "데코레이션 데이터와 Prefab이 일치하지 않습니다: " +
                    data.buildingName
                );
                continue;
            }

            BuildingCardUI card =
                Instantiate(buildingCardPrefab, content);

            card.Setup(
                data,
                prefab,
                buildingPlacement,
                inventoryUI,
                buildingModeManager
            );

            card.SetDetailPanel(detailUI);
            if (catalogBuilt) card.ApplyCompactLayout(ArtSize);
            decorationCards.Add(data, card);
        }

        ApplyFilter();
    }

    // 지금 고른 장소([실외]/[실내])와 분류에 맞는 카드만 분류·이름 순서로 보여 주고, 선택이 없으면 첫 카드를 선택한다.
    private void ApplyFilter()
    {
        if (content == null)
            return;

        var visible = new List<BuildingCardUI>();

        foreach (BuildingCardUI card in AllCards())
        {
            bool show = Matches(card);
            card.gameObject.SetActive(show);

            if (show)
                visible.Add(card);
        }

        visible.Sort((a, b) =>
        {
            int byGroup = BuildCatalog.SortKey(a.Data).CompareTo(BuildCatalog.SortKey(b.Data));
            return byGroup != 0 ? byGroup : string.CompareOrdinal(a.Data.buildingName, b.Data.buildingName);
        });

        for (int i = 0; i < visible.Count; i++)
            visible[i].transform.SetSiblingIndex(i);

        RefreshChips(visible.Count);

        if (detailUI == null)
            return;

        detailUI.ClearIfHidden();

        if (detailUI.SelectedCard != null && detailUI.SelectedCard.gameObject.activeSelf)
            return;

        if (visible.Count > 0)
            detailUI.Select(visible[0]);
    }

    private IEnumerable<BuildingCardUI> AllCards()
    {
        foreach (BuildingCardUI card in buildingCards)
        {
            if (card != null && card.Data != null)
                yield return card;
        }

        foreach (BuildingCardUI card in decorationCards.Values)
        {
            if (card != null && card.Data != null)
                yield return card;
        }
    }

    private bool Matches(BuildingCardUI card)
    {
        if (BuildCatalog.PlaceOf(card.Data) != place)
            return false;

        return group == BuildCategory.Auto || BuildCatalog.CategoryOf(card.Data) == group;
    }

    // ----- 분류 칩과 격자 만들기 (게임 시작 때 한 번) -----

    private void BuildCatalogLayout()
    {
        if (catalogBuilt || content == null)
            return;

        ScrollRect scroll = content.GetComponentInParent<ScrollRect>(true);

        if (scroll == null)
            return;

        catalogBuilt = true;

        // 예전 분류 칩(전체·생산·특수·장식)은 숨긴다
        if (categoryChips != null)
            categoryChips.gameObject.SetActive(false);

        RectTransform scrollRect = (RectTransform)scroll.transform;
        RectTransform panel = (RectTransform)scrollRect.parent;
        float panelHeight = panel.rect.height > 1f ? panel.rect.height : FallbackHeight;
        float width = scrollRect.sizeDelta.x > 1f ? scrollRect.sizeDelta.x : 480f;

        // 목록: 분류 칩 두 줄 아래, 창 아래 끝까지. 위아래로 스크롤 (마우스 휠)
        scrollRect.anchorMin = scrollRect.anchorMax = new Vector2(0f, 1f);
        scrollRect.pivot = new Vector2(0f, 1f);
        scrollRect.anchoredPosition = new Vector2(scrollRect.anchoredPosition.x, -GridTop);
        scrollRect.sizeDelta = new Vector2(width, Mathf.Max(60f, panelHeight - GridTop));

        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;

        if (scroll.horizontalScrollbar != null)
        {
            scroll.horizontalScrollbar.gameObject.SetActive(false);
            scroll.horizontalScrollbar = null;
        }

        if (scroll.viewport != null)
        {
            scroll.viewport.anchorMin = Vector2.zero;
            scroll.viewport.anchorMax = Vector2.one;
            scroll.viewport.offsetMin = Vector2.zero;
            scroll.viewport.offsetMax = Vector2.zero;
        }

        // 격자: 한 줄에 Columns 개, 위에서부터 채운다
        RectTransform contentRect = (RectTransform)content;
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;

        foreach (LayoutGroup old in content.GetComponents<LayoutGroup>())
            DestroyImmediate(old);

        GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
        float cellWidth = Mathf.Floor((width - 8f - CellSpacing * (Columns - 1)) / Columns);
        grid.cellSize = new Vector2(cellWidth, CellHeight);
        grid.spacing = new Vector2(CellSpacing, CellSpacing);
        grid.padding = new RectOffset(2, 2, 2, 2);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 비었을 때 안내
        emptyText = CozyRuntimeUI.Text(scrollRect, "EmptyText", "이 분류에는 아직 없어요", 11f, CozyRuntimeUI.Muted,
            TextAlignmentOptions.Center, false);
        CozyRuntimeUI.Stretch(emptyText.rectTransform, 0f, 0f, 0f, 0f);
        emptyText.gameObject.SetActive(false);

        // 첫 줄: [건설|철거] 옆에 [실외] [실내], 오른쪽 끝에 개수
        float placeX = 160f;
        placeChips[BuildPlace.Outdoor] = MakeChip(panel, BuildCatalog.PlaceName(BuildPlace.Outdoor), placeX, 0f, 56f, 28f, 12.5f,
            () => SelectPlace(BuildPlace.Outdoor));
        placeChips[BuildPlace.Indoor] = MakeChip(panel, BuildCatalog.PlaceName(BuildPlace.Indoor), placeX + 60f, 0f, 56f, 28f, 12.5f,
            () => SelectPlace(BuildPlace.Indoor));

        countText = CozyRuntimeUI.Text(panel, "CatalogCount", "", 11f, CozyRuntimeUI.Muted, TextAlignmentOptions.MidlineRight, false);
        CozyRuntimeUI.TopLeft(countText.rectTransform, width - 80f, 0f, 78f, 28f);

        // 둘째 줄: 장소마다 분류 칩
        CreateGroupRow(panel, BuildPlace.Outdoor, BuildCatalog.OutdoorGroups);
        CreateGroupRow(panel, BuildPlace.Indoor, BuildCatalog.IndoorGroups);
    }

    private void CreateGroupRow(RectTransform panel, BuildPlace rowPlace, BuildCategory[] groups)
    {
        RectTransform row = CozyRuntimeUI.Rect(panel, "Groups_" + rowPlace);
        CozyRuntimeUI.TopLeft(row, 0f, 32f, 400f, 24f);
        groupRows[rowPlace] = row.gameObject;

        float x = 0f;

        foreach (BuildCategory g in groups)
        {
            BuildCategory captured = g;
            string text = BuildCatalog.GroupName(g);
            float w = 18f + text.Length * 12f;
            groupChips[(rowPlace, g)] = MakeChip(row, text, x, 0f, w, 24f, 11f, () => SelectGroup(captured));
            x += w + 4f;
        }
    }

    private Chip MakeChip(Transform parent, string text, float x, float y, float w, float h, float size, Action onClick)
    {
        Image background = CozyRuntimeUI.Image(parent, "Chip_" + text, "rounded_white", ChipOffColor, true);
        background.color = ChipOffColor;
        CozyRuntimeUI.TopLeft(background.rectTransform, x, y, w, h);

        Button button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick());

        TMP_Text label = CozyRuntimeUI.Text(background.transform, "Label", text, size, CozyRuntimeUI.Wood,
            TextAlignmentOptions.Center, true);
        CozyRuntimeUI.Stretch(label.rectTransform, 2f, 0f, 2f, 0f);

        return new Chip { background = background, label = label };
    }

    private void SelectPlace(BuildPlace newPlace)
    {
        if (place == newPlace)
            return;

        place = newPlace;
        group = BuildCategory.Auto;
        ResetScroll();
        ApplyFilter();
    }

    private void SelectGroup(BuildCategory newGroup)
    {
        if (group == newGroup)
            return;

        group = newGroup;
        ResetScroll();
        ApplyFilter();
    }

    private void ResetScroll()
    {
        ScrollRect scroll = content != null ? content.GetComponentInParent<ScrollRect>(true) : null;

        if (scroll != null)
            scroll.verticalNormalizedPosition = 1f;
    }

    // 고른 칩은 진한 나무색, 나머지는 옅게. 고른 장소의 분류 줄만 보인다
    private void RefreshChips(int shownCount)
    {
        if (!catalogBuilt)
            return;

        foreach (var pair in placeChips)
            Paint(pair.Value, pair.Key == place);

        foreach (var pair in groupRows)
            pair.Value.SetActive(pair.Key == place);

        foreach (var pair in groupChips)
            Paint(pair.Value, pair.Key.Item1 == place && pair.Key.Item2 == group);

        if (countText != null)
            countText.text = shownCount + "개";

        if (emptyText != null)
            emptyText.gameObject.SetActive(shownCount == 0);
    }

    private static void Paint(Chip chip, bool on)
    {
        chip.background.color = on ? ChipOnColor : ChipOffColor;
        chip.label.color = on ? CozyRuntimeUI.Cream : CozyRuntimeUI.Wood;
    }
}
