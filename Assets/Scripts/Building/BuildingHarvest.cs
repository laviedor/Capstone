using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 메인 건물의 수확 기능.
/// 설치 후 일정 시간(건물마다 BuildingData.productionInterval, 없으면 30초)이 지나면 건물 위에 수확 버튼을 띄우고,
/// 버튼을 누르면 자원을 지급한 뒤 다시 타이머를 시작한다.
/// 수확 버튼은 받을 자원을 그림과 개수로 보여 주는 둥근 말풍선이다. 예) [골드 그림 ×10]
/// (자원 그림은 인벤토리 창의 자원 칸과 같은 것을 쓴다: ResourceIcons)
/// 지급 자원은 BuildingData의 생산 목록(productions)을 따른다. (예: 대장간 = 돌 40)
/// 생산 목록이 비어 있는 건물은 수확하지 않는다 (지금 수확하는 건물: 내 집, 대장간, 빨간 헛간, 잡화점)
/// 내 집은 업그레이드 단계에 따라 수확량이 늘어난다 (HouseUpgrade)
/// 생산 목록이 있는 건물을 설치하면 BuildingPlacement가 자동으로 붙인다.
/// </summary>
[RequireComponent(typeof(Building))]
public class BuildingHarvest : MonoBehaviour
{
    [Header("수확 설정")]
    // 수확 버튼이 다시 뜨기까지 걸리는 시간(초)
    [SerializeField] private float harvestInterval = 30f;
    // BuildingData에 생산 목록이 없을 때 지급할 자원 종류
    [SerializeField] private ResourceType defaultRewardType = ResourceType.Gold;
    // BuildingData에 생산 목록이 없을 때 지급할 자원 수량
    [SerializeField] private int defaultRewardAmount = 10;
    // 켜면 같은 건물의 자동 생산(BuildingProduction)을 끄고 수확 버튼으로만 자원을 받는다
    [SerializeField] private bool replaceAutoProduction = true;

    [Header("버튼 모양")]
    // 버튼 크기(월드 단위). 높이는 그대로 쓰고, 폭은 내용(자원 그림과 개수)에 맞춰 정한다 (x 는 가장 좁을 때의 폭)
    [SerializeField] private Vector2 buttonSize = new Vector2(0.9f, 0.6f);
    // 건물 위쪽 끝과 버튼 사이 간격
    [SerializeField] private float buttonMargin = 0.3f;
    // 버튼 배경 색 (골드 그림이 묻히지 않게 밝은 노랑)
    [SerializeField] private Color buttonColor = new Color(1f, 0.93f, 0.66f, 1f);
    // 버튼 테두리 색
    [SerializeField] private Color outlineColor = new Color(0.45f, 0.27f, 0.08f, 1f);
    // 버튼 글자 색
    [SerializeField] private Color textColor = new Color(0.3f, 0.18f, 0.05f, 1f);
    // 버튼 안의 자원 그림 크기(월드 단위)
    [SerializeField] private float iconSize = 0.4f;
    // 버튼 안의 개수 글자 크기
    [SerializeField] private float labelFontSize = 3.4f;
    // 버튼 정렬 순서 (건물보다 위)
    [SerializeField] private int buttonSortingOrder = 50;
    // 버튼 글꼴 (비어 있으면 프로젝트의 한글 글꼴 D2Coding을 자동으로 찾는다)
    [SerializeField] private TMP_FontAsset labelFont;

    // 같은 오브젝트의 건물 정보
    private Building building;
    // 자원을 지급할 대상
    private PlayerResources playerResources;
    // 마지막 수확 이후 지난 시간
    private float timer;
    // 수확 가능 상태(버튼 표시 중) 여부
    private bool isReady;
    // 생성한 수확 버튼 오브젝트 (건물 크기 배율의 영향을 받지 않도록 건물 밖에 둔다)
    private GameObject buttonObject;
    // 만들어진 버튼의 실제 크기 (폭은 내용에 따라 달라진다)
    private Vector2 bubbleSize;

    // 버튼 안 배치 (월드 단위)
    private const float SidePadding = 0.13f;  // 내용과 버튼 좌우 끝 사이
    private const float IconGap = 0.04f;      // 자원 그림과 개수 사이
    private const float GroupGap = 0.16f;     // 자원이 여러 종류일 때 그 사이
    private const float OutlineWidth = 0.03f; // 테두리 두께
    // 수확 시 지급할 자원 목록
    private readonly List<ResourceAmount> rewards = new List<ResourceAmount>();

