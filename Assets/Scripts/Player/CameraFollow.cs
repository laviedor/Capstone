using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>플레이어 또는 선택된 건물을 추적하고 카메라 이동 범위 및 줌을 제어한다.</summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    // 기본 카메라 추적 대상인 플레이어
    [SerializeField] private Transform target;

    [Header("Map Bounds")]
    // 카메라가 벗어나지 않도록 제한할 맵 경계
    [SerializeField] private MapBounds mapBounds;

    [Header("Follow")]
    // 목표 위치로 부드럽게 이동하는 보간 속도
    [SerializeField] private float followSpeed = 5f;

    [Header("Zoom")]
    // 마우스 휠 줌 감도
    [SerializeField] private float zoomSpeed = 1f;
    // 카메라 직교 크기의 최소값
    [SerializeField] private float minZoom = 2f;
    // 카메라 직교 크기의 최대값
    [SerializeField] private float maxZoom = 8f;

    [Header("Screen Fit")]
    // 켜면 MapBounds를 하나의 화면 틀(1920x270 기준)로 사용한다. 맵 밖은 절대 보이지 않게 한다.
    //   배율 1 이면 맵 세로 전체가 화면 높이에 딱 맞는다. 하단 띠 창(약 270px)에서는 캐릭터가 너무 작게 보이므로
    //   기본은 그보다 가깝게(확대) 보고, 카메라가 플레이어를 가로·세로로 따라간다
    [SerializeField] private bool fitToMapBounds = true;

    [Header("Screen Fit Zoom (마우스 휠)")]
    // 맵 세로 전체가 보이는 크기 대비 확대 배율. 1 = 맵 전체, 2 = 두 배로 가깝게
    //   1.85 정도면 270px 높이 창에서 캐릭터·건물 그림이 원래 도트 크기(1:1)에 가깝게 그려져 가장 또렷하다
    [SerializeField] private float fitZoomDefault = 1.7f;
    [SerializeField] private float fitZoomMin = 1f;
    [SerializeField] private float fitZoomMax = 2.2f;
    // 휠 한 칸에 바뀌는 배율
    [SerializeField] private float fitZoomStep = 0.15f;
    // 배율이 바뀔 때 부드럽게 따라가는 속도
    [SerializeField] private float fitZoomSmoothing = 12f;

    private const string ZoomPrefKey = "CameraFitZoom"; // 고른 배율을 기억해 다음 실행에도 쓴다
    private float fitZoom = 1f;       // 목표 배율
    private float shownFitZoom = 1f;  // 지금 화면에 쓰는 배율 (목표로 부드럽게 다가간다)
    private float nextZoomStepTime;   // 이 시각 전의 스크롤은 무시 (트랙패드 연속 입력)

    [Header("Drag Pan")]
    // 좌클릭 드래그로 화면 둘러보기 사용 여부
    [SerializeField] private bool enableDragPan = true;
    // 이 거리(px) 이상 움직여야 클릭이 아닌 드래그로 판정
    [SerializeField] private float dragThresholdPixels = 8f;
    // 트랙패드 가로 스크롤로 둘러보는 속도 (0이면 사용 안 함)
    [SerializeField] private float horizontalScrollPanSpeed = 1f;
    // 둘러본 뒤 조작이 없으면 플레이어로 돌아오기까지의 시간(초). 0이면 자동 복귀 안 함
    [SerializeField] private float returnToPlayerDelay = 5f;

    [Header("Edge Pan (화면 끝 이동)")]
    // 마우스를 화면 왼쪽·오른쪽 끝에 가져가면 그쪽으로 화면이 흘러간다 (설정 GameSettings.EdgePan, 기본 켜짐)
    // 건설·철거 모드와 바닥 바꾸기 모드에서는 위·아래 끝으로도 움직인다
    // 화면 끝에서 이 비율(창 가로 대비) 안쪽까지가 화면 이동 구역
    [SerializeField] private float edgePanZoneRatio = 0.05f;
    // 화면 이동 구역의 최소 너비(px)
    [SerializeField] private float edgePanMinZone = 28f;
    // 맨 끝에 댔을 때 1초에 움직이는 거리 (화면 높이의 배수: 카메라 크기가 달라도 같은 느낌)
    [SerializeField] private float edgePanSpeed = 2.4f;

    private BuildingModeManager buildingModeManager;

    // 같은 게임 오브젝트의 Camera 컴포넌트
    private Camera cam;

    // 좌클릭이 화면(UI 밖)에서 시작되어 드래그 후보인지 여부
    private bool isPanPointerDown = false;
    // 현재 드래그로 화면을 움직이는 중인지 여부
    private bool isDragging = false;
    // 좌클릭을 누른 화면 좌표
    private Vector2 pressScreenPosition;
    // 직전 프레임의 드래그 화면 좌표
    private Vector2 lastDragScreenPosition;

    // 사용자가 직접 둘러보는 중이라 플레이어 추적을 멈춘 상태
    private bool isManualView = false;
    // 마지막으로 직접 둘러본 시각
    private float lastManualViewTime;

    // 클릭과 드래그를 구분하는 기준 거리(px). MousePathfinding에서 같은 값을 사용
    public float DragThresholdPixels => dragThresholdPixels;
    // 현재 드래그 중인지 여부
    public bool IsDragging => isDragging;

    // 건물 위치 보기 모드
    private bool isViewingBuilding = false;

    // 확인할 건물
    // 건물 보기 모드에서 추적할 건물 위치
    private Transform viewingTarget;

    // 현재 건물 보기 모드 여부를 외부에서 조회
    public bool IsViewingBuilding => isViewingBuilding;
    public MapBounds CurrentMapBounds => mapBounds;

    /// <summary>카메라 컴포넌트를 캐싱한다.</summary>
    private void Awake()
    {
        cam = GetComponent<Camera>();

        // 지난번에 고른 확대 배율 (없으면 기본값)
        float saved = fitZoomDefault;
        try { saved = PlayerPrefs.GetFloat(ZoomPrefKey, fitZoomDefault); } catch { }
        fitZoom = shownFitZoom = Mathf.Clamp(saved, fitZoomMin, fitZoomMax);
    }

    /// <summary>처음 화면은 캐릭터를 가운데에 두고 시작한다 (씬에 놓인 카메라 자리에서 천천히 따라가지 않게).</summary>
    private void Start()
    {
        if (fitToMapBounds)
            ApplyScreenFit();

        isManualView = false;
        SnapToPlayer();
    }

    // 화면 끝 이동은 마우스가 실제로 움직인 뒤부터 쓴다.
    //   게임을 막 켰을 때나 다른 창을 쓰다 돌아왔을 때는 마우스 위치가 (0, 0) 처럼 엉뚱하게 읽혀,
    //   마우스를 왼쪽 끝에 댄 것으로 보고 화면이 혼자 왼쪽 끝까지 흘러가는 일이 있었다
    private bool edgePanArmed;

    private void OnApplicationFocus(bool focus)
    {
        if (!focus)
            edgePanArmed = false;
    }

    /// <summary>지금 확대 배율 (1 = 맵 세로 전체가 보임)</summary>
    public float FitZoom => fitZoom;

    /// <summary>마우스 휠(또는 트랙패드 세로 스크롤)로 확대 배율을 바꾼다. UI 위에서는 그 UI 의 스크롤에 양보한다.</summary>
    private void HandleFitZoomInput()
    {
        if (Mouse.current == null || IsPointerOverUI())
            return;

        float scroll = Mouse.current.scroll.ReadValue().y;

        if (Mathf.Approximately(scroll, 0f))
            return;

        // 트랙패드는 한 번 쓸어도 스크롤이 여러 번 들어오므로, 한 단계 바꾼 뒤 잠깐은 무시한다
        if (Time.unscaledTime < nextZoomStepTime)
            return;

        nextZoomStepTime = Time.unscaledTime + 0.08f;

        float next = Mathf.Clamp(fitZoom + Mathf.Sign(scroll) * fitZoomStep, fitZoomMin, fitZoomMax);

        if (Mathf.Approximately(next, fitZoom))
            return;

        fitZoom = next;

        try { PlayerPrefs.SetFloat(ZoomPrefKey, fitZoom); } catch { }
    }

    /// <summary>이동 후 카메라 추적, 줌, 드래그 둘러보기를 처리한다.</summary>
    private void LateUpdate()
    {
        if (fitToMapBounds)
        {
            HandleFitZoomInput();
            ApplyScreenFit();
        }
        else
        {
            HandleZoom();
        }

        if (isViewingBuilding)
        {
            FollowBuilding();
            return;
        }

        // 화면 둘러보기: 기본은 마우스를 게임 창 왼쪽·오른쪽 끝에 대면 그쪽으로 움직인다 (끌기로는 움직이지 않음)
        //   설정에서 '화면 끝 이동'을 끄면 화면 끝에 대도 움직이지 않고, 예전처럼 좌클릭으로 끌어서 둘러본다
        //   건설·바닥 바꾸기 중에는 좌클릭이 놓기·칠하기에 쓰이므로 끌기로는 절대 움직이지 않는다 (위·아래 끝으로도 움직일 수 있다)
        bool placing = InPlacementMode();

        if (placing || GameSettings.EdgePan)
        {
            isPanPointerDown = false;
            isDragging = false;

            if (GameSettings.EdgePan)
                HandleEdgePan(placing);
        }
        else
        {
            HandleDragPan();
        }

        HandleHorizontalScrollPan();

        if (isManualView)
        {
            UpdateManualView();
        }
        else
        {
            FollowTarget();
        }
    }

    /// <summary>
    /// 카메라 크기를 맵(MapBounds)에 맞춘다. 창 크기가 바뀌어도 매 프레임 다시 계산한다.
    /// - 세로: 맵 높이가 화면 높이에 딱 맞는다.
    /// - 가로: 창이 맵 비율보다 넓으면 맵 가로가 딱 맞게 줄이고,
    ///         좁으면(노트북 등) 맵 일부만 보이며 나머지는 드래그로 둘러본다.
    /// </summary>
    private void ApplyScreenFit()
    {
        if (cam == null || mapBounds == null)
            return;

        Bounds bounds = mapBounds.Bounds;

        float sizeByHeight =
            bounds.size.y / 2f;

        float sizeByWidth =
            bounds.size.x / (2f * cam.aspect);

        // 확대 배율만큼 가깝게 (배율이 바뀌면 부드럽게)
        shownFitZoom = Mathf.Lerp(shownFitZoom, fitZoom, 1f - Mathf.Exp(-fitZoomSmoothing * Time.unscaledDeltaTime));
        if (Mathf.Abs(shownFitZoom - fitZoom) < 0.001f) shownFitZoom = fitZoom;

        cam.orthographicSize = Mathf.Min(sizeByHeight, sizeByWidth) / Mathf.Max(1f, shownFitZoom);
    }

    /// <summary>좌클릭 드래그로 카메라를 움직인다. 클릭(짧은 이동)은 MousePathfinding이 처리한다.</summary>
    private void HandleDragPan()
    {
        if (!enableDragPan || cam == null || Mouse.current == null)
            return;

        ButtonControl leftButton = Mouse.current.leftButton;
        Vector2 screenPosition = Mouse.current.position.ReadValue();

        if (leftButton.wasPressedThisFrame)
        {
            // UI(슬라이더, 스크롤 목록 등) 위에서 시작한 드래그는 화면을 움직이지 않는다
            isPanPointerDown = !IsPointerOverUI();
            isDragging = false;
            pressScreenPosition = screenPosition;
            lastDragScreenPosition = screenPosition;
        }

        if (isPanPointerDown && leftButton.isPressed)
        {
            if (!isDragging &&
                Vector2.Distance(screenPosition, pressScreenPosition) >= dragThresholdPixels)
            {
                isDragging = true;
            }

            if (isDragging)
            {
                // 마우스 아래의 땅이 손가락을 따라오도록 같은 거리만큼 반대로 카메라 이동
                Vector3 previousWorld = cam.ScreenToWorldPoint(lastDragScreenPosition);
                Vector3 currentWorld = cam.ScreenToWorldPoint(screenPosition);

                Vector3 delta = previousWorld - currentWorld;
                delta.z = 0f;

                // 맵 세로 전체가 보일 때(배율 1)는 위아래로 움직일 곳이 없다 (ClampCameraPosition 이 가운데에 둔다)

                MoveCameraManually(delta);

                lastDragScreenPosition = screenPosition;
            }
        }

        if (leftButton.wasReleasedThisFrame || !leftButton.isPressed)
        {
            isPanPointerDown = false;
            isDragging = false;
        }
    }

    /// <summary>건설·철거 모드 또는 바닥 바꾸기 모드인지 (좌클릭이 놓기·칠하기에 쓰이는 동안)</summary>
    public bool InPlacementMode()
    {
        if (buildingModeManager == null)
            buildingModeManager = FindFirstObjectByType<BuildingModeManager>();

        return TilePainter.IsActive || (buildingModeManager != null && buildingModeManager.IsBuildMode);
    }

    /// <summary>마우스가 게임 창의 왼쪽·오른쪽 끝에 있으면 그쪽으로 화면을 움직인다. 끝에 가까울수록 빠르다.
    /// vertical 이면 위·아래 끝으로도 움직인다 (건설·바닥 바꾸기 중: 평소에는 카메라가 캐릭터를 세로로 따라가므로 좌우만)</summary>
    private void HandleEdgePan(bool vertical)
    {
        if (cam == null || Mouse.current == null || !Application.isFocused)
            return;

        // 마우스가 한 번이라도 움직이기 전에는 위치를 믿지 않는다 (시작 직후 (0, 0) 으로 읽히는 경우)
        if (!edgePanArmed)
        {
            if (Mouse.current.delta.ReadValue().sqrMagnitude < 0.01f)
                return;

            edgePanArmed = true;
        }

        Vector2 mouse = Mouse.current.position.ReadValue();

        // 창 밖이거나 UI(오른쪽 아래 메뉴 아이콘, 안내 바 등) 위면 움직이지 않는다
        if (mouse.x < 0f || mouse.y < 0f || mouse.x > Screen.width || mouse.y > Screen.height || IsPointerOverUI())
            return;

        float zone = Mathf.Max(edgePanMinZone, Screen.width * edgePanZoneRatio);
        float direction = 0f;

        if (mouse.x < zone)
            direction = -(1f - mouse.x / zone);
        else if (mouse.x > Screen.width - zone)
            direction = 1f - (Screen.width - mouse.x) / zone;

        // 확대해서 맵 세로가 다 보이지 않으면 위·아래 끝으로도 움직인다 (창이 낮으므로 구역은 세로의 일정 비율)
        float zoneY = Mathf.Max(10f, Screen.height * 0.1f);
        float directionY = 0f;

        if (!vertical)
            zoneY = -1f; // 위·아래 끝은 쓰지 않음

        if (mouse.y < zoneY)
            directionY = -(1f - mouse.y / zoneY);
        else if (mouse.y > Screen.height - zoneY)
            directionY = 1f - (Screen.height - mouse.y) / zoneY;

        if (Mathf.Approximately(direction, 0f) && Mathf.Approximately(directionY, 0f))
            return;

        // 끝에 가까울수록 빠르게 (부드럽게 시작하도록 제곱)
        float speed = edgePanSpeed * cam.orthographicSize * 2f;
        float amountX = Mathf.Sign(direction) * direction * direction * speed * Time.unscaledDeltaTime;
        float amountY = Mathf.Sign(directionY) * directionY * directionY * speed * 0.6f * Time.unscaledDeltaTime;
        MoveCameraManually(new Vector3(amountX, amountY, 0f));
    }

    /// <summary>트랙패드 두 손가락 가로 스와이프(또는 가로 휠)로 카메라를 좌우로 움직인다.</summary>
    private void HandleHorizontalScrollPan()
    {
        if (!enableDragPan || horizontalScrollPanSpeed <= 0f ||
            cam == null || Mouse.current == null)
            return;

        float scrollX = Mouse.current.scroll.ReadValue().x;

        if (scrollX == 0f)
            return;

        float worldDelta =
            scrollX * horizontalScrollPanSpeed * 0.01f * cam.orthographicSize;

        MoveCameraManually(new Vector3(worldDelta, 0f, 0f));
    }

    /// <summary>직접 둘러보기로 카메라를 옮기고 플레이어 추적을 잠시 멈춘다.</summary>
    private void MoveCameraManually(Vector3 delta)
    {
        Vector3 position = transform.position + delta;

        if (mapBounds != null)
        {
            position = ClampCameraPosition(position);
        }

        transform.position = position;

        isManualView = true;
        lastManualViewTime = Time.unscaledTime;
    }

    /// <summary>둘러보는 중에는 위치를 유지하고, 일정 시간 조작이 없으면 플레이어 추적으로 돌아간다.</summary>
    private void UpdateManualView()
    {
        // 끌고 있거나 건설·바닥 바꾸기 중이면 둘러보던 자리에 그대로 둔다 (그 모드가 끝나고 한동안 조작이 없으면 돌아온다)
        if (isDragging || InPlacementMode())
        {
            lastManualViewTime = Time.unscaledTime;
        }
        else if (returnToPlayerDelay > 0f &&
                 Time.unscaledTime - lastManualViewTime >= returnToPlayerDelay)
        {
            isManualView = false;
            FollowTarget();
            return;
        }

        // 줌이 바뀌어도 맵 밖이 보이지 않도록 위치만 다시 제한
        if (mapBounds != null)
        {
            transform.position = ClampCameraPosition(transform.position);
        }
    }

    /// <summary>지금 누르고 있는 좌클릭으로는 화면을 끌지 않는다. (꾹 눌러 이동이 시작됐을 때 호출)</summary>
    public void CancelDragPan()
    {
        isPanPointerDown = false;
        isDragging = false;
    }

    /// <summary>둘러보기를 끝내고 플레이어 추적을 다시 시작한다. (캐릭터 이동 클릭 시 호출)</summary>
    public void ResumeFollow()
    {
        isManualView = false;
    }

    /// <summary>마우스가 UI 위에 있는지 확인한다.</summary>
    private bool IsPointerOverUI()
    {
        return EventSystem.current != null &&
               EventSystem.current.IsPointerOverGameObject();
    }

    // 기존 플레이어 추적
    // 일반 모드에서 플레이어 위치를 추적
    private void FollowTarget()
    {
        if (target == null || cam == null)
            return;

        MoveCamera(target.position);
    }

    // 건물 위치 추적
    // 건물 보기 모드에서 선택된 건물 위치를 추적
    private void FollowBuilding()
    {
        if (viewingTarget == null)
        {
            ReturnToPlayer();
            return;
        }

        MoveCamera(viewingTarget.position);
    }

    // 카메라 이동 공통 함수
    /// <summary>목표 위치로 부드럽게 이동하고 필요하면 맵 범위 안으로 제한한다.</summary>
    private void MoveCamera(Vector3 targetPosition)
    {
        Vector3 desiredPosition = new Vector3(
            targetPosition.x,
            targetPosition.y,
            transform.position.z
        );

        Vector3 followPosition = Vector3.Lerp(
            transform.position,
            desiredPosition,
            Mathf.Clamp01(followSpeed * Time.deltaTime)
        );

        if (mapBounds != null)
        {
            followPosition =
                ClampCameraPosition(followPosition);
        }

        transform.position = followPosition;
    }

    // 건물 위치 보기 시작
    /// <summary>설치된 건물을 카메라의 추적 대상으로 설정한다.</summary>
    public void ViewBuilding(Building building)
    {
        if (building == null || !building.IsPlaced)
        {
            Debug.LogWarning("설치된 건물이 아닙니다.");
            return;
        }

        viewingTarget = building.transform;
        isViewingBuilding = true;

        Debug.Log(
            "건물 위치 보기: " +
            building.Data.buildingName
        );
    }

    // 플레이어 카메라로 복귀
    /// <summary>건물 보기 모드를 종료하고 플레이어 추적으로 돌아간다.</summary>
    public void ReturnToPlayer()
    {
        isViewingBuilding = false;
        viewingTarget = null;
        isManualView = false;

        Debug.Log("플레이어 카메라로 복귀");
    }

    /// <summary>화면 크기를 고려해 카메라 중심이 맵 밖으로 벗어나지 않게 한다.</summary>
    private Vector3 ClampCameraPosition(Vector3 position)
    {
        Bounds bounds = mapBounds.Bounds;

        // 현재 직교 카메라의 화면 높이 절반
        float cameraHalfHeight =
            cam.orthographicSize;

        // 화면 종횡비를 반영한 너비 절반
        float cameraHalfWidth =
            cameraHalfHeight * cam.aspect;

        float minX =
            bounds.min.x + cameraHalfWidth;

        float maxX =
            bounds.max.x - cameraHalfWidth;

        float minY =
            bounds.min.y + cameraHalfHeight;

        float maxY =
            bounds.max.y - cameraHalfHeight;

        // 맵이 화면보다 좁다면 맵 중앙에 고정
        if (minX > maxX)
        {
            position.x = bounds.center.x;
        }
        else
        {
            position.x = Mathf.Clamp(
                position.x,
                minX,
                maxX
            );
        }

        // 맵이 화면보다 낮다면(확대하지 않아 세로 전체가 보이면) 맵 중앙에 고정
        if (minY > maxY)
        {
            position.y = bounds.center.y;
        }
        else
        {
            position.y = Mathf.Clamp(
                position.y,
                minY,
                maxY
            );
        }

        return position;
    }

    /// <summary>휠 입력으로 직교 카메라 크기를 조절하되 맵 크기와 줌 한계를 적용한다.</summary>
    private void HandleZoom()
    {
        if (cam == null || Mouse.current == null)
            return;

        float scroll =
            Mouse.current.scroll.ReadValue().y;

        if (scroll == 0)
            return;

        cam.orthographicSize -=
            scroll * zoomSpeed * 0.01f;

        float allowedMaxZoom = maxZoom;

        if (mapBounds != null)
        {
            Bounds bounds = mapBounds.Bounds;

            // 맵 높이로 계산한 최대 직교 크기
            float maxZoomByHeight =
                bounds.size.y / 2f;

            // 맵 너비와 카메라 비율로 계산한 최대 직교 크기
            float maxZoomByWidth =
                bounds.size.x / (2f * cam.aspect);

            float mapMaxZoom = Mathf.Min(
                maxZoomByHeight,
                maxZoomByWidth
            );

            allowedMaxZoom = Mathf.Min(
                maxZoom,
                mapMaxZoom
            );
        }

        // 맵이 최소 줌 크기보다 작은 경우도 처리
        allowedMaxZoom = Mathf.Max(
            minZoom,
            allowedMaxZoom
        );

        cam.orthographicSize = Mathf.Clamp(
            cam.orthographicSize,
            minZoom,
            allowedMaxZoom
        );
    }

    // 씬 전환 시 카메라의 이동 경계를 변경한다.
    public void SetMapBounds(MapBounds newBounds)
    {
        mapBounds = newBounds;

        // 기존 수동 카메라 이동 상태 해제
        isManualView = false;
        isDragging = false;
        isPanPointerDown = false;

        // 건물 보기 모드 해제
        isViewingBuilding = false;
        viewingTarget = null;
    }

    //House Scene 
    // 씬 전환 직후 플레이어 위치로 카메라를 이동한다.
    public void SnapToPlayer()
    {
        if (target == null)
            return;

        Vector3 position = new Vector3(
            target.position.x,
            target.position.y,
            transform.position.z
        );

        if (mapBounds != null && cam != null)
        {
            position = ClampCameraPosition(position);
        }

        transform.position = position;
    }
}
