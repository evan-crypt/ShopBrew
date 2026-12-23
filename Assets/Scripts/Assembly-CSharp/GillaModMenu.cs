using System;
using System.Collections.Generic;
using UnityEngine;

// The app's mod menu
public class GillaModMenu : MonoBehaviour
{
    public static Color Accent { get { return Themes[theme]; } }

    private static readonly Color[] Themes =
    {
        new Color(0.45f, 0.62f, 1f), new Color(0.72f, 0.47f, 1f), new Color(1f, 0.42f, 0.55f),
        new Color(0.34f, 0.88f, 0.62f), new Color(1f, 0.7f, 0.3f), new Color(0.35f, 0.88f, 0.95f)
    };

    private static readonly string[] Tabs = { "Spawn", "Guns", "Players", "Me", "Game", "Fun", "Style" };
    private const string ThemeKey = "Gilla.Mods.Theme";
    private const float Head = 38f;
    private const float Side = 92f;
    private const float Row = 36f;
    private const float Gap = 7f;
    private const int PlexW = 320;
    private const int PlexH = 168;
    private const int Dots = 46;
    private static int theme;

    private bool open;
    private float shown;
    private int tab;
    private readonly float[] scroll = new float[Tabs.Length];
    private readonly float[] tall = new float[Tabs.Length];
    private float unit;
    private Rect window;
    private int finger = -1;
    private Vector2 began;
    private Vector2 last;
    private bool dragging;
    private Vector2? tap;
    private Action todo;
    private float x;
    private float y;
    private float wide;
    private bool inside;
    private Vector2 origin;
    private GUIStyle words;
    private Texture2D plex;
    private Color32[] px;
    private readonly Vector2[] at = new Vector2[Dots];
    private readonly Vector2[] going = new Vector2[Dots];
    private float nextPlex;

    public static bool Wanted
    {
        get
        {
#if GILLA_MODTEST
            return true;
#else
            return Application.platform == RuntimePlatform.IPhonePlayer;
#endif
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!Wanted) return;
        GameObject go = new GameObject("GillaModMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaModMenu>();
    }

    private void Awake()
    {
        theme = Mathf.Clamp(PlayerPrefs.GetInt(ThemeKey, 0), 0, Themes.Length - 1);
        for (int i = 0; i < Dots; i++)
        {
            at[i] = new Vector2(UnityEngine.Random.value * PlexW, UnityEngine.Random.value * PlexH);
            going[i] = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(5f, 14f);
        }
    }

    // ---- touches, top left origin ----

    private static Vector2 Flip(Vector2 p) { return new Vector2(p.x, Screen.height - p.y); }

    private Rect Tab
    {
        get
        {
            Rect safe = Screen.safeArea;
            return new Rect(safe.center.x - 40f * unit, Screen.height - safe.yMax + 6f * unit, 80f * unit, 30f * unit);
        }
    }

    public bool Down(int id, Vector2 screen)
    {
        if (!GorillaSim.DesktopOn) return false;
        Vector2 p = Flip(screen);
        if (!open)
        {
            if (!Grow(Tab, 6f * unit).Contains(p)) return false;
            open = true;
            finger = -2;
            return true;
        }
        if (!window.Contains(p)) return false;
        if (finger >= 0) return true;
        finger = id;
        began = last = p;
        dragging = false;
        return true;
    }

    public void Move(int id, Vector2 screen)
    {
        if (id != finger) return;
        Vector2 p = Flip(screen);
        if (!dragging && (p - began).magnitude > 9f * unit) dragging = true;
        if (dragging && began.x > window.x + Side * unit) scroll[tab] -= (p.y - last.y) / unit;
        last = p;
    }

    public void Up(int id)
    {
        if (id != finger) return;
        if (!dragging) tap = last;
        finger = -1;
    }

    private static Rect Grow(Rect r, float by) { return new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f); }

