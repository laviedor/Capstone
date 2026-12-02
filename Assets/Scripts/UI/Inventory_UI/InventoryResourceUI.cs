using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 플레이어가 보유한 나무·돌·골드 수량을 인벤토리 텍스트에 표시한다.
public class InventoryResourceUI : MonoBehaviour
{
    // 자원 보유량을 조회할 플레이어 자원 관리 컴포넌트
    [Header("Player Resources")]
    [SerializeField] private PlayerResources playerResources;

    // 자원 종류별 표시용 TextMeshPro 텍스트
    [Header("Resource Texts")]
    [SerializeField] private TMP_Text woodText;
    [SerializeField] private TMP_Text stoneText;
    [SerializeField] private TMP_Text goldText;

    // true면 "나무: 12" 대신 숫자만 표시한다 (아이콘 옆에 숫자를 두는 디자인용)
    [SerializeField] private bool numbersOnly;

    // 매 프레임 최신 자원 보유량을 UI에 반영한다.
    private void Update()
    {
        // 자원 관리 컴포넌트가 연결되지 않았으면 갱신을 중단한다.
        if (playerResources == null)
            return;

        // 나무 보유량 표시
        woodText.text = (numbersOnly ? "" : "나무: ") +
            playerResources.GetAmount(ResourceType.Wood);

        // 돌 보유량 표시
        stoneText.text = (numbersOnly ? "" : "돌: ") +
            playerResources.GetAmount(ResourceType.Stone);

        // 골드 보유량 표시
        goldText.text = (numbersOnly ? "" : "골드: ") +
            playerResources.GetAmount(ResourceType.Gold);
    }

    // 그 자원의 그림: 자원 칸에서 숫자 옆에 놓인 아이콘. 다른 곳(건물 위의 수확 표시 등)에서 같은 그림을 쓸 때 부른다 (ResourceIcons). 없으면 null
    public Sprite GetIcon(ResourceType type)
    {
        TMP_Text text = type == ResourceType.Wood ? woodText
            : type == ResourceType.Stone ? stoneText
            : type == ResourceType.Gold ? goldText
            : null;

        if (text == null || text.transform.parent == null)
            return null;

        // 숫자와 같은 칸 안에 있는 그림 (칸의 바탕 그림은 뺀다)
        Transform pill = text.transform.parent;

        foreach (Image image in pill.GetComponentsInChildren<Image>(true))
        {
            if (image.transform != pill && image.sprite != null)
                return image.sprite;
        }

        return null;
    }
}
