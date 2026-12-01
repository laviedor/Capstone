using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 게임 화면의 UI(창, 버튼, 글자)를 한꺼번에 키운다.
//   모니터 하단의 낮은 창(약 270px)에서는 원래 크기의 UI 와 글자가 너무 작아서, 모든 UI 캔버스를 Factor 배만큼 키운다.
//   방법: 화면 크기에 맞춰 늘어나는 캔버스(CanvasScaler: Scale With Screen Size)의 기준 해상도를 Factor 로 나눈다
//         (기준 해상도가 작아지면 같은 창에서 UI 가 그만큼 크게 그려진다). 캔버스마다 원래 값을 기억해 두어 두 번 키우지 않는다
//   적용 대상: 씬에 있는 캔버스(마을 씬, 나중에 불러오는 집·필드 씬 포함)와 코드가 만드는 캔버스(CozyRuntimeUI, HouseMovePopup)
//   창이 낮아서 커진 UI 가 화면 밖으로 나가면 안 되는 것:
//     오른쪽 위 도구 줄 아래에 열리는 [광장 채팅] 창과 [친구] 창은 화면 아래 끝을 넘지 않게 높이를 줄인다 (안쪽은 늘어나는 배치라 그대로 맞는다)
//   Tab 창(인벤토리·건설·탐색)은 1.2배까지는 270px 창 안에 들어가도록 계산해 두었다. Factor 를 더 키우면 위쪽 탭이 잘릴 수 있다
public static class UIScale
{
    // UI 확대 배율
    public const float Factor = 1.2f;

    // 화면 아래 끝을 넘지 않게 높이를 줄일 창 (오른쪽 위 도구 줄 아래에 열리는 창)
    private static readonly string[] FitPanels = { "ChatPanel", "FriendPanel" };

    // 이미 키운 캔버스 (두 번 키우지 않게)
    private static readonly HashSet<CanvasScaler> scaled = new HashSet<CanvasScaler>();

    // 캔버스 하나를 키운다 (이미 키웠으면 그대로)
    public static void Apply(CanvasScaler scaler)
    {
        if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            return;

        scaled.RemoveWhere(s => s == null); // 사라진 캔버스는 정리

        if (!scaled.Add(scaler))
            return;

        scaler.referenceResolution /= Factor;

        foreach (string name in FitPanels)
        {
            Transform panel = scaler.transform.Find(name);

            if (panel is RectTransform rect && rect.GetComponent<UIKeepInsideCanvas>() == null)
                rect.gameObject.AddComponent<UIKeepInsideCanvas>();
        }
    }

    private static void ApplyToScene(Scene scene)
    {
        if (!scene.isLoaded)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (CanvasScaler scaler in root.GetComponentsInChildren<CanvasScaler>(true))
                Apply(scaler);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToScene(scene);
    }
}
