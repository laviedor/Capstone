using UnityEngine;

// 지도제작 건물의 설치 여부에 따라 탐색 기능을 해금한다.
public static class ExplorationUnlock
{
    // 지도제작 건물의 Building ID
    public const string RequiredBuildingID = "tiny_01";

    // 탐색 기능이 활성화되어 있는지 확인
    public static bool IsUnlocked
    {
        get
        {
            Building[] buildings =
                Object.FindObjectsByType<Building>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

            foreach (Building building in buildings)
            {
                // 유효하지 않은 건물 제외
                if (building == null)
                    continue;

                // 미리보기 건물 제외
                if (!building.IsPlaced)
                    continue;

                // 건물 데이터가 없는 경우 제외
                if (building.Data == null)
                    continue;

                // 지도제작 건물이 설치되어 있는지 확인
                if (building.Data.buildingID == RequiredBuildingID)
                    return true;
            }

            return false;
        }
    }

    // 탐색 잠금 안내 메시지
    public const string LockedTitle =
        "지도제작 건물이 필요해요";

    public const string LockedDescription =
        "마을에 지도제작 건물을 설치하면 탐색 기능을 사용할 수 있어요.";
}