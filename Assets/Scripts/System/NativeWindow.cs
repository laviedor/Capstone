using System;
using System.Runtime.InteropServices;
using UnityEngine;

// 게임 창을 제목 표시줄(닫기·최소화 버튼이 있는 윗줄) 없이, 사용자가 끌어서 옮기거나 크기를 바꿀 수 없게 만든다.
//   Windows: 창 스타일에서 제목 표시줄·테두리·시스템 메뉴를 빼고 테두리 없는 창(WS_POPUP)으로 바꾼다 (user32.dll)
//   macOS  : 제목 표시줄을 투명하게 하고 제목과 닫기·최소화·확대 버튼을 숨기며, 게임 화면이 창 전체를 덮게 한다.
//            창을 끌어 옮길 수 없게 하고 크기 조절도 끈다 (Objective-C 런타임 직접 호출, 플러그인 없음)
//            (아예 테두리 없는 창으로 바꾸면 macOS 에서는 키보드 입력을 받지 못해 채팅·로그인을 칠 수 없으므로 이렇게 한다)
//   창 크기와 위치는 DesktopWindowLayout 이 정한다. 빌드에서만 동작하고 에디터에서는 아무것도 하지 않는다.
//   게임을 끄는 방법: 톱니바퀴 메뉴의 [게임 종료], 또는 Alt+F4(Windows) / Cmd+Q(macOS)
public static class NativeWindow
{
    // 제목 표시줄을 없애고 창을 고정한다. 했으면 true
    public static bool MakeFixedWithoutTitleBar()
    {
#if UNITY_EDITOR
        return false;
#elif UNITY_STANDALONE_WIN
        return Windows.Apply();
#elif UNITY_STANDALONE_OSX
        return Mac.Apply();
#else
        return false;
#endif
    }

    // 창을 (화면 왼쪽 위 기준 픽셀 좌표) x, y 에 width x height 크기로 놓는다. Windows 에서만 직접 놓고, 했으면 true
    //   (macOS 는 Unity 의 Screen.SetResolution / MoveMainWindowTo 로 충분하다)
    public static bool PlaceWindow(RectInt rect)
    {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
        return Windows.Place(rect);
#else
        return false;
#endif
    }

    // 지금 창이 있는 모니터의 작업 영역 (작업표시줄 제외, 가상 화면 좌표). Windows 에서만, 알아냈으면 true
    public static bool TryGetWorkArea(out RectInt workArea)
    {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
        return Windows.TryGetWorkArea(out workArea);
#else
        workArea = default;
        return false;
#endif
    }

#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
    private static class Windows
    {
        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const long WS_CAPTION = 0x00C00000L;
        private const long WS_THICKFRAME = 0x00040000L;
        private const long WS_MINIMIZEBOX = 0x00020000L;
        private const long WS_MAXIMIZEBOX = 0x00010000L;
        private const long WS_SYSMENU = 0x00080000L;
        private const long WS_POPUP = 0x80000000L;
        private const long WS_EX_DLGMODALFRAME = 0x00000001L;
        private const long WS_EX_WINDOWEDGE = 0x00000100L;
        private const long WS_EX_CLIENTEDGE = 0x00000200L;
        private const long WS_EX_STATICEDGE = 0x00020000L;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder name, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

        private static IntPtr window;
        private static uint searchPid;
        private static IntPtr searchResult;

        // EnumWindows 가 창마다 부른다 (IL2CPP 빌드에서도 되도록 static 콜백)
        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        private static bool OnWindow(IntPtr hWnd, IntPtr _)
        {
            GetWindowThreadProcessId(hWnd, out uint owner);

            if (owner != searchPid || !IsWindowVisible(hWnd))
                return true;

            var name = new System.Text.StringBuilder(64);
            GetClassName(hWnd, name, name.Capacity);

            if (name.ToString() != "UnityWndClass")
                return true;

            searchResult = hWnd;
            return false; // 찾았으니 그만
        }

