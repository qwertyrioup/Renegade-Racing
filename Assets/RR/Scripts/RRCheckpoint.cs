using UnityEngine;

public class RRCheckpoint : MonoBehaviour
{
    public RRVehicleController player;
    public Vector2 position;
    public float angle;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == player.chassis) player.SetCheckpoint(position, angle);
    }
}
