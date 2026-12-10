"""Makes our build of the Windhawk mod "macOS Gestures - Mission Control" from the author's source.

Why: a pinch that opens Pinchdeck passes through a moment with three fingers on the pad, which the mod took for its swipe,
and Windows took the rest for "four fingers down = show desktop". Here Pinchdeck is the only judge of what the fingers do;
the mod asks it (shared memory + a message, see src/Gestures.cs) and performs the four-finger swipes itself.
Without Pinchdeck running the mod behaves exactly like the original.

usage: patch.py original.wh.cpp result.wh.cpp
"""
import io, sys

src, dst = sys.argv[1:3]
t = io.open(src, encoding='utf-8-sig', newline='').read().replace('\r\n', '\n')

def rep(a, b):
    global t
    if t.count(a) != 1:
        sys.exit('the mod has changed, %d matches for: %s' % (t.count(a), a[:90]))
    t = t.replace(a, b)

rep('// @id              macos-gestures-mission-control\n', '// @id              local@macos-gestures-mission-control\n')
rep('// @name            macOS Gestures - Mission Control\n', '// @name            macOS Gestures - Mission Control (with Pinchdeck pinch)\n')

# ---- the link -------------------------------------------------------------
rep('''static bool g_hasPreviousCentroid = false;
''', '''static bool g_hasPreviousCentroid = false;

// ---------------------------------------------------------------------------
// Pinchdeck: the launcher opened by a four-finger pinch. It sees every finger on
// the touchpad and decides what a touch is; see LinkFresh() for what is used.
// ---------------------------------------------------------------------------

struct TouchLink {
    LONG magic;
    LONG tick;        // GetTickCount() of the last touchpad frame
    LONG fingers;     // on the pad now
    LONG most;        // most at once in this touch; stays at 3 if it belongs to this mod
    LONG verdict;
    LONG sequence;
    LONG converging;  // three fingers are closing in on each other: not a swipe
    LONG reserved;
    // Written here, for Pinchdeck's log.
    LONG kinds;
    LONG events;
    LONG action;
    LONG heartbeat;
    LONG cancelled;
};
constexpr LONG LINK_MAGIC = 0x47505041;
constexpr UINT WM_APP_TOUCH = WM_APP + 20;  // from Pinchdeck: wParam 0 = four fingers down, 1 = pinch, 3-6 = swipe left/right/up/down
constexpr double LINK_LANDING_MS = 30.0;    // how long a three-finger swipe waits for a fourth finger

static HANDLE g_linkMap = nullptr;
static volatile TouchLink* g_link = nullptr;
static bool g_linkAlive = false;       // Pinchdeck is running
static double g_threeSinceMs = 0.0;    // when the fingers of this swipe were all down
static double g_lastTouchMs = 0.0;
static int g_localMost = 0;            // most fingers of this touch, as seen here
static bool g_desktopShown = false;    // our last four-finger swipe down showed the desktop

static void UpdateLink() {
    const bool running = FindWindowW(nullptr, L"Pinchdeck.Control.5E1C7A2B") != nullptr;
    if (running && !g_link) {
        g_linkMap = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, L"Local\\\\Pinchdeck.Touch.5E1C7A2B");
        if (g_linkMap) {
            g_link = static_cast<volatile TouchLink*>(
                MapViewOfFile(g_linkMap, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(TouchLink)));
            if (!g_link) {
                CloseHandle(g_linkMap);
                g_linkMap = nullptr;
            }
        }
    }
    const bool alive = running && g_link && g_link->magic == LINK_MAGIC;
    if (alive != g_linkAlive) {
        g_linkAlive = alive;
        Wh_Log(L"Pinchdeck: %s.", alive ? L"linked" : L"not running");
    }
    if (g_link) {
        g_link->heartbeat = static_cast<LONG>(GetTickCount());
    }
}

static void CloseLink() {
    g_linkAlive = false;
    if (g_link) {
        g_link->heartbeat = 0;
        UnmapViewOfFile(const_cast<TouchLink*>(g_link));
        g_link = nullptr;
    }
    if (g_linkMap) {
        CloseHandle(g_linkMap);
        g_linkMap = nullptr;
    }
}

// The numbers describe the fingers that are on the pad right now.
static bool LinkFresh() {
    return g_linkAlive && GetTickCount() - static_cast<DWORD>(g_link->tick) < 250;
}
''')

# ---- overlay messages -----------------------------------------------------
rep('''static void OnAltReleaseInMc();

static LRESULT CALLBACK OverlayProc(''', '''static void OnAltReleaseInMc();
static void OnTouchVerdict(int code);

static LRESULT CALLBACK OverlayProc(''')
rep('''        case WM_APP_WIN_TAB:
            ToggleFromKeyboard();
            return 0;
''', '''        case WM_APP_TOUCH:
            OnTouchVerdict(static_cast<int>(wp));
            return 0;
        case WM_APP_WIN_TAB:
            ToggleFromKeyboard();
            return 0;
''')

