using UnityEngine;

public class RRCustomGate : MonoBehaviour
{
    public RRCustomTrack track;
    public int checkpoint = -1;
    private bool crossed;
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (crossed || other != track.player.chassis) return;
        crossed = true;
        if (checkpoint >= 0) track.CrossCheckpoint(checkpoint);
        else if (!track.player.RaceFinished)
        {
            track.finishCount++;
            track.player.RaceFinished = true;
            track.hud.BeginFinish();
        }
    }
}
