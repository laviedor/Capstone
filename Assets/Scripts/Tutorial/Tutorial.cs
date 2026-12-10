using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 처음 온 사람(게스트 회원가입, Steam 회원가입)에게 보여 주는 튜토리얼 (시연용)
//   순서: 집 짓기 → 가방에서 옷 입기 → 탐색 나가기 → 자원 캐기 → 마을로 돌아오기 → 대장간 짓기
//         → 삽 만들기 → 페인트붓 만들기 → 흙길 만들기 → 집 칠하기 → 광장 가기
//   안내: 왼쪽 위 안내판에 할 일을 쓰고, 눌러야 할 곳으로 손이 움직여 가서 톡톡 두드린다 (둘레에 빛나는 고리)
//     손은 지금 상태를 보고 다음에 누를 곳을 고른다 (창이 닫혀 있으면 여는 버튼, 열려 있으면 그 안의 버튼, 땅이면 놓을 자리)
//     손과 고리는 클릭을 막지 않는다
//   진행 상황은 이 컴퓨터에 계정별로 저장한다 (PlayerPrefs "tutorial.<유저 id>"): 게임을 껐다 켜도 이어서 한다
//     예전부터 있던 계정은 저장된 것이 없으므로 튜토리얼이 뜨지 않는다
public class Tutorial : MonoBehaviour
{
    private enum Step { Welcome, House, Equip, Explore, Harvest, Return, Blacksmith, Shovel, Brush, Road, Paint, Plaza, Finish }

    private static readonly string[] Titles =
    {
        "어서 오세요!", "집 짓기", "옷 입기", "탐색 나가기", "자원 캐기", "마을로 돌아가기",
        "대장간 짓기", "삽 만들기", "페인트붓 만들기", "흙길 만들기", "집 칠하기", "광장 가기", "튜토리얼 끝!",
    };

    private const int DoneValue = 100;     // 저장값: 끝냄
    private const int HarvestGoal = 2;     // 캐야 할 자원 수
    private const int RoadGoal = 4;        // 흙으로 바꿀 칸 수
    private const string HouseId = "player_house";
    private const string SmithId = "blacksmith";
    private const float ThinkInterval = 0.15f;

    private static Tutorial instance;

    private bool running;
    private Step step;
    private float nextThink;

    // 단계별로 센 것
    private int harvested;
    private readonly HashSet<ResourceNode.ResourceKind> harvestedKinds = new HashSet<ResourceNode.ResourceKind>();
    private int roadCells;
    private int paintStart;
    private readonly Dictionary<EquipmentSlot, EquipmentItemData> wornAtStart = new Dictionary<EquipmentSlot, EquipmentItemData>();
    private EquipmentItemData equipTarget;

    // 이번에 가리킬 곳
    private string message = "";
    private RectTransform targetUI;
    private Vector3? targetWorld;
    private bool scrolledTo;
    private RectTransform lastScrolled;

    // 화면
    private RectTransform canvas;
    private RectTransform panel;
    private TMP_Text chipText, titleText, messageText;
    private Button actionButton, skipButton;
    private TMP_Text actionLabel, skipLabel;
    private float skipArmedUntil = -1f;
    private RectTransform hand, ring;
    private Image handImage, ringImage;
    private Sprite handUp, handPress;
    private Vector2 handPos;
    private bool handShown;

