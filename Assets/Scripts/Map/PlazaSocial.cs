using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 광장을 유저들이 모여 노는 곳으로 꾸민다 (MultiverseScenery 가 광장 풍경을 만들 때 함께 붙인다)
//   구역 (왼쪽부터)
//     피크닉 잔디밭: 그네가 달린 큰 나무, 돗자리 두 장, 장미 덤불
//     카페 테라스(원래 있던 것) 위로 꼬마전구 줄
//     캠프파이어: 모닥불(타닥타닥 움직임, 불빛, 불티)을 통나무·그루터기 의자가 둘러싼다
//     분수 광장(원래 있던 것): 위아래로 꼬마전구 줄, 분수 둘레를 돌아다니는 비둘기 (사람이 다가가면 날아간다)
//       비둘기와 그네는 컴퓨터 시계(UTC)로 움직여서, 같은 광장에 있는 모두의 화면에서 같은 자리·같은 박자로 보인다
//     공연 무대: 올라가서 설 수 있다 (계단은 오른쪽 앞). 가끔 음표가 떠오른다. 앞에 관객용 의자
//     게시판, 아이스크림 수레와 의자, 돗자리
//     정자: 안에 들어가 설 수 있다 (입구는 앞 가운데 계단). 둘레에 장미 덤불, 나비
//   분수 광장 바닥: 네 모서리가 한 칸씩 계단처럼 깎여 있던 것을 반듯한 직사각형으로 채운다
//   큰길: 화면 양 끝까지 이어 붙이고(원래는 끝에서 잔디가 조금 보였다), 가운데에 돌 꽃무늬, 분필 놀이(사방치기·낙서),
//     꽃잎, 가로등 깃발을 두고, 광장 양쪽 어귀에 아이콘 이정표와 화분을, 큰길에서 각 구역으로 징검돌 길을 낸다
//   원래 풍경 중 새 구역과 겹치는 나무·덤불·벤치·꽃은 숨기고, 그 칸도 다시 지나갈 수 있게 한다
//   서 있는 것들은 뒤로 가면 가려진 부분만 반투명하게 보인다 (BuildingOcclusion.AddOccluder)
//   그림: Resources/Plaza/*.png (1유닛 = 50px, 캐릭터·광장 소품과 같은 도트 크기)
public class PlazaSocial : MonoBehaviour
{
    private const string Folder = "Plaza/";
    private const float Cell = 0.5f;          // 마을 그리드 한 칸
    private const float Px = 1f / 50f;        // 그림 1픽셀
    private const int GroundOrder = -8;       // 돗자리, 불빛 (광장 바닥 -9 위, 발자국 -4 아래)
    private const int StandOrder = 0;         // 서 있는 것 (원래 광장 소품과 같음, 같은 순서끼리는 z 로 앞뒤)
    private const int CreatureOrder = 2;      // 비둘기
    private const int OverheadOrder = 15;     // 머리 위: 꼬마전구 줄, 음표

    // 원래 풍경에서 새 구역과 겹치면 숨길 것들 (가로등·카페·분수는 그대로 둔다)
    private static readonly Dictionary<string, float> Removable = new Dictionary<string, float>
    {
        { "tree", 0.3f }, { "bush", 0.55f }, { "bench", 0.8f }, { "flowers", 0f },
    };

    // 새 구역 자리 (원래 풍경을 비울 곳)
    private static readonly Rect[] Clear =
    {
        Rect.MinMaxRect(-35.8f, 0.5f, -27.6f, 4.9f),   // 피크닉 잔디밭
        Rect.MinMaxRect(-25.0f, -5.4f, -17.8f, -2.0f), // 캠프파이어
        Rect.MinMaxRect(14.2f, 0.8f, 20.0f, 4.9f),     // 공연 무대
        Rect.MinMaxRect(25.4f, 0.8f, 30.2f, 4.9f),     // 정자
        Rect.MinMaxRect(11.9f, -2.9f, 14.1f, -1.4f),   // 게시판
        Rect.MinMaxRect(18.9f, -5.4f, 22.0f, -1.9f),   // 아이스크림 수레
        Rect.MinMaxRect(25.4f, -5.4f, 31.2f, -2.3f),   // 돗자리
        Rect.MinMaxRect(17.2f, 0.55f, 18.8f, 0.8f),    // 무대로 가는 징검돌
        Rect.MinMaxRect(-11.7f, 0.6f, -10.0f, 1.6f),   // 왼쪽 이정표
        Rect.MinMaxRect(10.0f, 0.6f, 11.7f, 1.6f),     // 오른쪽 이정표
    };

    private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    private readonly List<SpriteRenderer> occluders = new List<SpriteRenderer>();
    private List<Vector3Int> blocked;
    private System.Random rng;

    // 광장 풍경(content)에 붙이고, 막는 칸을 blockedCells 에 더한다. content 가 켜질 때(광장에 들어갈 때) 움직이기 시작한다
    public static void Attach(GameObject content, List<Vector3Int> blockedCells)
    {
        if (content == null || content.GetComponent<PlazaSocial>() != null)
            return;

        PlazaSocial social = content.AddComponent<PlazaSocial>();
        social.blocked = blockedCells;
        social.rng = new System.Random(20261211);
        social.Build();
    }

    private void OnDestroy()
    {
        foreach (SpriteRenderer occluder in occluders)
            BuildingOcclusion.RemoveOccluder(occluder);
    }

    // ----- 만들기 -----