    // 찾은 한글 글꼴 (모든 건물이 공유)
    private static TMP_FontAsset cachedFont;

    // 수확 가능 여부
    public bool IsReady => isReady;
    // 다음 수확까지 남은 시간(초)
    public float RemainingTime => Mathf.Max(0f, harvestInterval - timer);

    /// <summary>수확으로 대체할 경우 기존 자동 생산을 끈다.</summary>
    private void Awake()
    {
        if (replaceAutoProduction)
        {
            BuildingProduction autoProduction = GetComponent<BuildingProduction>();

            if (autoProduction != null)
                autoProduction.enabled = false;
        }
    }

    /// <summary>필요한 참조를 찾고 수확 버튼을 만든 뒤 타이머를 시작한다.</summary>
    private void Start()
    {
        building = GetComponent<Building>();

        // 생산 목록이 없는 건물은 수확하지 않는다 (프리팹에 미리 붙어 있어도 꺼 둔다)
        if (building == null || !Produces(building.Data))
        {
            enabled = false;
            return;
        }

        // 수확 주기는 건물마다 BuildingData.productionInterval(초)을 쓴다 (비어 있으면 이 컴포넌트의 기본값)
        //   서버도 같은 값으로 계산한다 (ServerDataExporter → buildings.json 의 harvestSeconds)
        if (building != null && building.Data != null && building.Data.productionInterval > 0f)
            harvestInterval = building.Data.productionInterval;

        SetupRewards();

        playerResources = FindFirstObjectByType<PlayerResources>();

        if (playerResources == null)
        {
            Debug.LogError("PlayerResources를 찾을 수 없어 수확 기능을 끕니다.");
            enabled = false;
            return;
        }

        CreateButton();

        timer = 0f;
        SetReady(false);
    }

    /// <summary>설치된 건물만 시간을 누적하고, 시간이 다 되면 수확 버튼을 띄운다.</summary>
    private void Update()
    {
        if (building == null || !building.IsPlaced || isReady)
            return;

        timer += Time.deltaTime;

        if (timer >= harvestInterval)
        {
            SetReady(true);
        }
    }

    /// <summary>버튼을 건물 위에 두고 살짝 위아래로 움직여 눈에 띄게 한다.</summary>
    private void LateUpdate()
    {
        if (isReady)
        {
            UpdateButtonPosition();
        }
    }

    /// <summary>자원을 지급하고 버튼을 숨긴 뒤 타이머를 다시 시작한다.</summary>
    public void Harvest()
    {
        if (!isReady || playerResources == null)
            return;

        // 수확은 서버에 알려야 한다 (재화는 서버가 계산한다). 알리지 못하면 수확하지 않는다
        if (BuildingSync.Instance != null && !BuildingSync.Instance.OnLocalHarvest(this))
            return;

        string buildingName =
            building != null && building.Data != null
                ? building.Data.buildingName
                : gameObject.name;

        foreach (ResourceAmount reward in rewards)
        {
            playerResources.AddResource(reward.resourceType, reward.amount);

            Debug.Log(buildingName + " 수확 : " + reward.resourceType + " +" + reward.amount);
        }

        timer = 0f;
        SetReady(false);
    }

    /// <summary>수확까지 남은 시간을 맞춘다. 서버가 알려 준 수확 타이머를 반영할 때 쓴다. (BuildingSync 에서 호출)</summary>
    public void SetRemainingTime(float seconds)
    {
        timer = Mathf.Clamp(harvestInterval - seconds, 0f, harvestInterval);
        SetReady(timer >= harvestInterval);
    }

    /// <summary>BuildingData의 생산 목록으로 지급 자원을 정하고, 없으면 기본값을 쓴다.</summary>
    private void SetupRewards()
    {
        rewards.Clear();

        BuildingData data = building != null ? building.Data : null;

        if (data != null && data.productions != null)
        {
            foreach (ResourceProduction production in data.productions)
            {
                if (production == null || production.amount <= 0)
                    continue;

                rewards.Add(new ResourceAmount
                {
                    resourceType = production.resourceType,
                    amount = production.amount
                });
            }
        }

        // 내 집: 업그레이드 단계에 맞는 수확량 (서버 house.json 과 같은 표)
        if (data != null && data.buildingID == HouseUpgrade.HouseBuildingId)
        {
            rewards.Clear();
            rewards.AddRange(HouseUpgrade.HarvestFor(HouseUpgrade.ShownLevel));
        }
    }