        // 이 게임의 창 (Unity 창 클래스, 이 프로세스의 보이는 창)
        private static IntPtr Find()
        {
            if (window != IntPtr.Zero)
                return window;

            searchPid = GetCurrentProcessId();
            searchResult = IntPtr.Zero;
            EnumWindows(OnWindow, IntPtr.Zero);
            IntPtr found = searchResult;

            if (found == IntPtr.Zero)
                found = GetActiveWindow();

            return window = found;
        }

        public static bool Apply()
        {
            IntPtr hWnd = Find();

            if (hWnd == IntPtr.Zero)
                return false;

            long style = GetWindowLongPtr(hWnd, GWL_STYLE).ToInt64();
            style &= ~(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU);
            style |= WS_POPUP;
            SetWindowLongPtr(hWnd, GWL_STYLE, new IntPtr(style));

            long exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
            exStyle &= ~(WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_STATICEDGE);
            SetWindowLongPtr(hWnd, GWL_EXSTYLE, new IntPtr(exStyle));
            return true;
        }

        public static bool Place(RectInt rect)
        {
            IntPtr hWnd = Find();

            if (hWnd == IntPtr.Zero)
                return false;

            return SetWindowPos(hWnd, IntPtr.Zero, rect.x, rect.y, rect.width, rect.height,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        }

        public static bool TryGetWorkArea(out RectInt workArea)
        {
            workArea = default;
            IntPtr hWnd = Find();

            if (hWnd == IntPtr.Zero)
                return false;

            var info = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };

            if (!GetMonitorInfo(MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST), ref info))
                return false;

            RECT r = info.rcWork;
            workArea = new RectInt(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            return workArea.width > 0 && workArea.height > 0;
        }
    }
#endif

#if !UNITY_EDITOR && UNITY_STANDALONE_OSX
    private static class Mac
    {
        private const string ObjC = "/usr/lib/libobjc.A.dylib";

        // NSWindowStyleMask
        private const ulong Resizable = 1UL << 3;
        private const ulong FullSizeContentView = 1UL << 15;
        private const long TitleHidden = 1;                       // NSWindowTitleHidden
        private static readonly long[] Buttons = { 0, 1, 2 };     // 닫기, 최소화, 확대

        [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector, long arg);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern ulong SendULong(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendULong(IntPtr receiver, IntPtr selector, ulong arg);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendBool(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool arg);

        private static IntPtr Sel(string name) => sel_registerName(name);

        // Unity 게임 창 (키 창 > 메인 창 > 첫 번째 창)
        private static IntPtr Find()
        {
            IntPtr app = Send(objc_getClass("NSApplication"), Sel("sharedApplication"));

            if (app == IntPtr.Zero)
                return IntPtr.Zero;

            IntPtr window = Send(app, Sel("keyWindow"));

            if (window == IntPtr.Zero)
                window = Send(app, Sel("mainWindow"));

            if (window == IntPtr.Zero)
            {
                IntPtr windows = Send(app, Sel("windows"));

                if (windows != IntPtr.Zero && SendULong(windows, Sel("count")) > 0)
                    window = Send(windows, Sel("objectAtIndex:"), 0L);
            }

            return window;
        }

        public static bool Apply()
        {
            IntPtr window = Find();

            if (window == IntPtr.Zero)
                return false;

            // 게임 화면이 제목 표시줄 자리까지 덮고, 창 크기는 바꿀 수 없게
            ulong mask = SendULong(window, Sel("styleMask"));
            mask |= FullSizeContentView;
            mask &= ~Resizable;
            SendULong(window, Sel("setStyleMask:"), mask);

            // 제목 표시줄은 투명하게, 제목 글자와 닫기·최소화·확대 버튼은 숨김
            SendBool(window, Sel("setTitlebarAppearsTransparent:"), true);
            Send(window, Sel("setTitleVisibility:"), TitleHidden);

            foreach (long kind in Buttons)
            {
                IntPtr button = Send(window, Sel("standardWindowButton:"), kind);

                if (button != IntPtr.Zero)
                    SendBool(button, Sel("setHidden:"), true);
            }

            // 끌어서 옮길 수 없게
            SendBool(window, Sel("setMovable:"), false);
            SendBool(window, Sel("setMovableByWindowBackground:"), false);
            return true;
        }
    }
#endif
}
