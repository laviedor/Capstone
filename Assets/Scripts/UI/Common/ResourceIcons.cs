using System.Collections.Generic;
using UnityEngine;

// 자원(나무, 돌, 골드)의 그림. 인벤토리 창의 자원 칸(InventoryResourceUI)에 놓인 아이콘과 같은 그림을 다른 곳에서도 쓰게 해 준다
//   (예: 건물 위의 수확 표시). 씬에 자원 칸이 없으면 골드만 CozyUI 의 동전 그림으로 대신하고, 나머지는 null 을 돌려준다
//   (부르는 쪽이 그림 대신 자원 이름을 글자로 보여 준다)
public static class ResourceIcons
{
    private static readonly Dictionary<ResourceType, Sprite> cache = new Dictionary<ResourceType, Sprite>();
    private static InventoryResourceUI source;

    public static Sprite Get(ResourceType type)
    {
        if (cache.TryGetValue(type, out Sprite cached) && cached != null)
            return cached;

        if (source == null)
            source = Object.FindFirstObjectByType<InventoryResourceUI>(FindObjectsInactive.Include);

        Sprite sprite = source != null ? source.GetIcon(type) : null;

        if (sprite == null && type == ResourceType.Gold)
            sprite = CozyRuntimeUI.Sprite("icon_coin");

        if (sprite != null)
            cache[type] = sprite;

        return sprite;
    }
}
