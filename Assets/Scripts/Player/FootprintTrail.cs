using System.Collections.Generic;
using UnityEngine;

// 이동 경로를 선 대신 발자국으로 보여 준다.
//   MousePathfinding 은 지금처럼 경로를 LineRenderer 의 점들(플레이어 위치 → 남은 꼭짓점들)로 갱신하고,
//   이 스크립트는 그 선을 숨긴 채 같은 점들을 따라 발자국을 찍는다. 걸어가면 지나온 만큼 발자국이 사라진다
//   발자국은 목적지에서부터 거꾸로 일정 간격으로 놓는다: 플레이어가 움직여도 남은 발자국은 제자리에 그대로 있다
//   왼발·오른발을 번갈아 길 양옆으로 살짝 비키고, 진행 방향을 향해 돌린다. 목적지에 가까울수록 옅어진다
//   건물 뒤에 찍힌 발자국은 건물 위에 반투명하게 그린다 (캐릭터와 같은 방식, BuildingOcclusion)
//   그림: Resources/PathMarks/footprint.png (크림색 발자국 + 갈색 테두리, 위쪽이 발끝)
[DefaultExecutionOrder(100)] // MousePathfinding 이 선을 갱신한 다음에 그린다
public class FootprintTrail : MonoBehaviour
{
    private const string SpritePath = "PathMarks/footprint";

    private const float Spacing = 0.42f;      // 발자국 사이 간격 (유닛)
    private const float SideOffset = 0.09f;   // 길 가운데에서 왼발·오른발이 비켜나는 거리
    private const float EndGap = 0.32f;       // 목적지 표시와 마지막 발자국 사이 간격
    private const float MinAhead = 0.2f;      // 플레이어 발밑 바로 앞은 비워 둔다 (캐릭터와 겹치지 않게)
    private const float FarAlpha = 0.55f;     // 가장 먼 발자국의 투명도
    private const int SortingOrder = -4;      // 바닥(잔디·흙·격자선) 위, 캐릭터·건물 아래
    public const int BehindSortingOrder = 9;  // 건물 뒤의 발자국: 건물 위, 캐릭터(10) 아래
    public const float BehindAlpha = 0.45f;   // 건물 뒤의 발자국 투명도 (원래 투명도에 곱한다)

    private LineRenderer line;
    private Sprite sprite;
    private Vector3[] points = new Vector3[64];
    private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
    private Transform holder;

    // 경로 선(LineRenderer)을 숨기고 그 자리에 발자국을 찍게 한다
    public static void Attach(LineRenderer line)
    {
        if (line == null)
            return;

        FootprintTrail trail = line.GetComponent<FootprintTrail>();

        if (trail == null)
            trail = line.gameObject.AddComponent<FootprintTrail>();

        trail.line = line;
        line.enabled = false; // 점들은 그대로 갱신되지만 화면에는 그리지 않는다
    }

    private void Awake()
    {
        sprite = Resources.Load<Sprite>(SpritePath);

        if (sprite == null)
            Debug.LogWarning("[발자국] 그림을 찾지 못했어요: Resources/" + SpritePath);

        holder = new GameObject("Footprints").transform;
        holder.hideFlags = HideFlags.HideInHierarchy;
    }

    private void OnDestroy()
    {
        if (holder != null)
            Destroy(holder.gameObject);
    }

    private void OnDisable()
    {
        HideFrom(0);
    }

    private void LateUpdate()
    {
        int used = 0;

        if (line != null && sprite != null && line.positionCount >= 2)
        {
            int count = line.positionCount;

            if (points.Length < count)
                points = new Vector3[count * 2];

            line.GetPositions(points);

            float total = 0f;

            for (int i = 0; i + 1 < count; i++)
                total += Vector2.Distance(points[i], points[i + 1]);

            // 목적지에서부터 거꾸로: k 번째 발자국은 목적지에서 EndGap + k * Spacing 떨어진 곳
            for (int k = 0; ; k++)
            {
                float fromPlayer = total - (EndGap + k * Spacing);

                if (fromPlayer < MinAhead)
                    break;

                PointAt(count, fromPlayer, out Vector2 position, out Vector2 direction);

                float side = k % 2 == 0 ? SideOffset : -SideOffset; // 목적지 기준이라 걸어도 왼발·오른발이 바뀌지 않는다
                Vector2 perpendicular = new Vector2(-direction.y, direction.x);
                Vector2 at = position + perpendicular * side;
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
                float alpha = Mathf.Lerp(1f, FarAlpha, Mathf.Clamp01(fromPlayer / Mathf.Max(total, 0.01f)));

                bool behind = BuildingOcclusion.IsBehind(at, at);

                SpriteRenderer print = Get(used++);
                print.transform.SetPositionAndRotation(new Vector3(at.x, at.y, points[0].z), Quaternion.Euler(0f, 0f, angle));
                print.sortingOrder = behind ? BehindSortingOrder : SortingOrder;
                print.color = new Color(1f, 1f, 1f, behind ? alpha * BehindAlpha : alpha);
                print.enabled = true;
            }
        }

        HideFrom(used);
    }

    // 플레이어 위치(첫 점)에서 경로를 따라 distance 만큼 간 곳과 그 구간의 방향
    private void PointAt(int count, float distance, out Vector2 position, out Vector2 direction)
    {
        for (int i = 0; i + 1 < count; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[i + 1];
            float length = Vector2.Distance(a, b);

            if (length <= 0.0001f)
                continue;

            if (distance <= length || i + 2 == count)
            {
                direction = (b - a) / length;
                position = a + direction * Mathf.Min(distance, length);
                return;
            }

            distance -= length;
        }

        position = points[count - 1];
        direction = Vector2.up;
    }

    private SpriteRenderer Get(int index)
    {
        while (pool.Count <= index)
        {
            GameObject go = new GameObject("Footprint");
            go.transform.SetParent(holder, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = SortingOrder;
            sr.enabled = false;
            pool.Add(sr);
        }

        return pool[index];
    }

    private void HideFrom(int index)
    {
        for (int i = index; i < pool.Count; i++)
        {
            if (pool[i] != null && pool[i].enabled)
                pool[i].enabled = false;
        }
    }
}
