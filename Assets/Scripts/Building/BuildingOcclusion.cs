using System.Collections.Generic;
using UnityEngine;

// 건물 뒤에 있는 것을 알아낸다 (캐릭터와 이동 발자국을 건물 위에 반투명하게 보이게 할 때 쓴다)
//   '뒤에 있다' = 땅 위치가 건물 자리(격자 칸)의 앞쪽 줄보다 안쪽(위쪽)이고, 화면에서 건물 그림의 보이는 부분과 겹친다
//   건물 그림의 보이는 부분은 스프라이트 메시(Tight: 그림의 불투명한 부분을 감싼 다각형)로 판단한다
//   건물 목록은 잠깐씩만 다시 모은다 (매 프레임 찾지 않는다)
//   가림 마스크: 캐릭터가 어떤 건물 뒤에 있으면 그 건물 모양의 SpriteMask 를 켠다 (MaskBehind)
//     캐릭터는 마스크 밖만 그대로, 마스크 안(건물에 가려진 부분)은 반투명한 복사본으로 그린다 (BehindBuildingFade)
//     아무도 뒤에 없는 건물의 마스크는 꺼 둔다
//   건물이 아닌 것(필드의 나무·바위 등)도 AddOccluder 로 넣으면 똑같이 다룬다
public static class BuildingOcclusion
{
    private const float RefreshInterval = 0.5f;

    private class Entry
    {
        public Building building;
        public SpriteRenderer body;
        public float frontY; // 건물 자리의 앞쪽(아래쪽) 끝 y
        public SpriteMask mask;
        public int maskFrame = -10; // 마지막으로 마스크가 필요했던 프레임
    }

    private const float MaskAlphaCutoff = 0.2f;

    private static readonly List<Entry> entries = new List<Entry>();
    private static readonly Dictionary<Building, Entry> byBuilding = new Dictionary<Building, Entry>();
    private static readonly List<Entry> extras = new List<Entry>(); // 건물이 아닌 가리는 것 (FieldScenery)

    // 건물이 아닌 그림을 가리는 것으로 넣는다. frontY: 그 물건이 땅에 닿은 앞쪽 끝 y
    public static void AddOccluder(SpriteRenderer body, float frontY)
    {
        if (body == null)
            return;

        extras.Add(new Entry { body = body, frontY = frontY });
        nextRefresh = -1f;
    }

    public static void RemoveOccluder(SpriteRenderer body)
    {
        extras.RemoveAll(e => e.body == body || e.body == null);
        nextRefresh = -1f;
    }
    private static float nextRefresh = -1f;
    private static int refreshedFrame = -1;
    private static Grid grid;

    // 스프라이트 메시 (sprite.vertices 는 읽을 때마다 새 배열을 만들어서 한 번만 읽어 둔다)
    private class Mesh2D
    {
        public Vector2[] vertices;
        public ushort[] triangles;
    }

    private static readonly Dictionary<Sprite, Mesh2D> meshes = new Dictionary<Sprite, Mesh2D>();

    // ground: 땅에 닿은 위치(발밑), point: 화면에서 겹치는지 볼 점. ground 가 건물보다 뒤이고 point 가 건물 그림과 겹치면 true
    public static bool IsBehind(Vector2 ground, Vector2 point)
    {
        Refresh();

        foreach (Entry entry in entries)
        {
            if (!Valid(entry))
                continue;

            if (ground.y <= entry.frontY)
                continue;

            if (Covers(entry.body, point))
                return true;
        }

        return false;
    }

    // 캐릭터용: ground 가 뒤에 있고 points 중 하나라도 겹치는 건물마다 가림 마스크를 이번 프레임 켠다. 그런 건물이 있으면 true
    //   LateUpdate 에서 부른다 (그 프레임 그리기 전에 마스크가 켜져 있어야 한다)
    public static bool MaskBehind(Vector2 ground, IList<Vector2> points)
    {
        Refresh();
        bool any = false;

        foreach (Entry entry in entries)
        {
            if (!Valid(entry) || ground.y <= entry.frontY)
                continue;

            for (int i = 0; i < points.Count; i++)
            {
                if (!Covers(entry.body, points[i]))
                    continue;

                EnableMask(entry);
                any = true;
                break;
            }
        }

        return any;
    }

    private static bool Valid(Entry entry) =>
        entry.body != null && entry.body.enabled && entry.body.gameObject.activeInHierarchy;

