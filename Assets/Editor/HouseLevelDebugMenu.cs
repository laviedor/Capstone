using UnityEditor;
using UnityEngine;

// 에디터 전용: 플레이 중에 집 단계와 지붕 색을 바꿔서 모양을 바로 확인한다 (서버에 저장되지 않는다)
//   메뉴: Tools > 집 단계 보기 > 1~4단계,  Tools > 페인팅 보기 > 붓 갖기(화면만) / 다음 색,  Tools > 필드 보기 > 숲으로 가기 / 마을로 돌아오기
//         Tools > 광장 보기 > 광장으로 가기 / 구역마다 서 보기
public static class HouseLevelDebugMenu
{
    [MenuItem("Tools/집 단계 보기/1단계")] private static void Level1() => HouseUpgrade.SetMyLevel(1);
    [MenuItem("Tools/집 단계 보기/2단계")] private static void Level2() => HouseUpgrade.SetMyLevel(2);
    [MenuItem("Tools/집 단계 보기/3단계")] private static void Level3() => HouseUpgrade.SetMyLevel(3);
    [MenuItem("Tools/집 단계 보기/4단계")] private static void Level4() => HouseUpgrade.SetMyLevel(4);

    // 페인트붓을 가진 것처럼 (화면에서만. 서버에는 없다)
    [MenuItem("Tools/페인팅 보기/붓 갖기 (화면만)")]
    private static void GiveBrush() => ToolInventory.Ensure().SetCount(CraftingRecipes.PaintBrush, 1);

    // 집·대장간·잡화점 지붕을 모두 다음 색으로
    [MenuItem("Tools/페인팅 보기/다음 색")]
    private static void NextColor()
    {
        int next = (BuildingPaint.MyColor(0) + 1) % BuildingPaint.Colors.Length;

        foreach (string id in BuildingPaint.Buildings)
            BuildingPaint.SetMine(id, next);
    }

    // 지도제작자의 집이 없어도 숲 필드로 바로 간다 / 마을로 돌아온다
    [MenuItem("Tools/필드 보기/숲으로 가기")]
    private static void GoForest()
    {
        if (FieldSceneManager.Instance != null)
            FieldSceneManager.Instance.MoveToField("ResourceField");
    }

    [MenuItem("Tools/필드 보기/마을로 돌아오기")]
    private static void GoVillage()
    {
        if (FieldSceneManager.Instance != null)
            FieldSceneManager.Instance.ReturnToVillage();
    }

    // 광장으로 가서 구역마다 서 보기 (서버에 연결되어 있어야 한다)
    [MenuItem("Tools/광장 보기/광장으로 가기")] private static void GoPlaza() => WorldSync.Instance?.GoMultiverse();
    [MenuItem("Tools/광장 보기/내 마을로 가기")] private static void GoHome() => WorldSync.Instance?.GoHome();
    [MenuItem("Tools/광장 보기/분수 앞")] private static void AtFountain() => Teleport(0f, -3.1f);
    [MenuItem("Tools/광장 보기/정자 안")] private static void InGazebo() => Teleport(27.25f, 1.75f);
    [MenuItem("Tools/광장 보기/무대 위")] private static void OnStage() => Teleport(15.75f, 2.25f);
    [MenuItem("Tools/광장 보기/캠프파이어")] private static void AtCampfire() => Teleport(-21.25f, -2.25f);
    [MenuItem("Tools/광장 보기/그네 나무 뒤")] private static void BehindTree() => Teleport(-33.25f, 1.75f);
    [MenuItem("Tools/광장 보기/큰길 왼쪽 끝")] private static void RoadLeft() => Teleport(-34.75f, -0.75f);
    [MenuItem("Tools/광장 보기/큰길 오른쪽 끝")] private static void RoadRight() => Teleport(34.75f, -0.75f);
    [MenuItem("Tools/광장 보기/광장 왼쪽 어귀")] private static void PlazaLeft() => Teleport(-12.25f, -0.75f);

