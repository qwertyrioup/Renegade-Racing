using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class RRMobileControls : MonoBehaviour
{
    public static bool Accelerate, Brake, TiltLeft, TiltRight;
    public Camera raceCamera;
    public Texture2D[] arrows;
    public Texture2D jumpArt;
    public Font labelFont;
    private static bool jump;
    private bool pointerDriven, jumpHeld;
    private GUIStyle jumpStyle;

    private readonly struct Layout
    {
        public readonly Rect Up, Down, Left, Right, Jump;

        public Layout(Rect stage, Rect safe)
        {
            const float size = 46, gap = 7;
            float left = Mathf.Max(0, (safe.xMin - stage.xMin) * 700 / stage.width) + 14;
            float right = Mathf.Min(700, (safe.xMax - stage.xMin) * 700 / stage.width) - 14;
            // Keep the minimap and mission strip clear below the controls.
            float row = Mathf.Min(348, (stage.yMax - safe.yMin) * 400 / stage.height - 12) - size;
            Left = new Rect(left, row, size, size);
            Jump = new Rect(Left.xMax + gap, row, 70, size);
            Right = new Rect(Jump.xMax + gap, row, size, size);
            Down = new Rect(right - size, row, size, size);
            Up = new Rect(Down.x, row - size - gap, size, size);
        }
    }

    public static void RequestJump() => jump = true;
    public static bool ConsumeJump() { bool result = jump; jump = false; return result; }

    private void Update()
    {
        if (!raceCamera) return;
        int buttons = 0;
#if ENABLE_INPUT_SYSTEM
        if (Time.timeScale > 0)
        {
            if (Touchscreen.current != null)
                foreach (var touch in Touchscreen.current.touches)
                    if (touch.press.isPressed) buttons |= Hit(touch.position.ReadValue());
            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
                buttons |= Hit(Mouse.current.position.ReadValue());
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Time.timeScale > 0)
        {
            foreach (var touch in Input.touches)
                if (touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled)
                    buttons |= Hit(touch.position);
            if (Input.GetMouseButton(0)) buttons |= Hit(Input.mousePosition);
        }
#endif
        if (buttons == 0 && !pointerDriven) return;
        Accelerate = (buttons & 1) != 0;
        Brake = (buttons & 2) != 0;
        TiltLeft = (buttons & 4) != 0;
        TiltRight = (buttons & 8) != 0;
        bool jumpPressed = (buttons & 16) != 0;
        if (jumpPressed && !jumpHeld) RequestJump();
        jumpHeld = jumpPressed;
        pointerDriven = buttons != 0;
    }

    private int Hit(Vector2 screen)
    {
        Rect stage = RRCameraAndHUD.HudRect(raceCamera);
        if (!stage.Contains(screen) || !Screen.safeArea.Contains(screen)) return 0;
        var layout = new Layout(stage, Screen.safeArea);
        Vector2 point = new Vector2((screen.x - stage.x) * 700 / stage.width,
            (stage.yMax - screen.y) * 400 / stage.height);
        if (layout.Up.Contains(point)) return 1;
        if (layout.Down.Contains(point)) return 2;
        if (layout.Left.Contains(point)) return 4;
        if (layout.Right.Contains(point)) return 8;
        return layout.Jump.Contains(point) ? 16 : 0;
    }

    private void OnDisable()
    {
        if (pointerDriven) Accelerate = Brake = TiltLeft = TiltRight = false;
        pointerDriven = jumpHeld = jump = false;
    }

    private void OnGUI()
    {
        if (!raceCamera || Event.current.type != EventType.Repaint) return;
        Rect stage = RRCameraAndHUD.HudRect(raceCamera);
        if (stage.width <= 0 || stage.height <= 0) return;
        var layout = new Layout(stage, Screen.safeArea);
        Matrix4x4 original = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(stage.x, Screen.height - stage.yMax, 0),
            Quaternion.identity, new Vector3(stage.width / 700, stage.height / 400, 1));
        if (arrows != null && arrows.Length == 4)
        {
            DrawButton(layout.Up, arrows[0], Accelerate);
            DrawButton(layout.Down, arrows[1], Brake);
            DrawButton(layout.Left, arrows[2], TiltLeft);
            DrawButton(layout.Right, arrows[3], TiltRight);
        }
        if (jumpArt) DrawJump(layout.Jump);
        GUI.matrix = original;
    }

    private void DrawJump(Rect rect)
    {
        Rect face = DrawButton(rect, jumpArt, jumpHeld);
        if (jumpStyle == null)
        {
            jumpStyle = new GUIStyle(GUI.skin.label)
            {
                font = labelFont, fontSize = 19, alignment = TextAnchor.MiddleCenter
            };
        }
        var shadow = new Rect(face.x + 1, face.y + 1, face.width, face.height);
        jumpStyle.normal.textColor = Color.black;
        GUI.Label(shadow, "JUMP", jumpStyle);
        jumpStyle.normal.textColor = Color.white;
        GUI.Label(face, "JUMP", jumpStyle);
    }

    private static Rect DrawButton(Rect rect, Texture2D artwork, bool pressed)
    {
        if (!artwork) return rect;
        Color previous = GUI.color;
        if (pressed)
        {
            rect = new Rect(rect.x + 1, rect.y + 2, rect.width - 2, rect.height - 2);
            GUI.color = previous * new Color(.84f, .84f, .84f, 1);
        }
        GUI.DrawTexture(rect, artwork, ScaleMode.StretchToFill);
        GUI.color = previous;
        return rect;
    }
}
