using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 광장 채팅을 하면 말한 사람의 캐릭터 머리 위(이름표 바로 위)에 잠깐 뜨는 말풍선
//   말한 사람의 캐릭터가 지금 내 화면에 있을 때만 뜬다 = 같은 곳에 같이 있는 사람들에게만 보인다 (내가 한 말은 내 캐릭터 위에 뜬다)
//   화면에 직접 그리는 UI 라서, 카메라가 멀어져 캐릭터가 작게 보여도 글자 크기는 그대로이고 캐릭터가 움직이면 따라간다
//   몇 초 뒤에 흐려지며 사라지고, 그 전에 같은 사람이 또 말하면 새 말로 바뀐다. 긴 말은 세 줄까지만 보이고 뒤는 … 으로 줄인다
//   화면 가장자리에서는 잘리지 않게 안쪽으로 밀리고, 꼬리는 계속 그 캐릭터를 가리킨다
//   다른 모든 UI(Tab 창, 도구 줄, 채팅 화면 ...)보다 아래에 그려서 창을 가리지 않는다 (채팅 화면이 열려 있으면 그 뒤로 비쳐 보인다)
//   ChatUI 가 광장 채팅을 받을 때마다 Show 를 부른다 (친구와의 1:1 채팅에는 말풍선이 없다). 캔버스는 처음 쓸 때 만든다
[DefaultExecutionOrder(1000)] // 카메라(CameraFollow)와 이름표(PlayerNameLabel)가 이번 프레임의 자리로 옮겨진 다음에 말풍선을 놓는다: 화면을 둘러볼 때 한 프레임씩 밀리지 않게
public class ChatBubbles : MonoBehaviour
{
    private const int SortingOrder = -10;     // 다른 모든 UI 캔버스(0 이상)보다 아래

    // 크기 (이 캔버스 단위)
    private const int FontSize = 13;
    private const float MaxTextWidth = 180f;  // 이보다 긴 말은 다음 줄로 넘긴다
    private const int MaxLines = 3;           // 이보다 긴 말은 잘라서 … 을 붙인다
    private const float PaddingX = 9f;
    private const float PaddingY = 6f;
    private const float MinWidth = 34f;
    private const float Border = 1.5f;        // 테두리 두께
    private const float Radius = 7f;          // 상자 모서리의 둥근 정도
    private const float TailSize = 9f;        // 꼬리 (45도 돌린 네모의 한 변, 아래쪽 절반이 상자 밖으로 나온다)
    private const float TailInset = 12f;      // 꼬리가 상자의 양 끝에서 이만큼은 떨어져 있게 한다
    private const float Gap = 2f;             // 이름표와 꼬리 끝 사이
    private const float ScreenMargin = 4f;    // 화면 끝과 말풍선 사이

    // 떠 있는 시간: 긴 말일수록 오래 (초)
    private const float MinSeconds = 4f;
    private const float MaxSeconds = 8f;
    private const float SecondsPerCharacter = 0.08f;
    private const float FadeIn = 0.12f;
    private const float FadeOut = 0.4f;

    private const float Diagonal = 0.7071f;   // 45도 돌린 네모의 한 변에 대한 꼭짓점까지의 거리 비율
    private const float TailDrop = (TailSize + Border * 2f) * Diagonal; // 상자 아래 끝에서 꼬리 끝(테두리 포함)까지

    private static readonly Color FillColor = CozyRuntimeUI.Cream;
    private static readonly Color OutlineColor = CozyRuntimeUI.Wood;
    private static readonly Color TextColor = CozyRuntimeUI.Ink;

    private class Bubble
    {
        public string speaker;
        public Transform character;      // 말한 사람의 캐릭터
        public Text nameText;            // 그 캐릭터의 이름표 글자 (말풍선은 그 바로 위에 뜬다)
        public SpriteRenderer body;      // 이름표가 없으면 몸 그림의 위에 띄운다
        public RectTransform root;       // 말풍선 상자 (왼쪽 아래가 기준)
        public RectTransform tail;
        public RectTransform tailOutline;
        public CanvasGroup group;
        public Text text;
        public float shownAt;            // 띄운 시각 (Time.unscaledTime)
        public float seconds;            // 떠 있는 시간
    }

    private static ChatBubbles instance;
    private static Sprite tailSprite;