    // ----- 시작 -----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("Tutorial");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<Tutorial>();
    }

    private static string Key(long userId) => "tutorial." + userId;

    /// <summary>방금 가입한 계정: 튜토리얼을 처음부터 하도록 적어 둔다 (로그인이 끝나면 시작한다).</summary>
    public static void StartFor(long userId)
    {
        PlayerPrefs.SetInt(Key(userId), (int)Step.Welcome);
        PlayerPrefs.Save();
    }

    /// <summary>지금 로그인한 계정으로 튜토리얼을 처음부터 다시 한다 (시연, 테스트용).</summary>
    public static void Restart()
    {
        if (instance == null || LoginUI.UserId <= 0)
            return;

        StartFor(LoginUI.UserId);
        instance.Begin(Step.Welcome);
    }

    /// <summary>지금 단계를 건너뛴다 (테스트용).</summary>
    public static void NextStep()
    {
        if (instance != null && instance.running)
            instance.Advance();
    }

    /// <summary>튜토리얼을 끝낸다.</summary>
    public static void Skip()
    {
        if (instance != null)
            instance.Finish();
    }

    private void Awake()
    {
        LoginUI.LoggedIn += OnLoggedIn;
        ResourceNode.Gathered += OnGathered;
        TilePainter.Painted += OnPainted;
    }

    private void OnDestroy()
    {
        LoginUI.LoggedIn -= OnLoggedIn;
        ResourceNode.Gathered -= OnGathered;
        TilePainter.Painted -= OnPainted;
    }

    private void OnLoggedIn()
    {
        int saved = PlayerPrefs.GetInt(Key(LoginUI.UserId), DoneValue);

        if (saved >= 0 && saved < (int)Step.Finish)
            Begin((Step)saved);
        else
            Stop();
    }

    private void Begin(Step from)
    {
        EnsureUI();
        running = true;
        Enter(from);
    }

    private void Enter(Step next)
    {
        step = next;
        scrolledTo = false;
        lastScrolled = null;
        skipArmedUntil = -1f;
        nextThink = 0f;

        if (LoginUI.UserId > 0)
        {
            PlayerPrefs.SetInt(Key(LoginUI.UserId), step == Step.Finish ? DoneValue : (int)step);
            PlayerPrefs.Save();
        }

        switch (step)
        {
            case Step.Equip:
                PrepareEquip();
                break;
            case Step.Harvest:
                harvested = 0;
                harvestedKinds.Clear();
                break;
            case Step.Road:
                roadCells = 0;
                break;
            case Step.Paint:
                paintStart = BuildingPaint.MyColor(BuildingPaint.IndexOf(HouseId));
                break;
        }

        panel.gameObject.SetActive(true);
        Refresh();
    }

    private void Advance()
    {
        if (step >= Step.Finish)
        {
            Stop();
            return;
        }

        Enter(step + 1);
    }

    private void Finish()
    {
        if (LoginUI.UserId > 0)
        {
            PlayerPrefs.SetInt(Key(LoginUI.UserId), DoneValue);
            PlayerPrefs.Save();
        }

        Stop();
    }

    private void Stop()
    {
        running = false;

        if (panel != null)
            panel.gameObject.SetActive(false);

        ShowHand(false);
    }

    private void OnGathered(ResourceNode node)
    {
        if (!running || node == null)
            return;

        if (step == Step.Harvest)
        {
            harvested++;
            harvestedKinds.Add(node.Kind);
        }
    }

    private void OnPainted(Vector3Int cell, string tile)
    {
        if (running && step == Step.Road && tile == GroundTileLayer.Dirt)
            roadCells++;
    }

    // ----- 매 프레임 -----

    private void Update()
    {
        if (!running)
            return;

        // 로그아웃: 다음 로그인 때 이어서 한다
        if (string.IsNullOrEmpty(LoginUI.Username))
        {
            Stop();
            return;
        }

        if (Time.unscaledTime >= nextThink)
        {
            nextThink = Time.unscaledTime + ThinkInterval;
            Refresh();
        }
    }

    private void LateUpdate()
    {
        if (running)
            MoveHand();
    }

    // 지금 단계가 끝났는지 보고, 아니면 안내할 말과 가리킬 곳을 정한다
    private void Refresh()
    {
        message = "";
        targetUI = null;
        targetWorld = null;

        bool done = Think();

        if (done)
        {
            Advance();
            return;
        }

        int number = Mathf.Clamp((int)step, 1, (int)Step.Plaza);
        chipText.text = step == Step.Welcome || step == Step.Finish ? "튜토리얼" : $"튜토리얼 {number}/{(int)Step.Plaza}";
        titleText.text = Titles[(int)step];
        messageText.text = message;

        bool action = step == Step.Welcome || step == Step.Finish;
        actionButton.gameObject.SetActive(action);
        actionLabel.text = step == Step.Welcome ? "시작하기" : "닫기";
        skipButton.gameObject.SetActive(step != Step.Finish);
        skipLabel.text = Time.unscaledTime < skipArmedUntil ? "정말요?" : "건너뛰기";

        RectTransform messageRect = messageText.rectTransform;
        messageRect.sizeDelta = new Vector2(action ? PanelSize.x - 16f - 74f : PanelSize.x - 16f, messageRect.sizeDelta.y);
    }

    private bool Think()
    {
        WorldSync world = WorldSync.Instance;

        if (step != Step.Welcome && step != Step.Finish && (world == null || !world.Entered))
        {
            message = "잠시만 기다려 주세요…";
            return false;
        }

        switch (step)
        {
            case Step.Welcome:
                message = "마을에 오신 걸 환영해요! 집을 짓고, 꾸미고, 광장에서 이웃을 만나는 법을 함께 해 봐요.";
                return false;

            case Step.House:
                return ThinkBuild(HouseId, "집");

            case Step.Equip:
                return ThinkEquip();

            case Step.Explore:
                if (InField)
                    return true;

                GuideToField("이제 숲으로 탐색을 나가 봐요.");
                return false;

            case Step.Harvest:
                return ThinkHarvest();

            case Step.Return:
                if (!InField && !InHouse && world.IsMine)
                    return true;

                GuideHome("캔 자원을 가지고 마을로 돌아가요.");
                return false;

            case Step.Blacksmith:
                return ThinkBuild(SmithId, "대장간");

            case Step.Shovel:
                return ThinkCraft(CraftingRecipes.Shovel, "삽", ToolInventory.HasShovel);

            case Step.Brush:
                return ThinkCraft(CraftingRecipes.PaintBrush, "페인트붓", ToolInventory.HasPaintBrush);

            case Step.Road:
                return ThinkRoad();

            case Step.Paint:
                return ThinkPaint();

            case Step.Plaza:
                return ThinkPlaza();

            default:
                message = "튜토리얼을 모두 마쳤어요! 광장에서 다른 주민들과 채팅하고 함께 놀아 보세요.";
                return false;
        }
    }

    // ----- 단계별 안내 -----

    // 집, 대장간 짓기
    private bool ThinkBuild(string id, string name)
    {
        if (FindBuilding(id) != null)
            return true;

        if (GuideNeedResources(CostOfBuilding(id), $"{name}{Eul(name)} 지으려면")) return false;
        if (GuideHome($"{name}{Eul(name)} 지으려면 먼저 내 마을로 가요.")) return false;

        BuildingModeManager mode = FindFirstObjectByType<BuildingModeManager>();
        BuildingPlacement placement = FindFirstObjectByType<BuildingPlacement>();

        if (mode != null && mode.IsBuildMode)
        {
            BuildingData picked = placement != null ? placement.CurrentBuildingData : null;

            if (mode.CurrentTool == BuildingTool.Build && picked != null && picked.buildingID == id)
            {
                Transform player = Player();
                Camera cam = Camera.main;

                if (player != null && placement.FindFreeSpot(player.position + new Vector3(2.5f, 0.5f, 0f), player.position, cam, out Vector3 spot))
                    PointWorld(spot, $"빈 땅을 눌러 {name}{Eul(name)} 놓아요. (초록색이면 지을 수 있어요)");
                else
                    message = $"빈 땅을 눌러 {name}{Eul(name)} 놓아요. (초록색이면 지을 수 있어요)";

                return false;
            }

            PointExit("BuildModeHUD", "", "를 눌러 지금 하던 것을 끝내요.");
            return false;
        }

        if (GuideCloseOthers(InventoryUI.Window.Building)) return false;

        InventoryUI inventory = Inventory();

        if (inventory != null && inventory.IsOpen && inventory.CurrentWindow == InventoryUI.Window.Building)
        {
            if (TileTabUI.CurrentTab != TileTabUI.Tab.Build)
            {
                Point(TileTabUI.TabButton(TileTabUI.Tab.Build), "[건설] 탭을 눌러요.");
                return false;
            }

            ConstructionDetailUI detail = FindFirstObjectByType<ConstructionDetailUI>();

            if (detail != null && detail.SelectedCard != null && detail.SelectedCard.Data != null &&
                detail.SelectedCard.Data.buildingID == id)
            {
                Point(detail.BuildButton, "[건설하기]를 눌러요.");
                return false;
            }

            BuildingCardUI card = FindCard(id);

            if (card != null)
            {
                ScrollIntoView((RectTransform)card.transform);
                Point(card, $"목록에서 {name}{Eul(name)} 골라요.");
            }
            else
            {
                message = $"목록에서 {name}{Eul(name)} 골라요.";
            }

            return false;
        }

        Point(QuickButton(InventoryUI.Window.Building), step == Step.House
            ? "먼저 내 집을 지어 봐요. 오른쪽 아래 [건설] 버튼을 눌러요."
            : "자원을 모았으니 도구를 만들 대장간을 지어요. [건설] 버튼을 눌러요.");
        return false;
    }

    // 가방에서 옷 입기
    private void PrepareEquip()
    {
        wornAtStart.Clear();
        equipTarget = null;
        PlayerEquipment equipment = PlayerEquipment.Instance;

        if (equipment == null)
            return;

        foreach (EquipmentSlot slot in new[] { EquipmentSlot.Hat, EquipmentSlot.Top, EquipmentSlot.Bottom })
            wornAtStart[slot] = equipment.GetEquipped(slot);

        // 모자 > 윗옷 > 아랫옷 순으로 아직 안 입은 것
        foreach (EquipmentSlot slot in new[] { EquipmentSlot.Hat, EquipmentSlot.Top, EquipmentSlot.Bottom })
        {
            foreach (EquipmentItemData item in equipment.OwnedItems)
            {
                if (item != null && item.slot == slot && !equipment.IsEquipped(item))
                {
                    equipTarget = item;
                    return;
                }
            }
        }
    }

    private bool ThinkEquip()
    {
        PlayerEquipment equipment = PlayerEquipment.Instance;

        if (equipment == null || equipTarget == null)
            return true; // 입을 것이 없으면 넘어간다

        foreach (KeyValuePair<EquipmentSlot, EquipmentItemData> worn in wornAtStart)
        {
            EquipmentItemData now = equipment.GetEquipped(worn.Key);

            if (now != null && now != worn.Value)
                return true;
        }

        if (GuideCloseOthers(InventoryUI.Window.Inventory)) return false;

        InventoryUI inventory = Inventory();
        string item = equipTarget.itemName;

        if (inventory != null && inventory.IsOpen && inventory.CurrentWindow == InventoryUI.Window.Inventory)
        {
            PlayerTabUI bag = FindFirstObjectByType<PlayerTabUI>();

            if (bag != null && bag.SelectedEquipment == equipTarget)
            {
                Point(bag.PrimaryButton, $"[장착하기]를 눌러 {item}{Eul(item)} {(equipTarget.slot == EquipmentSlot.Hat ? "써" : "입어")} 봐요.");
                return false;
            }

            RectTransform slot = bag != null ? bag.SlotOf(equipTarget) : null;

            if (slot != null)
            {
                ScrollIntoView(slot);
                Point(slot, $"가방에 처음부터 들어 있던 {item}{Eul(item)} 골라요.");
            }
            else
            {
                message = $"가방에서 {item}{Eul(item)} 골라요.";
            }

            return false;
        }

        Point(QuickButton(InventoryUI.Window.Inventory), "멋지게 지었어요! 이번엔 [가방] 버튼을 눌러 기본 옷을 입어 봐요.");
        return false;
    }

    // 숲에서 자원 캐기
    private bool ThinkHarvest()
    {
        if (harvested >= HarvestGoal)
            return true;

        if (!InField)
        {
            GuideToField("자원을 캐려면 숲으로 가요.");
            return false;
        }

        if (GuideCloseOthers(null)) return false;

        ResourceNode node = NearestNode();

        if (node == null)
        {
            message = $"자원이 다시 자랄 때까지 조금만 기다려요. ({harvested}/{HarvestGoal})";
            return false;
        }

        string kind = KindName(node.Kind);
        PointWorld(CenterOf(node.gameObject), $"{kind}{Eul(kind)} 눌러 캐요. 다 캘 때까지 기다려요. ({harvested}/{HarvestGoal})");
        return false;
    }

    // 대장간에서 삽, 페인트붓 만들기
    private bool ThinkCraft(string recipeId, string name, bool owned)
    {
        if (owned)
            return true;

        CraftingRecipes.Recipe recipe = CraftingRecipes.Find(recipeId);

        if (GuideNeedResources(recipe != null ? recipe.cost : null, $"{name}{Eul(name)} 만들려면")) return false;
        if (GuideHome($"{name}{Eul(name)} 만들려면 먼저 내 마을로 가요.")) return false;

        if (CraftingUI.IsOpen)
        {
            Transform card = Child(Root("CraftingUI"), "Recipe_" + recipeId);
            Point(Child(card, "CraftButton"), $"{name}의 [만들기]를 눌러요.");
            return false;
        }

        if (GuideCloseOthers(null)) return false;

        Building smith = FindBuilding(SmithId);

        if (smith == null)
        {
            message = "대장간이 있어야 만들 수 있어요.";
            return false;
        }

        PointWorld(CenterOf(smith.gameObject), step == Step.Shovel
            ? "대장간을 눌러 제작 창을 열고 길을 만들 [삽]을 만들어요."
            : "이번엔 집을 칠할 [페인트붓]을 만들어요. 대장간을 눌러요.");
        return false;
    }

    // 삽으로 흙길 만들기
    private bool ThinkRoad()
    {
        if (roadCells >= RoadGoal)
            return true;

        if (GuideHome("길을 만들려면 먼저 내 마을로 가요.")) return false;

        if (TilePainter.IsActive)
        {
            Building house = FindBuilding(HouseId);
            string say = $"집 앞 잔디를 눌러(끌어도 돼요) 흙길을 만들어요. ({Mathf.Min(roadCells, RoadGoal)}/{RoadGoal})";

            if (house != null)
            {
                Bounds b = BoundsOf(house.gameObject);
                PointWorld(new Vector3(b.center.x, b.min.y - 0.35f - 0.5f * Mathf.Min(roadCells, RoadGoal - 1), 0f), say);
            }
            else
            {
                message = say;
            }

            return false;
        }

        if (CraftingUI.IsOpen)
        {
            Point(Child(Root("CraftingUI"), "Close"), "제작 창을 닫아요.");
            return false;
        }

        if (GuideCloseOthers(InventoryUI.Window.Building)) return false;

        InventoryUI inventory = Inventory();

        if (inventory != null && inventory.IsOpen && inventory.CurrentWindow == InventoryUI.Window.Building)
        {
            if (TileTabUI.CurrentTab != TileTabUI.Tab.Tile)
                Point(TileTabUI.TabButton(TileTabUI.Tab.Tile), "[타일] 탭을 눌러요.");
            else
                Point(TileTabUI.TileButton(GroundTileLayer.Dirt), "흙의 [칠하기]를 눌러요.");

            return false;
        }

        Point(QuickButton(InventoryUI.Window.Building), "삽이 생겼어요! [건설] 버튼을 눌러 길을 만들어 봐요.");
        return false;
    }

    // 페인트붓으로 집 칠하기
    private bool ThinkPaint()
    {
        if (BuildingPaint.MyColor(BuildingPaint.IndexOf(HouseId)) != paintStart)
            return true;

        if (GuideHome("집을 칠하려면 먼저 내 마을로 가요.")) return false;

        if (TilePainter.IsActive)
        {
            PointExit("TilePainterHUD", "길을 다 만들었어요! ", "를 눌러요.");
            return false;
        }

        if (CraftingUI.IsOpen)
        {
            Point(Child(Root("CraftingUI"), "Close"), "제작 창을 닫아요.");
            return false;
        }

        BuildingModeManager mode = FindFirstObjectByType<BuildingModeManager>();

        if (mode != null && mode.IsBuildMode)
        {
            if (mode.CurrentTool != BuildingTool.Paint)
            {
                PointExit("BuildModeHUD", "", "를 눌러 지금 하던 것을 끝내요.");
                return false;
            }

            if (PaintModeUI.PaletteOpen)
            {
                Point(PaintModeUI.BlobRect(paintStart == 4 ? 3 : 4), "마음에 드는 색을 골라요.");
                return false;
            }

            Building house = FindBuilding(HouseId);

            if (house != null)
                PointWorld(CenterOf(house.gameObject), "칠할 집을 눌러요.");
            else
                message = "칠할 집을 눌러요.";

            return false;
        }

        if (GuideCloseOthers(InventoryUI.Window.Building)) return false;

        InventoryUI inventory = Inventory();

        if (inventory != null && inventory.IsOpen && inventory.CurrentWindow == InventoryUI.Window.Building)
        {
            if (TileTabUI.CurrentTab != TileTabUI.Tab.Paint)
                Point(TileTabUI.TabButton(TileTabUI.Tab.Paint), "[페인팅] 탭을 눌러요.");
            else
                Point(Child(Child(inventory.transform, "Cozy_PaintPanel"), "Start"), "[건물 칠하기]를 눌러요.");

            return false;
        }

        Point(QuickButton(InventoryUI.Window.Building), "이제 페인트붓으로 집을 칠해 봐요. [건설] 버튼을 눌러요.");
        return false;
    }

    // 광장 가기
    private bool ThinkPlaza()
    {
        WorldSync world = WorldSync.Instance;

        if (world != null && world.InMultiverse)
            return true;

        BuildingModeManager mode = FindFirstObjectByType<BuildingModeManager>();

        if (mode != null && mode.IsBuildMode)
        {
            PointExit("BuildModeHUD", "예쁘게 칠했어요! ", "를 눌러요.");
            return false;
        }

        if (TilePainter.IsActive)
        {
            PointExit("TilePainterHUD", "", "를 눌러요.");
            return false;
        }

        Point(Find("HUDCanvas/TopBar/WorldBar/MultiverseButton"), "마지막이에요! 위의 [광장] 버튼을 눌러 이웃들이 모이는 광장으로 가요.");
        return false;
    }

    // ----- 자주 쓰는 안내 -----

    // 내 마을(바깥)이 아니면 돌아가는 길을 안내한다. 안내했으면 true
    private bool GuideHome(string why)
    {
        WorldSync world = WorldSync.Instance;

        if (InField)
        {
            GuideFieldWindow(why, "[이동하기]를 눌러 마을로 돌아가요.");
            return true;
        }

        if (InHouse)
        {
            message = why + " 집 밖으로 나가요.";
            return true;
        }

        if (world != null && !world.IsMine)
        {
            Point(Find("HUDCanvas/TopBar/WorldBar/HomeButton"), why + " [내 마을] 버튼을 눌러요.");
            return true;
        }

        return false;
    }

    // 숲으로 가는 길을 안내한다
    private void GuideToField(string why)
    {
        if (InHouse)
        {
            message = why + " 먼저 집 밖으로 나가요.";
            return;
        }

        if (GuideCloseOthers(InventoryUI.Window.Field)) return;

        GuideFieldWindow(why, null);
    }

    // 탐색 창: 닫혀 있으면 [탐색] 버튼, 열려 있으면 숲 → 이동 버튼
    private void GuideFieldWindow(string why, string moveText)
    {
        InventoryUI inventory = Inventory();

        if (inventory != null && inventory.IsOpen && inventory.CurrentWindow == InventoryUI.Window.Field)
        {
            FieldSelectionUI field = FindFirstObjectByType<FieldSelectionUI>();

            if (field == null)
            {
                message = why;
                return;
            }

            if (field.MoveButton != null && field.MoveButton.interactable)
                Point(field.MoveButton, moveText ?? "[이동하기]를 눌러 숲으로 출발해요.");
            else
                Point(field.ForestButton, "지도에서 [숲]을 골라요.");

            return;
        }

        Point(QuickButton(InventoryUI.Window.Field), why + " 오른쪽 아래 [탐색] 버튼을 눌러요.");
    }

    // 자원이 모자라면 숲에서 더 캐 오도록 안내한다. 안내했으면 true
    private bool GuideNeedResources(ResourceAmount[] cost, string why)
    {
        string lack = Lacking(cost);

        if (lack == null)
            return false;

        if (!InField)
        {
            GuideToField($"{why} {lack}이(가) 더 필요해요. 숲에서 캐 와요.");
            return true;
        }

        if (GuideCloseOthers(null))
            return true;

        ResourceNode node = NearestNode();

        if (node != null)
            PointWorld(CenterOf(node.gameObject), $"자원을 더 캐요. ({lack} 부족)");
        else
            message = $"자원이 다시 자랄 때까지 기다려요. ({lack} 부족)";

        return true;
    }

    // 지금 단계에 방해되는 모드나 창을 닫게 한다 (keep: 열려 있어도 되는 창). 안내했으면 true
    private bool GuideCloseOthers(InventoryUI.Window? keep)
    {
        BuildingModeManager mode = FindFirstObjectByType<BuildingModeManager>();

        if (mode != null && mode.IsBuildMode)
        {
            PointExit("BuildModeHUD", "", "를 눌러 지금 하던 것을 끝내요.");
            return true;
        }

        if (TilePainter.IsActive)
        {
            PointExit("TilePainterHUD", "", "를 눌러 지금 하던 것을 끝내요.");
            return true;
        }

        if (CraftingUI.IsOpen)
        {
            Point(Child(Root("CraftingUI"), "Close"), "제작 창을 닫아요.");
            return true;
        }

        InventoryUI inventory = Inventory();

        // 다른 창이 떠 있으면 바닥·건물을 눌러도 움직이지 않으므로 닫는다 (같은 버튼을 다시 누르면 닫힌다)
        if (inventory != null && inventory.IsOpen && (keep == null || inventory.CurrentWindow != keep.Value))
        {
            if (keep != null)
                return false; // 원하는 창의 버튼을 누르면 바로 바뀐다

            Point(QuickButton(inventory.CurrentWindow), "열린 창을 닫아요. (같은 버튼을 한 번 더 눌러요)");
            return true;
        }

        return false;
    }

    // ----- 상태 읽기 -----

    private static bool InField => FieldSceneManager.Instance != null && FieldSceneManager.Instance.IsInField;
    private static bool InHouse => HouseSceneManager.Instance != null && HouseSceneManager.Instance.IsInsideHouse;

    private static InventoryUI Inventory() => FindFirstObjectByType<InventoryUI>();

    private static Transform Player()
    {
        MousePathfinding mover = FindFirstObjectByType<MousePathfinding>();
        return mover != null ? mover.transform : null;
    }

    private static Building FindBuilding(string id)
    {
        foreach (Building building in FindObjectsByType<Building>(FindObjectsSortMode.None))
        {
            if (building != null && building.IsPlaced && building.Data != null && building.Data.buildingID == id)
                return building;
        }

        return null;
    }

    private static BuildingCardUI FindCard(string id)
    {
        foreach (BuildingCardUI card in FindObjectsByType<BuildingCardUI>(FindObjectsSortMode.None))
        {
            if (card != null && card.Data != null && card.Data.buildingID == id && card.gameObject.activeInHierarchy)
                return card;
        }

        return null;
    }

    private static ResourceAmount[] CostOfBuilding(string id)
    {
        foreach (BuildingCardUI card in FindObjectsByType<BuildingCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (card != null && card.Data != null && card.Data.buildingID == id)
                return card.Data.constructionCosts;
        }

        return null;
    }

    // 모자란 자원 ("나무 30, 돌 20"). 다 있으면 null
    private static string Lacking(ResourceAmount[] cost)
    {
        PlayerResources resources = FindFirstObjectByType<PlayerResources>();

        if (cost == null || resources == null)
            return null;

        List<string> parts = new List<string>();

        foreach (ResourceAmount need in cost)
        {
            if (need == null)
                continue;

            int short_ = need.amount - resources.GetAmount(need.resourceType);

            if (short_ > 0)
                parts.Add($"{ResourceName(need.resourceType)} {short_}");
        }

        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }

    private static string ResourceName(ResourceType type) =>
        type == ResourceType.Wood ? "나무" : type == ResourceType.Stone ? "돌" : type == ResourceType.Gold ? "골드" : type.ToString();

    private static string KindName(ResourceNode.ResourceKind kind) =>
        kind == ResourceNode.ResourceKind.Wood ? "나무" : kind == ResourceNode.ResourceKind.Stone ? "돌" : "금광석";

    // 아직 안 캔 종류(나무 > 돌 > 금)를 먼저, 그다음 가까운 것
    private ResourceNode NearestNode()
    {
        Transform player = Player();
        ResourceNode best = null;
        float bestScore = float.MaxValue;

        foreach (ResourceNode node in FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
        {
            if (node == null || node.IsDepleted)
                continue;

            float score = player != null ? Vector2.Distance(player.position, node.transform.position) : 0f;

            if (harvestedKinds.Contains(node.Kind))
                score += 1000f;

            score += (int)node.Kind * 100f;

            if (score < bestScore)
            {
                bestScore = score;
                best = node;
            }
        }

        return best;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        SpriteRenderer[] renderers = go.GetComponentsInChildren<SpriteRenderer>();

        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.one);

        Bounds bounds = renderers[0].bounds;

        foreach (SpriteRenderer r in renderers)
        {
            if (r.enabled)
                bounds.Encapsulate(r.bounds);
        }

        return bounds;
    }

    private static Vector3 CenterOf(GameObject go)
    {
        Bounds b = BoundsOf(go);
        return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.4f), 0f);
    }

    // 이름 뒤 조사 '을/를'
    private static string Eul(string word)
    {
        if (string.IsNullOrEmpty(word))
            return "을";

        char last = word[word.Length - 1];

        if (last < 0xAC00 || last > 0xD7A3)
            return "을(를)";

        return (last - 0xAC00) % 28 == 0 ? "를" : "을";
    }

    // ----- UI 찾기 -----

    private static RectTransform QuickButton(InventoryUI.Window window) => Find("QuickMenuHUD/Buttons/Button_" + window);

    private static RectTransform Find(string path)
    {
        GameObject go = GameObject.Find(path);
        return go != null ? go.transform as RectTransform : null;
    }

    private static Transform Root(string name)
    {
        GameObject go = GameObject.Find(name);
        return go != null ? go.transform : null;
    }

    private static RectTransform ChildOf(string root, string name) => Child(Root(root), name) as RectTransform;

    // 켜져 있는 자식 중 이름이 같은 첫 번째 (깊이 상관없이)
    private static Transform Child(Transform root, string name)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (!child.gameObject.activeInHierarchy)
                continue;

            if (child.name == name)
                return child;

            Transform found = Child(child, name);

            if (found != null)
                return found;
        }

        return null;
    }

    // 스크롤 목록 안의 항목이 가려져 있으면 보이게 한 번 굴린다 (그 뒤로는 사용자가 굴려도 그대로 둔다)
    private void ScrollIntoView(RectTransform item)
    {
        if (item == null || (scrolledTo && lastScrolled == item))
            return;

        scrolledTo = true;
        lastScrolled = item;

        ScrollRect scroll = item.GetComponentInParent<ScrollRect>();

        if (scroll == null || scroll.content == null || !scroll.vertical)
            return;

        RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        Canvas.ForceUpdateCanvases();
        Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(view, item);
        Rect r = view.rect;
        float dy = 0f;

        if (b.max.y > r.yMax) dy = b.max.y - r.yMax + 4f;
        else if (b.min.y < r.yMin) dy = b.min.y - r.yMin - 4f;

        if (Mathf.Abs(dy) > 0.01f)
        {
            scroll.StopMovement();
            scroll.content.anchoredPosition -= new Vector2(0f, dy);
        }
    }

    // 건설·바닥 바꾸기 안내 바의 나가기 버튼 (모드에 따라 [취소], [끝내기] 등 글자가 달라서 버튼 글자를 그대로 쓴다)
    private void PointExit(string hud, string before, string after)
    {
        RectTransform button = ChildOf(hud, "ExitButton");
        TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        string name = label != null && !string.IsNullOrEmpty(label.text) ? label.text : "끝내기";
        Point(button, $"{before}[{name}]{after}");
    }

    private void Point(Component ui, string say)
    {
        message = say;
        targetUI = ui != null ? ui.transform as RectTransform : null;
        targetWorld = null;
    }

    private void PointWorld(Vector3 world, string say)
    {
        message = say;
        targetUI = null;
        targetWorld = world;
    }

    // ----- 화면 -----

    private static readonly Vector2 PanelSize = new Vector2(360f, 58f);
    private const float HandScale = 1.7f;

    private void EnsureUI()
    {
        if (canvas != null)
            return;

        canvas = CozyRuntimeUI.CreateCanvas("TutorialUI", 500);
        DontDestroyOnLoad(canvas.gameObject);

        // 안내판 (왼쪽 위)
        Image background = CozyRuntimeUI.Image(canvas, "Panel", "card", CozyRuntimeUI.Cream, true);
        panel = background.rectTransform;
        CozyRuntimeUI.TopLeft(panel, 8f, 8f, PanelSize.x, PanelSize.y);

        Image chip = CozyRuntimeUI.Image(panel, "Chip", "btn_primary", new Color32(0x3F, 0x7A, 0x2E, 0xFF));
        CozyRuntimeUI.TopLeft(chip.rectTransform, 7f, 6f, 78f, 18f);
        chipText = CozyRuntimeUI.Text(chip.transform, "Label", "튜토리얼", 9.5f, Color.white, TextAlignmentOptions.Center, true);
        CozyRuntimeUI.Stretch(chipText.rectTransform, 2f, 0f, 2f, 2f);

        titleText = CozyRuntimeUI.Text(panel, "Title", "", 11.5f, CozyRuntimeUI.Ink, TextAlignmentOptions.MidlineLeft, true);
        CozyRuntimeUI.TopLeft(titleText.rectTransform, 92f, 6f, PanelSize.x - 92f - 68f, 18f);

        skipButton = CozyRuntimeUI.Button(panel, "Skip", "btn_secondary", "건너뛰기", CozyRuntimeUI.Wood, 9f, OnSkip, CozyRuntimeUI.Cream);
        CozyRuntimeUI.TopLeft((RectTransform)skipButton.transform, PanelSize.x - 7f - 58f, 6f, 58f, 18f);
        skipLabel = skipButton.GetComponentInChildren<TMP_Text>();

        messageText = CozyRuntimeUI.Text(panel, "Message", "", 10f, CozyRuntimeUI.Muted, TextAlignmentOptions.TopLeft, false, true);
        CozyRuntimeUI.TopLeft(messageText.rectTransform, 9f, 27f, PanelSize.x - 16f, 28f);
        messageText.overflowMode = TextOverflowModes.Ellipsis;

        actionButton = CozyRuntimeUI.Button(panel, "Action", "btn_primary", "시작하기", Color.white, 10.5f, OnAction, new Color32(0x3F, 0x7A, 0x2E, 0xFF));
        CozyRuntimeUI.TopLeft((RectTransform)actionButton.transform, PanelSize.x - 7f - 68f, 30f, 68f, 22f);
        actionLabel = actionButton.GetComponentInChildren<TMP_Text>();

        // 가리키는 손과 고리 (클릭을 막지 않는다)
        handUp = Resources.Load<Sprite>("Tutorial/hand_0");
        handPress = Resources.Load<Sprite>("Tutorial/hand_1");

        ringImage = CozyRuntimeUI.Image(canvas, "Ring", null, Color.white);
        ringImage.sprite = Resources.Load<Sprite>("Tutorial/ring");
        ringImage.type = Image.Type.Simple;
        ring = ringImage.rectTransform;
        ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
        ring.pivot = new Vector2(0.5f, 0.5f);

        handImage = CozyRuntimeUI.Image(canvas, "Hand", null, Color.white);
        handImage.sprite = handUp;
        handImage.type = Image.Type.Simple;
        hand = handImage.rectTransform;
        hand.anchorMin = hand.anchorMax = new Vector2(0.5f, 0.5f);
        hand.pivot = new Vector2(6.5f / 22f, 1f - 0.5f / 22f); // 손가락 끝
        hand.sizeDelta = new Vector2(22f, 22f) * HandScale;

        ShowHand(false);
        panel.gameObject.SetActive(false);
    }

    private void OnAction()
    {
        if (step == Step.Welcome)
            Advance();
        else if (step == Step.Finish)
            Finish();
    }

    // 두 번 눌러야 건너뛴다
    private void OnSkip()
    {
        if (Time.unscaledTime < skipArmedUntil)
        {
            Finish();
            return;
        }

        skipArmedUntil = Time.unscaledTime + 3f;
        skipLabel.text = "정말요?";
    }

    private void ShowHand(bool on)
    {
        handShown = on;

        if (hand != null)
            hand.gameObject.SetActive(on);

        if (ring != null)
            ring.gameObject.SetActive(on);
    }

    // 손을 목표 쪽으로 미끄러지듯 옮기고, 도착하면 톡톡 두드린다
    private void MoveHand()
    {
        if (canvas == null)
            return;

        if (!TargetOnScreen(out Vector2 screen, out Vector2 size))
        {
            ShowHand(false);
            return;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 goal);
        float toCanvas = canvas.rect.height / Mathf.Max(1f, Screen.height);
        Vector2 goalSize = size * toCanvas;

        if (!handShown)
        {
            ShowHand(true);
            handPos = goal + new Vector2(60f, -40f);
        }

        float dt = Time.unscaledDeltaTime;
        handPos = Vector2.Lerp(handPos, goal, 1f - Mathf.Exp(-9f * dt));
        bool arrived = Vector2.Distance(handPos, goal) < 3f;

        // 화면 아래쪽이면 위에서 아래로 가리키고, 가장자리 가까이면 손을 뒤집어 화면 안에 둔다
        bool down = screen.y < Screen.height * 0.5f;
        bool flip = down ? screen.x < Screen.width * 0.12f : screen.x > Screen.width * 0.9f;

        float phase = Mathf.Repeat(Time.unscaledTime * 1.3f, 1f);
        float lift = arrived ? (0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f)) * 9f : 9f;
        bool pressing = arrived && lift < 1.6f;

        hand.anchoredPosition = handPos + new Vector2(0f, down ? lift : -lift);
        hand.localRotation = Quaternion.Euler(0f, 0f, down ? 180f : 0f);
        hand.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
        handImage.sprite = pressing ? handPress : handUp;

        // 고리: 목표 둘레에서 숨 쉬듯 커졌다 작아진다
        Vector2 ringSize = targetUI != null
            ? new Vector2(Mathf.Clamp(goalSize.x + 14f, 26f, 200f), Mathf.Clamp(goalSize.y + 14f, 26f, 120f))
            : new Vector2(44f, 44f);
        float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 5f);
        ring.anchoredPosition = goal;
        ring.sizeDelta = ringSize * pulse;
        ringImage.color = new Color(1f, 1f, 1f, 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f));
    }

    // 목표의 화면 위치(픽셀)와 크기. 목표가 없거나 꺼져 있으면 false
    private bool TargetOnScreen(out Vector2 screen, out Vector2 size)
    {
        screen = default;
        size = default;

        if (targetUI != null)
        {
            if (!targetUI.gameObject.activeInHierarchy)
                return false;

            Canvas owner = targetUI.GetComponentInParent<Canvas>();
            Camera uiCamera = owner != null && owner.renderMode != RenderMode.ScreenSpaceOverlay ? owner.worldCamera : null;
            Vector3[] corners = new Vector3[4];
            targetUI.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[2]);
            screen = (min + max) * 0.5f;
            size = max - min;
        }
        else if (targetWorld.HasValue)
        {
            Camera cam = Camera.main;

            if (cam == null)
                return false;

            screen = cam.WorldToScreenPoint(targetWorld.Value);
        }
        else
        {
            return false;
        }

        // 화면 밖이면 가장자리에 붙여 그쪽을 가리킨다
        screen.x = Mathf.Clamp(screen.x, 24f, Screen.width - 24f);
        screen.y = Mathf.Clamp(screen.y, 24f, Screen.height - 24f);
        return true;
    }
}
