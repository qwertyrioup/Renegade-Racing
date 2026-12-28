using System;
using UnityEngine;

// Original Level 1 rivals were NOT generic force-driven cars. The SWF embeds
// compressed 10 FPS race recordings for each competitor (AiCar.as).
// This component replays the original X/Y/rotation for each rival without
// Rigidbody2D or Collider2D, so the bus cannot crush the player's chassis.
[Serializable] public class RRReplayFrame
{
    public float x;
    public float y;
    public float angle;
    public int rear;
    public int front;
    public int state;
}

[Serializable] public class RRReplayData
{
    public string name;
    public int carType;
    public int frameRate = 10;
    public RRReplayFrame[] frames;
}

public class RRReplayGhost : MonoBehaviour
{
    public TextAsset recording;
    public TextAsset recording2, recording3;
    public float originY;
    public float bodyWidthPixels;
    public float bodyHeightPixels;
    public float rearRadius, frontRadius, maxVelocity;
    public Transform rearWheel;
    public Transform frontWheel;
    public float speedMultiplier = 1f;
    public bool useCatchup;
    public Vector2 normalSpeed, playerAheadSpeed, playerBehindSpeed;
    [Tooltip("Delay before the rival starts moving. Acts like a brief starting signal.")]
    public float startDelay = 1.2f;
    public AudioClip engineClip;
    public float engineVolume;
    public float engineRadius;
    public AudioClip turboClip;
    public bool turboOnGrid;
    [Tooltip("Original recording root scale for a course copied under another scene name. Zero uses the original scene mapping.")]
    public float recordingAuthoredScaleY;

    private RRReplayData data;
    private AudioSource engine;
    private AudioSource tires, cues;
    private RRVehicleEffects trackEffects;
    private float nextGrass, tireGain;
    private bool wasTurboing;
    private RRVehicleTurboLight turboLight;

    public void SetPoliceLightAnchors(Vector2 red, Vector2 blue, int sortingLayer, int bodyOrder) =>
        turboLight?.SetPoliceAnchors(red, blue, sortingLayer, bodyOrder);
    private Rigidbody2D listenerBody;
    private RRVehicleController playerCar;
    private RRCameraAndHUD raceCamera;
    private const int FlashFrameRate = 30;
    private const int CatchupChangeFrames = 5 * FlashFrameRate;
    private float replayTime, previousReplayTime, frameAccumulator;
    private int catchupFrames;
    public bool CatchingUp { get; private set; }
    public TextAsset SelectedRecording { get; private set; }
    private float elapsed;
    private float rearSpin, frontSpin;
    private Vector3 rearBase;
    private Vector3 frontBase;

    // The recorded coordinates are anchored to the original Death Ink ghost size.
    // When its scene Transform is scaled down to 0.4, the wheels rise above the
    // original road contact height. Preserve that contact height without touching
    // recordings, wheel anchors, or the visual mesh.
    private float deathInkGroundCorrectionY;

    // Serialized wheel rest offsets, captured in Awake before any replay suspension movement.
    // Read-only: exposes geometry for the modern cosmetic renderer; never changes replay motion.
    public Vector3 RearRestLocalPosition => rearBase;
    public Vector3 FrontRestLocalPosition => frontBase;
    public float ProgressX => transform.position.x;
    public bool RecordingFinished { get; private set; }

    private void Awake()
    {
        if (rearWheel) rearBase = rearWheel.localPosition;
        if (frontWheel) frontBase = frontWheel.localPosition;
        if (!recording) { Debug.LogWarning($"Missing replay data: {name}"); return; }
        float choice = UnityEngine.Random.value * 3;
        SelectedRecording = choice < 1 ? recording :
            choice < 2 && recording2 ? recording2 : choice < 3 && recording3 ? recording3 : recording;
        data = JsonUtility.FromJson<RRReplayData>(SelectedRecording.text);
        if (data == null || data.frames == null || data.frames.Length < 2)
        {
            Debug.LogWarning($"Invalid AI recording: {recording.name}");
            return;
        }
        // Recording carType indexes the original Registry.cars XML.
        if (data.carType is 6 or 8)
            turboLight = RRVehicleTurboLight.Create(transform, data.carType == 6 ? "car7" : "car9", bodyWidthPixels, bodyHeightPixels);
        // Only Death Ink AI (carType 10). The 10 original standard-sized ghosts
        // were authored at scale 1; Level05 was authored at scale 0.5. All are
        // now intended to render at scale 0.4. Keep the original wheel-bottom
        // world height instead of leaving the newly smaller tyres in the air.
        if (data.carType == 10 && rearWheel && frontWheel)
        {
            float authoredScaleY = recordingAuthoredScaleY > 0 ? recordingAuthoredScaleY :
                string.Equals(gameObject.scene.name, "Level05", StringComparison.OrdinalIgnoreCase) ? .5f : 1f;
            float wheelBottomAtRest = Mathf.Min(
                rearBase.y - rearRadius / 100f,
                frontBase.y - frontRadius / 100f);
            deathInkGroundCorrectionY =
    (authoredScaleY - transform.localScale.y) * wheelBottomAtRest
    + 0.03f;
#if UNITY_EDITOR
            Debug.Log($"[DeathInk-Ground-v4] {gameObject.scene.name}/{name}: " +
                $"scale={transform.localScale.y:F3}, original={authoredScaleY:F3}, " +
                $"Y correction={deathInkGroundCorrectionY:F3}", this);
#endif
        }
        ApplyFrame(0f, false);
        playerCar = FindFirstObjectByType<RRVehicleController>();
        raceCamera = FindFirstObjectByType<RRCameraAndHUD>();
        if (useCatchup) speedMultiplier = PickSpeed(normalSpeed);
        if (engineClip && engineRadius > 0 && playerCar && playerCar.body)
        {
            listenerBody = playerCar.body;
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = engineClip;
            engine.playOnAwake = false;
            engine.loop = true;
            engine.volume = 0;
            engine.Play();
            trackEffects = playerCar.GetComponent<RRVehicleEffects>();
            tires = gameObject.AddComponent<AudioSource>();
            tires.playOnAwake = false;
            tires.loop = true;
            cues = gameObject.AddComponent<AudioSource>();
            cues.playOnAwake = false;
        }
    }

