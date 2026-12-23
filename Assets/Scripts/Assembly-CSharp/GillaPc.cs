using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;

public static class GillaPc
{
    public static bool On
    {
        get { return Application.platform != RuntimePlatform.Android; }
    }

    public static string Port
    {
        get
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WebGLPlayer: return "WEB PORT";
                case RuntimePlatform.IPhonePlayer: return "IOS PORT";
                default: return "PC PORT";
            }
        }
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

    private static Matrix4x4 seen;
    private static Vector3 eye;
    private static bool saw;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        saw = false;
        RenderPipelineManager.endCameraRendering -= Look;
        RenderPipelineManager.endCameraRendering += Look;
    }

    private static void Look(ScriptableRenderContext context, Camera cam)
    {
        if (cam != Camera.main) return;
        seen = (cam.projectionMatrix * cam.worldToCameraMatrix).inverse;
        eye = cam.transform.position;
        saw = true;
    }

    // As last drawn
    public static Ray Aim
    {
        get
        {
            Vector2 at = Pointer;
            if (!saw) return Camera.main.ScreenPointToRay(at);
            Vector3 far = seen.MultiplyPoint(new Vector3(at.x / Screen.width * 2f - 1f, at.y / Screen.height * 2f - 1f, 0.5f));
            return new Ray(eye, (far - eye).normalized);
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

    private static readonly RaycastHit[] hits = new RaycastHit[64];
    private static int aimFrame = -1;
    private static int aimLayer;
    private static Collider aimed;

    public static bool Aimed(Collider mine)
    {
        Camera cam = Camera.main;
        if (mine == null || cam == null) return false;
        int layer = mine.gameObject.layer;
        if (aimFrame != Time.frameCount || aimLayer != layer)
        {
            aimFrame = Time.frameCount;
            aimLayer = layer;
            Ray ray = Aim;
            aimed = Nearest(ray, Physics.RaycastNonAlloc(ray, hits, 5f, 1 << layer, QueryTriggerInteraction.Collide), false);
            if (aimed == null) aimed = Nearest(ray, Physics.SphereCastNonAlloc(ray, 0.03f, hits, 5f, 1 << layer, QueryTriggerInteraction.Collide), true);
            Debug.Log("[GillaPc] pressed " + (aimed != null ? aimed.name : "nothing") + ", view moved " + Vector3.Angle(ray.direction, cam.ScreenPointToRay(Pointer).direction).ToString("0.0") + " deg, " + (ray.origin - cam.transform.position).magnitude.ToString("0.00") + " m");
        }
        return aimed == mine;
    }

    private static Collider Nearest(Ray ray, int count, bool beside)
    {
        Collider best = null;
        float least = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i].collider;
            if (!IsButton(c)) continue;
            float far = beside ? Vector3.Cross(ray.direction, c.bounds.center - ray.origin).sqrMagnitude : hits[i].distance;
            if (far >= least) continue;
            least = far;
            best = c;
        }
        return best;
    }

    private static bool IsButton(Collider c)
    {
        return c.TryGetComponent(out PressKey _) || c.TryGetComponent(out GillaDoorButton _)
            || c.TryGetComponent(out GillaModeButton _) || c.TryGetComponent(out GillaSandboxButton _);
    }

    public static void Lock(bool on)
    {
        if (GillaTouch.On) return;
        CursorLockMode want = on ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != want) Cursor.lockState = want;
        Cursor.visible = !on;
    }
}
