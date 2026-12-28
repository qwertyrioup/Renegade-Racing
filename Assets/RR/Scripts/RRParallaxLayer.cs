using UnityEngine;

// Project the authored Flash layer positions through the original 700 x 400 stage.
[DefaultExecutionOrder(10)]
public class RRParallaxLayer : MonoBehaviour
{
    public Transform followCamera;
    public Sprite art;
    public Vector2 authoredCentre;
    public Vector2 authoredSize;
    public Vector2 scrollFactor;
    public float originY;
    public float textureScrollX;
    public float textureScrollY;
    public float velocityX;
    public float velocityY;
    public float startX;
    public float startY;
    public float zoomMultiplier = 1;
    public bool repeatX;
    public bool repeatY;
    public int drawOrder;
    public Color tint = Color.white;

    private Transform[] strips;

    private void Awake()
    {
        if (!art || !followCamera) return;
        strips = new Transform[(repeatX ? 5 : 1) * (repeatY ? 5 : 1)];
        for (int i = 0; i < strips.Length; i++)
        {
            var piece = new GameObject("Flash background tile");
            piece.transform.SetParent(transform, false);
            var renderer = piece.AddComponent<SpriteRenderer>();
            renderer.sprite = art;
            renderer.sortingOrder = drawOrder;
            renderer.color = tint;
            strips[i] = piece.transform;
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (strips == null) return;
        Vector3 cameraPosition = followCamera.position;
        Vector2 flashScroll = new Vector2(350 - 100 * cameraPosition.x, 200 - originY + 100 * cameraPosition.y);
        Vector2 stageCentre = authoredCentre + Vector2.Scale(flashScroll, scrollFactor);
        float width = authoredSize.x * zoomMultiplier / 100;
        float height = authoredSize.y * zoomMultiplier / 100;
        float x = cameraPosition.x + (stageCentre.x - 350) / 100;
        float y = cameraPosition.y - (stageCentre.y - 200) * zoomMultiplier / 100;
        if (repeatX)
        {
            // The Flash scrolling sprites anchor the bitmap fill at stage X = 0.
            float offset = (startX + flashScroll.x * textureScrollX + velocityX * Time.timeSinceLevelLoad) / 100;
            x = cameraPosition.x - 3.5f + width / 2 + offset * zoomMultiplier;
            x = cameraPosition.x + Mathf.Repeat(x - cameraPosition.x + width / 2, width) - width / 2;
        }
        if (repeatY)
        {
            float offset = (startY + flashScroll.y * textureScrollY + velocityY * Time.timeSinceLevelLoad) / 100;
            y = cameraPosition.y + 2 - height / 2 - offset * zoomMultiplier;
            y = cameraPosition.y + Mathf.Repeat(y - cameraPosition.y + height / 2, height) - height / 2;
        }

        Vector3 scale = new Vector3(width / art.bounds.size.x, height / art.bounds.size.y, 1);
        for (int i = 0; i < strips.Length; i++)
        {
            strips[i].localScale = scale;
            int columns = repeatX ? 5 : 1, rows = repeatY ? 5 : 1;
            strips[i].position = new Vector3(x + (i % columns - columns / 2) * width,
                y + (i / columns - rows / 2) * height, 0);
        }
    }
}