    private void Update()
    {
        unit = Mathf.Max(1f, Screen.height / 390f);
        shown = Mathf.MoveTowards(shown, open ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        if (todo != null)
        {
            Action now = todo;
            todo = null;
            try { now(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (GillaMods.Me != null) GillaMods.Me.Say("That didn't work here");
            }
        }
        if (shown > 0f && Time.unscaledTime >= nextPlex) DrawPlexus();
    }

    // ---- plexus ----

    private void DrawPlexus()
    {
        float dt = Mathf.Min(0.1f, Time.unscaledTime - nextPlex + 0.033f);
        nextPlex = Time.unscaledTime + 0.033f;
        if (plex == null)
        {
            plex = new Texture2D(PlexW, PlexH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            px = new Color32[PlexW * PlexH];
        }
        Color a = Accent;
        for (int py = 0; py < PlexH; py++)
        {
            float t = py / (float)PlexH;
            Color32 row = Color.Lerp(new Color(0.035f, 0.04f, 0.07f), new Color(0.05f + a.r * 0.1f, 0.05f + a.g * 0.1f, 0.08f + a.b * 0.1f), t);
            for (int i = py * PlexW, end = i + PlexW; i < end; i++) px[i] = row;
        }
        for (int i = 0; i < Dots; i++)
        {
            at[i] += going[i] * dt;
            if (at[i].x < 0f || at[i].x > PlexW) { going[i].x = -going[i].x; at[i].x = Mathf.Clamp(at[i].x, 0f, PlexW); }
            if (at[i].y < 0f || at[i].y > PlexH) { going[i].y = -going[i].y; at[i].y = Mathf.Clamp(at[i].y, 0f, PlexH); }
        }
        const float Near = 58f;
        for (int i = 0; i < Dots; i++)
        {
            for (int k = i + 1; k < Dots; k++)
            {
                float far = (at[i] - at[k]).magnitude;
                if (far < Near) Line(at[i], at[k], a, (1f - far / Near) * 0.5f);
            }
        }
        for (int i = 0; i < Dots; i++)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    Blend((int)at[i].x + dx, (int)at[i].y + dy, a, Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / 2.4f) * 0.9f);
        }
        plex.SetPixels32(px);
        plex.Apply(false);
    }

    private void Line(Vector2 from, Vector2 to, Color c, float strength)
    {
        Vector2 by = to - from;
        int steps = Mathf.Max(1, (int)Mathf.Max(Mathf.Abs(by.x), Mathf.Abs(by.y)));
        bool flat = Mathf.Abs(by.x) >= Mathf.Abs(by.y);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = from + by * (i / (float)steps);
            float v = flat ? p.y : p.x;
            int low = Mathf.FloorToInt(v);
            float part = v - low;
            if (flat) { Blend((int)p.x, low, c, strength * (1f - part)); Blend((int)p.x, low + 1, c, strength * part); }
            else { Blend(low, (int)p.y, c, strength * (1f - part)); Blend(low + 1, (int)p.y, c, strength * part); }
        }
    }

    private void Blend(int bx, int by, Color c, float k)
    {
        if (k <= 0f || bx < 0 || by < 0 || bx >= PlexW || by >= PlexH) return;
        int i = by * PlexW + bx;
        px[i] = Color32.Lerp(px[i], c, k);
    }

    // ---- drawing ----