    private void Build()
    {
        TidyOldScenery();
        ExtendRoad();
        SquareCorners();
        DecorateRoad();

        // 피크닉 잔디밭
        SwingTree(new Vector2(-33.3f, 1.0f));
        Flat("blanket_red", new Vector2(-29.4f, 3.35f));
        Flat("blanket_blue", new Vector2(-29.1f, 1.55f));
        Stand("rose_bush", new Vector2(-35.1f, 3.8f), 0.3f, 0.3f);
        Stand("rose_bush", new Vector2(-31.4f, 4.2f), 0.3f, 0.3f);

        // 카페 테라스 꼬마전구
        Vector2 poleA = new Vector2(-27.4f, 2.1f), poleB = new Vector2(-14.0f, 2.1f);
        Stand("light_pole", poleA, 0.1f, 0.15f);
        Stand("light_pole", poleB, 0.1f, 0.15f);
        Garland(poleA + new Vector2(0f, 1.78f), poleB + new Vector2(0f, 1.78f), 0.6f);

        // 분수 광장 꼬마전구 (가로등 머리끼리)
        Garland(new Vector2(-9.3f, 2.85f + 1.3f), new Vector2(9.3f, 2.85f + 1.3f), 0.8f);
        Garland(new Vector2(-9.3f, -3.75f + 1.3f), new Vector2(9.3f, -3.75f + 1.3f), 0.7f);

        // 캠프파이어
        Campfire(new Vector2(-21.5f, -3.7f));

        // 공연 무대와 관객 의자
        Stage(new Vector2(17.0f, 1.5f));
        Stand("stool", new Vector2(15.3f, 1.0f), 0f, 0f);
        Stand("stool", new Vector2(16.2f, 0.9f), 0f, 0f);
        Stand("stool", new Vector2(17.1f, 1.0f), 0f, 0f);

        // 정자와 장미
        Gazebo(new Vector2(27.75f, 1.25f));
        Stand("rose_bush", new Vector2(25.6f, 1.1f), 0.3f, 0.3f);
        Stand("rose_bush", new Vector2(29.8f, 3.95f), 0.3f, 0.3f);
        Stand("rose_bush", new Vector2(25.9f, 3.9f), 0.3f, 0.3f);

        // 게시판, 아이스크림 수레, 돗자리
        Stand("notice_board", new Vector2(13.0f, -2.1f), 0.7f, 0.25f);
        Stand("icecream_cart", new Vector2(20.3f, -3.45f), 1.1f, 0.55f);
        Stand("stool", new Vector2(19.3f, -4.35f), 0f, 0f);
        Stand("stool", new Vector2(21.4f, -4.4f), 0f, 0f);
        Flat("blanket_blue", new Vector2(27.0f, -3.2f));
        Flat("blanket_red", new Vector2(29.6f, -4.3f));
        Stand("rose_bush", new Vector2(31.0f, -2.9f), 0.3f, 0.3f);

        CreatePigeons();
        CreateButterflies(new Vector2(27.75f, 2.4f));
    }

    // 큰길이 화면 끝보다 조금 앞에서 끝나 잔디가 보였다: 양 끝 줄을 바깥으로 두 칸씩 이어 붙인다
    private void ExtendRoad()
    {
        Transform floor = transform.Find("Floor");
        Tilemap tilemap = floor != null ? floor.GetComponent<Tilemap>() : null;

        if (tilemap == null)
            return;

        tilemap.CompressBounds();
        BoundsInt bounds = tilemap.cellBounds;

        for (int y = bounds.yMin; y < bounds.yMax; y++)
        {
            TileBase left = tilemap.GetTile(new Vector3Int(bounds.xMin, y, 0));
            TileBase right = tilemap.GetTile(new Vector3Int(bounds.xMax - 1, y, 0));

            for (int k = 1; k <= 2; k++)
            {
                if (left != null)
                    tilemap.SetTile(new Vector3Int(bounds.xMin - k, y, 0), left);

                if (right != null)
                    tilemap.SetTile(new Vector3Int(bounds.xMax - 1 + k, y, 0), right);
            }
        }
    }

    // 분수 광장 바닥 (칸 x -20~19, y -8~6) 을 직사각형으로 채우고, 둘레 칸의 테두리 타일을 다시 고른다
    //   테두리 타일 이름: CobbleEdge_ + 이웃 8칸에 바닥이 있는지 (북 동 남 서 북동 북서 남동 남서, 있으면 1)
    //   직각 모서리 타일은 원래 없어서 Resources/Plaza/Floor 에서 불러온다 (기존 타일의 네 귀퉁이를 이어 붙여 만든 그림)
    private static readonly Vector3Int[] Around =
    {
        new Vector3Int(0, 1, 0), new Vector3Int(1, 0, 0), new Vector3Int(0, -1, 0), new Vector3Int(-1, 0, 0),
        new Vector3Int(1, 1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, -1, 0),
    };

