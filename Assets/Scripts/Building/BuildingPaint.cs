using System;
using System.Collections.Generic;
using UnityEngine;

// 페인팅: 페인트붓(대장간에서 제작)으로 내 집, 대장간, 잡화점의 지붕 색을 바꾼다.
//   색은 번호로 저장한다: 0 = 원래 색, 1~8 = Colors 순서 (서버 paint.js 와 같은 번호)
//   지붕 자리는 미리 만든 그림(Resources/Paint/<이름>_roof.png, 흰 칸 = 지붕)으로 정한다
//     집: house_lv1~4_roof (단계별 집 그림과 같은 크기), 대장간: blacksmith_roof, 잡화점: market_shop_roof
//   칠할 때는 원래 픽셀의 밝기를 그대로 두고 색만 바꾼다 (기와 무늬와 그림자가 남는다)
//   내 색은 서버 재화 알림의 'paint_<건물 id>' 아이템으로 온다 (ResourceSync). 친구 마을에서는 그 친구의 색 (WorldSync.Paint)
//   마을에 놓인 건물의 그림은 HouseLevelVisuals 가 바꾼다
public static class BuildingPaint
{
    public const string BrushId = CraftingRecipes.PaintBrush;
    public const string ItemPrefix = "paint_";

    // 칠할 수 있는 건물 (서버 paint.js BUILDINGS 와 같은 순서)
    public static readonly string[] Buildings = { HouseUpgrade.HouseBuildingId, "blacksmith", "market_shop" };
    public static readonly string[] BuildingNames = { "내 집", "대장간", "잡화점" };

    public struct PaintColor
    {
        public string name;
        public Color32 color;

        public PaintColor(string name, Color32 color)
        {
            this.name = name;
            this.color = color;
        }
    }

    // 0 번은 원래 색 (color 는 쓰지 않음)
    public static readonly PaintColor[] Colors =
    {
        new PaintColor("원래 색", new Color32(0, 0, 0, 0)),
        new PaintColor("빨강", new Color32(196, 72, 60, 255)),
        new PaintColor("주황", new Color32(224, 132, 64, 255)),
        new PaintColor("노랑", new Color32(226, 186, 78, 255)),
        new PaintColor("초록", new Color32(96, 156, 82, 255)),
        new PaintColor("파랑", new Color32(74, 118, 196, 255)),
        new PaintColor("보라", new Color32(140, 96, 184, 255)),
        new PaintColor("분홍", new Color32(226, 124, 156, 255)),
        new PaintColor("회색", new Color32(110, 112, 122, 255)),
    };

    // 원래 색 견본 (탭에서 0번 칸에 보여 줄 색)
    public static readonly Color32[] OriginalColors =
    {
        new Color32(188, 80, 64, 255),
        new Color32(61, 61, 61, 255),
        new Color32(232, 88, 68, 255),
    };

    private static readonly int[] mine = new int[3];

    // 내 색이 바뀌면 (서버가 알려 줌, 또는 내가 칠함)
    public static event Action Changed;

    public static int IndexOf(string buildingId) => Array.IndexOf(Buildings, buildingId);

    public static bool IsPaintable(string buildingId) => IndexOf(buildingId) >= 0;

    public static int MyColor(int index) => index >= 0 && index < mine.Length ? mine[index] : 0;

    public static void SetMine(string buildingId, int color)
    {
        int index = IndexOf(buildingId);

        if (index < 0)
            return;

        color = Mathf.Clamp(color, 0, Colors.Length - 1);

        if (mine[index] == color)
            return;

        mine[index] = color;
        Changed?.Invoke();
    }

    // 지금 화면에 보이는 마을의 그 건물 색: 내 마을(또는 서버에 들어가기 전)이면 내 색, 친구 마을이면 그 친구의 색
    public static int ShownColor(string buildingId)
    {
        int index = IndexOf(buildingId);

        if (index < 0)
            return 0;

        WorldSync world = WorldSync.Instance;

        if (world == null || !world.Entered || world.IsMine)
            return mine[index];

        int[] paint = world.Paint;
        return paint != null && index < paint.Length ? Mathf.Clamp(paint[index], 0, Colors.Length - 1) : 0;
    }

    // ----- 칠한 그림 만들기 -----

    private static readonly Dictionary<(int, int), Sprite> painted = new Dictionary<(int, int), Sprite>();
    private static readonly Dictionary<int, Color32[]> texturePixels = new Dictionary<int, Color32[]>();
    private static readonly Dictionary<string, Color32[]> masks = new Dictionary<string, Color32[]>();