    /// <summary>이 건물이 수확하는 건물인지 (생산 목록에 자원이 하나라도 있으면)</summary>
    public static bool Produces(BuildingData data)
    {
        if (data == null || data.productions == null)
            return false;

        foreach (ResourceProduction production in data.productions)
        {
            if (production != null && production.amount > 0)
                return true;
        }

        return false;
    }

    /// <summary>수확량이 바뀌었을 때 (예: 집 업그레이드) 버튼의 그림과 개수를 다시 만든다</summary>
    public void RefreshRewards()
    {
        if (!enabled || building == null)
            return;

        SetupRewards();

        if (buttonObject != null)
            Destroy(buttonObject);

        CreateButton();
        SetReady(isReady);
    }

    /// <summary>버튼에 꼭 필요한 글자 (이 글자들을 그릴 수 있는 글꼴을 고르는 데 쓴다. 곱하기 기호는 없으면 x 로 대신하므로 뺀다).</summary>
    private string GetLabelCharacters()
    {
        string characters = "x0123456789";

        foreach (ResourceAmount reward in rewards)
        {
            characters += GetResourceName(reward.resourceType);
        }

        return characters;
    }

    /// <summary>자원 종류의 한글 이름. (자원 그림이 없을 때 그림 대신 쓴다)</summary>
    private static string GetResourceName(ResourceType type)
    {
        switch (type)
        {
            case ResourceType.Gold:
                return "골드";
            case ResourceType.Stone:
                return "돌";
            case ResourceType.Wood:
                return "나무";
            default:
                return type.ToString();
        }
    }

    /// <summary>수확 가능 상태를 바꾸고 버튼 표시 여부를 맞춘다.</summary>
    private void SetReady(bool ready)
    {
        isReady = ready;

        if (buttonObject != null)
        {
            buttonObject.SetActive(ready && isActiveAndEnabled);

            if (ready)
                UpdateButtonPosition();
        }
    }

    /// <summary>
    /// 받을 자원을 그림과 개수로 보여 주는 둥근 말풍선 모양의 수확 버튼을 만든다. 예) [골드 그림 ×10]
    /// 자원이 여러 종류면 옆으로 나란히 놓고, 버튼 폭은 내용에 맞춘다. 클릭 판정용 콜라이더도 그 크기로 붙인다.
    /// </summary>
    private void CreateButton()
    {
        buttonObject = new GameObject(gameObject.name + "_HarvestButton");

        TMP_FontAsset font = labelFont != null ? labelFont : FindFontFor(GetLabelCharacters());
        // 곱하기 기호가 없는 글꼴이면 영문자 x 로 대신한다
        string times = font != null && font.HasCharacter('×', true, true) ? "×" : "x";

        // 내용: 자원마다 [그림][×개수] 를 왼쪽부터 놓는다 (나중에 전체를 가운데로 옮긴다)
        Transform content = new GameObject("Content").transform;
        content.SetParent(buttonObject.transform, false);
        float width = 0f; // 지금까지 놓은 내용의 폭

        foreach (ResourceAmount reward in rewards)
        {
            if (width > 0f)
                width += GroupGap;

            Sprite icon = ResourceIcons.Get(reward.resourceType);

            if (icon != null)
            {
                GameObject iconObject = new GameObject("Icon_" + reward.resourceType);
                iconObject.transform.SetParent(content, false);

                SpriteRenderer iconRenderer = iconObject.AddComponent<SpriteRenderer>();
                iconRenderer.sprite = icon;
                iconRenderer.sortingOrder = buttonSortingOrder + 1;

                // 그림의 긴 쪽이 iconSize 가 되게 하고, 그림의 가운데를 제자리에 맞춘다 (스프라이트의 기준점이 가운데가 아닐 수 있다)
                float scale = iconSize / Mathf.Max(icon.bounds.size.x, icon.bounds.size.y);
                iconObject.transform.localScale = new Vector3(scale, scale, 1f);
                iconObject.transform.localPosition = new Vector3(width + iconSize / 2f, 0f, 0f) - icon.bounds.center * scale;

                width += iconSize + IconGap;
            }

            // 그림이 없는 자원은 이름으로 대신한다. 예) "돌 ×6"
            string label = (icon != null ? "" : GetResourceName(reward.resourceType) + " ") + times + reward.amount;

            GameObject labelObject = new GameObject("Amount_" + reward.resourceType);
            labelObject.transform.SetParent(content, false);

            TextMeshPro text = labelObject.AddComponent<TextMeshPro>();

            if (font != null)
            {
                text.font = font;
                text.fontSharedMaterial = font.material;
            }

            text.text = label;
            text.color = textColor;
            text.fontSize = labelFontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.sortingOrder = buttonSortingOrder + 1;

            Vector2 labelSize = text.GetPreferredValues(label);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);
            text.rectTransform.sizeDelta = labelSize;
            text.rectTransform.localPosition = new Vector3(width, 0f, 0f);

            width += labelSize.x;
        }