    private void Update()
    {
        if (data == null || data.frames == null || data.frames.Length < 2) return;
        elapsed += Time.deltaTime;
        frameAccumulator += Time.deltaTime * FlashFrameRate;
        while (frameAccumulator >= 1)
        {
            frameAccumulator--;
            previousReplayTime = replayTime;
            UpdatePlaybackTick();
        }
        float simulationFrame = replayTime * data.frameRate;
        RecordingFinished = simulationFrame >= data.frames.Length - 1;
        // Keep Flash's logic ticks, but render continuously between their poses.
        float renderFrame = Mathf.Lerp(previousReplayTime, replayTime, frameAccumulator) * data.frameRate;
        ApplyFrame(Mathf.Min(renderFrame, data.frames.Length - 1), true);
    }

    private static float PickSpeed(Vector2 range) => UnityEngine.Random.Range(range.x, range.y);

    private void UpdatePlaybackTick()
    {
        float offset = playerCar ? ProgressX - bodyWidthPixels / 200f -
            (playerCar.body.position.x - playerCar.car.width / 200f) : 0;
        float threshold = 8f / (raceCamera ? raceCamera.ReplayZoom : 1f);
        bool started = elapsed >= startDelay;
        if (started)
        {
            float multiplier = playerCar && playerCar.TurboLevel != 0 && Mathf.Abs(offset) < threshold * 1.5f
                ? Mathf.Min(1, speedMultiplier) : speedMultiplier;
            replayTime += multiplier / FlashFrameRate;
        }
        else if (turboOnGrid && turboClip && cues && UnityEngine.Random.value < 1f / 250)
        {
            Vector2 soundOffset = (Vector2)transform.position - listenerBody.position;
            float gain = Mathf.Clamp01(1 - soundOffset.magnitude / engineRadius);
            if (gain > 0) cues.PlayOneShot(turboClip, gain);
        }

        if (!useCatchup || !playerCar) return;
        if (Mathf.Abs(offset) > threshold)
        {
            if (!CatchingUp || catchupFrames == 0)
            {
                CatchingUp = true;
                speedMultiplier = PickSpeed(offset > 0 ? playerBehindSpeed : playerAheadSpeed);
                catchupFrames = CatchupChangeFrames;
            }
        }
        else if (CatchingUp)
        {
            CatchingUp = false;
            speedMultiplier = PickSpeed(normalSpeed);
        }
        if (catchupFrames > 0) catchupFrames--;
    }