    private readonly List<Bubble> bubbles = new List<Bubble>(); // 지금 떠 있는 말풍선 (한 사람에 하나)
    private RectTransform canvasRect;
    private Canvas canvas;
    private Font font;

    // speaker 가 한 말을 그 사람의 캐릭터 머리 위에 띄운다. 그 캐릭터가 지금 내 화면에 없으면 아무 일도 없다
    public static void Show(string speaker, string text, Font font)
    {
        if (string.IsNullOrEmpty(speaker) || string.IsNullOrWhiteSpace(text)) return;

        Transform character = FindCharacter(speaker);
        if (character == null) return; // 같은 곳에 없는 사람의 말: 채팅 화면의 대화 목록에만 보인다

        if (instance == null) instance = Create(font);
        instance.ShowOn(speaker, character, text);
    }

    // 그 이름의 캐릭터: 나면 내 캐릭터, 아니면 같은 곳에 있어 화면에 만들어져 있는 다른 플레이어
    static Transform FindCharacter(string speaker)
    {
        if (speaker == LoginUI.Username)
        {
            LocalPlayerSync me = FindFirstObjectByType<LocalPlayerSync>();
            return me != null ? me.transform : null;
        }

        foreach (RemotePlayer player in FindObjectsByType<RemotePlayer>(FindObjectsSortMode.None))
        {
            if (player.PlayerName == speaker) return player.transform;
        }
        return null;
    }

    static ChatBubbles Create(Font font)
    {
        RectTransform canvasRect = CozyRuntimeUI.CreateCanvas("ChatBubbles", SortingOrder);
        // 방금 만든 캔버스는 다음에 그려질 때까지 화면 배율(CanvasScaler)이 적용되지 않는다.
        // 처음 띄우는 말풍선도 크기와 자리를 바로 계산할 수 있게 지금 적용시킨다
        Canvas.ForceUpdateCanvases();

        GraphicRaycaster raycaster = canvasRect.GetComponent<GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = false; // 보여 주기만 한다: 마우스는 그대로 뒤의 게임 화면에 닿는다

        ChatBubbles created = canvasRect.gameObject.AddComponent<ChatBubbles>();
        created.canvasRect = canvasRect;
        created.canvas = canvasRect.GetComponent<Canvas>();
        created.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return created;
    }