    // source 그림의 지붕을 color 번 색으로 칠한 그림 (0 번이거나 지붕 그림이 없으면 source 그대로). 한 번 만든 것은 다시 쓴다
    public static Sprite Apply(Sprite source, string buildingId, int color)
    {
        if (source == null || color <= 0 || color >= Colors.Length)
            return source;

        var key = (source.GetInstanceID(), color);

        if (painted.TryGetValue(key, out Sprite cached) && cached != null)
            return cached;

        Sprite result = Create(source, buildingId, Colors[color].color);
        painted[key] = result;
        return result;
    }

    private static Sprite Create(Sprite source, string buildingId, Color32 target)
    {
        Rect rect = source.rect; // (textureRect 는 Tight 그림에서 투명한 가장자리를 잘라낸 크기라서 쓰지 않는다)
        int w = Mathf.RoundToInt(rect.width);
        int h = Mathf.RoundToInt(rect.height);
        Color32[] mask = Mask(buildingId == HouseUpgrade.HouseBuildingId ? source.name : buildingId, w, h);
        Color32[] all = Pixels(source.texture);

        if (mask == null || all == null)
            return source;

        int texWidth = source.texture.width;
        int x0 = Mathf.RoundToInt(rect.x);
        int y0 = Mathf.RoundToInt(rect.y);
        var pixels = new Color32[w * h];
        double sum = 0;
        int count = 0;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color32 c = all[(y0 + y) * texWidth + x0 + x];
                pixels[y * w + x] = c;

                if (mask[y * w + x].a > 127 && c.a > 0)
                {
                    sum += Luminance(c);
                    count++;
                }
            }
        }

        if (count == 0)
            return source;

        // 지붕의 평균 밝기를 고른 색으로: 더 밝은 칸은 밝게, 어두운 칸은 어둡게
        float reference = Mathf.Max(1f, (float)(sum / count));

        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 c = pixels[i];

            if (mask[i].a <= 127 || c.a == 0)
                continue;

            float k = Luminance(c) / reference;
            pixels[i] = new Color32(Tone(target.r, k), Tone(target.g, k), Tone(target.b, k), c.a);
        }

        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = source.texture.filterMode,
            wrapMode = TextureWrapMode.Clamp,
            name = source.name + "_paint",
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false); // Tight 메시를 만들 때 픽셀을 읽으므로 읽기 가능한 채로 둔다

        Vector2 pivot = new Vector2(source.pivot.x / rect.width, source.pivot.y / rect.height);
        // Tight: 그림의 보이는 부분만 감싼 메시 (BuildingOcclusion 이 건물 뒤를 판단할 때 쓴다)
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, w, h), pivot, source.pixelsPerUnit, 0, SpriteMeshType.Tight);
        sprite.name = source.name;
        return sprite;
    }

    private static float Luminance(Color32 c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

    private static byte Tone(byte channel, float k)
    {
        float v = k <= 1f ? channel * k : channel + (255 - channel) * Mathf.Min(1f, k - 1f) * 0.7f;
        return (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
    }

    // 지붕 그림 (흰 칸 = 지붕). 크기가 그림과 다르면 쓰지 않는다
    private static Color32[] Mask(string name, int w, int h)
    {
        string path = "Paint/" + name + "_roof";

        if (masks.TryGetValue(path, out Color32[] cached))
            return cached;

        Texture2D texture = Resources.Load<Texture2D>(path);
        Color32[] pixels = null;

        if (texture != null && texture.width == w && texture.height == h)
        {
            try
            {
                pixels = texture.GetPixels32();
            }
            catch (Exception e)
            {
                Debug.LogWarning("지붕 그림을 읽을 수 없습니다: " + path + " (" + e.Message + ")");
            }
        }
        else if (texture != null)
        {
            Debug.LogWarning($"지붕 그림 크기가 다릅니다: {path} {texture.width}x{texture.height} / 그림 {w}x{h}");
        }

        masks[path] = pixels;
        return pixels;
    }

    // 그림 텍스처의 픽셀. 압축되었거나 읽기 금지인 텍스처도 화면용 텍스처로 한 번 옮겨 그려서 읽는다
    private static Color32[] Pixels(Texture2D texture)
    {
        if (texture == null)
            return null;

        int id = texture.GetInstanceID();

        if (texturePixels.TryGetValue(id, out Color32[] cached))
            return cached;

        RenderTexture previous = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(texture.width, texture.height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

        Graphics.Blit(texture, rt);
        RenderTexture.active = rt;
        var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, false);
        copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        copy.Apply(false, false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] pixels = copy.GetPixels32();
        UnityEngine.Object.Destroy(copy);
        texturePixels[id] = pixels;
        return pixels;
    }
}
