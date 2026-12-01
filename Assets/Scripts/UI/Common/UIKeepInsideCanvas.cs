using UnityEngine;

// 위쪽에 붙어 아래로 열리는 창(광장 채팅, 친구 창)이 캔버스(화면) 아래 끝을 넘지 않게 높이를 줄인다.
//   UI 를 키우면(UIScale) 낮은 창에서는 원래 높이가 다 들어가지 않으므로 남는 만큼만 쓴다. 공간이 넉넉하면 원래 높이로 둔다
//   창 안쪽은 창 크기에 맞춰 늘어나는 배치라 높이만 바꾸면 된다. UIScale 이 붙인다
public class UIKeepInsideCanvas : MonoBehaviour
{
    private const float BottomMargin = 12f;
    private const float MinHeight = 120f;

    private RectTransform rect;
    private RectTransform canvasRect;
    private float baseHeight;

    private void Awake()
    {
        rect = (RectTransform)transform;
        baseHeight = rect.sizeDelta.y;
        Canvas canvas = GetComponentInParent<Canvas>(true);
        canvasRect = canvas != null ? (RectTransform)canvas.rootCanvas.transform : null;
    }

    private void OnEnable() => Fit();

    private void LateUpdate() => Fit();

    private void Fit()
    {
        if (rect == null || canvasRect == null)
            return;

        // 위쪽 기준(앵커 y = 1, 기준점 위쪽)으로 놓인 창만
        if (!Mathf.Approximately(rect.anchorMin.y, 1f) || !Mathf.Approximately(rect.anchorMax.y, 1f))
            return;

        // 창 위쪽 끝이 캔버스 위에서 내려온 거리 (기준점이 위쪽이 아니어도 맞게)
        float fromTop = -rect.anchoredPosition.y - rect.sizeDelta.y * (1f - rect.pivot.y);
        float available = canvasRect.rect.height - fromTop - BottomMargin;
        float height = Mathf.Max(MinHeight, Mathf.Min(baseHeight, available));

        if (Mathf.Approximately(rect.sizeDelta.y, height))
            return;

        // 높이를 바꿔도 위쪽 끝은 그대로 두도록 기준점 위치를 함께 옮긴다
        float delta = height - rect.sizeDelta.y;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        rect.anchoredPosition += new Vector2(0f, -delta * (1f - rect.pivot.y));
    }
}
