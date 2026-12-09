using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 건설 창의 [페인팅] 탭 내용: 페인트붓으로 내 집, 대장간, 잡화점의 지붕 색을 바꾼다.
//   ┌ 붓 안내 + [건물 칠하기] ┐ ┌ 내 집 ┐ ┌ 대장간 ┐ ┌ 잡화점 ┐    건물 카드: 칠한 모습 그림, 이름, 지금 색
//   [건물 칠하기] 를 누르면 창이 닫히고 페인팅 모드가 된다: 마을의 건물을 클릭하면 팔레트가 뜬다 (PaintModeUI)
//   페인트붓이 없으면(대장간에서 만들기 전) 버튼과 카드가 잠겨 있고 안내만 보인다
//   TileTabUI 가 [페인팅] 탭을 만들 때 함께 만든다
public class PaintTabUI : MonoBehaviour
{
    private class Card
    {
        public int index;
        public Image art;
        public TMP_Text current;
        public Image chip;
    }

    private readonly List<Card> cards = new List<Card>();
    private TMP_Text infoTitle;
    private TMP_Text infoText;
    private Image infoIcon;
    private Button startButton;
    private ConstructionListUI constructionList;
    private bool dirty = true;

    public static PaintTabUI Create(Transform parent)
    {
        RectTransform root = CozyRuntimeUI.Rect(parent, "Cozy_PaintPanel");
        CozyRuntimeUI.Stretch(root, 0f, 0f, 0f, 0f);

        HorizontalLayoutGroup layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        PaintTabUI ui = root.gameObject.AddComponent<PaintTabUI>();
        ui.Build(root);
        root.gameObject.SetActive(false);
        return ui;
    }

    private void Build(RectTransform root)
    {
        CreateInfoCard(root);

        for (int i = 0; i < BuildingPaint.Buildings.Length; i++)
            cards.Add(CreateCard(root, i));

        BuildingPaint.Changed += MarkDirty;
        HouseUpgrade.Changed += MarkDirty;
        ToolInventory.Changed += MarkDirty;
    }

    private void OnDestroy()
    {
        BuildingPaint.Changed -= MarkDirty;
        HouseUpgrade.Changed -= MarkDirty;
        ToolInventory.Changed -= MarkDirty;
    }

    private void MarkDirty() => dirty = true;

    private void OnEnable() => dirty = true;

    // 왼쪽 안내 카드: 붓 그림과 쓰는 법 (붓이 없으면 만드는 곳 안내)
    private void CreateInfoCard(Transform parent)
    {
        Image background = CozyRuntimeUI.Image(parent, "Info", "card", CozyRuntimeUI.Cream);
        LayoutElement element = background.gameObject.AddComponent<LayoutElement>();
        element.flexibleWidth = 1.3f;
        RectTransform c = background.rectTransform;

        Image iconBox = CozyRuntimeUI.Image(c, "IconBox", "slot", new Color32(0xF3, 0xE3, 0xC8, 0xFF));
        CozyRuntimeUI.TopLeft(iconBox.rectTransform, 10f, 10f, 52f, 52f);
        RectTransform iconRect = CozyRuntimeUI.Rect(iconBox.transform, "Icon");
        CozyRuntimeUI.Stretch(iconRect, 7f, 7f, 7f, 7f);
        infoIcon = iconRect.gameObject.AddComponent<Image>();
        infoIcon.sprite = Resources.Load<Sprite>("Crafting/paintbrush_icon");
        infoIcon.preserveAspect = true;
        infoIcon.raycastTarget = false;

        infoTitle = CozyRuntimeUI.Text(c, "Title", "", 13.5f, CozyRuntimeUI.Ink, TextAlignmentOptions.MidlineLeft, true);
        Row(infoTitle.rectTransform, 72f, 10f, 14f, 20f);

        infoText = CozyRuntimeUI.Text(c, "Text", "", 10.5f, CozyRuntimeUI.Muted, TextAlignmentOptions.TopLeft, false);
        infoText.textWrappingMode = TextWrappingModes.Normal;
        infoText.richText = true;
        Row(infoText.rectTransform, 12f, 12f, 68f, 50f);

        startButton = CozyRuntimeUI.Button(c, "Start", "btn_primary", "건물 칠하기", Color.white, 12f,
            () => PaintModeUI.Begin(), new Color32(0x3F, 0x7A, 0x2E, 0xFF));
        RectTransform b = (RectTransform)startButton.transform;
        b.anchorMin = new Vector2(0f, 0f);
        b.anchorMax = new Vector2(1f, 0f);
        b.pivot = new Vector2(0.5f, 0f);
        b.offsetMin = new Vector2(12f, 10f);
        b.offsetMax = new Vector2(-12f, 40f);
    }