    private static void EnableMask(Entry entry)
    {
        if (entry.mask == null)
        {
            GameObject go = new GameObject("OcclusionMask");
            go.transform.SetParent(entry.body.transform, false);
            entry.mask = go.AddComponent<SpriteMask>();
            entry.mask.alphaCutoff = MaskAlphaCutoff;
        }

        // 집 단계, 지붕 색이 바뀌면 그림도 바뀐다
        if (entry.mask.sprite != entry.body.sprite)
            entry.mask.sprite = entry.body.sprite;

        // 마스크에는 좌우·상하 뒤집기가 없어서 크기로 뒤집는다 (뒤집어 놓은 풍경)
        Vector3 flip = new Vector3(entry.body.flipX ? -1f : 1f, entry.body.flipY ? -1f : 1f, 1f);

        if (entry.mask.transform.localScale != flip)
            entry.mask.transform.localScale = flip;

        entry.maskFrame = Time.frameCount;
        entry.mask.enabled = true;
    }

    // 여러 점 중 하나라도 가려지면 true (캐릭터 몸의 여러 곳을 본다)
    public static bool IsBehind(Vector2 ground, IList<Vector2> points)
    {
        for (int i = 0; i < points.Count; i++)
        {
            if (IsBehind(ground, points[i]))
                return true;
        }

        return false;
    }

    private static void Refresh()
    {
        if (refreshedFrame == Time.frameCount)
            return;

        refreshedFrame = Time.frameCount;

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + RefreshInterval;
            entries.Clear();

            if (grid == null)
                grid = Object.FindFirstObjectByType<Grid>();

            foreach (Building building in Object.FindObjectsByType<Building>(FindObjectsSortMode.None))
            {
                if (building == null || !building.IsPlaced)
                    continue;

                SpriteRenderer body = building.GetComponent<SpriteRenderer>();

                if (body == null)
                    body = building.GetComponentInChildren<SpriteRenderer>();

                if (body == null)
                    continue;

                // 마스크를 다시 만들지 않도록 전에 만든 것을 그대로 쓴다
                if (!byBuilding.TryGetValue(building, out Entry entry))
                    byBuilding[building] = entry = new Entry { building = building };

                entry.body = body;
                entries.Add(entry);
            }

            // 사라진 건물은 잊는다
            List<Building> gone = null;

            foreach (Building building in byBuilding.Keys)
            {
                if (building == null)
                    (gone ??= new List<Building>()).Add(building);
            }

            if (gone != null)
            {
                foreach (Building building in gone)
                    byBuilding.Remove(building);
            }

            extras.RemoveAll(e => e.body == null);
            entries.AddRange(extras);
        }

        // 건물이 옮겨질 수 있으니 앞쪽 끝은 매번 다시 잰다. 지난 프레임에도 필요 없던 마스크는 끈다
        foreach (Entry entry in entries)
        {
            if (entry.body == null)
                continue;

            if (entry.mask != null && entry.mask.enabled && entry.maskFrame < Time.frameCount - 1)
                entry.mask.enabled = false;

            if (entry.building == null)
                continue; // 건물이 아닌 것은 넣을 때 준 앞쪽 끝을 그대로 쓴다

            entry.frontY = grid != null
                ? grid.CellToWorld(entry.building.OriginCell).y
                : entry.body.bounds.min.y;
        }
    }

    // 화면의 점이 그림의 보이는 부분(스프라이트 메시) 안에 있는지
    private static bool Covers(SpriteRenderer renderer, Vector2 point)
    {
        Sprite sprite = renderer.sprite;

        if (sprite == null || !renderer.bounds.Contains(new Vector3(point.x, point.y, renderer.bounds.center.z)))
            return false;

        Vector2 local = renderer.transform.InverseTransformPoint(point);

        if (renderer.flipX) local.x = -local.x;
        if (renderer.flipY) local.y = -local.y;

        if (!meshes.TryGetValue(sprite, out Mesh2D mesh))
        {
            mesh = new Mesh2D { vertices = sprite.vertices, triangles = sprite.triangles };
            meshes[sprite] = mesh;
        }

        Vector2[] vertices = mesh.vertices;
        ushort[] triangles = mesh.triangles;

        for (int i = 0; i + 2 < triangles.Length; i += 3)
        {
            if (InTriangle(local, vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]]))
                return true;
        }

        return false;
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b);
        float d2 = Cross(p, b, c);
        float d3 = Cross(p, c, a);
        bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
        bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(negative && positive);
    }

    private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
}