    void ShowOn(string speaker, Transform character, string value)
    {
        Bubble bubble = bubbles.Find(b => b.speaker == speaker);
        float now = Time.unscaledTime;

        if (bubble == null)
        {
            bubble = NewBubble();
            bubble.speaker = speaker;
            bubble.shownAt = now;
            bubbles.Add(bubble);
        }
        else
        {
            bubble.shownAt = now - FadeIn; // 떠 있던 말풍선은 말만 바뀐다 (다시 서서히 나타나지 않는다)
        }

        if (bubble.character != character)
        {
            bubble.character = character;
            PlayerNameLabel label = character.GetComponentInChildren<PlayerNameLabel>();
            bubble.nameText = label != null ? label.GetComponentInChildren<Text>() : null;
            bubble.body = character.GetComponentInChildren<SpriteRenderer>();
        }

        SetText(bubble, value);
        bubble.seconds = Mathf.Clamp(MinSeconds + bubble.text.text.Length * SecondsPerCharacter, MinSeconds, MaxSeconds);
        bubble.root.SetAsLastSibling(); // 방금 한 말이 다른 말풍선보다 위에 보이게
        bubble.group.alpha = Alpha(bubble, now);

        Camera cam = Camera.main;
        if (cam != null) Place(bubble, cam);
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        float now = Time.unscaledTime;

        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble bubble = bubbles[i];

            // 다 보여 줬거나, 그 사람이 다른 곳으로 가서 캐릭터가 사라짐
            if (bubble.character == null || now - bubble.shownAt >= bubble.seconds)
            {
                Destroy(bubble.root.gameObject);
                bubbles.RemoveAt(i);
                continue;
            }

            bool visible = cam != null && bubble.character.gameObject.activeInHierarchy;
            bubble.group.alpha = visible ? Alpha(bubble, now) : 0f;
            if (visible) Place(bubble, cam);
        }
    }

    // 서서히 나타났다가 끝날 때 서서히 사라진다
    static float Alpha(Bubble bubble, float now)
    {
        float age = now - bubble.shownAt;
        return Mathf.Clamp01(Mathf.Min(age / FadeIn, (bubble.seconds - age) / FadeOut));
    }

    // 말풍선 꼬리 끝이 가리킬 곳 (월드 좌표): 이름표 글자의 바로 위. 이름표가 없으면 몸 그림의 위
    static Vector3 Anchor(Bubble bubble)
    {
        if (bubble.nameText != null && bubble.nameText.isActiveAndEnabled)
        {
            // 이름표 글자는 이름표 한가운데에 놓여 있다: 가운데에서 글자 높이의 절반 남짓 올라간 곳이 글자의 위 끝
            Transform label = bubble.nameText.transform;
            return label.position + label.up * (bubble.nameText.fontSize * 0.62f * label.lossyScale.y);
        }

        if (bubble.body != null)
        {
            Bounds bounds = bubble.body.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        return bubble.character.position;
    }

    // 캐릭터를 따라 말풍선을 놓는다. 글자가 흐려지지 않게 화면 픽셀에 맞춘 자리에 놓는다
    void Place(Bubble bubble, Camera cam)
    {
        float scale = canvas.scaleFactor;
        Vector3 screen = cam.WorldToScreenPoint(Anchor(bubble));
        Vector2 point = new Vector2(screen.x, screen.y) / scale; // 캔버스 단위 (화면 왼쪽 아래가 원점)
        Vector2 canvasSize = canvasRect.rect.size;
        Vector2 size = bubble.root.rect.size;

        float left = point.x - size.x * 0.5f;
        float bottom = point.y + Gap + TailDrop;

        // 캐릭터가 화면 안에 있으면 말풍선이 화면 밖으로 잘리지 않게 안쪽으로 민다
        bool onScreen = point.x >= 0f && point.x <= canvasSize.x && point.y >= 0f && point.y <= canvasSize.y;
        if (onScreen)
        {
            float maxLeft = canvasSize.x - ScreenMargin - size.x;
            if (maxLeft >= ScreenMargin) left = Mathf.Clamp(left, ScreenMargin, maxLeft);

            float maxBottom = canvasSize.y - ScreenMargin - size.y;
            if (bottom > maxBottom) bottom = Mathf.Max(maxBottom, ScreenMargin);
        }

        left = Snap(left, scale);
        bottom = Snap(bottom, scale);
        bubble.root.anchoredPosition = new Vector2(left, bottom);

        // 꼬리는 상자가 밀려나도 캐릭터 쪽을 가리킨다 (상자의 둥근 모서리에는 걸치지 않게)
        float tailX = size.x >= TailInset * 2f ? Mathf.Clamp(point.x - left, TailInset, size.x - TailInset) : size.x * 0.5f;
        bubble.tail.anchoredPosition = bubble.tailOutline.anchoredPosition = new Vector2(tailX, 0f);
    }

    // 말을 넣고 상자 크기를 글자에 맞춘다
    void SetText(Bubble bubble, string value)
    {
        float scale = canvas.scaleFactor;
        Text text = bubble.text;
        RectTransform textRect = text.rectTransform;

        text.text = Fit(text, value.Replace('\n', ' ').Replace('\r', ' ').Trim());

        // 한 줄에 다 들어가면 그 폭만큼, 아니면 MaxTextWidth 에서 줄을 바꾼다. 높이는 폭이 정해진 뒤에 알 수 있다
        float width = SnapUp(Mathf.Min(text.preferredWidth + 1f, MaxTextWidth), scale);
        textRect.sizeDelta = new Vector2(width, textRect.sizeDelta.y);
        float height = SnapUp(text.preferredHeight, scale);
        textRect.sizeDelta = new Vector2(width, height);

        float paddingX = Snap(Mathf.Max(PaddingX, (MinWidth - width) * 0.5f), scale);
        float paddingY = Snap(PaddingY, scale);
        textRect.anchoredPosition = new Vector2(paddingX, paddingY);
        bubble.root.sizeDelta = new Vector2(width + paddingX * 2f, height + paddingY * 2f);
    }

    // MaxLines 줄 안에 들어가는 글: 넘치면 넘치는 부분을 자르고 … 을 붙인다 (몇 줄이 되는지는 글자를 실제로 놓아 봐야 안다)
    static string Fit(Text text, string value)
    {
        TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(MaxTextWidth, 0f));
        TextGenerator generator = text.cachedTextGeneratorForLayout;

        generator.Populate(value, settings);
        if (generator.lineCount <= MaxLines) return value;

        // MaxLines 번째 줄의 끝에서부터, … 을 붙여도 넘치지 않을 때까지 한 글자씩 줄인다
        int end = Mathf.Clamp(generator.lines[MaxLines].startCharIdx, 1, value.Length);
        for (; end > 0; end--)
        {
            if (end < value.Length && char.IsLowSurrogate(value[end])) continue; // 두 칸짜리 글자(이모지 등)의 가운데는 자르지 않는다

            string cut = value.Substring(0, end).TrimEnd() + "…";
            generator.Populate(cut, settings);
            if (generator.lineCount <= MaxLines) return cut;
        }
        return "…";
    }

    // 캔버스 단위의 길이를 화면 픽셀에 맞춘다
    static float Snap(float units, float scale) => Mathf.Round(units * scale) / scale;

    static float SnapUp(float units, float scale) => Mathf.Ceil(units * scale - 0.01f) / scale;

    // ---------- 말풍선 만들기 ----------

    // 그리는 순서: 상자 테두리 - 꼬리 테두리 - 상자 - 꼬리 - 글자
    //   (상자가 꼬리 테두리의 위쪽 절반을 덮고, 꼬리가 상자 아래 테두리의 꼬리 자리를 덮어서 한 덩어리로 보인다)
    Bubble NewBubble()
    {
        RectTransform root = CozyRuntimeUI.Rect(canvasRect, "Bubble");
        root.anchorMin = root.anchorMax = Vector2.zero; // 화면 왼쪽 아래가 기준
        root.pivot = Vector2.zero;

        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        RectTransform outline = Box(root, "Outline", OutlineColor, Radius + Border);
        CozyRuntimeUI.Stretch(outline, -Border, -Border, -Border, -Border);
        RectTransform tailOutline = Tail(root, "TailOutline", OutlineColor, TailSize + Border * 2f);

        RectTransform fill = Box(root, "Fill", FillColor, Radius);
        CozyRuntimeUI.Stretch(fill, 0f, 0f, 0f, 0f);
        RectTransform tail = Tail(root, "Tail", FillColor, TailSize);

        RectTransform textRect = CozyRuntimeUI.Rect(root, "Text");
        textRect.anchorMin = textRect.anchorMax = Vector2.zero;
        textRect.pivot = Vector2.zero;

        Text text = textRect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = FontSize;
        text.color = TextColor;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false; // 채팅에 적힌 <b> 같은 태그를 꾸밈으로 해석하지 않고 글자 그대로 보여 준다
        text.raycastTarget = false;

        return new Bubble { root = root, group = group, tail = tail, tailOutline = tailOutline, text = text };
    }

    // 모서리가 둥근 상자 (radius: 모서리의 둥근 정도, 캔버스 단위)
    RectTransform Box(Transform parent, string objectName, Color color, float radius)
    {
        Image image = CozyRuntimeUI.Image(parent, objectName, "rounded_white", color);
        image.color = color;

        Sprite sprite = image.sprite;
        if (sprite != null && sprite.border.x > 0f)
        {
            // 둥근 모서리(스프라이트의 테두리 영역)가 radius 로 그려지도록 배율을 맞춘다
            float cornerUnits = sprite.border.x / (sprite.pixelsPerUnit / canvas.referencePixelsPerUnit);
            image.pixelsPerUnitMultiplier = cornerUnits / radius;
        }
        return image.rectTransform;
    }

    // 꼬리: 상자 아래 변 위에 가운데를 둔, 45도 돌린 네모
    RectTransform Tail(Transform parent, string objectName, Color color, float size)
    {
        RectTransform rect = CozyRuntimeUI.Rect(parent, objectName);
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        rect.localRotation = Quaternion.Euler(0f, 0f, 45f);

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = TailSprite();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    // 꼬리로 쓸 흰 네모 그림: 가장자리 한 줄을 투명하게 비워 두어, 돌려 그려도 변이 계단처럼 보이지 않는다
    static Sprite TailSprite()
    {
        if (tailSprite != null) return tailSprite;

        const int size = 16;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ChatBubbleTail",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = x > 0 && y > 0 && x < size - 1 && y < size - 1;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        tailSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        tailSprite.name = "ChatBubbleTail";
        return tailSprite;
    }
}
