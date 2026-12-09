using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 탐색 필드(숲, ResourceField 씬)의 풍경: 숲속 빈터처럼 꾸민다
//   뒤쪽(위)  : 참나무·전나무가 두 줄로 빽빽한 숲 벽
//   앞쪽(아래): 덤불과 고사리가 화면 아래 끝을 따라 늘어선다
//   빈터 안   : 나무 몇 그루, 연못, 이끼 낀 바위, 그루터기, 쓰러진 통나무, 덤불, 작은 돌, 버섯, 고사리, 꽃 무더기
//   살아 있는 것: 나비가 날아다니고, 숲 벽에서 가끔 나뭇잎이 떨어진다
//   필드 씬이 열릴 때마다 스스로 만들고(씬에 따로 놓지 않아도 됨), 씬이 닫히면 함께 사라진다
//   자리는 정해진 씨앗(Seed)으로 고르므로 들어갈 때마다 같은 모습이다. 자원(나무·돌·금) 자리 주변은 비워 둔다
//   나무·연못·바위·그루터기·통나무·덤불이 있는 칸은 지나갈 수 없다 (MousePathfinding 이 Blocks 로 묻는다)
//   나무·덤불·바위 뒤로 가면 가려진 부분만 반투명하게 보인다 (BuildingOcclusion.AddOccluder)
//   그림: Resources/Field/*.png (1칸 = 0.02 유닛, 캐릭터와 같은 도트 크기)
public class FieldScenery : MonoBehaviour
{
    public const string FieldSceneName = "ResourceField";

    private const int Seed = 20261210;
    private const string Folder = "Field/";
    private const int StandingOrder = 1;    // 서 있는 것 (캐릭터 10 아래, 같은 순서끼리는 z 로 위아래 줄을 정한다)
    private const int GroundOrder = -6;     // 땅에 붙은 꽃 (바닥 -10 위, 발자국 -4 아래)
    private const int PondOrder = -7;
    private const int FlyingOrder = 15;     // 나비, 떨어지는 잎 (캐릭터 위)

    private static readonly List<Rect> blocked = new List<Rect>();

    // 이 월드 위치(칸 가운데)가 풍경에 막혀 있는지
    public static bool Blocks(Vector2 world)
    {
        for (int i = 0; i < blocked.Count; i++)
        {
            if (blocked[i].Contains(world))
                return true;
        }

        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != FieldSceneName)
            return;