# ---- cancelling a swipe that turned out to be something else --------------
rep('''// A game, a fullscreen video or a presentation has the screen. Mission Control
// is not wanted there''', '''// A fourth finger has landed: what looked like a three-finger swipe was the
// beginning of something else. Everything goes back as if it had never started.
static void CancelSwipe() {
    const bool something = g_altHeld || g_dragging;
    if (g_altHeld) {
        INPUT in[2] = {};  // Esc closes the switcher without switching
        in[0].type = INPUT_KEYBOARD;
        in[0].ki.wVk = VK_ESCAPE;
        in[0].ki.wScan = static_cast<WORD>(MapVirtualKeyW(VK_ESCAPE, MAPVK_VK_TO_VSC));
        in[1] = in[0];
        in[1].ki.dwFlags = KEYEVENTF_KEYUP;
        SendInput(2, in, sizeof(INPUT));
    }
    EndSwipe();
    if (something && g_link) {
        g_link->cancelled = g_link->cancelled + 1;
    }
    if (!g_dragging) {
        return;
    }
    g_dragging = false;
    if (!g_visible) {
        return;
    }
    if (g_dragBase > 0.5f) {  // it was open before: stay open
        g_open = true;
        SetClickThrough(false);
        StartSpring(1.0f, 0.0f);
    } else {
        HideOverlay(true);
    }
}

// A game, a fullscreen video or a presentation has the screen. Mission Control
// is not wanted there''')

# ---- a three-finger swipe does not start while the fourth finger may come --
rep('''    if (std::hypot(g_axisAccX, g_axisAccY) < AXIS_LOCK_DISTANCE) {
        return;
    }
''', '''    if (std::hypot(g_axisAccX, g_axisAccY) < AXIS_LOCK_DISTANCE) {
        return;
    }
    if (g_linkAlive && FINGER_COUNT == 3 &&
        (NowMs() - g_threeSinceMs < LINK_LANDING_MS || (LinkFresh() && g_link->converging))) {
        return;  // the travel is kept and replayed once it is clear that this is a swipe
    }
''')
rep('''    if (count != FINGER_COUNT) {
        g_hasPreviousCentroid = false;
''', '''    const double touchMs = NowMs();
    if (count == 0 || touchMs - g_lastTouchMs > 400.0) {
        g_localMost = 0;
    }
    g_lastTouchMs = touchMs;
    g_localMost = std::max(g_localMost, count);
    if (g_link) {
        g_link->events = g_link->events + 1;
    }

    if (g_linkAlive && FINGER_COUNT == 3) {
        bool taken = g_localMost >= 4;
        if (LinkFresh()) {
            taken = g_link->most >= 4;
            if (!taken && count >= 4 && g_link->fingers < 4) {
                g_hasPreviousCentroid = false;
                return;  // Pinchdeck has not seen this frame yet: the next one tells
            }
        }
        if (taken) {
            g_hasPreviousCentroid = false;
            CancelSwipe();
            return;
        }
    }

    if (count != FINGER_COUNT) {
        g_hasPreviousCentroid = false;
''')
rep('''        OnSwipeDelta(x - g_previousCentroidX, y - g_previousCentroidY);
    }
''', '''        OnSwipeDelta(x - g_previousCentroidX, y - g_previousCentroidY);
    } else {
        g_threeSinceMs = touchMs;
    }
''')
rep('''    auto pos = physical.PhysicalPosition();
    auto* pointer = AddPointer(point.PointerId());
''', '''    // A finger whose release never reached us must not count in this touch.
    if (g_linkAlive && NowMs() - g_lastTouchMs > 1000.0) {
        for (auto& stale : g_pointers) {
            stale.active = false;
        }
    }

    auto pos = physical.PhysicalPosition();
    auto* pointer = AddPointer(point.PointerId());
''')