    // 튜토리얼 (시연 준비, 테스트)
    [MenuItem("Tools/튜토리얼/처음부터 시작")] private static void TutorialRestart() => Tutorial.Restart();
    [MenuItem("Tools/튜토리얼/다음 단계로")] private static void TutorialNext() => Tutorial.NextStep();
    [MenuItem("Tools/튜토리얼/끝내기")] private static void TutorialSkip() => Tutorial.Skip();
    [MenuItem("Tools/튜토리얼/창 열기: 건설")] private static void OpenBuild() => OpenWindow(InventoryUI.Window.Building);
    [MenuItem("Tools/튜토리얼/창 열기: 가방")] private static void OpenBag() => OpenWindow(InventoryUI.Window.Inventory);
    [MenuItem("Tools/튜토리얼/창 열기: 탐색")] private static void OpenField() => OpenWindow(InventoryUI.Window.Field);

    [MenuItem("Tools/튜토리얼/대장간 놓기 시작")] private static void PlaceSmith()
    {
        foreach (BuildingCardUI card in Object.FindObjectsByType<BuildingCardUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (card.Data != null && card.Data.buildingID == "blacksmith") { card.StartPlacement(); return; }
        }
    }

    private static void OpenWindow(InventoryUI.Window window)
    {
        InventoryUI inventory = Object.FindFirstObjectByType<InventoryUI>();
        if (inventory != null) inventory.Open(window);
    }

    [MenuItem("Tools/튜토리얼/대장간 놓기 시작", true)]
    [MenuItem("Tools/튜토리얼/창 열기: 건설", true)]
    [MenuItem("Tools/튜토리얼/창 열기: 가방", true)]
    [MenuItem("Tools/튜토리얼/창 열기: 탐색", true)]
    [MenuItem("Tools/튜토리얼/처음부터 시작", true)]
    [MenuItem("Tools/튜토리얼/다음 단계로", true)]
    [MenuItem("Tools/튜토리얼/끝내기", true)]
    private static bool TutorialPlaying() => Application.isPlaying;

    private static void Teleport(float x, float y)
    {
        MousePathfinding mover = Object.FindFirstObjectByType<MousePathfinding>();
        typeof(MousePathfinding)
            .GetMethod("MovePlayerTo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.Invoke(mover, new object[] { new Vector3(x, y, 0f) });
    }

    [MenuItem("Tools/광장 보기/광장으로 가기", true)]
    [MenuItem("Tools/광장 보기/내 마을로 가기", true)]
    [MenuItem("Tools/광장 보기/분수 앞", true)]
    [MenuItem("Tools/광장 보기/정자 안", true)]
    [MenuItem("Tools/광장 보기/무대 위", true)]
    [MenuItem("Tools/광장 보기/캠프파이어", true)]
    [MenuItem("Tools/광장 보기/그네 나무 뒤", true)]
    [MenuItem("Tools/광장 보기/큰길 왼쪽 끝", true)]
    [MenuItem("Tools/광장 보기/큰길 오른쪽 끝", true)]
    [MenuItem("Tools/광장 보기/광장 왼쪽 어귀", true)]
    [MenuItem("Tools/필드 보기/숲으로 가기", true)]
    [MenuItem("Tools/필드 보기/마을로 돌아오기", true)]
    [MenuItem("Tools/집 단계 보기/1단계", true)]
    [MenuItem("Tools/집 단계 보기/2단계", true)]
    [MenuItem("Tools/집 단계 보기/3단계", true)]
    [MenuItem("Tools/집 단계 보기/4단계", true)]
    [MenuItem("Tools/페인팅 보기/붓 갖기 (화면만)", true)]
    [MenuItem("Tools/페인팅 보기/다음 색", true)]
    private static bool OnlyWhilePlaying() => EditorApplication.isPlaying;
}
