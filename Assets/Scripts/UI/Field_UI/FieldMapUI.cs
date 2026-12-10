using UnityEngine;

// 필드 탭 지도에서 현재 위치에 맞게 "여기" 표시를 켜고 끈다.
public class FieldMapUI : MonoBehaviour
{
    [Header("현재 위치 표시")]
    [SerializeField] private GameObject villageHereBadge;

    // 예전에 지도제작 건물이 없으면 지도를 흐리게 잠그던 곳. 이제 탐색은 언제나 할 수 있어서 늘 켜 둔다
    [SerializeField] private CanvasGroup mapCanvasGroup;

    private void OnEnable()
    {
        RefreshMapUI();
    }

    public void RefreshMapUI()
    {
        FieldSceneManager manager = FieldSceneManager.Instance;
        bool inField = manager != null && manager.IsInField;

        if (villageHereBadge != null)
            villageHereBadge.SetActive(!inField);

        if (mapCanvasGroup != null)
        {
            mapCanvasGroup.alpha = 1f;
            mapCanvasGroup.interactable = true;
            mapCanvasGroup.blocksRaycasts = true;
        }
    }
}