    private void OnGUI()
    {
        GUI.depth = -10;
        if (Event.current.type != EventType.Repaint || !GorillaSim.DesktopOn || GillaMods.Me == null) return;
        if (words == null) words = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Clip };
        if (shown < 1f)
        {
            Rect b = Tab;
            Fill(b, new Color(0.04f, 0.05f, 0.09f, 0.82f * (1f - shown)), 15f);
            Edge(b, With(Accent, 0.9f * (1f - shown)), 15f);
            Write(b, "MODS", 14f, new Color(1f, 1f, 1f, 1f - shown), TextAnchor.MiddleCenter, true);
            if (GillaMods.Me.gun != GillaMods.Gun.None) Write(new Rect(b.x - 80f * unit, b.yMax + 2f * unit, b.width + 160f * unit, 18f * unit), GillaMods.GunName(GillaMods.Me.gun) + " gun: hold Run", 11f, With(Color.white, 0.85f * (1f - shown)), TextAnchor.MiddleCenter, false);
        }
        if (shown > 0f) DrawWindow();
        else if (GillaMods.Me.Said.Length > 0) Toast(Screen.safeArea.center.x, Screen.height - Screen.safeArea.yMax + 60f * unit);
        tap = null;
    }

    private void DrawWindow()
    {
        Rect safe = Screen.safeArea;
        float w = Mathf.Min(560f, safe.width / unit - 24f) * unit, h = Mathf.Min(318f, Screen.height / unit - 20f) * unit;
        float slide = (1f - shown) * 24f * unit;
        window = new Rect(safe.center.x - w * 0.5f, (Screen.height - h) * 0.5f - slide, w, h);
        GUI.color = With(Color.white, shown);
        GUI.DrawTexture(window, plex != null ? plex : (Texture)Texture2D.blackTexture, ScaleMode.StretchToFill, true, 0f, With(Color.white, 0.94f * shown), 0f, 16f * unit);
        Edge(window, With(Accent, 0.55f), 16f);

        Rect top = new Rect(window.x, window.y, w, Head * unit);
        Write(new Rect(top.x + 16f * unit, top.y, 200f * unit, top.height), "Gilla mods", 17f, Color.white, TextAnchor.MiddleLeft, true);
        string news = GillaMods.Me.Said;
        if (news.Length == 0) news = Room();
        Write(new Rect(top.x + 130f * unit, top.y, w - 190f * unit, top.height), news, 12f, With(Color.white, 0.7f), TextAnchor.MiddleRight, false);
        Rect shut = new Rect(top.xMax - 42f * unit, top.y + 5f * unit, 32f * unit, 28f * unit);
        Fill(shut, With(Color.white, 0.1f), 9f);
        Write(shut, "X", 14f, Color.white, TextAnchor.MiddleCenter, true);
        if (Hit(Grow(shut, 5f * unit))) todo = () => open = false;

        for (int i = 0; i < Tabs.Length; i++)
        {
            Rect r = new Rect(window.x + 10f * unit, window.y + (Head + 2f + i * 38f) * unit, (Side - 18f) * unit, 34f * unit);
            if (i == tab) Fill(r, With(Accent, 0.9f), 9f);
            else Fill(r, With(Color.white, 0.07f), 9f);
            Write(r, Tabs[i], 13f, i == tab ? new Color(0.03f, 0.04f, 0.08f) : With(Color.white, 0.88f), TextAnchor.MiddleCenter, i == tab);
            int to = i;
            if (Hit(r)) todo = () => tab = to;
        }

        Rect area = new Rect(window.x + Side * unit, window.y + Head * unit, w - (Side + 10f) * unit, h - (Head + 10f) * unit);
        float most = Mathf.Max(0f, tall[tab] - area.height / unit);
        scroll[tab] = Mathf.Clamp(scroll[tab], 0f, most);
        GUI.BeginGroup(area);
        inside = true;
        origin = area.position;
        x = 0f;
        y = 2f - scroll[tab];
        wide = area.width / unit - (most > 0f ? 9f : 0f);
        switch (tab)
        {
            case 0: SpawnTab(); break;
            case 1: GunsTab(); break;
            case 2: PlayersTab(); break;
            case 3: MeTab(); break;
            case 4: GameTab(); break;
            case 5: FunTab(); break;
            default: StyleTab(); break;
        }
        tall[tab] = y + scroll[tab] + 4f;
        inside = false;
        GUI.EndGroup();
        if (most > 0f)
        {
            float bar = area.height * area.height / unit / tall[tab];
            Fill(new Rect(area.xMax - 4f * unit, area.y + (area.height - bar) * scroll[tab] / most, 3f * unit, bar), With(Accent, 0.7f), 1.5f);
        }
        GUI.color = Color.white;
    }

    private static string Room()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Runner == null || !boot.Runner.IsRunning) return "Offline: only you see it";
        int others = GillaMods.Me.Others().Count;
        return others == 0 ? "Online, just you" : "Online with " + others + (others == 1 ? " other" : " others");
    }

    private void Toast(float middle, float top)
    {
        Rect r = new Rect(middle - 130f * unit, top, 260f * unit, 28f * unit);
        Fill(r, new Color(0.04f, 0.05f, 0.09f, 0.85f), 14f);
        Write(r, GillaMods.Me.Said, 13f, Color.white, TextAnchor.MiddleCenter, false);
    }

    private static Color With(Color c, float a) { c.a *= a; return c; }

    private void Fill(Rect r, Color c, float round)
    {
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, With(c, shown > 0f && window.Overlaps(r) || inside ? Mathf.Max(shown, 0.01f) : 1f), 0f, round * unit);
    }

    private void Edge(Rect r, Color c, float round)
    {
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, Mathf.Max(1f, 1.2f * unit), round * unit);
    }

    private void Write(Rect r, string text, float size, Color c, TextAnchor how, bool bold)
    {
        words.fontSize = Mathf.RoundToInt(size * unit);
        words.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        words.alignment = how;
        words.normal.textColor = c;
        GUI.Label(r, text, words);
    }

    private bool Hit(Rect r)
    {
        if (!tap.HasValue || todo != null) return false;
        Vector2 p = tap.Value - (inside ? origin : Vector2.zero);
        if (inside && (p.y < 0f || p.x < 0f)) return false;
        return r.Contains(p);
    }

    // ---- widgets ----

    private void Title(string text)
    {
        if (x > 0f) Next();
        Write(new Rect(4f * unit, y * unit, wide * unit, 24f * unit), text, 13f, Accent, TextAnchor.MiddleLeft, true);
        y += 25f;
    }

    private void Next()
    {
        x = 0f;
        y += Row + Gap;
    }

    private Rect Cell(int across)
    {
        float w = (wide - Gap * (across - 1)) / across;
        if (x + w > wide + 1f) Next();
        Rect r = new Rect(x * unit, y * unit, w * unit, Row * unit);
        x += w + Gap;
        return r;
    }

    private void Press(int across, string text, Action act, bool lit = false)
    {
        Rect r = Cell(across);
        Fill(r, lit ? With(Accent, 0.9f) : With(Color.white, 0.11f), 9f);
        Write(r, text, text.Length > 15 && across > 2 ? 11f : 13f, lit ? new Color(0.03f, 0.04f, 0.08f) : Color.white, TextAnchor.MiddleCenter, lit);
        if (Hit(r)) todo = act;
    }

    private void Switch(int across, string text, bool on, Action<bool> set)
    {
        Rect r = Cell(across);
        Fill(r, With(Color.white, on ? 0.17f : 0.09f), 9f);
        Write(new Rect(r.x + 11f * unit, r.y, r.width - 56f * unit, r.height), text, 13f, Color.white, TextAnchor.MiddleLeft, false);
        Rect track = new Rect(r.xMax - 44f * unit, r.center.y - 9f * unit, 34f * unit, 18f * unit);
        Fill(track, on ? Accent : With(Color.white, 0.22f), 9f);
        Fill(new Rect(on ? track.xMax - 16f * unit : track.x + 2f * unit, track.y + 2f * unit, 14f * unit, 14f * unit), Color.white, 7f);
        if (Hit(r)) todo = () => set(!on);
    }

    private void Step(string text, string value, Action less, Action more)
    {
        if (x > 0f) Next();
        Rect r = Cell(1);
        Fill(r, With(Color.white, 0.09f), 9f);
        Write(new Rect(r.x + 11f * unit, r.y, r.width * 0.5f, r.height), text, 13f, Color.white, TextAnchor.MiddleLeft, false);
        Rect plus = new Rect(r.xMax - 42f * unit, r.y + 4f * unit, 38f * unit, 28f * unit);
        Rect mid = new Rect(plus.x - 62f * unit, r.y, 62f * unit, r.height);
        Rect minus = new Rect(mid.x - 38f * unit, plus.y, 38f * unit, plus.height);
        Fill(minus, With(Color.white, 0.14f), 8f);
        Fill(plus, With(Color.white, 0.14f), 8f);
        Write(minus, "-", 17f, Color.white, TextAnchor.MiddleCenter, true);
        Write(plus, "+", 17f, Color.white, TextAnchor.MiddleCenter, true);
        Write(mid, value, 13f, Accent, TextAnchor.MiddleCenter, true);
        if (Hit(minus)) todo = less;
        else if (Hit(plus)) todo = more;
    }

    private void Note(string text)
    {
        if (x > 0f) Next();
        Write(new Rect(4f * unit, y * unit, wide * unit, 20f * unit), text, 11.5f, With(Color.white, 0.65f), TextAnchor.MiddleLeft, false);
        y += 23f;
    }

    // ---- tabs ----

    private void SpawnTab()
    {
        GillaMods m = GillaMods.Me;
        string name = m.picked != null ? m.picked.name : "nothing";
        Press(2, "Spawn " + name, m.SpawnFront, true);
        Switch(2, "Spawn gun", m.gun == GillaMods.Gun.Spawn, on => m.gun = on ? GillaMods.Gun.Spawn : GillaMods.Gun.None);
        Press(4, "x1", () => m.spawnMany = 1, m.spawnMany == 1);
        Press(4, "x5", () => m.spawnMany = 5, m.spawnMany == 5);
        Press(4, "x10", () => m.spawnMany = 10, m.spawnMany == 10);
        Press(4, "Clear mine", m.ClearMine);
        Note(m.gun == GillaMods.Gun.Spawn ? "Close this, look somewhere, and hold Run to spawn there." : "Pick a thing, then spawn it in front of you or use the gun.");
        Title("Things");
        foreach (GillaMods.Thing t in m.things) if (t.monster == null) Pick(m, t);
        Title("Monsters");
        foreach (GillaMods.Thing t in m.things) if (t.monster != null) Pick(m, t);
        if (x > 0f) Next();
    }

    private void Pick(GillaMods m, GillaMods.Thing t)
    {
        Press(3, t.name, () => m.picked = t, m.picked == t);
    }

    private void GunsTab()
    {
        GillaMods m = GillaMods.Me;
        Note("Pick a gun, close this, look at a target, and hold Run.");
        foreach (GillaMods.Gun g in Enum.GetValues(typeof(GillaMods.Gun)))
        {
            GillaMods.Gun mine = g;
            Press(3, GillaMods.GunName(g), () => m.gun = mine, m.gun == g);
        }
        if (x > 0f) Next();
        Switch(1, "Rapid fire while Run is held", m.rapid, on => m.rapid = on);
        Next();
        Note("The spawn and monster guns use what's picked in Spawn.");
    }

    private void PlayersTab()
    {
        GillaMods m = GillaMods.Me;
        List<NetworkApe> others = m.Others();
        Title("Who");
        Press(3, "Everyone", () => m.everyone = true, m.everyone);
        foreach (NetworkApe ape in others)
        {
            Fusion.PlayerRef who = ape.Object.StateAuthority;
            Press(3, GillaMods.NameOf(ape), () => { m.target = who; m.everyone = false; }, !m.everyone && m.target == who);
        }
        if (others.Count == 0) Note("Nobody else is in the room yet.");
        Title("Do to them");
        Press(3, "Launch up", () => m.Tell(GillaMods.Do.Launch, Vector3.up * 14f, "Launched"));
        Press(3, "Knock down", () => m.Tell(GillaMods.Do.Knock, new Vector3(UnityEngine.Random.Range(-4f, 4f), 2f, UnityEngine.Random.Range(-4f, 4f)), "Knocked down"));
        Press(3, "Freeze 5 s", () => m.Tell(GillaMods.Do.Freeze, Vector3.right * 5f, "Froze"));
        Press(3, "Bring here", m.Bring);
        Press(3, "Giant", () => m.Tell(GillaMods.Do.Size, Vector3.right * 2.5f, "Grew"));
        Press(3, "Tiny", () => m.Tell(GillaMods.Do.Size, Vector3.right * 0.25f, "Shrank"));
        Press(3, "Normal size", () => m.Tell(GillaMods.Do.Size, Vector3.right, "Reset"));
        Press(3, "Moon gravity", () => m.Tell(GillaMods.Do.Gravity, Vector3.right * 0.25f, "Moon gravity for"));
        Press(3, "Normal gravity", () => m.Tell(GillaMods.Do.Gravity, Vector3.right, "Reset"));
        Press(3, "Paint", () => { Color c = Color.HSVToRGB(UnityEngine.Random.value, 0.85f, 1f); m.Tell(GillaMods.Do.Paint, new Vector3(c.r, c.g, c.b), "Painted"); });
        Press(3, "To monster", () => { GillaMods.Thing t = m.picked != null && m.picked.monster != null ? m.picked : m.things.Find(q => q.monster != null); if (t != null) m.Tell(GillaMods.Do.Monster, Vector3.right * t.number, t.name + ":"); });
        Press(3, "Back to ape", () => m.Tell(GillaMods.Do.Monster, Vector3.zero, "Back to ape:"));
        Title("Orbit");
        Switch(2, "Orbit player", m.Orbiting, m.SetOrbit);
        Press(2, "Teleport to them", m.GoTo);
        Step("Distance", m.orbitWide.ToString("0.0") + " m", () => m.orbitWide = Mathf.Max(0.6f, m.orbitWide - 0.4f), () => m.orbitWide = Mathf.Min(10f, m.orbitWide + 0.4f));
        Step("Speed", m.orbitFast.ToString("0.0"), () => m.orbitFast = Mathf.Max(0.2f, m.orbitFast - 0.3f), () => m.orbitFast = Mathf.Min(8f, m.orbitFast + 0.3f));
    }

    private void MeTab()
    {
        GillaMods m = GillaMods.Me;
        Title("Moving");
        Switch(2, "Fly through walls", m.Flying, m.SetFly);
        Switch(2, "Speed boost", m.Fast, on => m.Fast = on);
        Switch(2, "Super jump", m.Jumpy, on => m.Jumpy = on);
        Switch(2, "Teleport gun", m.gun == GillaMods.Gun.Teleport, on => m.gun = on ? GillaMods.Gun.Teleport : GillaMods.Gun.None);
        Title("Gravity");
        Press(4, "Normal", () => m.MyGravity(1f));
        Press(4, "Moon", () => m.MyGravity(0.25f));
        Press(4, "None", () => m.MyGravity(0f));
        Press(4, "Upside down", () => m.MyGravity(-0.4f));
        Title("Size (everyone sees it)");
        foreach (float s in new[] { 0.1f, 0.3f, 0.6f, 1f, 1.5f, 2f, 3f })
        {
            float size = s;
            Press(4, s + "x", () => m.SetSize(size), Mathf.Approximately(MonsterPlayer.ApeSize, s));
        }
        Title("Be a monster");
        Press(3, "Ape", () => GillaMods.Got(GillaMods.Do.Monster, Vector3.zero), !MonsterPlayer.IsMonster);
        foreach (GillaMods.Thing t in m.things)
        {
            if (t.monster == null) continue;
            int n = t.number;
            Press(3, t.name, () => GillaMods.Got(GillaMods.Do.Monster, Vector3.right * n), MonsterPlayer.Current == n);
        }
        if (x > 0f) Next();
    }

    private void GameTab()
    {
        GillaMods m = GillaMods.Me;
        Title("Move the whole room to");
        foreach (NetworkBootstrap.Lobby kind in Enum.GetValues(typeof(NetworkBootstrap.Lobby)))
        {
            NetworkBootstrap.Lobby to = kind;
            Press(4, kind == NetworkBootstrap.Lobby.Splash ? "Splash" : kind.ToString(), () => m.MoveRoom(to), NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.Kind == kind);
        }
        Title("Next mode (Be the Monster rooms)");
        string[] modes = { "1 monster", "Infection", "Shapeshifter", "2 monsters" };
        GillaModeRound round = GillaModeRound.Current;
        for (int i = 0; i < modes.Length; i++)
        {
            byte mode = (byte)i;
            string name = modes[i];
            Press(4, name, () => m.Panel(GillaModeRound.AskMode, mode, "Next mode: " + name), round != null && round.Live && round.PanelModeNow == i);
        }
        Title("Round");
        Press(3, "Start now", () => m.Panel(GillaModeRound.AskStart, 1, "Starting the hunt"));
        Press(3, "Apes win", () => m.Panel(GillaModeRound.AskEnd, GillaModeRound.ApesWin, "Apes win"));
        Press(3, "Monster wins", () => m.Panel(GillaModeRound.AskEnd, GillaModeRound.MonsterWins, "Monster wins"));
        Press(3, "I'm the monster", m.PickMe);
        Press(3, "Pick player", () => { if (m.Target != null) m.PickMonster(m.target, GillaMods.NameOf(m.Target) + " is next"); else m.Say("Pick a player in Players first"); });
        Press(3, "Random monster", () => m.Panel(GillaModeRound.AskDraw, 0, "Random again"));
        Title("Hunt length");
        foreach (int min in new[] { 1, 3, 5, 10, 30 })
        {
            int to = min;
            Press(5, min + " min", () => m.Panel(GillaModeRound.AskMinutes, (byte)to, to + " minute hunts"));
        }
        Title("Map");
        string[] maps = { "Map 1", "Map 2", "Map 3", "Map 4" };
        GillaMapVote vote = GillaMapVote.Instance;
        for (int i = 0; i < GillaModeRound.MapsHere && i < maps.Length; i++)
        {
            byte map = (byte)i;
            string name = vote != null && vote.maps != null && i < vote.maps.Length && !string.IsNullOrEmpty(vote.maps[i].label) ? vote.maps[i].label : maps[i];
            Press(4, name, () => m.Panel(GillaModeRound.AskMap, map, "Next map: " + name), round != null && round.Live && round.PanelMapNow == i);
        }
        if (x > 0f) Next();
    }

    private void FunTab()
    {
        GillaMods m = GillaMods.Me;
        Title("Toggles");
        Switch(2, "Rain " + (m.picked != null ? m.picked.name.ToLowerInvariant() : ""), m.rain, on => m.rain = on);
        Switch(2, "Halo of things", m.halo, m.SetHalo);
        Switch(2, "Rainbow fur", m.rainbow, on => m.rainbow = on);
        Switch(2, "Pulsing size", m.pulse, on => { m.pulse = on; if (!on) m.SetSize(1f); });
        Title("Right now");
        Press(3, "Confetti", () => m.Party(GillaMods.Fx.Confetti));
        Press(3, "Fireworks", () => m.Party(GillaMods.Fx.Firework));
        Press(3, "Everyone up", () => { bool was = m.everyone; m.everyone = true; m.Tell(GillaMods.Do.Launch, Vector3.up * 14f, "Launched"); m.everyone = was; });
        Press(3, "Open doors", () => { foreach (GillaDoor d in FindObjectsByType<GillaDoor>(FindObjectsSortMode.None)) if (!d.IsOpen && !d.Busy) d.Press(); m.Say("Doors open"); });
        Press(3, "Shut doors", () => { GillaDoor.CloseAll(); m.Say("Doors shut"); });
        Press(3, "Fix doors", () => { GillaDoor.ResetAll(); m.Say("Doors fixed"); });
        Press(2, "Remove all monsters", m.ClearMonsters);
        Press(2, "Remove my things", m.ClearMine);
        Next();
        Note("Rain falls on whoever's picked in Players, or on you if you're alone.");
    }

    private void StyleTab()
    {
        Title("Colour");
        for (int i = 0; i < Themes.Length; i++)
        {
            Rect r = Cell(6);
            Fill(r, Themes[i], 9f);
            if (i == theme) Edge(r, Color.white, 9f);
            int to = i;
            if (Hit(r)) todo = () => { theme = to; PlayerPrefs.SetInt(ThemeKey, to); PlayerPrefs.Save(); };
        }
        Next();
        Title("Reset");
        Press(1, "Turn everything off", GillaMods.Me.AllOff);
        Next();
        Note("Others see your mods only if they have this version of the game.");
    }
}
