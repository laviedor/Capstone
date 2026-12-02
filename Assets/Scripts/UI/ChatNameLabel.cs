using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 광장 채팅의 한 줄에서 말한 사람의 이름 (ChatUI 가 다른 사람의 이름에 붙인다)
//   우클릭하면 그 사람에 대한 메뉴(PlayerContextMenu)가 마우스 옆에 뜬다: 친구 추가, 친구라면 1:1 채팅 / 마을 방문 / 친구 삭제
//   마우스를 올리면 밝아져서 누를 수 있다는 것을 알려 준다
public class ChatNameLabel : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private string playerName;
    private Text label;
    private Color normalColor;

    public void Init(string name, Text text)
    {
        playerName = name;
        label = text;
        normalColor = text.color;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right) return;

        // 채팅으로는 이름만 알 수 있다 (유저 id 는 0): 메뉴가 친구 목록에서 닉네임으로 찾는다
        PlayerContextMenu.Show(playerName, 0, eventData.position);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (label != null) label.color = Color.white;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (label != null) label.color = normalColor;
    }
}