    private void ApplyFrame(float t,bool animateWheels)
    {
        int i = Mathf.FloorToInt(t);
        int j = Mathf.Min(i+1,data.frames.Length-1);
        float blend = t - i;
        RRReplayFrame a = data.frames[i], b = data.frames[j];
        bool crash = (b.state & (1 << 6)) != 0;
        float nextX = crash ? a.x : b.x;
        float nextY = crash ? a.y : b.y;
        bool teleport = Mathf.Abs(nextY - a.y) > 4095;
        float x = teleport ? nextX : Mathf.Lerp(a.x, nextX, blend);
        float y = teleport ? nextY : Mathf.Lerp(a.y, nextY, blend);
        // Flash's angle increases clockwise because its Y axis goes down.
        float angle = crash ? a.angle : Mathf.LerpAngle(a.angle, b.angle, blend);

        // Death Ink's scale-0.4 ground correction is only valid while upright.
        // A constant downward offset makes the roof/front clip into the track
        // during flips. Fade it continuously with uprightness, and never push
        // an inverted replay ghost farther into the ground.
        // All other cars retain zero correction and their original replay pose.
        float upright = Mathf.Max(0f, Mathf.Cos(angle * Mathf.Deg2Rad));
        float correctedY = (originY-y-bodyHeightPixels*.5f)/100f
            + deathInkGroundCorrectionY * upright;
        transform.position = new Vector3((x+bodyWidthPixels*.5f)/100f,
            correctedY,-0.12f);
        transform.rotation = Quaternion.Euler(0f,0f,-angle);

        float rearTravel = Mathf.Lerp(a.rear, b.rear, blend) - 1;
        float frontTravel = Mathf.Lerp(a.front, b.front, blend) - 1;
        if (rearWheel) rearWheel.localPosition = rearBase + Vector3.up * (rearTravel / 100f);
        if (frontWheel) frontWheel.localPosition = frontBase + Vector3.up * (frontTravel / 100f);
        if (!animateWheels) return;

        // Audio and effects read the simulation frame so interpolation does not delay cues.
        int currentFrame = Mathf.Min(Mathf.FloorToInt(replayTime * data.frameRate), data.frames.Length - 1);
        a = data.frames[currentFrame];
        b = data.frames[Mathf.Min(currentFrame + 1, data.frames.Length - 1)];
        bool turboing = elapsed >= startDelay && !RecordingFinished && (a.state & (1 << 7)) != 0;
        turboLight?.Update(turboing);
        bool nextCrash = (b.state & (1 << 6)) != 0;
        nextX = nextCrash ? a.x : b.x;
        nextY = nextCrash ? a.y : b.y;
        teleport = Mathf.Abs(nextY - a.y) > 4095;
        float speed = Vector2.Distance(new Vector2(a.x, a.y), new Vector2(nextX, nextY));
        if (engine && listenerBody)
        {
            // AiCar.soundsAndEmitters uses displacement per recorded frame in Flash pixels.
            Vector2 offset = (Vector2)transform.position - listenerBody.position;
            float proximity = Mathf.Clamp01(1 - offset.magnitude / engineRadius);
            float displacement = RecordingFinished || teleport || elapsed < startDelay ? 0 : speed;
            engine.volume = Mathf.Min(displacement / 512f + .05f, engineVolume / 3f) * proximity;
            engine.panStereo = Mathf.Clamp(offset.x / engineRadius, -1, 1);
            UpdateRecordedEffects(a.state, displacement, offset, proximity, turboing);
        }
        if ((a.state & 1) == 0) speed = -speed;
        UpdateWheelSpin(rearWheel, rearRadius, a.state, 3, speed, ref rearSpin);
        UpdateWheelSpin(frontWheel, frontRadius, a.state, 4, speed, ref frontSpin);
    }

    private void UpdateRecordedEffects(int state, float speed, Vector2 offset, float proximity, bool turboing)
    {
        bool started = elapsed >= startDelay && !RecordingFinished;
        if (turboClip)
        {
            cues.panStereo = engine.panStereo;
            if (turboing && !wasTurboing)
            {
                // AiCar uses 1.5 times the local radius for a turbo cue, before adding the global radius.
                float gain = .5f * Mathf.Clamp01(1 - offset.magnitude / (engineRadius + 2.5f));
                if (data.carType == 6) gain *= RRVehicleEffects.PoliceSirenGain;
                if (gain > 0) cues.PlayOneShot(turboClip, gain);
            }
        }
        wasTurboing = turboing;

        bool rearContact = (state & (1 << 3)) != 0;
        bool frontContact = (state & (1 << 4)) != 0;
        if (trackEffects && started && (rearContact || frontContact) && (state & (1 << 1)) != 0)
        {
            bool spin = (state & (1 << 2)) != 0;
            float strength = spin ? maxVelocity * 2 / 45f : speed / 90f;
            AudioClip clip = spin ? trackEffects.spinSound : trackEffects.skid;
            if (clip && tires.clip != clip)
            {
                tires.clip = clip;
                tireGain = 0;
                tires.Play();
            }
            tireGain = Mathf.Clamp01(tireGain + (spin ? strength * .02f : speed * .001f) * 60 * Time.deltaTime);
            if (strength > .25f && Time.time >= nextGrass)
            {
                nextGrass = Time.time + 4f / 60;
                Transform wheel = rearContact ? rearWheel : frontWheel;
                float radius = rearContact ? rearRadius : frontRadius;
                if (wheel) trackEffects.EmitTireGrass((Vector2)wheel.position - Vector2.up * (radius / 100f),
                    strength, transform.eulerAngles.z);
            }
        }
        else tireGain /= 1 + 3 * Time.deltaTime;
        tires.volume = tireGain * proximity;
        tires.panStereo = engine.panStereo;
    }

    private void UpdateWheelSpin(Transform wheel, float radius, int state, int contactBit, float speed, ref float spin)
    {
        if (!wheel || wheel.childCount == 0) return;
        if ((state & (1 << contactBit)) == 0) spin /= 1 + .6f * Time.deltaTime;
        else if ((state & (1 << 2)) != 0) spin = maxVelocity * 2;
        else if ((state & (1 << 1)) != 0) spin = 0;
        else spin = speed * 20 / radius;
        wheel.GetChild(0).Rotate(0, 0, -spin * (Time.deltaTime * 60));
    }
}
