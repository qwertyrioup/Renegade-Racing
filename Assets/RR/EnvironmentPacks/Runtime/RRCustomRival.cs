using UnityEngine;

// New-course kinematic opponents, not Flash recordings. Inherits only the existing
// HUD's rival/ProgressX contract. Its own Awake/Update replace replay callbacks.
// No changes to RRReplayGhost, its recordings, or the physical player controller.
public class RRCustomRival : RRReplayGhost
{
    public RRCustomTrack track;
    public float cruiseSpeed = 6.5f, gridX;
    private float x, speed, rearAngle, frontAngle;
    private Vector3 rearOffset, frontOffset;
    private AudioSource motor;
    public bool Finished { get; private set; }
    private void Awake()
    {
        x = gridX;
        rearOffset = rearWheel.localPosition; frontOffset = frontWheel.localPosition;
        motor = gameObject.AddComponent<AudioSource>();
        motor.clip = engineClip; motor.loop = true; motor.playOnAwake = false; motor.volume = 0;
        if (engineClip) motor.Play();
    }
    private void Update()
    {
        if (!track || track.Data == null) return;
        float dt = Time.deltaTime;
        if (Time.timeSinceLevelLoad >= startDelay && !Finished)
        {
            float slope = (track.Height(x + 1) - track.Height(x - 1)) / 2;
            float desired = cruiseSpeed / Mathf.Sqrt(1 + slope * slope) * Mathf.Clamp(1 - slope * .4f, .65f, 1.15f);
            speed = Mathf.MoveTowards(speed, desired, dt * 2.2f);
            x += speed * dt;
            Finished = x >= track.Data.finish.x + 3;
        }
        else speed = Mathf.MoveTowards(speed, 0, dt * 3);
        float rearX = x + rearOffset.x, frontX = x + frontOffset.x;
        float rearY = track.Height(rearX) + rearRadius, frontY = track.Height(frontX) + frontRadius;
        float angle = Mathf.Atan2(frontY - rearY, frontX - rearX) * Mathf.Rad2Deg;
        var rotation = Quaternion.Euler(0, 0, angle);
        float y = (rearY + frontY) / 2 - (rotation * ((rearOffset + frontOffset) / 2)).y;
        transform.SetPositionAndRotation(new Vector3(x, y, 0), rotation);
        rearAngle -= speed * dt / Mathf.Max(.01f, rearRadius) * Mathf.Rad2Deg;
        frontAngle -= speed * dt / Mathf.Max(.01f, frontRadius) * Mathf.Rad2Deg;
        rearWheel.rotation = Quaternion.Euler(0, 0, rearAngle);
        frontWheel.rotation = Quaternion.Euler(0, 0, frontAngle);
        float distance = Vector2.Distance(transform.position, track.player.body.position);
        motor.volume = engineVolume * Mathf.Clamp01(1 - distance / Mathf.Max(1, engineRadius));
        motor.pitch = Mathf.Clamp(.7f + speed * .07f, .7f, 1.6f);
    }
}
