using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 페인팅 모드 (건설·철거 모드와 같은 방식)
//   건설 창 [페인팅] 탭의 [건물 칠하기] 를 누르면 시작한다 (Begin). 화면 아래 안내 바에 [페인팅] 이 보인다
//   마을의 내 집, 대장간, 잡화점에 마우스를 올리면 반짝이고, 클릭하면 그 건물 옆에 나무 팔레트가 뜬다
//   팔레트에는 물감 9개(원래 색 + 8색)가 짜여 있다
//     물감에 마우스를 올리면 흰 테두리가 생기고 살짝 들리며, 가운데에 색 이름이 보인다
//     물감을 클릭하면 그 자리에서 바로 지붕 색이 바뀐다 (서버에 저장, 지금 색 물감은 노란 테두리)
//   팔레트 닫기: 빈 곳 클릭, 우클릭, 팔레트의 X / 모드 끝내기: 안내 바의 [끝내기], 팔레트가 없을 때 우클릭
//   BuildingModeManager 가 시작할 때 스스로 만든다 (씬에 따로 놓지 않아도 됨)
public class PaintModeUI : MonoBehaviour
{
    // 팔레트 그림(Resources/Paint/palette.png) 1칸 = UI 2
    private const float Zoom = 2f;
    private const float Gap = 6f;
    private const float BottomBarSpace = 50f; // 화면 아래 안내 바 자리
    private static readonly Vector2 PaletteSize = new Vector2(92f, 62f);
    private static readonly Vector2 BlobSize = new Vector2(12f, 10f);

    // 물감 자리 (팔레트 그림 칸 좌표, 물감 그림의 가운데. palette.png 를 만들 때 쓴 자리와 같다)
    private static readonly Vector2[] BlobCenters =
    {
        new Vector2(25, 13), new Vector2(37, 9), new Vector2(50, 8), new Vector2(63, 10), new Vector2(74, 16),
        new Vector2(81, 27), new Vector2(79, 39), new Vector2(69, 48), new Vector2(56, 51),
    };

    private static readonly Color HoverRing = Color.white;
    private static readonly Color CurrentRing = new Color32(0xFF, 0xD6, 0x5C, 0xFF);
    private static readonly Color HoverTintA = new Color(1f, 1f, 1f, 1f);
    private static readonly Color HoverTintB = new Color(1f, 0.93f, 0.74f, 1f);

    private static PaintModeUI instance;

    private class Blob
    {
        public RectTransform rect;
        public Vector2 home;
        public Image body;
        public Image ring;
    }

    private BuildingModeManager modeManager;
    private RectTransform canvas;
    private RectTransform palette;
    private TMP_Text title;
    private TMP_Text colorName;
    private readonly List<Blob> blobs = new List<Blob>();

    private Building target;        // 팔레트를 띄운 건물
    private int hoverColor = -1;    // 마우스를 올린 물감
    private int closedFrame = -1;
    private float openedAt;
    private ChatClient chatClient;

    // 마우스를 올린 건물 강조 (원래 색을 기억해 두었다가 되돌린다)
    private Building highlighted;
    private readonly List<KeyValuePair<SpriteRenderer, Color>> originalColors =
        new List<KeyValuePair<SpriteRenderer, Color>>();

    // 팔레트가 떠 있거나 이번 프레임에 닫혔으면 (안내 바가 우클릭으로 모드를 끝내지 않게)
    // 튜토리얼: 팔레트가 떠 있는지, color 번 물감의 자리
    public static bool PaletteOpen => instance != null && instance.target != null;
    public static RectTransform BlobRect(int color) =>
        instance != null && instance.target != null && color >= 0 && color < instance.blobs.Count ? instance.blobs[color].rect : null;

    public static bool AnyOpen => instance != null && (instance.target != null || instance.closedFrame == Time.frameCount);

    public static void Ensure(BuildingModeManager manager)
    {
        if (instance != null)
        {
            instance.modeManager = manager;
            return;
        }

        RectTransform root = CozyRuntimeUI.CreateCanvas("PaintModeUI", 245);
        instance = root.gameObject.AddComponent<PaintModeUI>();
        instance.modeManager = manager;
        instance.canvas = root;
        instance.Build();
    }

