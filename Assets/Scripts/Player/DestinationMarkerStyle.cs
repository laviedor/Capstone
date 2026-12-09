using UnityEngine;

// 목적지 표시를 발자국과 어울리는 모양으로 바꾼다: 땅에 놓인 납작한 원형 표시(갈색 테두리 · 크림 고리 · 가운데 점)가
//   살짝 커졌다 작아지며 숨 쉬듯 움직인다.
//   MousePathfinding 이 목적지 표시(DestinationMarker 프리팹)를 만들 때 Apply 로 붙인다
//   그림: Resources/PathMarks/destination.png
public class DestinationMarkerStyle : MonoBehaviour
{
    private const string SpritePath = "PathMarks/destination";
    private const int SortingOrder = -4;     // 발자국과 같은 높이 (바닥 위, 캐릭터·건물 아래)
    private const float PulseScale = 0.1f;   // 커지는 정도
    private const float PulseSpeed = 4f;     // 숨 쉬는 빠르기
    private const float PopSeconds = 0.12f;  // 처음 나타날 때 톡 튀어나오는 시간

    private const float DismissSeconds = 0.15f; // 도착하면 작아지며 사라지는 시간

    private static Sprite cached;
    private float shownAt;
    private Vector3 lastPosition;
    private float dismissedAt = -1f;
    private float dismissFromScale = 1f;
    private SpriteRenderer marker;

    // 목적지 표시를 치운다: 작아지며 사라진 뒤 지워진다 (이 스크립트가 없으면 바로 지운다)
    public static void Dismiss(GameObject marker)
    {
        if (marker == null)
            return;

        DestinationMarkerStyle style = marker.GetComponent<DestinationMarkerStyle>();

        if (style == null || !marker.activeInHierarchy)
        {
            Destroy(marker);
            return;
        }

        style.dismissedAt = Time.time;
        style.dismissFromScale = marker.transform.localScale.x;
    }

    public static void Apply(GameObject marker)
    {
        if (marker == null)
            return;

        if (cached == null)
            cached = Resources.Load<Sprite>(SpritePath);

        SpriteRenderer sr = marker.GetComponentInChildren<SpriteRenderer>();

        if (sr != null && cached != null)
        {
            sr.sprite = cached;
            sr.color = Color.white;
            sr.sortingOrder = SortingOrder;
        }

        if (marker.GetComponent<DestinationMarkerStyle>() == null)
            marker.AddComponent<DestinationMarkerStyle>();
    }

    private void OnEnable()
    {
        marker = GetComponentInChildren<SpriteRenderer>();
        shownAt = Time.time;
        lastPosition = transform.position;
    }

    private void Update()
    {
        if (dismissedAt >= 0f)
        {
            float t = (Time.time - dismissedAt) / DismissSeconds;

            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            transform.localScale = Vector3.one * dismissFromScale * (1f - t);
            return;
        }

        // 다른 곳을 목적지로 고르면(같은 표시를 옮김) 다시 톡 튀어나온다
        if ((transform.position - lastPosition).sqrMagnitude > 0.0001f)
        {
            shownAt = Time.time;
            lastPosition = transform.position;
        }

        float age = Time.time - shownAt;
        float pop = Mathf.Clamp01(age / PopSeconds);
        float pulse = 1f + Mathf.Sin(age * PulseSpeed) * PulseScale * 0.5f + PulseScale * 0.5f;
        transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, pop) * pulse;

        // 건물 뒤의 목적지는 발자국처럼 건물 위에 반투명하게
        if (marker != null)
        {
            bool behind = BuildingOcclusion.IsBehind(transform.position, transform.position);
            marker.sortingOrder = behind ? FootprintTrail.BehindSortingOrder : SortingOrder;
            marker.color = new Color(1f, 1f, 1f, behind ? FootprintTrail.BehindAlpha : 1f);
        }
    }
}
