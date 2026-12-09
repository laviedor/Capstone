using System;
using System.Collections.Generic;
using UnityEngine;

// 내 집 업그레이드 (1 ~ 4단계).
//   단계가 오르면 집 모양이 바뀌고(그림: Resources/House/house_lv1~4, 원래 집 그림을 바탕으로 따뜻한 색·곁채·2층을 더함) 수확하는 골드가 늘어난다.
//     1단계 작은 오두막(원래 집 + 붉은 기와·불 켜진 창·꽃상자) → 2단계 아늑한 집(오른쪽 곁채) → 3단계 2층 집 → 4단계 아늑한 저택(3단계와 같은 크기에 덧창·박공 현관·돌계단·다락 창·덩굴장미·걸이 화분)
//   비용과 수확량은 서버 Server/data/house.json 과 같게 유지한다 (실제 계산은 서버가 한다)
//   단계는 서버에 저장된다 (재화 알림의 'house_level' 아이템: 개수 = 단계 - 1)
//   친구 마을에 가면 그 친구의 집 단계로 보인다 (월드 정보의 houseLevel, WorldSync.HouseLevel)
//   업그레이드는 내 마을에서 내 집을 클릭하면 뜨는 [업그레이드] 버튼으로 연다 (HouseMovePopup → HouseUpgradeUI)
public static class HouseUpgrade
{
    public const string HouseBuildingId = "player_house";
    public const string LevelItemId = "house_level";
    public const int MaxLevel = 4;

    public class Level
    {
        public int level;
        public string name;
        public ResourceAmount[] cost;   // 이 단계로 올리는 비용 (1단계는 없음)
        public int harvestGold;         // 이 단계에서 한 번 수확할 때 받는 골드
    }

    public static readonly Level[] Levels =
    {
        new Level { level = 1, name = "작은 오두막", cost = new ResourceAmount[0], harvestGold = 20 },
        new Level { level = 2, name = "아늑한 집", cost = Cost(300, 150, 200), harvestGold = 35 },
        new Level { level = 3, name = "2층 집", cost = Cost(700, 400, 600), harvestGold = 55 },
        new Level { level = 4, name = "아늑한 저택", cost = Cost(1500, 1000, 1500), harvestGold = 80 },
    };

    private static int myLevel = 1;

    // 내 집 단계가 바뀌면 (서버가 알려 줌)
    public static event Action Changed;

    public static int MyLevel => myLevel;

    // 지금 화면에 보이는 마을의 집 단계: 내 마을(또는 서버에 들어가기 전)이면 내 단계, 친구 마을이면 그 친구의 단계
    public static int ShownLevel
    {
        get
        {
            WorldSync world = WorldSync.Instance;

            if (world == null || !world.Entered || world.IsMine)
                return myLevel;

            return Mathf.Clamp(world.HouseLevel, 1, MaxLevel);
        }
    }

    public static Level Get(int level) => Levels[Mathf.Clamp(level, 1, MaxLevel) - 1];

    public static void SetMyLevel(int level)
    {
        level = Mathf.Clamp(level, 1, MaxLevel);

        if (level == myLevel)
            return;

        myLevel = level;
        Changed?.Invoke();
    }

    // 그 단계에서 집이 한 번 수확할 때 받는 양
    public static List<ResourceAmount> HarvestFor(int level)
    {
        return new List<ResourceAmount>
        {
            new ResourceAmount { resourceType = ResourceType.Gold, amount = Get(level).harvestGold }
        };
    }

    // 단계별 집 그림. 1단계 그림이 원래 집 그림과 같은 자리에 오도록 기준점을 맞춘다
    //   (176 x 176 그림. 1단계는 원래 집 그림을 (40,60) 에 그대로 둔 것이라 기준점도 원래 그림의 가운데: x 88, 아래에서 58)
    private static readonly Sprite[] sprites = new Sprite[MaxLevel + 1];

    public static Sprite SpriteFor(int level)
    {
        level = Mathf.Clamp(level, 1, MaxLevel);

        if (sprites[level] != null)
            return sprites[level];

        Texture2D texture = Resources.Load<Texture2D>("House/house_lv" + level);

        if (texture == null)
            return null;

        texture.filterMode = FilterMode.Bilinear;
        sprites[level] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 58f / texture.height), 100f, 0, SpriteMeshType.Tight);
        sprites[level].name = "house_lv" + level;
        return sprites[level];
    }

    // 이 건물이 업그레이드할 수 있는 내 집인지 (내 마을의 내 집)
    public static bool IsMyHouse(Building building)
    {
        if (building == null || building.Data == null || building.Data.buildingID != HouseBuildingId)
            return false;

        WorldSync world = WorldSync.Instance;
        return world == null || !world.Entered || world.IsMine;
    }

    private static ResourceAmount[] Cost(int wood, int stone, int gold)
    {
        return new[]
        {
            new ResourceAmount { resourceType = ResourceType.Wood, amount = wood },
            new ResourceAmount { resourceType = ResourceType.Stone, amount = stone },
            new ResourceAmount { resourceType = ResourceType.Gold, amount = gold },
        };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateVisuals()
    {
        GameObject holder = new GameObject("HouseLevelVisuals");
        UnityEngine.Object.DontDestroyOnLoad(holder);
        holder.hideFlags = HideFlags.HideInHierarchy;
        holder.AddComponent<HouseLevelVisuals>();
    }
}