    // 페인팅 모드 시작 (건설 창 [페인팅] 탭의 버튼). 시작했으면 true
    public static bool Begin()
    {
        if (!ToolInventory.HasPaintBrush)
        {
            Toast.Show("대장간에서 페인트붓을 먼저 만들어 주세요.");
            return false;
        }

        // 친구 마을, 광장에서는 칠할 수 없다
        if (WorldSync.BlockBuildingChange())
            return false;

        if ((FieldSceneManager.Instance != null && FieldSceneManager.Instance.IsInField) ||
            (HouseSceneManager.Instance != null && HouseSceneManager.Instance.IsInsideHouse))
        {
            Toast.Show("마을에서만 건물을 칠할 수 있어요.");
            return false;
        }

        BuildingModeManager manager = instance != null && instance.modeManager != null
            ? instance.modeManager
            : FindFirstObjectByType<BuildingModeManager>();

        if (manager == null)
        {
            Debug.LogError("BuildingModeManager를 찾을 수 없어 페인팅 모드를 켤 수 없습니다.");
            return false;
        }

        InventoryUI inventory = FindFirstObjectByType<InventoryUI>();

        if (inventory != null)
            inventory.CloseInventory();

        manager.EnterPaintMode();
        return true;
    }

    // ----- 팔레트 만들기 -----

    private void Build()
    {
        palette = CozyRuntimeUI.Rect(canvas, "Palette");
        palette.anchorMin = palette.anchorMax = new Vector2(0.5f, 0.5f);
        palette.pivot = new Vector2(0f, 0.5f);
        palette.sizeDelta = PaletteSize * Zoom;

        Image board = palette.gameObject.AddComponent<Image>();
        board.sprite = Resources.Load<Sprite>("Paint/palette");
        board.raycastTarget = true; // 팔레트 위 클릭은 마을로 가지 않는다

        // 가운데: 건물 이름, 색 이름
        title = CozyRuntimeUI.Text(palette, "Title", "", 12.5f, CozyRuntimeUI.Ink, TextAlignmentOptions.Center, true);
        CozyRuntimeUI.TopLeft(title.rectTransform, 30f * Zoom, 21f * Zoom, 36f * Zoom, 8f * Zoom);

        colorName = CozyRuntimeUI.Text(palette, "ColorName", "", 10.5f, CozyRuntimeUI.Ink, TextAlignmentOptions.Center, false);
        CozyRuntimeUI.TopLeft(colorName.rectTransform, 28f * Zoom, 30f * Zoom, 40f * Zoom, 8f * Zoom);

        Sprite body = Resources.Load<Sprite>("Paint/paint_blob");
        Sprite shine = Resources.Load<Sprite>("Paint/paint_blob_shine");
        Sprite ring = Resources.Load<Sprite>("Paint/paint_blob_ring");

        for (int i = 0; i < BuildingPaint.Colors.Length && i < BlobCenters.Length; i++)
            blobs.Add(CreateBlob(i, body, shine, ring));

        // 닫기 (오른쪽 위)
        Button close = CozyRuntimeUI.Button(palette, "Close", "btn_secondary", "X", CozyRuntimeUI.Wood, 10f, Close, CozyRuntimeUI.Cream);
        RectTransform c = (RectTransform)close.transform;
        c.anchorMin = c.anchorMax = new Vector2(1f, 1f);
        c.pivot = new Vector2(1f, 1f);
        c.sizeDelta = new Vector2(22f, 20f);
        c.anchoredPosition = new Vector2(4f, 4f);

        palette.gameObject.SetActive(false);
    }

    private Blob CreateBlob(int index, Sprite bodySprite, Sprite shineSprite, Sprite ringSprite)
    {
        Blob blob = new Blob();
        Vector2 topLeft = BlobCenters[index] - new Vector2(Mathf.Floor(BlobSize.x / 2f), Mathf.Floor(BlobSize.y / 2f));

        blob.rect = CozyRuntimeUI.Rect(palette, "Paint" + index);
        CozyRuntimeUI.TopLeft(blob.rect, topLeft.x * Zoom, topLeft.y * Zoom, BlobSize.x * Zoom, BlobSize.y * Zoom);
        blob.home = blob.rect.anchoredPosition;

        // 테두리 (물감보다 한 칸씩 크다, 물감 뒤에 그린다)
        RectTransform ringRect = CozyRuntimeUI.Rect(blob.rect, "Ring");
        CozyRuntimeUI.Stretch(ringRect, -2f * Zoom, -2f * Zoom, -2f * Zoom, -2f * Zoom);
        blob.ring = ringRect.gameObject.AddComponent<Image>();
        blob.ring.sprite = ringSprite;
        blob.ring.raycastTarget = false;
        blob.ring.enabled = false;

        RectTransform bodyRect = CozyRuntimeUI.Rect(blob.rect, "Body");
        CozyRuntimeUI.Stretch(bodyRect, 0f, 0f, 0f, 0f);
        blob.body = bodyRect.gameObject.AddComponent<Image>();
        blob.body.sprite = bodySprite;
        blob.body.raycastTarget = true;

        RectTransform shineRect = CozyRuntimeUI.Rect(blob.rect, "Shine");
        CozyRuntimeUI.Stretch(shineRect, 0f, 0f, 0f, 0f);
        Image shine = shineRect.gameObject.AddComponent<Image>();
        shine.sprite = shineSprite;
        shine.raycastTarget = false;

        EventTrigger trigger = blob.body.gameObject.AddComponent<EventTrigger>();
        AddTrigger(trigger, EventTriggerType.PointerEnter, _ => SetHover(index));
        AddTrigger(trigger, EventTriggerType.PointerExit, _ =>
        {
            if (hoverColor == index)
                SetHover(-1);
        });
        AddTrigger(trigger, EventTriggerType.PointerClick, data =>
        {
            if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left)
                Pick(index);
        });

