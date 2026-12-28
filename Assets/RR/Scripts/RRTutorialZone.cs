using UnityEngine;

public class RRTutorialZone : MonoBehaviour
{
    public RRVehicleController player;
    public RRCameraAndHUD hud;
    public Texture2D art;
    public Rect screenRect;
    public float duration;
    private bool shown;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (shown || other != player.chassis) return;
        shown = true;
        hud.ShowTutorial(art, screenRect, duration);
    }
}
