using UnityEngine;

public class FieldMapUI : MonoBehaviour
{
    [Header("현재 위치 표시")]
    [SerializeField] private GameObject villageHereBadge;

    [Header("탐색 잠금 설정")]
    [SerializeField] private CanvasGroup mapCanvasGroup;

    [SerializeField, Range(0f, 1f)]
    private float lockedAlpha = 0.4f;

    private void OnEnable()
    {
        RefreshMapUI();
    }

    public void RefreshMapUI()
    {
        FieldSceneManager manager = FieldSceneManager.Instance;

        bool inField =
            manager != null && manager.IsInField;

        // 기존 현재 위치 표시 기능 유지
        if (villageHereBadge != null)
        {
            villageHereBadge.SetActive(!inField);
        }

        // 필드에서는 마을 복귀를 위해 잠금 해제
        bool unlocked =
            inField || ExplorationUnlock.IsUnlocked;

        if (mapCanvasGroup != null)
        {
            // 지도 투명도 변경
            mapCanvasGroup.alpha =
                unlocked ? 1f : lockedAlpha;

            // 잠금 상태에서는 지도 조작 불가능
            mapCanvasGroup.interactable = unlocked;
            mapCanvasGroup.blocksRaycasts = unlocked;
        }
    }
}