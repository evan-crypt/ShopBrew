using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// The app's own buttons
public class GillaTouchPad : MonoBehaviour
{
    private sealed class Button
    {
        public string key;
        public string words;
        public Vector2 at;
        public float size;
        public bool stays;
        public bool on;
    }

    private sealed class Finger
    {
        public Button button;
        public bool stick;
        public bool hold;
        public bool menu;
        public float far;
        public float since;
    }

    private const float StickSize = 132f;
    private const float Still = 10f;
    private const float HoldAfter = 0.22f;
    private const float LookSpeed = 2.5f;

    private readonly Button[] buttons =
    {
        new Button { key = "j", words = "Jump", at = new Vector2(58f, 62f), size = 76f },
        new Button { key = "c", words = "Crouch", at = new Vector2(142f, 50f), size = 62f, stays = true },
        new Button { key = "qe", words = "Grab", at = new Vector2(54f, 146f), size = 62f },
        new Button { key = "!", words = "Attack", at = new Vector2(130f, 126f), size = 62f },
        new Button { key = "h", words = "Run", at = new Vector2(206f, 98f), size = 66f },
        new Button { key = "x", words = "Morph", at = new Vector2(44f, -30f), size = 54f },
        new Button { key = "v", words = "Talk", at = new Vector2(112f, -30f), size = 54f },
        new Button { key = "l", words = "Light", at = new Vector2(180f, -30f), size = 54f },
        new Button { key = "r", words = "Fuse", at = new Vector2(248f, -30f), size = 54f },
    };

