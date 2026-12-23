using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public static class GillaPc
{
    public static bool On
    {
        get { return !Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer; }
    }

    public static bool Locked
    {
        get { return GillaTouch.On || Cursor.lockState == CursorLockMode.Locked; }
    }

    public static Vector2 Pointer
    {
        get
        {
            if (GillaTouch.Aiming) return GillaTouch.Point;
            if (Locked) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        }
    }

    private static bool Ready
    {
        get { return On && Locked && !GillaFreecam.On && Keyboard.current != null && Mouse.current != null; }
    }

    public static bool Shift { get { return Ready && Keyboard.current.xKey.isPressed; } }

    public static bool Talk { get { return Ready && Keyboard.current.vKey.isPressed; } }

    public static float Trigger { get { return Ready && Mouse.current.rightButton.isPressed ? 1f : 0f; } }

    public static float Grip(XRNode hand)
    {
        int held = MonsterPlayer.TestGrips;
        return held > 0 && (held & (hand == XRNode.LeftHand ? 1 : 2)) != 0 ? 1f : 0f;
    }

    public static bool Click(XRNode hand)
    {
        if (!Ready) return false;
        return hand == XRNode.LeftHand ? Keyboard.current.spaceKey.isPressed : GorillaSim.CrouchHeld;
    }

    public static void Lock(bool on)
    {
        if (GillaTouch.On) return;
        CursorLockMode want = on ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != want) Cursor.lockState = want;
        Cursor.visible = !on;
    }
}