    private void SquareCorners()
    {
        Transform floor = transform.Find("Floor");
        Tilemap tilemap = floor != null ? floor.GetComponent<Tilemap>() : null;

        if (tilemap == null)
            return;

        // 이름으로 쓸 수 있는 기존 타일
        var tiles = new Dictionary<string, TileBase>();

        foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
        {
            TileBase tile = tilemap.GetTile(cell);

            if (tile != null && !tiles.ContainsKey(tile.name))
                tiles[tile.name] = tile;
        }

        if (!tiles.TryGetValue("Cobble_0", out TileBase plain))
            return;

        for (int x = -20; x <= 19; x++)
        {
            for (int y = -8; y <= 6; y++)
            {
                Vector3Int cell = new Vector3Int(x, y, 0);

                if (!tilemap.HasTile(cell))
                    tilemap.SetTile(cell, plain);
            }
        }

        for (int x = -21; x <= 20; x++)
        {
            for (int y = -9; y <= 7; y++)
            {
                Vector3Int cell = new Vector3Int(x, y, 0);
                TileBase current = tilemap.GetTile(cell);

                if (current == null || current.name.StartsWith("Deck"))
                    continue;

                char[] bits = new char[8];

                for (int i = 0; i < 8; i++)
                    bits[i] = tilemap.HasTile(cell + Around[i]) ? '1' : '0';

                string mask = new string(bits);

                if (mask == "11111111")
                {
                    if (!current.name.StartsWith("Cobble_"))
                        tilemap.SetTile(cell, plain);

                    continue;
                }

                string name = "CobbleEdge_" + mask;

                if (current.name == name)
                    continue;

                if (!tiles.TryGetValue(name, out TileBase edge))
                {
                    Sprite sprite = Resources.Load<Sprite>(Folder + "Floor/" + name);

                    if (sprite == null)
                    {
                        Debug.LogWarning("[광장] 바닥 테두리 타일이 없어요: " + name);
                        continue;
                    }

                    Tile created = ScriptableObject.CreateInstance<Tile>();
                    created.name = name;
                    created.sprite = sprite;
                    created.colliderType = Tile.ColliderType.None;
                    tiles[name] = edge = created;
                }

                tilemap.SetTile(cell, edge);
            }
        }
    }

    // 큰길 꾸미기 (큰길: y -1.5 ~ 0.5, 가운데 -0.5)
    private void DecorateRoad()
    {
        // 가운데 돌 꽃무늬
        foreach (float x in new[] { -29f, -17f, 16.5f, 27.5f })
            Flat("road_inlay", new Vector2(x, -0.5f));

        // 분필 놀이: 광장 왼쪽 어귀의 사방치기, 여기저기 낙서
        Flat("chalk_hopscotch", new Vector2(-12.9f, -0.5f));
        Flat("chalk_heart", new Vector2(24.0f, -0.15f));
        Flat("chalk_sun", new Vector2(32.6f, -0.85f));
        Flat("chalk_star", new Vector2(-24.8f, -0.2f));
        Flat("chalk_flower", new Vector2(-33.2f, -0.8f));
        Flat("chalk_smile", new Vector2(11.9f, -0.2f));

        // 바람에 날려 온 꽃잎
        Flat("petals_0", new Vector2(-31.5f, 0.2f));
        Flat("petals_1", new Vector2(28.9f, 0.1f));
        Flat("petals_0", new Vector2(-26.0f, -1.1f));
        Flat("petals_1", new Vector2(6.8f, -0.9f));

        // 큰길 가로등마다 깃발 (막대 오른쪽, 등 아래)
        Vector2[] lamps = { new Vector2(-30f, 0.65f), new Vector2(-22f, -1.95f), new Vector2(14f, 0.65f), new Vector2(22f, -1.95f), new Vector2(30f, 0.65f) };

        for (int i = 0; i < lamps.Length; i++)
        {
            SpriteRenderer banner = Create(i % 2 == 0 ? "lamp_banner_red" : "lamp_banner_blue",
                lamps[i] + new Vector2(Px, 0.88f), StandOrder, lamps[i].y - 0.01f);

            if (banner != null)
                Occluder(banner, lamps[i].y);
        }

        // 광장 양쪽 어귀: 이정표(왼쪽: 카페·캠프파이어·피크닉 / 오른쪽: 무대·아이스크림·정자)와 화분
        Stand("signpost_left", new Vector2(-10.65f, 0.85f), 0.1f, 0.15f);
        Stand("signpost_right", new Vector2(10.65f, 0.85f), 0.1f, 0.15f);
        Stand("flower_pot_pink", new Vector2(-11.35f, 0.72f), 0f, 0f);
        Stand("flower_pot_yellow", new Vector2(11.35f, 0.72f), 0f, 0f);

        // 큰길에서 각 구역으로 가는 징검돌
        Path(new Vector2(18.5f, 0.72f), new Vector2(18.4f, 1.05f));                              // 무대 계단
        Path(new Vector2(27.7f, 0.72f), new Vector2(27.82f, 1.0f));                              // 정자 계단
        Path(new Vector2(-20.55f, -1.78f), new Vector2(-20.42f, -2.12f), new Vector2(-20.55f, -2.45f)); // 캠프파이어
        Path(new Vector2(27.25f, -1.78f), new Vector2(27.4f, -2.12f), new Vector2(27.25f, -2.45f));    // 돗자리
        Path(new Vector2(-28.65f, 0.75f));                                                        // 피크닉
        Path(new Vector2(-31.95f, 0.75f));                                                        // 그네
    }

    private void Path(params Vector2[] stones)
    {
        foreach (Vector2 p in stones)
        {
            SpriteRenderer stone = Flat("stone_step_" + rng.Next(3), p);

            if (stone != null)
                stone.flipX = rng.NextDouble() < 0.5;
        }
    }

    // 원래 풍경 중 새 구역과 겹치는 것을 숨기고 그 칸을 비운다. 남은 서 있는 소품은 뒤로 가면 반투명하게
    private void TidyOldScenery()
    {
        Transform props = transform.Find("Props");

        if (props == null)
            return;

        foreach (Transform prop in props)
        {
            Vector2 p = prop.position;

            if (Removable.TryGetValue(prop.name, out float half) && InClearArea(p))
            {
                prop.gameObject.SetActive(false);
                blocked.RemoveAll(c =>
                    Mathf.Abs(CellCenter(c).x - p.x) <= half + 0.26f && Mathf.Abs(CellCenter(c).y - p.y) <= 0.5f);
                continue;
            }

            SpriteRenderer sr = prop.GetComponent<SpriteRenderer>();

            if (sr != null && prop.name != "fountain_ring" && prop.name != "flowers")
            {
                // 새로 놓은 것들과 앞뒤가 맞도록 원래 소품도 화면 위쪽(뒤)일수록 z 를 크게 둔다
                prop.position = new Vector3(p.x, p.y, p.y * 0.001f);
                Occluder(sr, p.y);
            }
        }
    }