# ---- the four-finger gestures of Windows come to us while Pinchdeck runs -----
rep('''    return FINGER_COUNT == 4 ? TouchpadGlobalGestureKinds::FourFingerManipulations
                             : TouchpadGlobalGestureKinds::ThreeFingerManipulations;
}
''', '''    if (FINGER_COUNT == 3 && g_linkAlive) {
        return static_cast<TouchpadGlobalGestureKinds>(
            static_cast<uint32_t>(TouchpadGlobalGestureKinds::ThreeFingerManipulations) | g_extraKinds);
    }
    return FINGER_COUNT == 4 ? TouchpadGlobalGestureKinds::FourFingerManipulations
                             : TouchpadGlobalGestureKinds::ThreeFingerManipulations;
}

// Asks for them, with fewer if this Windows refuses some.
static void ApplyGestures() {
    while (true) {
        try {
            g_controller.SupportedGestures(DesiredGestures());
            break;
        } catch (winrt::hresult_error const& e) {
            if (!g_linkAlive || !g_extraKinds) {
                throw;
            }
            Wh_Log(L"Gesture kinds %u refused: 0x%08X", g_extraKinds, static_cast<unsigned>(e.code()));
            g_extraKinds = g_extraKinds == (LINK_FOUR | LINK_FIVE) ? LINK_FOUR : 0;
        }
    }
    g_requestedGestures = DesiredGestures();
    g_acceptedGestures = g_controller.SupportedGestures();
    if (g_link) {
        g_link->kinds = static_cast<LONG>(static_cast<uint32_t>(g_acceptedGestures));
    }
}
''')
rep('''// What we want the controller to be set to.
''', '''constexpr uint32_t LINK_FOUR = static_cast<uint32_t>(TouchpadGlobalGestureKinds::FourFingerManipulations);
constexpr uint32_t LINK_FIVE = static_cast<uint32_t>(TouchpadGlobalGestureKinds::FiveFingerManipulations);
static uint32_t g_extraKinds = LINK_FOUR | LINK_FIVE;
static TouchpadGlobalGestureKinds g_requestedGestures = TouchpadGlobalGestureKinds::None;
static TouchpadGlobalGestureKinds g_acceptedGestures = TouchpadGlobalGestureKinds::None;

// What we want the controller to be set to.
''')
rep('''        g_controller.SupportedGestures(DesiredGestures());
        g_controller.Enabled(true);
        g_eventsSeen = false;
''', '''        ApplyGestures();
        g_controller.Enabled(true);
        g_eventsSeen = false;
''')
rep('''        if (!g_controller.Enabled() || g_controller.SupportedGestures() != DesiredGestures()) {
            Wh_Log(L"Controller settings were changed by someone else; re-applying.");
            g_controller.SupportedGestures(DesiredGestures());
''', '''        if (!g_controller.Enabled() || g_controller.SupportedGestures() != g_acceptedGestures ||
            DesiredGestures() != g_requestedGestures) {
            Wh_Log(L"Controller settings were changed (by someone else, or Pinchdeck came or went); re-applying.");
            ApplyGestures();
''')
rep('''            // Safety net: the real taskbar must never stay hidden.
''', '''            UpdateLink();

            // Safety net: the real taskbar must never stay hidden.
''')

# ---- what the four fingers did --------------------------------------------
rep('''static void LoadSettings();

DWORD WINAPI TouchpadThreadProc(void*) {''', '''static void SendShowDesktop() {
    INPUT in[4] = {};
    const WORD keys[4] = { VK_LWIN, 'D', 'D', VK_LWIN };
    for (int i = 0; i < 4; i++) {
        in[i].type = INPUT_KEYBOARD;
        in[i].ki.wVk = keys[i];
        in[i].ki.wScan = static_cast<WORD>(MapVirtualKeyW(keys[i], MAPVK_VK_TO_VSC));
        in[i].ki.dwFlags = (i >= 2 ? KEYEVENTF_KEYUP : 0) | (keys[i] == VK_LWIN ? KEYEVENTF_EXTENDEDKEY : 0);
    }
    SendInput(4, in, sizeof(INPUT));
}

static bool IsDesktopInFront() {
    wchar_t cls[64] = {};
    HWND fg = GetForegroundWindow();
    return fg && GetClassNameW(fg, cls, 64) && (!wcscmp(cls, L"WorkerW") || !wcscmp(cls, L"Progman"));
}

// Pinchdeck has decided what the fingers are doing. The swipes do what Windows
// does with four fingers, except that up opens Mission Control, not Task View.
static void OnTouchVerdict(int code) {
    if (!g_linkAlive || FINGER_COUNT != 3) {
        return;
    }
    g_link->action = code;
    g_hasPreviousCentroid = false;
    CancelSwipe();
    if (code == 1) {
        if (g_visible) {
            HideOverlay(false);
        }
        return;
    }
    if (code < 3 || !(static_cast<uint32_t>(g_acceptedGestures) & LINK_FOUR)) {
        return;  // Windows still has the four-finger swipes
    }
    if (code == 3 || code == 4) {
        if (!g_visible) {
            SendWinCtrlKey(code == 3 ? VK_RIGHT : VK_LEFT, 1);  // the desktops follow the fingers
        }
    } else if (code == 5) {
        if (g_visible) {
            return;
        }
        if (g_desktopShown && IsDesktopInFront()) {
            SendShowDesktop();  // brings the windows back
        } else if (!DISABLE_IN_FULLSCREEN || !IsFullscreenAppActive()) {
            // Windows gives the focus only to the program that had the last input: an empty
            // mouse event (no movement, no button) makes that us.
            INPUT nothing{};
            nothing.type = INPUT_MOUSE;
            SendInput(1, &nothing, sizeof(nothing));
            ToggleFromKeyboard();
        }
        g_desktopShown = false;
    } else if (code == 6) {
        if (g_visible) {
            BeginClose(-1);
        } else if (!IsDesktopInFront()) {
            SendShowDesktop();
            g_desktopShown = true;
        }
    }
}

static void LoadSettings();

DWORD WINAPI TouchpadThreadProc(void*) {''')
rep('''    CleanupController();

    StopPrewarm();
''', '''    CleanupController();
    CloseLink();

    StopPrewarm();
''')

io.open(dst, 'w', encoding='utf-8', newline='').write(t.replace('\n', '\r\n'))
print('patched')
