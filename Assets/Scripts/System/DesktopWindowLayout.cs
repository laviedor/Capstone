using System.Collections;
using UnityEngine;

/// <summary>
/// 데스크톱 컴패니언용 창 배치.
/// 실행한 모니터의 작업 영역(작업표시줄·Dock 제외)을 읽어서, 가로는 모니터 폭 전체,
/// 세로는 기준 비율(1920x270)에 맞춘 높이로 정해 모니터 맨 아래에 붙인다.
///   예) 1920x1080 → 1920x270, 2560x1440 → 2560x360, 1440x900 → 1440x203
/// 아주 넓은 모니터(울트라와이드 등)에서 높이가 너무 커지면 작업 영역 높이의 maxHeightRatio 까지만 쓰고,
/// 그때는 가로도 기준 비율에 맞춰 줄여 가운데에 둔다 (맵 밖이 보이지 않게).
/// 너무 작은 모니터에서는 높이를 minHeight 까지는 확보한다 (보이지 않는 부분은 CameraFollow의 드래그로 둘러본다).
/// 창에는 제목 표시줄(닫기·최소화 버튼)이 없고, 사용자가 옮기거나 크기를 바꿀 수 없다 (NativeWindow).
/// 그래도 창이 다른 곳으로 옮겨지거나 크기가 바뀌면(Windows 의 창 맞춤 단축키, 모니터 해상도 변경 등) 곧바로 제자리로 되돌린다.
/// 같은 PC에 게임 창을 여러 개 띄우면 두 번째 창부터는 먼저 뜬 창 위에 쌓아 겹치지 않게 한다.
/// 빌드에서만 자동 실행되며, 에디터에서는 Game 창 해상도로 테스트한다.
/// </summary>
public class DesktopWindowLayout : MonoBehaviour
{
    // 기준 화면 비율: 이 비율의 창에서 맵 가로 전체가 딱 맞게 보인다
    public const float ReferenceAspect = 1920f / 270f;

    // 창 높이 최소값(px)
    [SerializeField] private int minHeight = 200;
    // 작업 영역 높이 대비 창 높이 최대 비율
    [SerializeField] private float maxHeightRatio = 0.4f;
    // 창을 위로 쌓을 때 창 사이 간격(px, 화면 배율 100% 기준)
    [SerializeField] private int stackGap = 8;
    // 창이 제자리에 있는지 확인하는 간격(초)
    [SerializeField] private float checkInterval = 0.5f;

    private Vector2Int placedPosition;   // 배치한 뒤 Unity 가 알려 준 창 위치 (이 값에서 벗어나면 되돌린다)
    private Vector2Int placedSize;
    private RectInt placedWorkArea;
    private bool placing;

#if !UNITY_EDITOR && (UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX)
    /// <summary>씬에 따로 배치하지 않아도 게임 시작 시 자동으로 생성한다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStartup()
    {
        GameObject layoutObject = new GameObject(nameof(DesktopWindowLayout));
        DontDestroyOnLoad(layoutObject);
        layoutObject.AddComponent<DesktopWindowLayout>();
    }
#endif

    private IEnumerator Start()
    {
        // 컴패니언 게임은 다른 창을 쓰는 동안에도 계속 돌아가야 한다
        Application.runInBackground = true;

        yield return Place(true);

        // 창이 옮겨졌거나 크기가 바뀌면 되돌린다
        var wait = new WaitForSecondsRealtime(checkInterval);

        while (true)
        {
            yield return wait;

            if (placing)
                continue;

            bool moved = Screen.mainWindowPosition != placedPosition;
            bool resized = Screen.width != placedSize.x || Screen.height != placedSize.y;
            bool displayChanged = !WorkArea().Equals(placedWorkArea);

            if (moved || resized || displayChanged)
                yield return Place(false);
        }
    }

    // 작업표시줄·Dock 을 뺀 실제 사용 가능 영역 (Unity 기준: 디스플레이 왼쪽 위가 원점)
    private static RectInt WorkArea()
    {
        DisplayInfo display = Screen.mainWindowDisplayInfo;
        RectInt workArea = display.workArea;

        if (workArea.width <= 0 || workArea.height <= 0)
            workArea = new RectInt(0, 0, display.width, display.height);

        return workArea;
    }

    /// <summary>창 크기를 계산해 적용하고, 제목 표시줄을 없앤 뒤 모니터 하단 가운데에 고정한다.</summary>
    private IEnumerator Place(bool first)
    {
        placing = true;
        DisplayInfo display = Screen.mainWindowDisplayInfo;
        RectInt workArea = WorkArea();

        int maxHeight = Mathf.Max(minHeight, Mathf.RoundToInt(workArea.height * maxHeightRatio));

        // 세로: 모니터 폭 전체를 기준 비율로 썼을 때의 높이 (너무 크거나 작으면 범위 안으로)
        int height = Mathf.Clamp(Mathf.RoundToInt(workArea.width / ReferenceAspect), minHeight, maxHeight);

        // 가로: 모니터 폭 전체. 높이를 줄였다면(울트라와이드) 그 높이의 기준 비율까지만
        int width = Mathf.Min(workArea.width, Mathf.RoundToInt(height * ReferenceAspect));

        // 한 PC 에서 게임 창을 여러 개 띄우면(멀티플레이 테스트) 두 번째 창부터 먼저 뜬 창 위에 차례로 쌓는다
        // (몇 번째 창인지는 AuthApi 가 정한다). 제목 표시줄이 없으므로 창 높이 + 간격만큼씩 올린다
        int windowsBelow = Mathf.Max(0, AuthApi.WindowNumber - 1);
        float displayScale = Screen.dpi > 0f ? Screen.dpi / 96f : 1f;
        int step = height + Mathf.CeilToInt(stackGap * displayScale);
        int offsetUp = windowsBelow * step;

        Screen.SetResolution(width, height, FullScreenMode.Windowed);

        // 해상도 변경은 다음 프레임 이후에 적용된다
        yield return null;
        yield return null;

        // 제목 표시줄(닫기·최소화)을 없애고, 끌어서 옮기거나 크기를 바꿀 수 없게 한다
        NativeWindow.MakeFixedWithoutTitleBar();
        yield return null;

        if (NativeWindow.TryGetWorkArea(out RectInt nativeArea))
        {
            // Windows: 테두리가 없어진 창을 그 모니터의 작업 영역 하단 가운데에 직접 놓는다 (가상 화면 좌표)
            var rect = new RectInt(
                nativeArea.x + (nativeArea.width - width) / 2,
                Mathf.Max(nativeArea.y, nativeArea.y + nativeArea.height - height - offsetUp),
                width,
                height);

            NativeWindow.PlaceWindow(rect);
        }
        else
        {
            // macOS 등: 제목 표시줄이 사라지며 화면 크기가 달라졌을 수 있어 한 번 더 맞춘 뒤 옮긴다
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return null;
            yield return null;

            Vector2Int position = new Vector2Int(
                workArea.x + (workArea.width - width) / 2,
                Mathf.Max(workArea.y, workArea.y + workArea.height - height - offsetUp));

            yield return Screen.MoveMainWindowTo(display, position);
        }

        yield return null;
        yield return null;

        placedPosition = Screen.mainWindowPosition;
        placedSize = new Vector2Int(Screen.width, Screen.height);
        placedWorkArea = workArea;
        placing = false;

        if (first)
        {
            Debug.Log("창 배치 완료: " + width + "x" + height + " @ " + placedPosition + " (작업 영역 " + workArea + ")");
        }
    }
}