        return blob;
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(action);
        trigger.triggers.Add(entry);
    }

    // ----- 매 프레임 -----

    private void Update()
    {
        bool active = modeManager != null && modeManager.isActiveAndEnabled &&
                      modeManager.IsBuildMode && modeManager.CurrentTool == BuildingTool.Paint;

        if (!active || Mouse.current == null)
        {
            if (target != null)
                Close();

            SetHighlight(null);
            return;
        }

        // 칠하던 건물이 사라지면 (철거, 마을 이동) 팔레트를 닫는다
        if (palette.gameObject.activeSelf && target == null)
            Close();

        bool overUI = UIInput.IsPointerOverUI();
        Building under = overUI ? null : BuildingAtPointer();
        Building paintable = under != null && BuildingPaint.IsPaintable(under.Data.buildingID) ? under : null;

        // 칠할 수 있는 건물에 마우스를 올리면 부드럽게 반짝인다 (팔레트를 띄운 건물은 색이 잘 보이게 그대로)
        if (paintable != null && paintable != target)
        {
            float t = (Mathf.Sin(Time.unscaledTime * 6f) + 1f) / 2f;
            SetHighlight(paintable, Color.Lerp(HoverTintA, HoverTintB, t));
        }
        else
        {
            SetHighlight(null);
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && !overUI)
        {
            if (paintable != null)
                Open(paintable);
            else if (under != null)
                Toast.Show("내 집, 대장간, 잡화점만 칠할 수 있어요.");
            else if (target != null)
                Close();
        }

        if (Mouse.current.rightButton.wasPressedThisFrame && target != null)
            Close();
    }

    private void LateUpdate()
    {
        if (target == null || !palette.gameObject.activeSelf)
            return;

        Place();

        // 열릴 때 살짝 커지며 나타난다
        float k = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.12f);
        float scale = Mathf.Lerp(0.85f, 1f, 1f - (1f - k) * (1f - k));
        palette.localScale = new Vector3(scale, scale, 1f);
    }

    // 건물 오른쪽에 팔레트를 둔다 (화면 밖으로 나가면 왼쪽에)
    private void Place()
    {
        Camera cam = Camera.main;

        if (cam == null)
            return;

        Bounds bounds = BoundsOf(target);
        Vector2 right = cam.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.center.y, 0f));
        Vector2 left = cam.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.center.y, 0f));

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, right, null, out Vector2 r);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, left, null, out Vector2 l);

        Rect area = canvas.rect;
        Vector2 size = palette.sizeDelta;
        bool flip = r.x + Gap + size.x > area.xMax - 4f;
        float x = flip ? l.x - Gap - size.x : r.x + Gap;
        x = Mathf.Clamp(x, area.xMin + 4f, area.xMax - size.x - 4f);

        float minY = area.yMin + BottomBarSpace + size.y / 2f;
        float maxY = area.yMax - 4f - size.y / 2f;
        float y = minY <= maxY ? Mathf.Clamp(r.y, minY, maxY) : (area.yMin + area.yMax) / 2f;

        palette.pivot = new Vector2(0f, 0.5f);
        palette.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
    }

    // 건물의 크기: 클릭 판정(충돌체)이 있으면 그것, 없으면 그림
    private static Bounds BoundsOf(Building building)
    {
        Collider2D collider = building.GetComponentInChildren<Collider2D>();

        if (collider != null)
            return collider.bounds;

        SpriteRenderer body = building.GetComponentInChildren<SpriteRenderer>();
        return body != null ? body.bounds : new Bounds(building.transform.position, Vector3.one);
    }

    // ----- 열고 닫기, 칠하기 -----

    private void Open(Building building)
    {
        if (!ToolInventory.HasPaintBrush)
        {
            Toast.Show("대장간에서 페인트붓을 먼저 만들어 주세요.");
            return;
        }

        bool fresh = target != building || !palette.gameObject.activeSelf;
        target = building;
        hoverColor = -1;
        palette.gameObject.SetActive(true);

        if (fresh)
            openedAt = Time.unscaledTime;

        RefreshBlobs();
        Place();
    }

    private void Close()
    {
        if (palette.gameObject.activeSelf || target != null)
            closedFrame = Time.frameCount;

        target = null;
        hoverColor = -1;
        palette.gameObject.SetActive(false);
    }

    private void SetHover(int color)
    {
        hoverColor = color;
        RefreshBlobs();
    }

    private void Pick(int color)
    {
        if (target == null || target.Data == null)
            return;

        if (!ToolInventory.HasPaintBrush)
        {
            Toast.Show("대장간에서 페인트붓을 먼저 만들어 주세요.");
            return;
        }

        string id = target.Data.buildingID;

        if (BuildingPaint.MyColor(BuildingPaint.IndexOf(id)) == color)
            return;

        if (chatClient == null)
            chatClient = FindFirstObjectByType<ChatClient>(FindObjectsInactive.Include);

        if (chatClient == null || !chatClient.SendPaint(id, color))
        {
            Toast.Show("서버에 연결되어 있지 않아 칠할 수 없어요.");
            return;
        }

        // 서버 답을 기다리지 않고 바로 칠한다 (서버가 거절하면 재화 알림으로 원래대로 돌아온다)
        BuildingPaint.SetMine(id, color);
        RefreshBlobs();
    }

    // 물감 색, 테두리, 가운데 글자를 지금 상태에 맞춘다
    private void RefreshBlobs()
    {
        if (target == null || target.Data == null)
            return;

        int building = BuildingPaint.IndexOf(target.Data.buildingID);
        int current = BuildingPaint.MyColor(building);

        for (int i = 0; i < blobs.Count; i++)
        {
            Blob blob = blobs[i];
            bool hover = i == hoverColor;
            bool now = i == current;

            blob.body.color = i == 0 && building >= 0
                ? (Color)BuildingPaint.OriginalColors[building]
                : (Color)BuildingPaint.Colors[i].color;
            blob.ring.enabled = hover || now;
            blob.ring.color = hover ? HoverRing : CurrentRing;
            blob.rect.anchoredPosition = blob.home + (hover ? new Vector2(0f, 2f) : Vector2.zero);
        }

        title.text = building >= 0 ? BuildingPaint.BuildingNames[building] : "";
        colorName.text = hoverColor >= 0
            ? BuildingPaint.Colors[hoverColor].name
            : "지금: " + BuildingPaint.Colors[current].name;
    }

    // ----- 마우스 아래 건물 -----

    // 마우스 위치의 설치된 건물 (겹치면 앞쪽 건물). BuildingDemolition 과 같은 방법
    private static Building BuildingAtPointer()
    {
        Camera cam = Camera.main;

        if (cam == null)
            return null;

        Vector3 world = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Collider2D[] hits = Physics2D.OverlapPointAll(new Vector2(world.x, world.y));

        Building best = null;
        int bestOrder = int.MinValue;
        float bestY = float.MaxValue;

        foreach (Collider2D hit in hits)
        {
            Building building = hit.GetComponentInParent<Building>();

            if (building == null || !building.IsPlaced || building.Data == null)
                continue;

            SpriteRenderer renderer = building.GetComponentInChildren<SpriteRenderer>();
            int order = renderer != null ? renderer.sortingOrder : 0;
            float y = building.transform.position.y;

            if (order > bestOrder || (order == bestOrder && y < bestY))
            {
                best = building;
                bestOrder = order;
                bestY = y;
            }
        }

        return best;
    }

    private void SetHighlight(Building building, Color tint = default)
    {
        if (highlighted != building)
        {
            foreach (KeyValuePair<SpriteRenderer, Color> pair in originalColors)
            {
                if (pair.Key != null)
                    pair.Key.color = pair.Value;
            }

            originalColors.Clear();
            highlighted = building;

            if (building != null)
            {
                foreach (SpriteRenderer renderer in building.GetComponentsInChildren<SpriteRenderer>())
                    originalColors.Add(new KeyValuePair<SpriteRenderer, Color>(renderer, renderer.color));
            }
        }

        if (building == null)
            return;

        foreach (KeyValuePair<SpriteRenderer, Color> pair in originalColors)
        {
            if (pair.Key != null)
                pair.Key.color = pair.Value * tint;
        }
    }

    private void OnDestroy()
    {
        SetHighlight(null);

        if (instance == this)
            instance = null;
    }
}
