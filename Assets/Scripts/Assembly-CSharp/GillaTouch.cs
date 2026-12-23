using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// The page sends touches
public class GillaTouch : MonoBehaviour
{
    public static bool On { get; private set; }
    public static bool Aiming { get; private set; }
    public static Vector2 Point { get; private set; }

    private static readonly Key[] keys = { Key.W, Key.A, Key.S, Key.D, Key.LeftShift, Key.Space, Key.C, Key.Q, Key.E, Key.X, Key.V, Key.L, Key.R, Key.M };
    private const string Letters = "wasdhjcqexvlrm";

    private int held;
    private int fresh;
    private int sent = -1;
    private Vector2 look;
    private bool down;
    private bool tapped;
    private bool attack;
    private int let;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GillaTouch");
        DontDestroyOnLoad(go);
        go.AddComponent<GillaTouch>();
    }

    public void Begin()
    {
        On = true;
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
        Application.targetFrameRate = -1;
    }

    public void Keys(string now)
    {
        int bits = 0;
        for (int i = 0; i < Letters.Length; i++) if (now.IndexOf(Letters[i]) >= 0) bits |= 1 << i;
        attack = now.IndexOf('!') >= 0;
        fresh |= bits & ~held;
        held = bits;
    }

    public void Look(string by)
    {
        look += Read(by);
    }

    public void Aim(string at)
    {
        SetPoint(at);
        down = true;
        tapped = true;
    }

    public void Drag(string at)
    {
        SetPoint(at);
    }

    public void Release()
    {
        down = false;
    }

    private static void SetPoint(string at)
    {
        Vector2 p = Read(at);
        Point = new Vector2(p.x * Screen.width, (1f - p.y) * Screen.height);
    }

    private static Vector2 Read(string pair)
    {
        string[] p = pair.Split(',');
        return new Vector2(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture));
    }

    private void Update()
    {
        if (!On || Keyboard.current == null || Mouse.current == null) return;
        int bits = held | fresh;
        fresh = 0;
        if (bits != sent)
        {
            KeyboardState state = new KeyboardState();
            for (int i = 0; i < keys.Length; i++) if ((bits & (1 << i)) != 0) state.Set(keys[i], true);
            InputSystem.QueueStateEvent(Keyboard.current, state);
            sent = bits;
        }
        bool press = down || tapped;
        tapped = false;
        // Point outlives press
        let = press ? 3 : Mathf.Max(0, let - 1);
        Aiming = let > 0;
        MouseState mouse = new MouseState { position = Aiming ? Point : new Vector2(Screen.width, Screen.height) * 0.5f, delta = look };
        look = Vector2.zero;
        InputSystem.QueueStateEvent(Mouse.current, mouse.WithButton(MouseButton.Left, press).WithButton(MouseButton.Right, attack));
    }
}
