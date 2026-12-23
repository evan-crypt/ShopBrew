using UnityEngine;
using UnityEngine.InputSystem;

public class GillaPcHud : MonoBehaviour
{
    private const string Keys =
        "WASD  move\nMouse  look\nShift  sprint\nSpace  jump\nC  crouch\n" +
        "Click  press / grab\nQ / E  left / right hand grab\nRight click  monster attack / throw\nX  shapeshift\nV  talk (push to talk)\nScroll  turn shop drums\n" +
        "L  headlamp\nR  light dynamite\n[ / ]  look speed\nM  menu\nH  hide this help\nEsc  free the mouse";

    private bool help = true;
    private GUIStyle text;
    private GUIStyle big;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) help = !help;
    }

    private void OnGUI()
    {
        if (GillaTouch.On || Event.current.type != EventType.Repaint) return;
        if (text == null)
        {
            text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = false };
            big = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        float unit = Mathf.Max(1f, Screen.height / 720f);
        text.fontSize = Mathf.RoundToInt(14f * unit);
        big.fontSize = Mathf.RoundToInt(26f * unit);
        if (help)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(6f * unit, 6f * unit, 250f * unit, 300f * unit), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Write(new Rect(14f * unit, 14f * unit, 420f * unit, 440f * unit), Keys, text);
        }
        if (GillaPc.Locked)
        {
            float dot = 4f * unit;
            Box((Screen.width - dot) * 0.5f, (Screen.height - dot) * 0.5f, dot, new Color(1f, 1f, 1f, 0.8f));
        }
        else if (!ModMenu.DeskShowing && !GillaFreecam.On)
        {
            Write(new Rect(0f, Screen.height * 0.7f, Screen.width, 60f * unit), "CLICK TO PLAY", big);
        }
    }

    private static void Box(float x, float y, float size, Color color)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, size + 2f, size + 2f), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, size, size), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private static void Write(Rect at, string words, GUIStyle style)
    {
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(at.x + 1f, at.y + 1f, at.width, at.height), words, style);
        style.normal.textColor = Color.white;
        GUI.Label(at, words, style);
    }
}
