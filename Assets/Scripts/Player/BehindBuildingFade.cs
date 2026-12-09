using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 캐릭터가 건물 뒤로 지나가면, 건물에 가려진 부분만 반투명하게 보이게 한다
//   (캐릭터는 건물보다 위에 그려지므로, 가려진 부분을 옅게 그려서 건물 뒤에 있다는 걸 보여 준다)
//   방법: 가리는 건물에 그 건물 모양의 SpriteMask 가 켜진다 (BuildingOcclusion.MaskBehind)
//     진짜 캐릭터(몸 + 입은 장비 그림)는 마스크 밖에서만 보이고 (VisibleOutsideMask)
//     똑같이 생긴 반투명 복사본(Ghost)은 마스크 안에서만 보인다 (VisibleInsideMask)
//   건물 뒤가 아니면 복사본을 숨기고 진짜 캐릭터는 마스크와 상관없이 그대로 그린다
//   내 캐릭터(PlayerEquipmentVisual)와 다른 사람 캐릭터(RemoteEquipmentVisual)에 스스로 붙는다
[DefaultExecutionOrder(200)] // 장비 그림이 LateUpdate 에서 몸을 따라간 다음에 복사한다
[RequireComponent(typeof(SpriteRenderer))]
public class BehindBuildingFade : MonoBehaviour
{
    public const float GhostAlpha = 0.5f; // 가려진 부분의 투명도

    private const string WearPrefix = "Wear_"; // 장비 그림 오브젝트 이름 (PlayerEquipmentVisual, RemoteEquipmentVisual)

    private SpriteRenderer body;
    private readonly List<SpriteRenderer> sources = new List<SpriteRenderer>(); // 몸 + 장비 그림
    private readonly List<SpriteRenderer> ghosts = new List<SpriteRenderer>();
    private Transform ghostRoot;
    private bool masking;
    private readonly Vector2[] probes = new Vector2[9];

    public static void Attach(GameObject character)
    {
        if (character != null && character.GetComponent<SpriteRenderer>() != null &&
            character.GetComponent<BehindBuildingFade>() == null)
            character.AddComponent<BehindBuildingFade>();
    }

    private void Awake()
    {
        body = GetComponent<SpriteRenderer>();

        ghostRoot = new GameObject("Ghost").transform;
        ghostRoot.SetParent(transform, false);
        ghostRoot.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        bool behind = false;

        if (body.enabled && body.sprite != null)
        {
            // 몸의 가운데, 위·아래, 왼쪽·오른쪽, 네 귀퉁이 근처 중 하나라도 건물과 겹치면
            Bounds b = body.bounds;
            Vector2 c = b.center;
            float dx = b.size.x * 0.3f;
            float dy = b.size.y * 0.35f;
            probes[0] = c;
            probes[1] = new Vector2(c.x, c.y - dy);
            probes[2] = new Vector2(c.x, c.y + dy);
            probes[3] = new Vector2(c.x - dx, c.y);
            probes[4] = new Vector2(c.x + dx, c.y);
            probes[5] = new Vector2(c.x - dx, c.y - dy);
            probes[6] = new Vector2(c.x + dx, c.y - dy);
            probes[7] = new Vector2(c.x - dx, c.y + dy);
            probes[8] = new Vector2(c.x + dx, c.y + dy);

            behind = BuildingOcclusion.MaskBehind(transform.position, probes);
        }

        if (behind)
        {
            // 건물 뒤에 있는 동안 장비를 바꿔도 따라가도록 매 프레임 맞춘다
            CollectSources();

            foreach (SpriteRenderer source in sources)
                source.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;

            SyncGhosts();
            ghostRoot.gameObject.SetActive(true);
            masking = true;
        }
        else if (masking)
        {
            StopMasking();
        }
    }

    // 몸과 장비 그림 (장비 그림은 장비 스크립트가 만든 'Wear_' 자식)
    private void CollectSources()
    {
        sources.Clear();
        sources.Add(body);

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);

            if (child == ghostRoot || !child.name.StartsWith(WearPrefix))
                continue;

            SpriteRenderer layer = child.GetComponent<SpriteRenderer>();

            if (layer != null)
                sources.Add(layer);
        }
    }

    // 복사본을 진짜 캐릭터와 똑같이 맞춘다 (그림, 뒤집기, 정렬 순서, 위치) + 반투명
    private void SyncGhosts()
    {
        while (ghosts.Count < sources.Count)
        {
            GameObject go = new GameObject("Ghost" + ghosts.Count);
            go.transform.SetParent(ghostRoot, false);
            SpriteRenderer ghost = go.AddComponent<SpriteRenderer>();
            ghost.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            ghosts.Add(ghost);
        }

        for (int i = 0; i < ghosts.Count; i++)
        {
            SpriteRenderer ghost = ghosts[i];

            if (i >= sources.Count || sources[i] == null)
            {
                ghost.enabled = false;
                continue;
            }

            SpriteRenderer source = sources[i];
            Transform from = source.transform;

            if (from == transform)
            {
                ghost.transform.localPosition = Vector3.zero;
                ghost.transform.localRotation = Quaternion.identity;
                ghost.transform.localScale = Vector3.one;
            }
            else
            {
                ghost.transform.localPosition = from.localPosition;
                ghost.transform.localRotation = from.localRotation;
                ghost.transform.localScale = from.localScale;
            }

            ghost.sprite = source.sprite;
            ghost.flipX = source.flipX;
            ghost.flipY = source.flipY;
            ghost.sharedMaterial = source.sharedMaterial;
            ghost.sortingLayerID = source.sortingLayerID;
            ghost.sortingOrder = source.sortingOrder;

            Color color = source.color;
            color.a *= GhostAlpha;
            ghost.color = color;
            ghost.enabled = source.enabled && source.sprite != null;
        }
    }

    // 건물 뒤에서 나오면: 진짜 캐릭터를 마스크와 상관없이 그리고 복사본은 숨긴다
    private void StopMasking()
    {
        masking = false;
        CollectSources();

        foreach (SpriteRenderer source in sources)
        {
            if (source != null)
                source.maskInteraction = SpriteMaskInteraction.None;
        }

        ghostRoot.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (masking)
            StopMasking();
    }
}