    private static bool InClearArea(Vector2 p)
    {
        foreach (Rect r in Clear)
        {
            if (r.Contains(p))
                return true;
        }

        return false;
    }

    // 서 있는 것: 발 위치(p)부터 위로 halfWidth*2 x depth 를 막고, 뒤로 가면 반투명하게
    private SpriteRenderer Stand(string name, Vector2 p, float halfWidth, float depth)
    {
        SpriteRenderer sr = Create(name, p, StandOrder, p.y);

        if (sr == null)
            return null;

        if (depth > 0f)
            Block(p.x - halfWidth, p.y - 0.05f, p.x + halfWidth, p.y + depth);

        Occluder(sr, p.y);
        return sr;
    }

    private SpriteRenderer Flat(string name, Vector2 p)
    {
        SpriteRenderer sr = Create(name, p, GroundOrder, 0f);

        // 분필 그림은 게임 창(절반쯤으로 줄어 보임)에서도 알아보게 조금 크게
        if (sr != null && name.StartsWith("chalk_"))
            sr.transform.localScale = new Vector3(1.4f, 1.4f, 1f);

        return sr;
    }

    private SpriteRenderer Create(string name, Vector2 p, int order, float depthY)
    {
        Sprite sprite = SpriteOf(name);

        if (sprite == null)
            return null;

        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        // 같은 정렬 순서끼리는 화면 위쪽(뒤)에 있는 것이 먼저 그려지도록 z 를 둔다
        go.transform.position = new Vector3(p.x, p.y, depthY * 0.001f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    private void Occluder(SpriteRenderer sr, float frontY)
    {
        BuildingOcclusion.AddOccluder(sr, frontY);
        occluders.Add(sr);
    }

    // ----- 칸 -----

    private static Vector2 CellCenter(Vector3Int c) => new Vector2((c.x + 0.5f) * Cell, (c.y + 0.5f) * Cell);

    private static Vector3Int CellAt(float x, float y) =>
        new Vector3Int(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(y / Cell), 0);

    // 가운데가 이 영역 안에 있는 칸을 모두 막는다
    private void Block(float xMin, float yMin, float xMax, float yMax)
    {
        for (int cx = Mathf.FloorToInt(xMin / Cell); cx <= Mathf.FloorToInt(xMax / Cell); cx++)
        {
            for (int cy = Mathf.FloorToInt(yMin / Cell); cy <= Mathf.FloorToInt(yMax / Cell); cy++)
            {
                Vector3Int cell = new Vector3Int(cx, cy, 0);
                Vector2 c = CellCenter(cell);

                if (c.x >= xMin && c.x <= xMax && c.y >= yMin && c.y <= yMax && !blocked.Contains(cell))
                    blocked.Add(cell);
            }
        }
    }

    private void Unblock(float x, float y) => blocked.Remove(CellAt(x, y));

    // ----- 구역별 -----

    private Transform swing;

    private void SwingTree(Vector2 foot)
    {
        Stand("swing_tree", foot, 0.3f, 0.3f);

        // 가지 아래(그림의 x 112, 위에서 82 픽셀)에 그네를 매단다
        SpriteRenderer seat = Create("swing", foot + new Vector2((112 - 70) * Px, (150 - 5 - 82) * Px), StandOrder, foot.y - 0.2f);

        if (seat != null)
            swing = seat.transform;
    }

    private SpriteRenderer fireRenderer, fireGlow;

    private void Campfire(Vector2 c)
    {
        fireRenderer = Stand("campfire_0", c, 0.5f, 0.25f);

        if (fireRenderer != null)
            fireRenderer.transform.localScale = new Vector3(1.35f, 1.35f, 1f);

        // 불빛: 바닥에 퍼지는 따뜻한 빛
        fireGlow = new GameObject("FireGlow").AddComponent<SpriteRenderer>();
        fireGlow.transform.SetParent(transform, false);
        fireGlow.transform.position = new Vector3(c.x, c.y + 0.1f, 0f);
        fireGlow.sprite = Glow(64, new Color(1f, 0.62f, 0.25f));
        fireGlow.sortingOrder = GroundOrder;
        fireGlow.transform.localScale = new Vector3(3.6f, 2.2f, 1f);

        Stand("log_seat", c + new Vector2(0f, 1.05f), 0.6f, 0.3f);
        SpriteRenderer lower = Stand("log_seat", c + new Vector2(0.1f, -1.05f), 0.6f, 0.3f);

        if (lower != null)
            lower.flipX = true;
        Stand("stump_seat", c + new Vector2(-2.0f, 0.05f), 0.22f, 0.25f);
        Stand("stump_seat", c + new Vector2(2.0f, 0.0f), 0.22f, 0.25f);
        Stand("stump_seat", c + new Vector2(-1.6f, -0.85f), 0.22f, 0.25f);
        Stand("stump_seat", c + new Vector2(1.7f, 0.95f), 0.22f, 0.25f);
    }

    private Vector2 stageAt;

    // 무대: 앞면 줄은 막고(계단 칸만 열림), 그 위 한 줄은 올라가 서는 곳, 그 뒤는 막는다
    private void Stage(Vector2 foot)
    {
        stageAt = foot;
        SpriteRenderer sr = Create("stage", foot, StandOrder, foot.y + 0.88f);

        if (sr == null)
            return;

        Occluder(sr, foot.y + 0.88f);

        float left = foot.x - 2.4f, right = foot.x + 2.4f;
        Block(left, foot.y - 0.05f, right, foot.y + 0.35f);          // 앞면
        Unblock(foot.x + 1.25f, foot.y + 0.25f);                       // 계단
        Unblock(foot.x + 1.75f, foot.y + 0.25f);
        Block(left, foot.y + 0.9f, right, foot.y + 2.9f);             // 무대 뒤
        // 무대 위 소품 자리 (스피커, 의자, 마이크, 기타)
        foreach (float dx in new[] { -1.75f, -0.75f, 0.25f, 0.75f, 1.75f })
            Block(foot.x + dx - 0.01f, foot.y + 0.7f, foot.x + dx + 0.01f, foot.y + 0.8f);
    }

    // 정자: 앞 난간 줄은 막고(가운데 계단 칸만 열림), 그 위 한 줄은 안에 서는 곳, 그 뒤는 막는다
    //   앞쪽(기둥·난간·지붕)과 뒤쪽(바닥·뒤 기둥·의자)을 나눠 그려서, 안에 서면 앞 난간만 앞에 보인다
    private void Gazebo(Vector2 foot)
    {
        SpriteRenderer back = Create("gazebo_back", foot, StandOrder, foot.y + 0.7f);
        SpriteRenderer front = Create("gazebo_front", foot, StandOrder, foot.y);

        if (back == null || front == null)
            return;

        Occluder(back, foot.y + 0.66f);
        Occluder(front, foot.y);

        float half = 1.6f;
        Block(foot.x - half, foot.y - 0.05f, foot.x + half, foot.y + 0.2f);   // 난간 줄
        Unblock(foot.x, foot.y);                                               // 입구 계단
        Block(foot.x - half, foot.y + 0.3f, foot.x - 1.4f, foot.y + 0.6f);    // 앞 기둥 옆
        Block(foot.x + 1.4f, foot.y + 0.3f, foot.x + half, foot.y + 0.6f);
        Block(foot.x - half, foot.y + 0.7f, foot.x + half, foot.y + 3.1f);    // 뒤 난간·의자부터 뒤
    }

    // ----- 꼬마전구 줄 -----

    private readonly List<SpriteRenderer> glows = new List<SpriteRenderer>();

    private void Garland(Vector2 a, Vector2 b, float sag)
    {
        const int ppu = 50;
        float minX = Mathf.Min(a.x, b.x), maxX = Mathf.Max(a.x, b.x);
        float maxY = Mathf.Max(a.y, b.y) + 0.15f, minY = Mathf.Min(a.y, b.y) - sag - 0.35f;
        int w = Mathf.CeilToInt((maxX - minX) * ppu) + 24, h = Mathf.CeilToInt((maxY - minY) * ppu) + 24;

        Texture2D wire = NewTexture(w, h);
        Texture2D glow = NewTexture(w, h);
        Color32[] wp = new Color32[w * h], gp = new Color32[w * h];

        System.Func<float, Vector2> at = t =>
            Vector2.Lerp(a, b, t) - new Vector2(0f, sag * 4f * t * (1f - t));
        Vector2Int ToPx(Vector2 v) => new Vector2Int(Mathf.RoundToInt((v.x - minX) * ppu) + 12, Mathf.RoundToInt((v.y - minY) * ppu) + 12);

        Color32 wireColor = new Color32(59, 42, 36, 255);
        int steps = w * 2;

        for (int i = 0; i <= steps; i++)
        {
            Vector2Int q = ToPx(at(i / (float)steps));
            Set(wp, w, h, q.x, q.y, wireColor);
        }

        Color32[] bulbs =
        {
            new Color32(255, 215, 122, 255), new Color32(255, 215, 122, 255), new Color32(244, 169, 188, 255),
            new Color32(255, 215, 122, 255), new Color32(168, 226, 196, 255), new Color32(255, 242, 196, 255),
        };
        float length = Vector2.Distance(a, b);
        int count = Mathf.Max(2, Mathf.RoundToInt(length / 0.42f));

        for (int i = 1; i < count; i++)
        {
            Vector2Int q = ToPx(at(i / (float)count));
            Color32 c = bulbs[i % bulbs.Length];
            Color32 dark = new Color32((byte)(c.r * 0.8f), (byte)(c.g * 0.72f), (byte)(c.b * 0.6f), 255);

            // 전구 (줄 아래로 매달림, 게임 창에서는 절반쯤으로 줄어 보여서 큼직하게)
            Set(wp, w, h, q.x, q.y - 1, wireColor);
            Set(wp, w, h, q.x + 1, q.y - 1, wireColor);
            for (int y = -6; y <= -2; y++)
            {
                for (int x = -1; x <= 2; x++)
                {
                    bool corner = (y == -6 || y == -2) && (x == -1 || x == 2);

                    if (!corner)
                        Set(wp, w, h, q.x + x, q.y + y, x == 2 || y == -6 ? dark : c);
                }
            }
            Set(wp, w, h, q.x, q.y - 3, new Color32(255, 255, 240, 255));

            // 은은한 빛
            for (int dy = -13; dy <= 5; dy++)
            {
                for (int dx = -9; dx <= 10; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + (dy + 4) * (dy + 4)) / 9.5f;

                    if (d >= 1f)
                        continue;

                    int k = Index(w, h, q.x + dx, q.y + dy);

                    if (k >= 0)
                        gp[k] = new Color32(c.r, c.g, c.b, (byte)Mathf.Max(gp[k].a, 120 * (1f - d) * (1f - d)));
                }
            }
        }

        wire.SetPixels32(wp);
        wire.Apply(false, true);
        glow.SetPixels32(gp);
        glow.Apply(false, true);

        Vector3 origin = new Vector3(minX - 12f / ppu, minY - 12f / ppu, 0f);
        SpriteRenderer wireRenderer = new GameObject("StringLights").AddComponent<SpriteRenderer>();
        wireRenderer.transform.SetParent(transform, false);
        wireRenderer.transform.position = origin;
        wireRenderer.sprite = Sprite.Create(wire, new Rect(0, 0, w, h), Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
        wireRenderer.sortingOrder = OverheadOrder;

        SpriteRenderer glowRenderer = new GameObject("StringLightsGlow").AddComponent<SpriteRenderer>();
        glowRenderer.transform.SetParent(transform, false);
        glowRenderer.transform.position = origin;
        glowRenderer.sprite = Sprite.Create(glow, new Rect(0, 0, w, h), Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
        glowRenderer.sortingOrder = OverheadOrder - 1;
        glows.Add(glowRenderer);
    }

    private static Texture2D NewTexture(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    private static int Index(int w, int h, int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? -1 : y * w + x;

    private static void Set(Color32[] p, int w, int h, int x, int y, Color32 c)
    {
        int k = Index(w, h, x, y);

        if (k >= 0)
            p[k] = c;
    }

    // 가운데가 밝고 가장자리로 갈수록 투명한 둥근 빛
    private static Sprite Glow(int size, Color color)
    {
        Texture2D t = NewTexture(size, size);
        t.filterMode = FilterMode.Bilinear;
        Color32[] p = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                float a = d >= 1f ? 0f : (1f - d) * (1f - d) * 0.55f;
                p[y * size + x] = new Color(color.r, color.g, color.b, a);
            }
        }

        t.SetPixels32(p);
        t.Apply(false, true);
        return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // ----- 비둘기 -----
    //   모두의 화면에서 같은 자리에 있도록 난수 대신 컴퓨터 시계(UTC)와 비둘기 번호로 만든 해시로 움직인다
    //   - 비둘기마다 40초에 한 번 사는 곳(분수 둘레의 한 자리)을 바꾼다: 날아갔다가 6초 뒤 새 자리에 내려앉는다
    //   - 사는 곳 둘레에서 몇 초마다 옆으로 종종걸음 친 뒤 모이를 쫀다
    //   - 사람(나든 다른 사람이든)이 가까이 오면 날아가고, 8초 단위로 맞춘 시각에 다시 내려앉는다
    //     (다른 사람의 위치는 조금 늦게 오지만, 내려앉는 시각을 8초 단위로 맞춰서 대개 모두 같은 때 돌아온다)

    private class Pigeon
    {
        public int index;
        public SpriteRenderer renderer;
        public Vector2 position, flyVelocity;
        public float flying = -1f, landedAt = -10f;
        public double scaredUntil;
    }

    private const double PigeonHomeSeconds = 40.0, PigeonAwaySeconds = 6.0, PigeonScareStep = 8.0;
    private const float PigeonSpeed = 1.1f, PigeonScareDistance = 0.9f;

    private readonly List<Pigeon> pigeons = new List<Pigeon>();
    private Sprite[] pigeonFrames;
    private Transform player;

    // 모두가 같이 쓰는 시계 (초)
    private static double SharedTime => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    private void CreatePigeons()
    {
        pigeonFrames = new[] { SpriteOf("pigeon_0"), SpriteOf("pigeon_1") };

        if (pigeonFrames[0] == null || pigeonFrames[1] == null)
            return;

        for (int i = 0; i < 6; i++)
        {
            SpriteRenderer sr = new GameObject("Pigeon").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = pigeonFrames[0];
            sr.sortingOrder = CreatureOrder;
            sr.enabled = false;
            pigeons.Add(new Pigeon { index = i, renderer = sr });
        }
    }

    // 0 이상 1 미만의 수. 같은 (a, b, salt) 면 어느 컴퓨터에서나 같다
    private static float Hash01(int a, long b, int salt)
    {
        unchecked
        {
            ulong h = (ulong)(uint)a * 0x9E3779B97F4A7C15UL ^ (ulong)b * 0xC2B2AE3D27D4EB4FUL ^ (ulong)(uint)salt * 0x165667B19E3779F9UL;
            h ^= h >> 33; h *= 0xFF51AFD7ED558CCDUL;
            h ^= h >> 33; h *= 0xC4CEB9FE1A85EC53UL;
            h ^= h >> 33;
            return (h >> 40) / (float)(1UL << 24);
        }
    }

    // i 번 비둘기가 homeSlot 번째 40초 동안 사는 곳: 분수 둘레 광장 바닥의 한 자리 (분수와 벤치 줄은 피한다)
    private static Vector2 PigeonHome(int i, long homeSlot)
    {
        float angle = Hash01(i, homeSlot, 1) * Mathf.PI * 2f;
        Vector2 p = new Vector2(
            Mathf.Cos(angle) * Mathf.Lerp(3.8f, 7.0f, Hash01(i, homeSlot, 2)),
            -0.6f + Mathf.Sin(angle) * Mathf.Lerp(2.2f, 2.6f, Hash01(i, homeSlot, 3)));
        p.y = Mathf.Clamp(p.y, -3.1f, 2.2f);
        return p;
    }

    // 사는 곳 둘레에서 step 번째로 걸어가 서는 자리
    private static Vector2 PigeonStep(int i, long homeSlot, long step) =>
        PigeonHome(i, homeSlot) + new Vector2((Hash01(i, step, 4) - 0.5f) * 1.2f, (Hash01(i, step, 5) - 0.5f) * 0.5f);

    // 한 걸음(옮겨 가서 쪼기)에 걸리는 시간. 비둘기마다 조금씩 달라서 박자가 엇갈린다 (6초보다 짧아야 한다)
    private static double PigeonStepSeconds(int i) => 2.6 + 0.37 * i;

    // 시계 t 에 i 번 비둘기가 있어야 할 자리. 사는 곳을 옮기는 중(날아가 있는 중)이면 false
    private static bool PigeonAt(int i, double t, out Vector2 position, out bool walking, out bool facingLeft, out bool pecking)
    {
        position = default;
        walking = facingLeft = pecking = false;

        double local = t + i * 6.7;
        long homeSlot = (long)System.Math.Floor(local / PigeonHomeSeconds);

        if (local - homeSlot * PigeonHomeSeconds < PigeonAwaySeconds)
            return false;

        double stepSeconds = PigeonStepSeconds(i);
        long step = (long)System.Math.Floor(t / stepSeconds);
        float sinceStep = (float)(t - step * stepSeconds);

        Vector2 from = PigeonStep(i, homeSlot, step - 1);
        Vector2 to = PigeonStep(i, homeSlot, step);
        Vector2 way = to - from;
        float walked = sinceStep * PigeonSpeed;

        facingLeft = way.x < 0f;

        if (walked < way.magnitude)
        {
            position = from + way.normalized * walked;
            walking = true;
        }
        else
        {
            position = to;
            float sinceArrived = sinceStep - way.magnitude / PigeonSpeed;
            pecking = sinceArrived < 1.2f && (long)System.Math.Floor(t * 5.0) % 2 == 0;
        }

        return true;
    }

    // 가까이 있는 사람 (나, 같은 광장의 다른 사람)
    private bool PersonNear(Vector2 at, float distance, out Vector2 person)
    {
        if (player != null && Vector2.Distance(player.position, at) < distance)
        {
            person = player.position;
            return true;
        }

        foreach (RemotePlayer other in RemotePlayer.Active)
        {
            if (other != null && Vector2.Distance(other.transform.position, at) < distance)
            {
                person = other.transform.position;
                return true;
            }
        }

        person = default;
        return false;
    }

    // 날아간다: 위로 멀어지며 사라진다 (그 뒤 내려앉는 때는 시계가 정한다)
    private void FlyAway(Pigeon pigeon, Vector2 away)
    {
        if (away.sqrMagnitude < 0.0001f)
            away = Vector2.right;

        away.Normalize();
        pigeon.flyVelocity = (away + Vector2.up * 1.2f).normalized * 3.5f;
        pigeon.flying = 0f;
        pigeon.renderer.flipX = away.x < 0f;
    }

    // ----- 나비 -----

    private class Butterfly
    {
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public Vector2 home, position, target;
        public float phase;
    }

    private readonly List<Butterfly> butterflies = new List<Butterfly>();

    private void CreateButterflies(Vector2 home)
    {
        string[] colors = { "Field/butterfly_white", "Field/butterfly_yellow", "Field/butterfly_blue" };

        for (int i = 0; i < 3; i++)
        {
            Sprite a = Resources.Load<Sprite>(colors[i] + "_0"), b = Resources.Load<Sprite>(colors[i] + "_1");

            if (a == null || b == null)
                continue;

            SpriteRenderer sr = new GameObject("Butterfly").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = a;
            sr.sortingOrder = OverheadOrder;
            Vector2 h = i == 0 ? new Vector2(-31.5f, 2.6f) : home + new Vector2(i * 1.2f - 1.8f, 0f);
            butterflies.Add(new Butterfly { renderer = sr, frames = new[] { a, b }, home = h, position = h, target = h, phase = Range(0f, 9f) });
        }
    }

    // ----- 음표 -----

    private class Note
    {
        public SpriteRenderer renderer;
        public Vector2 start;
        public float age = -1f, sway;
    }

    private readonly List<Note> notes = new List<Note>();
    private float nextNote;

    private void EnsureNotes()
    {
        if (notes.Count > 0)
            return;

        Color[] tints =
        {
            new Color(0.95f, 0.45f, 0.55f), new Color(0.35f, 0.55f, 0.9f), new Color(0.95f, 0.7f, 0.2f), new Color(0.4f, 0.75f, 0.55f),
        };

        for (int i = 0; i < 6; i++)
        {
            Sprite sprite = SpriteOf(i % 2 == 0 ? "note_0" : "note_1");

            if (sprite == null)
                return;

            SpriteRenderer sr = new GameObject("Note").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = sprite;
            sr.sortingOrder = OverheadOrder;
            sr.color = tints[i % tints.Length];
            sr.enabled = false;
            notes.Add(new Note { renderer = sr });
        }
    }

    // ----- 움직임 -----

    private void Update()
    {
        float now = Time.time, dt = Time.deltaTime;

        // 그네: 천천히 흔들린다
        if (swing != null)
        {
            swing.localRotation = Quaternion.Euler(0f, 0f, (float)System.Math.Sin(SharedTime * 1.7) * 9f);
        }

        // 모닥불: 그림 세 장을 돌리고, 불빛이 일렁인다
        if (fireRenderer != null && fireGlow != null)
        {
            Sprite frame = SpriteOf("campfire_" + (int)(now * 8f) % 3);

            if (frame != null)
                fireRenderer.sprite = frame;

            float flicker = 1f + Mathf.Sin(now * 9f) * 0.05f + Mathf.Sin(now * 23f) * 0.03f;
            fireGlow.transform.localScale = new Vector3(3.6f * flicker, 2.2f * flicker, 1f);
            fireGlow.color = new Color(1f, 1f, 1f, 0.85f + Mathf.Sin(now * 13f) * 0.1f);
        }

        // 꼬마전구: 은은하게 깜빡인다
        for (int i = 0; i < glows.Count; i++)
            glows[i].color = new Color(1f, 1f, 1f, 0.75f + Mathf.Sin(now * 2.2f + i * 1.7f) * 0.25f);

        UpdatePigeons(now, dt);
        UpdateButterflies(now, dt);
        UpdateNotes(now, dt);
    }

    private void UpdatePigeons(float now, float dt)
    {
        if (player == null)
        {
            MousePathfinding mover = FindFirstObjectByType<MousePathfinding>();
            player = mover != null ? mover.transform : null;
        }

        double t = SharedTime;

        foreach (Pigeon pigeon in pigeons)
        {
            SpriteRenderer sr = pigeon.renderer;

            // 날아가는 중
            if (pigeon.flying >= 0f)
            {
                pigeon.flying += dt;
                pigeon.position += pigeon.flyVelocity * dt;
                sr.sprite = pigeonFrames[(int)(now * 14f) % 2];
                sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - pigeon.flying / 1.2f));
                sr.transform.position = new Vector3(pigeon.position.x, pigeon.position.y, 0f);

                if (pigeon.flying > 1.2f)
                {
                    pigeon.flying = -1f;
                    sr.enabled = false;
                }

                continue;
            }

            bool here = PigeonAt(pigeon.index, t, out Vector2 spot, out bool walking, out bool facingLeft, out bool pecking) &&
                        t >= pigeon.scaredUntil;

            if (!here)
            {
                // 사는 곳을 옮길 때가 됐다: 보이던 비둘기는 날아간다
                if (sr.enabled)
                    FlyAway(pigeon, new Vector2(sr.flipX ? -1f : 1f, 0f));

                continue;
            }

            // 사람이 가까이 있으면 날아가고, 8초 단위로 맞춘 시각까지 돌아오지 않는다
            if (PersonNear(spot, PigeonScareDistance, out Vector2 person))
            {
                pigeon.scaredUntil = System.Math.Ceiling((t + 5.0) / PigeonScareStep) * PigeonScareStep;

                if (sr.enabled)
                    FlyAway(pigeon, spot - person);

                continue;
            }

            // 내려앉음: 살짝 나타난다
            if (!sr.enabled)
            {
                sr.enabled = true;
                pigeon.landedAt = now;
            }

            pigeon.position = spot;
            sr.flipX = facingLeft;
            sr.sprite = pecking ? pigeonFrames[1] : pigeonFrames[0];
            sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01((now - pigeon.landedAt) / 0.4f));

            float hop = walking ? Mathf.Abs(Mathf.Sin(now * 16f)) * 0.04f : 0f;
            sr.transform.position = new Vector3(spot.x, spot.y + hop, 0f);
        }
    }

    private void UpdateButterflies(float now, float dt)
    {
        foreach (Butterfly fly in butterflies)
        {
            Vector2 to = fly.target - fly.position;

            if (to.magnitude < 0.15f)
                fly.target = fly.home + new Vector2(Range(-2f, 2f), Range(-0.8f, 1.4f));
            else
                fly.position += to.normalized * 0.6f * dt;

            float t = now * 3f + fly.phase;
            fly.renderer.transform.position = new Vector3(
                fly.position.x + Mathf.Sin(t * 0.7f) * 0.12f, fly.position.y + Mathf.Sin(t * 1.9f) * 0.1f + 0.4f, 0f);
            fly.renderer.sprite = fly.frames[(int)((now + fly.phase) * 7f) % 2];
            fly.renderer.flipX = to.x < 0f;
        }
    }

    private void UpdateNotes(float now, float dt)
    {
        EnsureNotes();

        if (notes.Count == 0)
            return;

        if (now >= nextNote)
        {
            nextNote = now + Range(1.0f, 2.4f);

            foreach (Note note in notes)
            {
                if (note.age >= 0f)
                    continue;

                note.start = stageAt + new Vector2(Range(-0.6f, 0.9f), Range(1.6f, 2.0f));
                note.age = 0f;
                note.sway = Range(0f, 6f);
                note.renderer.enabled = true;
                break;
            }
        }

        foreach (Note note in notes)
        {
            if (note.age < 0f)
                continue;

            note.age += dt;
            float life = 2.6f, k = note.age / life;

            if (k >= 1f)
            {
                note.age = -1f;
                note.renderer.enabled = false;
                continue;
            }

            note.renderer.transform.position = new Vector3(
                note.start.x + Mathf.Sin(note.age * 2.4f + note.sway) * 0.2f + note.age * 0.15f, note.start.y + note.age * 0.55f, 0f);
            Color c = note.renderer.color;
            c.a = k < 0.15f ? k / 0.15f : (k > 0.7f ? 1f - (k - 0.7f) / 0.3f : 1f);
            note.renderer.color = c;
        }
    }

    // ----- 그림, 난수 -----

    private Sprite SpriteOf(string name)
    {
        if (!sprites.TryGetValue(name, out Sprite sprite))
        {
            sprite = Resources.Load<Sprite>(Folder + name);
            sprites[name] = sprite;

            if (sprite == null)
                Debug.LogWarning("[광장] 그림을 찾지 못했어요: Resources/" + Folder + name);
        }

        return sprite;
    }

    private float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);
}