    private readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
    private GillaTouch game;
    private GillaModMenu menu;
    private Texture2D disc;
    private GUIStyle style;
    private Vector2 push;
    private string sent = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!GillaModMenu.Wanted) return;
        GameObject go = new GameObject("GillaTouchPad");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaTouchPad>();
    }

    private static float Unit { get { return Mathf.Max(1f, Screen.height / 390f); } }

    private static Vector2 StickAt
    {
        get { Rect safe = Screen.safeArea; return new Vector2(safe.xMin + 90f * Unit, safe.yMin + 88f * Unit); }
    }

    private static Vector2 Place(Button b)
    {
        Rect safe = Screen.safeArea;
        return new Vector2(safe.xMax - b.at.x * Unit, b.at.y < 0f ? safe.yMax + b.at.y * Unit : safe.yMin + b.at.y * Unit);
    }

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        Application.targetFrameRate = 60;
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    private void Update()
    {
        if (game == null)
        {
            game = FindAnyObjectByType<GillaTouch>();
            if (game == null) return;
            game.Begin();
            menu = FindAnyObjectByType<GillaModMenu>();
        }
        foreach (Touch t in Touch.activeTouches)
        {
            if (t.phase == TouchPhase.Began) Down(t);
            if (!fingers.TryGetValue(t.touchId, out Finger f)) continue;
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) Up(t, f);
            else Move(t, f);
        }
        if (Touch.activeTouches.Count == 0 && fingers.Count > 0) Clear();
        SendKeys();
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus && game != null) { Clear(); SendKeys(); }
    }

    private void Clear()
    {
        foreach (KeyValuePair<int, Finger> f in fingers)
        {
            if (f.Value.hold) game.Release();
            if (f.Value.menu) menu.Up(f.Key);
        }
        fingers.Clear();
        push = Vector2.zero;
        foreach (Button b in buttons) if (!b.stays) b.on = false;
    }

    private void Down(Touch t)
    {
        Finger f = new Finger { since = Time.unscaledTime };
        fingers[t.touchId] = f;
        Vector2 p = t.screenPosition;
        if (menu != null && menu.Down(t.touchId, p))
        {
            f.menu = true;
            return;
        }
        foreach (Button b in buttons)
        {
            if ((p - Place(b)).magnitude > b.size * 0.55f * Unit) continue;
            f.button = b;
            b.on = !b.stays || !b.on;
            return;
        }
        f.stick = (p - StickAt).magnitude < StickSize * 0.6f * Unit;
    }

    private void Move(Touch t, Finger f)
    {
        if (f.menu)
        {
            menu.Move(t.touchId, t.screenPosition);
            return;
        }
        if (f.button != null) return;
        if (f.stick)
        {
            push = Vector2.ClampMagnitude((t.screenPosition - StickAt) / (StickSize * 0.5f * Unit), 1f);
            return;
        }
        Vector2 by = t.phase == TouchPhase.Moved ? t.delta / Unit : Vector2.zero;
        f.far += by.magnitude;
        if (f.hold) game.Drag(Spot(t));
        else if (f.far >= Still) game.Look(Pair(by * LookSpeed));
        else if (Time.unscaledTime - f.since >= HoldAfter)
        {
            f.hold = true;
            game.Aim(Spot(t));
        }
    }

    private void Up(Touch t, Finger f)
    {
        fingers.Remove(t.touchId);
        if (f.menu)
        {
            menu.Up(t.touchId);
            return;
        }
        if (f.button != null)
        {
            if (!f.button.stays) f.button.on = false;
            return;
        }
        if (f.stick)
        {
            push = Vector2.zero;
            return;
        }
        if (!f.hold && f.far < Still) game.Aim(Spot(t));
        game.Release();
    }

    private void SendKeys()
    {
        string now = "";
        if (push.magnitude > 0.25f)
        {
            Vector2 d = push.normalized;
            if (d.y > 0.38f) now += "w";
            if (d.y < -0.38f) now += "s";
            if (d.x < -0.38f) now += "a";
            if (d.x > 0.38f) now += "d";
            if (push.magnitude > 0.92f) now += "h";
        }
        foreach (Button b in buttons)
        {
            if (b.on && now.IndexOf(b.key) < 0) now += b.key;
            if (b.key == "h") GillaMods.Firing = b.on;
        }
        if (now == sent) return;
        sent = now;
        game.Keys(now);
    }

    private static string Spot(Touch t)
    {
        return Pair(new Vector2(t.screenPosition.x / Screen.width, 1f - t.screenPosition.y / Screen.height));
    }

    private static string Pair(Vector2 v)
    {
        return v.x.ToString("0.#####", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.#####", CultureInfo.InvariantCulture);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !GorillaSim.DesktopOn) return;
        if (disc == null) disc = GetDisc();
        if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        style.fontSize = Mathf.RoundToInt(13f * Unit);
        Draw(StickAt, StickSize, new Color(0f, 0f, 0f, 0.4f));
        Draw(StickAt + push * 40f * Unit, 54f, new Color(1f, 1f, 1f, 0.65f));
        foreach (Button b in buttons)
        {
            bool shoots = b.key == "h" && GillaMods.Me != null && GillaMods.Me.gun != GillaMods.Gun.None;
            Color idle = shoots ? GillaModMenu.Accent : Color.black;
            idle.a = shoots ? 0.6f : 0.45f;
            Draw(Place(b), b.size, b.on ? new Color(0.44f, 0.75f, 0.45f, 0.8f) : idle);
            GUI.Label(Box(Place(b), b.size * 1.4f), shoots ? "Run\nshoot" : b.words, style);
        }
    }

    private static Rect Box(Vector2 at, float size)
    {
        float s = size * Unit;
        return new Rect(at.x - s * 0.5f, Screen.height - at.y - s * 0.5f, s, s);
    }

    private void Draw(Vector2 at, float size, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(Box(at, size), disc);
        GUI.color = Color.white;
    }

    private static Texture2D GetDisc()
    {
        const int N = 128;
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[N * N];
        for (int i = 0; i < px.Length; i++)
        {
            float far = new Vector2(i % N - 63.5f, i / N - 63.5f).magnitude;
            px[i] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(63.5f - far)));
        }
        t.SetPixels32(px);
        t.Apply(false, true);
        return t;
    }
}