        GameObject root = new GameObject("FieldScenery");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<FieldScenery>().scene = scene;
    }

    private Scene scene;
    private System.Random rng;
    private Bounds area;
    private readonly List<Vector2> spawns = new List<Vector2>();
    private readonly List<KeyValuePair<Vector2, float>> placed = new List<KeyValuePair<Vector2, float>>();
    private readonly List<SpriteRenderer> occluders = new List<SpriteRenderer>();
    private readonly List<Vector2> canopies = new List<Vector2>(); // 잎이 떨어질 자리 (숲 벽 나무 위)
    private readonly List<Vector2> bases = new List<Vector2>();    // 빈터 안의 서 있는 것 자리 (발치에 풀을 심는다)
    private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    private void Start()
    {
        rng = new System.Random(Seed);
        FindArea();
        Build();
        CreateLife();

        // 들어오자마자 서 있는 칸이 막혔으면 가까운 빈칸으로
        MousePathfinding pathfinding = FindFirstObjectByType<MousePathfinding>();

        if (pathfinding != null)
            pathfinding.EnsurePlayerOnWalkableCell();
    }

    private void OnDestroy()
    {
        blocked.Clear();

        foreach (SpriteRenderer occluder in occluders)
            BuildingOcclusion.RemoveOccluder(occluder);
    }

    // 필드 범위(MapBounds)와 자원 자리
    private void FindArea()
    {
        area = new Bounds(Vector3.zero, new Vector3(70f, 10f, 1f));

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            MapBounds bounds = root.GetComponentInChildren<MapBounds>(true);

            if (bounds != null)
                area = bounds.Bounds;

            foreach (ResourceSpawnPoint point in root.GetComponentsInChildren<ResourceSpawnPoint>(true))
                spawns.Add(point.transform.position);
        }
    }

    // ----- 꾸미기 -----

    private void Build()
    {
        float minX = area.min.x, maxX = area.max.x, minY = area.min.y, maxY = area.max.y;

        // 1) 뒤쪽 숲 벽: 뒷줄은 촘촘히, 앞줄은 띄엄띄엄 (뒷줄 사이로 들어가면 나무 뒤에 서게 된다)
        for (float x = minX - 0.6f; x < maxX + 0.6f; x += Range(0.85f, 1.3f))
        {
            Vector2 p = new Vector2(x + Range(-0.15f, 0.15f), maxY - 0.95f + Range(-0.1f, 0.15f));

            if (NearSpawn(p, 1.4f))
                continue;

            Tree(p, true);
        }

        for (float x = minX + Range(0f, 1f); x < maxX; x += Range(1.5f, 2.6f))
        {
            Vector2 p = new Vector2(x, maxY - 1.75f + Range(-0.15f, 0.15f));

            if (NearSpawn(p, 1.8f))
                continue;

            Tree(p, true);
        }

        // 2) 앞쪽 덤불 줄 (화면 아래 끝에 반쯤 걸친다)
        for (float x = minX - 0.3f; x < maxX + 0.3f; x += Range(0.55f, 0.95f))
        {
            Vector2 p = new Vector2(x, minY + Range(-0.05f, 0.12f));

            if (NearSpawn(p, 1.0f))
                continue;

            if (rng.NextDouble() < 0.25)
                Small(Pick("fern_a", "fern_b"), p + new Vector2(0f, 0.15f));
            else
                Standing(Pick("bush_a", "bush_b", "bush_berry", "bush_a"), p, 0.3f, new Vector2(0.6f, 0.5f), 0.1f);
        }

        // 3) 빈터 안
        float zoneMin = minY + 0.9f, zoneMax = maxY - 2.4f;
        float width = maxX - minX;

        int trees = Mathf.Max(4, Mathf.RoundToInt(width / 6f));

        for (int i = 0; i < trees; i++)
        {
            float cx = minX + (i + 0.5f) * width / trees;
            TryPlace(() => new Vector2(cx + Range(-2.5f, 2.5f), Range(zoneMin + 0.6f, zoneMax)), 1.3f, 2.2f,
                p => Tree(p, false));
        }

        for (int i = 0; i < 2; i++)
        {
            float cx = minX + width * (i == 0 ? 0.3f : 0.72f);
            TryPlace(() => new Vector2(cx + Range(-4f, 4f), Range(zoneMin + 0.4f, zoneMax - 0.4f)), 1.8f, 2.8f, Pond);
        }

        Scatter(6, 0.7f, 1.6f, zoneMin, zoneMax, p => Standing("rock_big", p, 0.6f, new Vector2(0.6f, 0.5f), 0.2f));
        Scatter(5, 0.6f, 1.6f, zoneMin, zoneMax, p => Standing("stump", p, 0.5f, new Vector2(0.5f, 0.5f), 0.15f));
        Scatter(4, 0.9f, 1.8f, zoneMin, zoneMax, p => Standing("log", p, 0.8f, new Vector2(0.9f, 0.5f), 0.2f));
        Scatter(14, 0.6f, 1.5f, zoneMin, zoneMax, p =>
            Standing(Pick("bush_a", "bush_b", "bush_berry"), p, 0.55f, new Vector2(0.6f, 0.5f), 0.15f));

        // 서 있는 것들의 발치에 풀·고사리·버섯을 모아 심는다 (자연스럽게 무리 지어 보이게)
        foreach (Vector2 b in bases.ToArray())
        {
            int n = rng.Next(1, 4);

            for (int i = 0; i < n; i++)
            {
                Vector2 p = b + new Vector2(Range(-0.7f, 0.7f), Range(-0.35f, -0.1f));

                if (!NearSpawn(p, 0.9f) && p.y > minY + 0.3f)
                    Small(Pick("grass_tall_a", "grass_tall_b", "fern_a", "fern_b", "mushrooms", "grass_tall_a"), p);
            }
        }

        // 작은 것들 (지나갈 수 있다)
        Scatter(12, 0.3f, 0.9f, minY + 0.5f, maxY - 2f, p => Small("rock_small", p));
        Scatter(10, 0.3f, 0.9f, minY + 0.5f, maxY - 2f, p => Small("mushrooms", p));
        Scatter(40, 0.3f, 0.8f, minY + 0.4f, maxY - 1.9f, p => Small(Pick("grass_tall_a", "grass_tall_b", "fern_a", "fern_b"), p));

        // 꽃은 무리로: 가운데 하나 + 둘레에 몇 개
        Scatter(16, 0.6f, 1.0f, minY + 0.5f, maxY - 2.1f, p =>
        {
            string kind = Pick("flowers_white", "flowers_yellow", "flowers_pink", "flowers_blue");
            Flat(kind, p, GroundOrder);

            for (int i = rng.Next(2, 5); i > 0; i--)
            {
                Vector2 q = p + new Vector2(Range(-1.1f, 1.1f), Range(-0.45f, 0.45f));

                if (!NearSpawn(q, 0.9f))
                    Flat(rng.NextDouble() < 0.7 ? kind : Pick("flowers_white", "flowers_yellow", "flowers_pink", "flowers_blue"), q, GroundOrder);
            }
        });
    }

    // 나무 (숲 벽이면 잎이 떨어질 자리도 기억한다)
    private void Tree(Vector2 p, bool wall)
    {
        string name = Pick("tree_oak_a", "tree_oak_b", "tree_pine_a", "tree_pine_b", "tree_oak_a");
        SpriteRenderer sr = Standing(name, p, wall ? 0.5f : 0.9f, new Vector2(0.5f, 0.5f), 0.15f);

        if (wall && sr != null)
        {
            canopies.Add(p + new Vector2(0f, 1.2f));
            bases.Remove(p);
        }
    }

    private void Pond(Vector2 p)
    {
        Flat("pond", p, PondOrder);
        Remember(p, 1.6f);
        blocked.Add(new Rect(p.x - 1.05f, p.y - 0.45f, 2.1f, 0.9f));
    }

    // 서 있는 것: 칸을 막고, 뒤에 서면 가려진 부분이 반투명해진다
    private SpriteRenderer Standing(string name, Vector2 p, float radius, Vector2 block, float blockUp)
    {
        SpriteRenderer sr = Create(name, p, StandingOrder, true);

        if (sr == null)
            return null;

        Remember(p, radius);
        bases.Add(p);
        blocked.Add(new Rect(p.x - block.x / 2f, p.y - block.y / 2f + blockUp, block.x, block.y));
        BuildingOcclusion.AddOccluder(sr, p.y);
        occluders.Add(sr);
        return sr;
    }

    // 작은 것: 서 있지만 지나갈 수 있다
    private void Small(string name, Vector2 p)
    {
        if (Create(name, p, StandingOrder, true) != null)
            Remember(p, 0.2f);
    }

    private void Flat(string name, Vector2 p, int order)
    {
        if (Create(name, p, order, order != PondOrder) != null && order != PondOrder)
            Remember(p, 0.25f);
    }

    private SpriteRenderer Create(string name, Vector2 p, int order, bool mayFlip)
    {
        Sprite sprite = SpriteOf(name);

        if (sprite == null)
            return null;

        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        // 같은 정렬 순서끼리는 화면 위쪽(뒤)에 있는 것이 먼저 그려지도록 z 를 둔다
        go.transform.position = new Vector3(p.x, p.y, order == StandingOrder ? p.y * 0.001f : 0f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.flipX = mayFlip && rng.NextDouble() < 0.5;
        return sr;
    }

    // ----- 자리 고르기 -----

    private void Scatter(int count, float radius, float spawnGap, float minY, float maxY, System.Action<Vector2> make)
    {
        for (int i = 0; i < count; i++)
            TryPlace(() => new Vector2(Range(area.min.x + 0.5f, area.max.x - 0.5f), Range(minY, maxY)), radius, spawnGap, make);
    }

    private void TryPlace(System.Func<Vector2> candidate, float radius, float spawnGap, System.Action<Vector2> make)
    {
        for (int attempt = 0; attempt < 25; attempt++)
        {
            Vector2 p = candidate();

            if (NearSpawn(p, spawnGap) || !Free(p, radius))
                continue;

            make(p);
            return;
        }
    }

    private bool Free(Vector2 p, float radius)
    {
        foreach (KeyValuePair<Vector2, float> other in placed)
        {
            if ((other.Key - p).sqrMagnitude < (other.Value + radius) * (other.Value + radius))
                return false;
        }

        return true;
    }

    private bool NearSpawn(Vector2 p, float gap)
    {
        foreach (Vector2 spawn in spawns)
        {
            if ((spawn - p).sqrMagnitude < gap * gap)
                return true;
        }

        return false;
    }

    private void Remember(Vector2 p, float radius) => placed.Add(new KeyValuePair<Vector2, float>(p, radius));

    private float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

    private string Pick(params string[] names) => names[rng.Next(names.Length)];

    private Sprite SpriteOf(string name)
    {
        if (!sprites.TryGetValue(name, out Sprite sprite))
        {
            sprite = Resources.Load<Sprite>(Folder + name);
            sprites[name] = sprite;

            if (sprite == null)
                Debug.LogWarning("[필드 풍경] 그림을 찾지 못했어요: Resources/" + Folder + name);
        }

        return sprite;
    }

    // ----- 나비, 떨어지는 잎 -----

    private class Butterfly
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public Vector2 position;
        public Vector2 target;
        public float speed;
        public float phase;
    }

    private class Leaf
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector2 start;
        public float age = -1f; // 0 보다 작으면 쉬는 중
        public float life;
        public float sway;
    }

    private readonly List<Butterfly> butterflies = new List<Butterfly>();
    private readonly List<Leaf> leaves = new List<Leaf>();
    private float nextLeaf;

    private void CreateLife()
    {
        string[] colors = { "butterfly_white", "butterfly_yellow", "butterfly_blue" };
        int count = Mathf.Max(4, Mathf.RoundToInt((area.max.x - area.min.x) / 10f));

        for (int i = 0; i < count; i++)
        {
            string color = colors[i % colors.Length];
            Sprite a = SpriteOf(color + "_0");
            Sprite b = SpriteOf(color + "_1");

            if (a == null || b == null)
                continue;

            GameObject go = new GameObject("Butterfly");
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = a;
            sr.sortingOrder = FlyingOrder;

            Butterfly fly = new Butterfly
            {
                transform = go.transform,
                renderer = sr,
                frames = new[] { a, b },
                position = RandomMeadowPoint(),
                speed = Range(0.5f, 0.9f),
                phase = Range(0f, 10f),
            };
            fly.target = RandomMeadowPoint();
            butterflies.Add(fly);
        }

        Sprite[] leafSprites = { SpriteOf("leaf_green"), SpriteOf("leaf_yellow") };

        for (int i = 0; i < 8; i++)
        {
            Sprite sprite = leafSprites[i % 2];

            if (sprite == null)
                continue;

            GameObject go = new GameObject("Leaf");
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = FlyingOrder;
            sr.enabled = false;
            leaves.Add(new Leaf { transform = go.transform, renderer = sr });
        }

        nextLeaf = Time.time + 1f;
    }

    private Vector2 RandomMeadowPoint() =>
        new Vector2(Range(area.min.x + 1f, area.max.x - 1f), Range(area.min.y + 0.8f, area.max.y - 1.6f));

    private void Update()
    {
        float dt = Time.deltaTime;
        float now = Time.time;

        // 나비: 목적지로 느릿느릿, 위아래로 살랑이며 날갯짓한다. 가까이 가면 근처에 새 목적지
        foreach (Butterfly fly in butterflies)
        {
            Vector2 to = fly.target - fly.position;

            if (to.magnitude < 0.2f)
            {
                Vector2 next = fly.position + new Vector2(Range(-4f, 4f), Range(-1.5f, 1.5f));
                next.x = Mathf.Clamp(next.x, area.min.x + 1f, area.max.x - 1f);
                next.y = Mathf.Clamp(next.y, area.min.y + 0.8f, area.max.y - 1.6f);
                fly.target = next;
            }
            else
            {
                fly.position += to.normalized * fly.speed * dt;
            }

            float t = now * 3f + fly.phase;
            Vector2 wobble = new Vector2(Mathf.Sin(t * 0.7f) * 0.15f, Mathf.Sin(t * 1.9f) * 0.12f);
            fly.transform.position = new Vector3(fly.position.x + wobble.x, fly.position.y + wobble.y + 0.5f, 0f);
            fly.renderer.sprite = fly.frames[(int)((now + fly.phase) * 7f) % 2];
            fly.renderer.flipX = to.x < 0f;
        }

        // 떨어지는 잎: 숲 벽 나무에서 가끔 하나씩, 흔들리며 내려와 사라진다
        if (canopies.Count > 0 && now >= nextLeaf)
        {
            nextLeaf = now + Range(0.8f, 2.2f);

            foreach (Leaf leaf in leaves)
            {
                if (leaf.age >= 0f)
                    continue;

                Vector2 canopy = canopies[rng.Next(canopies.Count)];
                leaf.start = canopy + new Vector2(Range(-0.4f, 0.4f), Range(-0.2f, 0.3f));
                leaf.age = 0f;
                leaf.life = Range(2.2f, 3.4f);
                leaf.sway = Range(0f, 6f);
                leaf.renderer.enabled = true;
                break;
            }
        }

        foreach (Leaf leaf in leaves)
        {
            if (leaf.age < 0f)
                continue;

            leaf.age += dt;
            float k = leaf.age / leaf.life;

            if (k >= 1f)
            {
                leaf.age = -1f;
                leaf.renderer.enabled = false;
                continue;
            }

            float x = leaf.start.x + Mathf.Sin(leaf.age * 2.6f + leaf.sway) * 0.25f + leaf.age * 0.15f;
            float y = leaf.start.y - leaf.age * 0.55f;
            leaf.transform.position = new Vector3(x, y, 0f);
            leaf.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(leaf.age * 2.6f + leaf.sway) * 35f);
            leaf.renderer.color = new Color(1f, 1f, 1f, k < 0.75f ? 1f : 1f - (k - 0.75f) / 0.25f);
        }
    }
}
