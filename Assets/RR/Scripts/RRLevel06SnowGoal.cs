using UnityEngine;

/// <summary>Level 6 only: mission 2 UI for destroying all 17 original snowmen.
/// Does not modify RRCameraAndHUD used by Levels 1-5.</summary>
[DefaultExecutionOrder(150)]
public sealed class RRLevel06SnowGoal : MonoBehaviour
{
    public RRVehicleController player;
    public int total = 17;
    public int Smashed { get; private set; }
    private Camera view;
    private GUIStyle label;

    public void MarkSmashed()
    {
        Smashed = Mathf.Min(total, Smashed + 1);
        if (Smashed == total)
            Debug.Log("[RR LEVEL06] Mission 2 complete: all 17 snowmen smashed.");
    }

    private void Awake() { view = GetComponent<Camera>(); }

    private void OnGUI()
    {
        if (!view || !player) return;
        Rect pixel = view.pixelRect;
        float width = Mathf.Min(pixel.width, pixel.height * 700f / 400f);
        float height = width * 400f / 700f;
        if (width < 1) return;
        float scale = width / 700f;
        Matrix4x4 previous = GUI.matrix;
        int oldDepth = GUI.depth;
        GUI.depth = -100; // Override generic mission-two label for this level only.
        GUI.matrix = Matrix4x4.TRS(new Vector3(pixel.center.x - width / 2,
            Screen.height - (pixel.center.y + height / 2), 0), Quaternion.identity,
            new Vector3(scale, scale, 1));
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            label.normal.textColor = Color.white;
        }
        var background = new Rect(560, 350, 128, 38);
        GUI.Box(background, GUIContent.none);
        GUI.color = Smashed >= total ? new Color(.17f,.6f,.22f,.95f) :
            new Color(.68f,.36f,.10f,.95f);
        GUI.DrawTexture(new Rect(562, 371, 124 * Smashed / Mathf.Max(1, total), 15), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(560, 348, 128, 21), "MISSION TWO", label);
        GUI.Label(new Rect(560, 368, 128, 20), "SNOWMEN " + Smashed + "/" + total, label);
        GUI.matrix = previous;
        GUI.depth = oldDepth;
    }
}
