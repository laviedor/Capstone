using UnityEngine;

// 건설 목록의 분류.
//   크게 실외 / 실내로 나누고, 그 안에서 다시 나눈다
//     실외: 건물(생산·특수 건물) · 환경물(나무, 풀, 꽃, 동물 등 자연) · 울타리 · 장식품(수레, 표지판 등)
//     실내: 가구(침대, 소파, 책장, 난로 등) · 장식품(화분, 소품 등)
//   실내 = 집 안 전용(BuildingData.houseOnly) 인 것, 나머지는 실외
//   세부 분류는 BuildingData.category 에 적어 두면 그대로 쓰고, 비워 두면(자동) 종류와 id 로 정한다
public enum BuildPlace
{
    Outdoor,
    Indoor
}

public enum BuildCategory
{
    Auto,       // 자동 (아래 규칙)
    Building,   // 건물
    Nature,     // 환경물
    Fence,      // 울타리
    Ornament,   // 장식품
    Furniture   // 가구
}

public static class BuildCatalog
{
    // 장소마다 보여 줄 분류 칩 (첫 번째는 '전체')
    public static readonly BuildCategory[] OutdoorGroups =
        { BuildCategory.Auto, BuildCategory.Building, BuildCategory.Nature, BuildCategory.Fence, BuildCategory.Ornament };

    public static readonly BuildCategory[] IndoorGroups =
        { BuildCategory.Auto, BuildCategory.Furniture, BuildCategory.Ornament };

    // 자동 분류에 쓰는 id 의 낱말
    private static readonly string[] NatureWords =
        { "tree", "bush", "grass", "flower", "plant", "rock", "stone", "stump", "pond", "animal", "mushroom", "hay" };

    private static readonly string[] FenceWords = { "fence", "gate", "hedge", "wall" };

    private static readonly string[] IndoorOrnamentWords =
        { "monstera", "plant", "flower", "catbed", "cat", "rug", "frame", "vase", "doll", "poster" };

    public static string PlaceName(BuildPlace place) => place == BuildPlace.Indoor ? "실내" : "실외";

    public static string GroupName(BuildCategory group)
    {
        switch (group)
        {
            case BuildCategory.Building: return "건물";
            case BuildCategory.Nature: return "환경물";
            case BuildCategory.Fence: return "울타리";
            case BuildCategory.Ornament: return "장식품";
            case BuildCategory.Furniture: return "가구";
            default: return "전체";
        }
    }

    public static BuildPlace PlaceOf(BuildingData data)
    {
        return data != null && data.houseOnly ? BuildPlace.Indoor : BuildPlace.Outdoor;
    }

    public static BuildCategory CategoryOf(BuildingData data)
    {
        if (data == null)
            return BuildCategory.Ornament;

        if (data.category != BuildCategory.Auto)
            return data.category;

        string id = (data.buildingID ?? "").ToLowerInvariant();

        if (PlaceOf(data) == BuildPlace.Indoor)
            return HasWord(id, IndoorOrnamentWords) ? BuildCategory.Ornament : BuildCategory.Furniture;

        if (data.buildingType != BuildingType.Decoration)
            return BuildCategory.Building;

        if (HasWord(id, FenceWords))
            return BuildCategory.Fence;

        if (HasWord(id, NatureWords))
            return BuildCategory.Nature;

        return BuildCategory.Ornament;
    }

    // 목록에서 보이는 순서: 분류 순서, 같은 분류 안에서는 이름순
    public static int SortKey(BuildingData data)
    {
        BuildCategory group = CategoryOf(data);
        int place = PlaceOf(data) == BuildPlace.Indoor ? 100 : 0;
        return place + (int)group;
    }

    private static bool HasWord(string id, string[] words)
    {
        foreach (string word in words)
        {
            if (id.Contains(word))
                return true;
        }

        return false;
    }
}
