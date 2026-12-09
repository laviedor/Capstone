using System.Collections.Generic;
using UnityEngine;

// 마을에 놓인 건물의 그림을 지금 상태에 맞춘다 (자주 확인하지만 바뀔 때만 손댄다)
//   집(player_house): 업그레이드 단계 그림 + 지붕 색, 수확량도 단계에 맞춘다 (HouseUpgrade)
//   대장간, 잡화점: 원래 그림 + 지붕 색 (BuildingPaint)
public class HouseLevelVisuals : MonoBehaviour
{
    private const float CheckInterval = 0.3f;

    private readonly Dictionary<Building, int> applied = new Dictionary<Building, int>();
    private readonly Dictionary<Building, Sprite> originals = new Dictionary<Building, Sprite>();
    private readonly List<Building> gone = new List<Building>();
    private float nextCheck;

    // 지붕 색이나 집 단계가 바뀌면 기다리지 않고 바로 다시 그린다 (페인팅 팔레트에서 고르면 곧바로 보이게)
    private void OnEnable()
    {
        BuildingPaint.Changed += Refresh;
        HouseUpgrade.Changed += Refresh;
    }

    private void OnDisable()
    {
        BuildingPaint.Changed -= Refresh;
        HouseUpgrade.Changed -= Refresh;
    }

    private void Refresh() => nextCheck = 0f;

    private void Update()
    {
        if (Time.unscaledTime < nextCheck)
            return;

        nextCheck = Time.unscaledTime + CheckInterval;
        int level = HouseUpgrade.ShownLevel;

        foreach (Building building in FindObjectsByType<Building>(FindObjectsSortMode.None))
        {
            if (building == null || !building.IsPlaced || building.Data == null)
                continue;

            string id = building.Data.buildingID;
            bool house = id == HouseUpgrade.HouseBuildingId;

            if (!house && !BuildingPaint.IsPaintable(id))
                continue;

            int color = BuildingPaint.ShownColor(id);
            int state = (house ? level * 100 : 0) + color;

            if (applied.TryGetValue(building, out int shown) && shown == state)
                continue;

            SpriteRenderer body = building.GetComponent<SpriteRenderer>();

            if (body != null)
            {
                Sprite baseSprite;

                if (house)
                {
                    baseSprite = HouseUpgrade.SpriteFor(level);
                }
                else
                {
                    // 처음 본 그림(프리팹 그림)을 원래 그림으로 기억해 둔다
                    if (!originals.TryGetValue(building, out baseSprite) || baseSprite == null)
                        originals[building] = baseSprite = body.sprite;
                }

                Sprite sprite = BuildingPaint.Apply(baseSprite, id, color);

                if (sprite != null)
                    body.sprite = sprite;
            }

            if (house && (!applied.TryGetValue(building, out int before) || before / 100 != level))
            {
                BuildingHarvest harvest = building.GetComponent<BuildingHarvest>();

                if (harvest != null)
                    harvest.RefreshRewards();
            }

            applied[building] = state;
        }

        // 사라진 건물은 잊는다
        gone.Clear();

        foreach (Building building in applied.Keys)
        {
            if (building == null)
                gone.Add(building);
        }

        foreach (Building building in gone)
        {
            applied.Remove(building);
            originals.Remove(building);
        }
    }
}
