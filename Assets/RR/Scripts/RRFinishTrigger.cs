using UnityEngine;

public class RRFinishTrigger : MonoBehaviour
{
    public RRVehicleController player;
    public RRCameraAndHUD hud;
    private bool finished;
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (finished || player == null || hud == null) return;
        if (other.attachedRigidbody != null && other.attachedRigidbody == player.body)
        {
            finished = true;
            player.RaceFinished = true;
            hud.BeginFinish();
            Debug.Log("Renegade Racing Level 1: Finish reached!");
        }
    }
}
