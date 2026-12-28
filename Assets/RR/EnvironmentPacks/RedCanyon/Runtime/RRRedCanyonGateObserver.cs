using UnityEngine;

// RRCheckpoint/RRFinishTrigger retain the real recovery and completion logic.
public class RRRedCanyonGateObserver : MonoBehaviour
{
    public RRRedCanyonCourse course;
    public int checkpoint=-1;
    private bool crossed;
    private void OnTriggerEnter2D(Collider2D other)
    {
        if(crossed || other!=course.track.player.chassis)return;
        crossed=true;
        // Do not call the prototype checkpoint helper: RRCheckpoint alone owns
        // recovery state. Telemetry must not add a green-light cue or extra reward.
        if(checkpoint>=0)
        {
            if(checkpoint==course.CheckpointContacts)course.CheckpointContacts++;
        }
        else {course.FinishContacts++;course.track.finishCount++;}
    }
}