    private Card CreateCard(Transform parent, int index)
    {
        Card card = new Card { index = index };

        Image background = CozyRuntimeUI.Image(parent, "Paint_" + BuildingPaint.Buildings[index], "card", CozyRuntimeUI.Cream);
        LayoutElement element = background.gameObject.AddComponent<LayoutElement>();
        element.flexibleWidth = 1f;
        RectTransform c = background.rectTransform;

        // 칠한 모습
        Image frame = CozyRuntimeUI.Image(c, "ArtFrame", "slot", new Color32(0xE8, 0xF3, 0xD6, 0xFF));
        CozyRuntimeUI.TopLeft(frame.rectTransform, 8f, 8f, 62f, 62f);
        RectTransform artRect = CozyRuntimeUI.Rect(frame.transform, "Art");
        CozyRuntimeUI.Stretch(artRect, 4f, 4f, 4f, 4f);
        card.art = artRect.gameObject.AddComponent<Image>();
        card.art.preserveAspect = true;
        card.art.raycastTarget = false;

        TMP_Text title = CozyRuntimeUI.Text(c, "Name", BuildingPaint.BuildingNames[index], 13.5f, CozyRuntimeUI.Ink,
            TextAlignmentOptions.MidlineLeft, true);
        Row(title.rectTransform, 78f, 8f, 14f, 18f);

        // 지금 색 칩 + 이름
        card.chip = CozyRuntimeUI.Image(c, "Chip", "rounded_white", Color.white);
        CozyRuntimeUI.TopLeft(card.chip.rectTransform, 78f, 36f, 14f, 14f);
        card.chip.raycastTarget = false;

        card.current = CozyRuntimeUI.Text(c, "Current", "", 10.5f, CozyRuntimeUI.Muted, TextAlignmentOptions.MidlineLeft, false);
        Row(card.current.rectTransform, 98f, 8f, 35f, 16f);

        TMP_Text hint = CozyRuntimeUI.Text(c, "Hint", "마을에서 클릭해 칠해요", 9.5f, CozyRuntimeUI.Muted,
            TextAlignmentOptions.MidlineLeft, false);
        Row(hint.rectTransform, 10f, 8f, 80f, 16f);

        return card;
    }

    private void Update()
    {
        if (!dirty)
            return;

        dirty = false;
        Refresh();
    }

    private void Refresh()
    {
        bool hasBrush = ToolInventory.HasPaintBrush;

        infoTitle.text = hasBrush ? "지붕 칠하기" : "페인트붓 필요";
        infoText.text = hasBrush
            ? "건물을 클릭하면 팔레트가 떠요.\n<b>친구에게도 내 색이 보여요.</b>"
            : "마을의 <b>대장간</b>을 클릭해 페인트붓을 만들면 지붕을 칠할 수 있어요.";
        infoIcon.color = hasBrush ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        startButton.interactable = hasBrush;

        foreach (Card card in cards)
        {
            string id = BuildingPaint.Buildings[card.index];
            int color = BuildingPaint.MyColor(card.index);

            card.current.text = BuildingPaint.Colors[color].name;
            card.chip.color = color == 0 ? (Color)BuildingPaint.OriginalColors[card.index] : (Color)BuildingPaint.Colors[color].color;
            card.art.sprite = BuildingPaint.Apply(BaseSprite(id), id, color);
            card.art.enabled = card.art.sprite != null;
            card.art.color = hasBrush ? Color.white : new Color(1f, 1f, 1f, 0.6f);
        }
    }

    // 칠하기 전 그림: 집은 지금 단계 그림, 대장간·잡화점은 건설 목록의 프리팹 그림
    private Sprite BaseSprite(string id)
    {
        if (id == HouseUpgrade.HouseBuildingId)
            return HouseUpgrade.SpriteFor(HouseUpgrade.MyLevel);

        if (constructionList == null)
            constructionList = FindFirstObjectByType<ConstructionListUI>(FindObjectsInactive.Include);

        GameObject prefab = constructionList != null ? constructionList.FindPrefab(id) : null;
        SpriteRenderer body = prefab != null ? prefab.GetComponent<SpriteRenderer>() : null;
        return body != null ? body.sprite : null;
    }

    // 부모 가로를 채우는 한 줄 (위에서 top 만큼 내려와 height 높이)
    private static void Row(RectTransform rt, float left, float right, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, -top - height);
        rt.offsetMax = new Vector2(-right, -top);
    }
}