        // 버튼 크기: 내용 폭에 좌우 여백을 더한다 (너무 좁지는 않게)
        bubbleSize = new Vector2(Mathf.Max(width + SidePadding * 2f, buttonSize.x), buttonSize.y);
        content.localPosition = new Vector3(-width / 2f, 0f, 0f);

        // 배경: 테두리 위에 바탕을 겹친 둥근 판
        AddBackground("Outline", bubbleSize + Vector2.one * (OutlineWidth * 2f), outlineColor, buttonSortingOrder - 1);
        AddBackground("Background", bubbleSize, buttonColor, buttonSortingOrder);

        // 클릭 판정
        BoxCollider2D buttonCollider = buttonObject.AddComponent<BoxCollider2D>();
        buttonCollider.size = bubbleSize;

        BuildingHarvestButton harvestButton =
            buttonObject.AddComponent<BuildingHarvestButton>();
        harvestButton.Initialize(this);

        buttonObject.SetActive(false);
    }

    /// <summary>버튼 뒤에 깔리는 둥근 판 하나. 모서리는 그대로 두고 가운데만 늘려서 그 크기(월드 단위)로 그린다.</summary>
    private void AddBackground(string objectName, Vector2 size, Color color, int sortingOrder)
    {
        GameObject background = new GameObject(objectName);
        background.transform.SetParent(buttonObject.transform, false);

        SpriteRenderer backgroundRenderer = background.AddComponent<SpriteRenderer>();
        backgroundRenderer.sprite = GetRoundedSprite();
        backgroundRenderer.drawMode = SpriteDrawMode.Sliced;
        backgroundRenderer.size = size;
        backgroundRenderer.color = color;
        backgroundRenderer.sortingOrder = sortingOrder;
    }

    // 버튼 배경용 둥근 네모 스프라이트 (모든 건물이 공유)
    private static Sprite roundedSprite;
    private const int RoundedTextureSize = 64; // 그림 크기(픽셀). 모서리 둘 사이에 늘릴 가운데 부분이 남아야 한다
    private const int RoundedRadius = 24;      // 모서리 반지름(픽셀)
    private const float RoundedPixelsPerUnit = 80f; // 반지름 24픽셀 = 0.3 월드 단위 (버튼 높이 0.6 의 절반: 양 끝이 반원이 된다)

    /// <summary>
    /// 흰색 둥근 네모 스프라이트를 만든다. 테두리(border)를 모서리 반지름만큼 주어, 늘려 그려도 모서리가 찌그러지지 않는다.
    /// (CozyUI 의 둥근 그림은 가운데 부분이 없어서 SpriteRenderer 로 늘리면 모서리만 그려진다)
    /// </summary>
    private static Sprite GetRoundedSprite()
    {
        if (roundedSprite != null)
            return roundedSprite;

        int size = RoundedTextureSize;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "HarvestButtonRounded";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;
        float straight = half - RoundedRadius; // 가운데에서 모서리 원의 중심까지

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 픽셀 가운데에서 둥근 네모의 가장자리까지의 거리 (안쪽이 음수). 가장자리 1픽셀은 부드럽게 흐린다
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - straight, 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - straight, 0f);
                float distance = Mathf.Sqrt(dx * dx + dy * dy) - RoundedRadius;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - distance) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        roundedSprite = Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            RoundedPixelsPerUnit,
            0,
            SpriteMeshType.FullRect,
            new Vector4(RoundedRadius, RoundedRadius, RoundedRadius, RoundedRadius)
        );
        roundedSprite.name = "HarvestButtonRounded";

        return roundedSprite;
    }

    /// <summary>건물 그림 위쪽 끝에 버튼을 두되, 화면 위로 벗어나지 않게 한다.</summary>
    private static CameraFollow cameraFollow;

    // 지금 보고 있는 맵의 경계 (마을 / 집 안 / 필드)
    private static MapBounds CurrentMapBounds()
    {
        if (cameraFollow == null)
            cameraFollow = FindFirstObjectByType<CameraFollow>();

        return cameraFollow != null ? cameraFollow.CurrentMapBounds : null;
    }

    private void UpdateButtonPosition()
    {
        if (buttonObject == null)
            return;

        float centerX = transform.position.x;
        float topY = transform.position.y + 1f;

        SpriteRenderer buildingRenderer = GetComponentInChildren<SpriteRenderer>();
        if (buildingRenderer != null)
        {
            centerX = buildingRenderer.bounds.center.x;
            topY = buildingRenderer.bounds.max.y;
        }

        float bob = Mathf.Sin(Time.time * 3f) * 0.05f;
        float y = topY + buttonMargin + buttonSize.y / 2f + bob;

        // 맵 위쪽 밖으로 나가지 않도록 제한 (카메라가 아니라 맵 경계 기준: 화면을 확대해 위아래로 움직여도 버튼이 화면을 따라오지 않고
        // 건물 위 제자리에 있다)
        MapBounds bounds = CurrentMapBounds();
        if (bounds != null)
        {
            float mapTop = bounds.Bounds.max.y;
            y = Mathf.Min(y, mapTop - buttonSize.y / 2f - 0.05f);
        }

        buttonObject.transform.position = new Vector3(centerX, y, 0f);
    }

    /// <summary>건물이 꺼지면(다른 씬으로 이동 등) 버튼도 숨긴다.</summary>
    private void OnDisable()
    {
        if (buttonObject != null)
            buttonObject.SetActive(false);
    }

    /// <summary>건물이 다시 켜지면 수확 가능 상태에 맞춰 버튼을 다시 보인다.</summary>
    private void OnEnable()
    {
        if (buttonObject != null)
        {
            buttonObject.SetActive(isReady);

            if (isReady)
                UpdateButtonPosition();
        }
    }

    /// <summary>건물이 철거되면 버튼도 함께 제거한다.</summary>
    private void OnDestroy()
    {
        if (buttonObject != null)
            Destroy(buttonObject);
    }

    // Resources 폴더 안의 한글 글꼴 파일 경로 (Assets/Resources/Fonts/D2CodingBold.ttf)
    private const string RuntimeFontResourcePath = "Fonts/D2CodingBold";

    /// <summary>
    /// 버튼 글자를 실제로 그릴 수 있는 글꼴을 찾는다. (한글이 없는 글꼴로 네모가 뜨는 것 방지)
    /// 1순위: Resources의 D2Coding .ttf로 실행 중에 만든 동적 글꼴 (필요한 한글을 자동 추가)
    /// 2순위: 이미 불러와진 TMP 글꼴 중 글자를 모두 그릴 수 있는 것
    /// </summary>
    private static TMP_FontAsset FindFontFor(string text)
    {
        string required = text.Replace("\n", "").Replace(" ", "");

        if (cachedFont != null && CanRender(cachedFont, required))
            return cachedFont;

        // 1순위: .ttf 원본으로 동적 글꼴 생성
        Font sourceFont = Resources.Load<Font>(RuntimeFontResourcePath);

        if (sourceFont != null)
        {
            TMP_FontAsset runtimeFont = TMP_FontAsset.CreateFontAsset(sourceFont);

            if (runtimeFont != null)
            {
                runtimeFont.name = "D2CodingBold (Runtime)";

                if (CanRender(runtimeFont, required))
                {
                    cachedFont = runtimeFont;
                    Debug.Log("수확 버튼 글꼴 : " + runtimeFont.name);
                    return cachedFont;
                }
            }
        }
        else
        {
            Debug.LogWarning("Resources/" + RuntimeFontResourcePath + " 글꼴 파일을 찾을 수 없습니다.");
        }

        // 2순위: 이미 불러와진 글꼴 중 글자를 그릴 수 있는 것
        foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (font != null && CanRender(font, required))
            {
                cachedFont = font;
                Debug.Log("수확 버튼 글꼴 : " + font.name);
                return cachedFont;
            }
        }

        Debug.LogWarning(
            "수확 버튼 글자를 표시할 한글 글꼴을 찾지 못했습니다. " +
            "BuildingHarvest의 Label Font에 한글 TMP 글꼴을 지정해 주세요."
        );

        return TMP_Settings.defaultFontAsset;
    }

    /// <summary>글꼴이 해당 글자를 모두 가지고 있는지 확인한다. (동적 글꼴이면 필요한 글자를 추가)</summary>
    private static bool CanRender(TMP_FontAsset font, string characters)
    {
        return font.HasCharacters(characters, out uint[] _, false, true);
    }
}
