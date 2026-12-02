using System;
using UnityEngine;

// 플레이어가 고르는 게임 설정. 이 컴퓨터에 저장되어 다음 실행에도 그대로 쓴다 (PlayerPrefs)
//   톱니바퀴 메뉴(AccountMenuUI)에서 바꾼다
public static class GameSettings
{
    private const string EdgePanKey = "Settings.EdgePan";

    private static bool loaded;
    private static bool edgePan = true;

    // 설정이 바뀌면
    public static event Action Changed;

    // 화면 끝 이동: 켜져 있으면 마우스를 게임 창 왼쪽·오른쪽 끝에 대면 화면이 그쪽으로 움직인다 (기본 켜짐)
    //   꺼져 있으면 화면 끝에 대도 움직이지 않고, 대신 좌클릭으로 끌어서 둘러본다 (CameraFollow)
    public static bool EdgePan
    {
        get
        {
            Load();
            return edgePan;
        }
        set
        {
            Load();

            if (edgePan == value)
                return;

            edgePan = value;

            try
            {
                PlayerPrefs.SetInt(EdgePanKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch
            {
                // 저장하지 못해도 이번 실행 동안은 바뀐 값으로 동작한다
            }

            Changed?.Invoke();
        }
    }

    private static void Load()
    {
        if (loaded)
            return;

        loaded = true;

        try
        {
            edgePan = PlayerPrefs.GetInt(EdgePanKey, 1) != 0;
        }
        catch
        {
            edgePan = true;
        }
    }
}
