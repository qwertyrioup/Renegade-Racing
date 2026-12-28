using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class RRVehicleController : MonoBehaviour
{
    // Flash uses 30 pixels per metre and the imported art uses 100.
    // Mass is preserved. Linear quantities scale once and torque scales twice.
    public const float Scale = 30f / 100f;
    public const float AreaScale = Scale * Scale;

    [Serializable]
    public class Wheel
    {
        public Rigidbody2D axle;
        public CircleCollider2D collider;
        public Vector2 anchor;
        public Rigidbody2D Body => collider.attachedRigidbody;
    }

    public Rigidbody2D body;
    public PolygonCollider2D chassis;
    public RRCarData car;
    public Wheel rear, front;
    public PhysicsMaterial2D bodyNormal, bodyGrounded, wheelNormal, noFriction;
    public float levelBottom;
    public RRWaterVolume[] waterVolumes = Array.Empty<RRWaterVolume>();
    public bool Grounded { get; private set; }
    public bool Skidding { get; private set; }
    public float EngineRevs => engineRevs;
    public event Action<Vector2> Recovering;
    public event Action Jumped;
    public event Action<string> Stunt;
    public event Action<int> TurboCharged;
    public float TurboLevel { get; private set; }
    public float TurboCharge { get; private set; }
    public bool TurboActive { get; private set; }
    public float startDelay;
    public int FrontFlipTotal { get; private set; }
    public int BackFlipTotal { get; private set; }
    public bool trackBackWheelies;
    public bool trackCampaignStunts;
    public float BackWheelieTime { get; private set; }
    public float FrontWheelieTime { get; private set; }
    public int ComboTotal { get; private set; }
    public int ComboBest { get; private set; }
    public int InvertTotal { get; private set; }
    public int TurboLevelBest { get; private set; }
    private int airStuntKinds;
    private float invertDuration, airborneDuration, frontWheelieDuration;
    private bool frontWheelie;
    public bool RaceStarted => Time.timeSinceLevelLoad >= startDelay;
    private static readonly float[] TurboSpeed = { 0, 4, 5, 5.5f, 6, 6.5f, 7, 7.25f, 7.5f, 7.75f, 8 };
    private float frontRotation, backRotation, previousRotation;
    private int frontFlips, backFlips;
    private bool backWheelie;
    private float backWheelieDuration;
    public bool RaceFinished { get; set; }
    public bool RaceEndReady { get; private set; }

    private readonly ContactPoint2D[] contacts = new ContactPoint2D[8];
    private Vector2 checkpoint;
    private float checkpointAngle;
    private bool jumpQueued;
    private bool jumping;
    private float crashFrames;
    private float engineRevs;
    private float startSpin;

    private void Awake()
    {
        checkpoint = body.position;
        // Rigidbody2D.inertia is a runtime property. The scene stores axle mass
        // but recomputes inertia when loading the collider-free axle.
        SetAxleInertia(rear.axle);
        SetAxleInertia(front.axle);
        // Group -1 in the original suppresses contacts between all car fixtures.
        Physics2D.IgnoreCollision(chassis, rear.collider);
        Physics2D.IgnoreCollision(chassis, front.collider);
        Physics2D.IgnoreCollision(rear.collider, front.collider);
    }

    private void SetAxleInertia(Rigidbody2D axle)
    {
        float radius = car.axilRadius / 100f;
        axle.inertia = .5f * axle.mass * radius * radius;
    }

    private static bool OldKey(KeyCode k)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(k);
#else
        return false;
#endif
    }
    private static bool OldKeyDown(KeyCode k)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(k);
#else
        return false;
#endif
    }
    private static bool NewKey(KeyCode k)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return false;
        switch(k)
        {
            case KeyCode.UpArrow: return keyboard.upArrowKey.isPressed;
            case KeyCode.DownArrow: return keyboard.downArrowKey.isPressed;
            case KeyCode.LeftArrow: return keyboard.leftArrowKey.isPressed;
            case KeyCode.RightArrow: return keyboard.rightArrowKey.isPressed;
            case KeyCode.W: return keyboard.wKey.isPressed;
            case KeyCode.A: return keyboard.aKey.isPressed;
            case KeyCode.S: return keyboard.sKey.isPressed;
            case KeyCode.D: return keyboard.dKey.isPressed;
            case KeyCode.Space: return keyboard.spaceKey.isPressed;
            case KeyCode.LeftShift: return keyboard.leftShiftKey.isPressed;
            case KeyCode.RightShift: return keyboard.rightShiftKey.isPressed;
            case KeyCode.R: return keyboard.rKey.isPressed;
        }
#endif
        return false;
    }
    private static bool Pressed(KeyCode a, KeyCode b) => OldKey(a) || OldKey(b) || NewKey(a) || NewKey(b);

    private void Update()
    {
        bool reset = OldKeyDown(KeyCode.Backspace);
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        reset |= keyboard != null && keyboard.backspaceKey.wasPressedThisFrame;
#endif
        jumpQueued |= RRMobileControls.ConsumeJump();
        if (reset) ResetCar();
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        bool jumpHeld = OldKey(KeyCode.Space) || NewKey(KeyCode.Space);
        if (!jumpHeld) jumping = false;
        bool gas = Pressed(KeyCode.UpArrow, KeyCode.W) || RRMobileControls.Accelerate;
        bool brake = Pressed(KeyCode.DownArrow, KeyCode.S) || RRMobileControls.Brake;
        bool left = Pressed(KeyCode.LeftArrow, KeyCode.A) || RRMobileControls.TiltLeft;
        bool right = Pressed(KeyCode.RightArrow, KeyCode.D) || RRMobileControls.TiltRight;
        bool rearOn = TryRoadContact(rear.collider, out var rearContact);
        bool frontOn = TryRoadContact(front.collider, out var frontContact);
        Grounded = rearOn || frontOn;
        bool bodyOn = TryRoadContact(chassis, out _);
        TurboActive = false;
        Vector2 velocity = body.linearVelocity / Scale;
        if (body.position.y < levelBottom)
        {
            if (RaceFinished) RaceEndReady = true;
            else ResetCar();
            return;
        }
        bool inWater = false;
        foreach (var water in waterVolumes)
            if (water.Contains(chassis)) { inWater = true; break; }

        if (inWater || bodyOn && !Grounded && Mathf.Abs(velocity.x) < 1.5f &&
            Mathf.Abs(velocity.y) < 1.5f && Mathf.Abs(body.angularVelocity) < .1f * Mathf.Rad2Deg)
        {
            crashFrames += inWater ? .6f : 1f;
            if (crashFrames > 40)
            {
                if (RaceFinished) RaceEndReady = true;
                else ResetCar();
            }
            return;
        }
        crashFrames = Mathf.Max(0, crashFrames - 1);

        if (RaceFinished)
        {
            TurboCharge = TurboLevel = 0;
            if (Grounded)
            {
                RaceEndReady |= Mathf.Abs(velocity.x) < .1f && Mathf.Abs(velocity.y) < .1f &&
                    Mathf.Abs(body.angularVelocity) < .1f * Mathf.Rad2Deg;
                body.linearVelocity /= 1 + UnityEngine.Random.Range(1.5f, 3f) * dt;
                bool sliding = body.linearVelocity.magnitude > 3 * Scale;
                SetMaterial(rear.collider, sliding ? noFriction : wheelNormal);
                SetMaterial(front.collider, sliding ? noFriction : wheelNormal);
                if (sliding) SpinWheels(0);
            }
            return;
        }

        if (!RaceStarted)
        {
            jumpQueued = false;
            return;
        }

        TrackFlips(Grounded || bodyOn);
        float speed = velocity.magnitude;
        if (trackBackWheelies || trackCampaignStunts) TrackBackWheelie(rearOn, frontOn, rearContact.normal, speed, dt);
        if (trackCampaignStunts) TrackCampaignStunts(rearOn, frontOn, bodyOn,
            rearOn ? rearContact.normal : frontContact.normal, speed, dt);
        float componentSpeed = Mathf.Abs(velocity.x) + Mathf.Abs(velocity.y);
        if (Grounded) engineRevs += (speed * car.engineSoundVelocityMultiplier - engineRevs) * dt;
        else engineRevs /= 1 + .3f * dt;
        startSpin = Mathf.Min(1, startSpin + .01f);
        body.angularDamping = Grounded
            ? componentSpeed * car.bodyAngularDampingWheelCollisionMultiplier
            : car.bodyAngularDamping;
        SetMaterial(chassis, Grounded ? bodyGrounded : bodyNormal);
        float damping = Grounded && !gas && !brake
            ? car.wheelFreeWheelAngularDamping : car.wheelAngularDamping;
        rear.Body.angularDamping = front.Body.angularDamping = damping;
        bool slip = false;

        if (Grounded)
        {
            var contact = rearOn ? rearContact : frontContact;
            var wheel = rearOn ? rear : front;
            Vector2 normal = contact.normal;
            Vector2 tangent = new Vector2(normal.y, -normal.x);
            Vector2 axleLine = (front.Body.position - rear.Body.position).normalized;
            bool forwards = speed >= .5f && Vector2.Angle(axleLine, velocity) < 120f;
            bool both = rearOn && frontOn;
            float force = car.velocity * (both ? 1f : car.oneWheelMultiplier) * dt * Scale;
            var road = contact.collider == wheel.collider ? contact.otherCollider : contact.collider;
            float friction = road && road.sharedMaterial ? road.sharedMaterial.friction : .5f;
            float drive = 0;
            if (jumpQueued || jumpHeld && !jumping)
            {
                jumping = jumpHeld;
                body.linearVelocity += normal * (car.jumpPower * Scale);
                Jumped?.Invoke();
            }

            if (gas)
            {
                float limit = car.maxVelocity + TurboSpeed[Mathf.CeilToInt(TurboLevel)];
                TurboActive = forwards && TurboLevel > 0;
                if (TurboActive) TurboLevel = Mathf.Max(0, TurboLevel - .16f * dt);
                float traction = speed * car.gripMultiplier * (both ? 1f : .5f);
                if (!forwards || engineRevs > traction && speed < car.maxVelocity / 1.2f)
                {
                    slip = true;
                    float divisor = friction > 0
                        ? Mathf.Max(1.5f, (engineRevs - traction) / (friction * startSpin)) : 1.5f;
                    drive = 1f / divisor;
                    SpinWheels(-car.maxVelocity);
                }
                else if (speed < limit) drive = 1;
                else slip = speed >= limit * 1.3f;
            }
            else if (brake)
            {
                if (forwards)
                {
                    slip = true;
                    drive = -car.brakeMultiplier * friction;
                    SpinWheels(0);
                }
                else if (speed < car.maxVelocity) drive = -car.reverseMultiplier;
            }
            body.AddForceAtPosition(tangent * (force * drive), wheel.Body.worldCenterOfMass, ForceMode2D.Impulse);

            float slopeAngle = Mathf.DeltaAngle(0, body.rotation);
            if (!(both && slopeAngle >= 50 && slopeAngle <= 90))
            {
                float angle = Vector2.Angle(tangent, axleLine) * Mathf.Deg2Rad;
                float torque = 1 + UnityEngine.Random.value * 3 +
                    car.angularVelocityWheelCollisionMultiplier * dt * componentSpeed;
                if (right) body.AddTorque(-torque * AreaScale *
                    (rearOn && !frontOn ? .2f : Mathf.Max(0, car.frontWheelieAngleMax - angle)));
                else if (left) body.AddTorque(torque * AreaScale *
                    (frontOn && !rearOn ? .2f : Mathf.Max(0, car.backWheelieAngleMax - angle)));
            }
            body.linearVelocity = new Vector2(
                Mathf.Clamp(body.linearVelocity.x, -100 * Scale, 100 * Scale),
                Mathf.Clamp(body.linearVelocity.y, -100 * Scale, 100 * Scale));
        }
        else
        {
            if (!bodyOn) body.AddForce(-body.linearVelocity * (car.airResistance * dt));
            if (brake) SpinWheels(car.maxVelocity);
            else if (gas)
            {
                if (engineRevs < 8) engineRevs += .6f * dt;
                SpinWheels(-car.maxVelocity);
            }
            if (!bodyOn && Mathf.Abs(body.angularVelocity) < car.angularVelocityMax * Mathf.Rad2Deg)
                body.AddTorque((right ? -1 : left ? 1 : 0) * car.angularVelocity * dt * AreaScale);
        }
        Skidding = Grounded && slip;
        SetMaterial(rear.collider, slip ? noFriction : wheelNormal);
        SetMaterial(front.collider, slip ? noFriction : wheelNormal);
        jumpQueued = false;
    }

    private bool TryRoadContact(Collider2D shape, out ContactPoint2D contact)
    {
        int count = shape.GetContacts(contacts);
        for (int i = 0; i < count; i++)
        {
            var point = contacts[i];
            var surface = point.collider == shape ? point.otherCollider : point.collider;
            // Level 1 track is static. The source excludes movable props from wheel support.
            if (!point.enabled || !surface || surface.attachedRigidbody || point.normal == Vector2.zero)
                continue;
            contact = point;
            return true;
        }
        contact = default;
        return false;
    }

    private static void SetMaterial(Collider2D shape, PhysicsMaterial2D material)
    {
        if (shape.sharedMaterial != material) shape.sharedMaterial = material;
    }

    private void TrackFlips(bool touching)
    {
        float angle = body.rotation;
        float delta = Mathf.DeltaAngle(previousRotation, angle);
        previousRotation = angle;
        if (touching)
        {
            frontRotation = backRotation = 180;
            frontFlips = backFlips = 0;
            return;
        }

        frontRotation -= delta;
        backRotation += delta;
        int count;
        string name;
        if (frontRotation > 360)
        {
            count = ++frontFlips;
            FrontFlipTotal++;
            frontRotation = 0;
            backRotation = 180;
            name = "FRONT FLIP";
        }
        else if (backRotation > 360)
        {
            count = ++backFlips;
            BackFlipTotal++;
            backRotation = 0;
            frontRotation = 180;
            name = "BACK FLIP";
        }
        else return;

        if (trackCampaignStunts && count == 1) RegisterAirStunt(name == "FRONT FLIP" ? 1 : 2);
        Stunt?.Invoke(count == 1 ? name + "!" : name + " x" + count);
        ChargeTurbo(.15f + count * .05f);
    }

    private void TrackBackWheelie(bool rearOn, bool frontOn, Vector2 normal, float speed, float dt)
    {
        if (!backWheelie)
        {
            if (!rearOn || frontOn) return;
            var tangent = new Vector2(normal.y, -normal.x);
            var axle = front.Body.position - rear.Body.position;
            backWheelie = Vector2.Angle(tangent, axle) * Mathf.Deg2Rad > .6f * car.backWheelieAngleMax;
        }
        else if (frontOn)
        {
            backWheelie = false;
            if (backWheelieDuration >= 1 - .0001f)
            {
                BackWheelieTime += backWheelieDuration;
                Stunt?.Invoke($"BACK WHEELIE {backWheelieDuration:F1}s");
                ChargeTurbo(backWheelieDuration * 1.25f / 13);
            }
            backWheelieDuration = 0;
        }
        else if (rearOn && speed > 1)
        {
            backWheelieDuration += dt;
        }
    }

    private void ChargeTurbo(float amount)
    {
        TurboCharge += amount * (.2f + car.statsTurbo / 16);
        if (TurboCharge < 1) return;
        TurboCharge = 0;
        int level = Mathf.Min(10, Mathf.CeilToInt(TurboLevel) + 1);
        bool increased = level > Mathf.CeilToInt(TurboLevel);
        TurboLevel = level - .001f;
        TurboLevelBest = Mathf.Max(TurboLevelBest, level);
        if (increased) TurboCharged?.Invoke(level);
    }

    private void RegisterAirStunt(int kind)
    {
        if ((airStuntKinds & kind) != 0) return;
        airStuntKinds |= kind;
        int count = ((airStuntKinds & 1) != 0 ? 1 : 0) + ((airStuntKinds & 2) != 0 ? 1 : 0) +
            ((airStuntKinds & 4) != 0 ? 1 : 0) + ((airStuntKinds & 8) != 0 ? 1 : 0);
        if (count <= 1) return;
        ComboTotal += count - 1;
        ComboBest = Mathf.Max(ComboBest, count - 1);
        Stunt?.Invoke(count == 2 ? "COMBO!" : "COMBO x" + (count - 1));
    }

    private void TrackCampaignStunts(bool rearOn, bool frontOn, bool bodyOn, Vector2 normal, float speed, float dt)
    {
        if (!Grounded && !bodyOn)
        {
            airborneDuration += dt;
            bool inverted = Mathf.Abs(Mathf.DeltaAngle(body.rotation, 180)) < 25;
            if (inverted) invertDuration += dt;
            else if (invertDuration > 0)
            {
                if (invertDuration >= .625f)
                {
                    InvertTotal++;
                    RegisterAirStunt(4);
                    Stunt?.Invoke($"INVERT {invertDuration:F1}s");
                    ChargeTurbo(.2f + invertDuration / 13);
                }
                invertDuration = 0;
            }
        }
        else
        {
            var tangent = new Vector2(normal.y, -normal.x);
            var axle = front.Body.position - rear.Body.position;
            if (Grounded && airborneDuration >= 1.5f && body.linearVelocity.x > 2 * Scale &&
                Vector2.Angle(tangent, axle) < .07f * Mathf.Rad2Deg)
            {
                RegisterAirStunt(8);
                Stunt?.Invoke("PERFECT LANDING");
                ChargeTurbo(.25f);
            }
            airborneDuration = invertDuration = 0;
            airStuntKinds = 0;
        }
        if (!frontWheelie)
        {
            frontWheelie = frontOn && !rearOn && Vector2.Angle(new Vector2(normal.y, -normal.x),
                front.Body.position - rear.Body.position) * Mathf.Deg2Rad > .6f * car.frontWheelieAngleMax;
        }
        else if (rearOn)
        {
            if (frontWheelieDuration >= 1)
            {
                FrontWheelieTime += frontWheelieDuration;
                Stunt?.Invoke($"FRONT WHEELIE {frontWheelieDuration:F1}s");
                ChargeTurbo(frontWheelieDuration / 13);
            }
            frontWheelie = false;
            frontWheelieDuration = 0;
        }
        else if (frontOn && speed > 1) frontWheelieDuration += dt;
    }

    private void SpinWheels(float radiansPerSecond)
    {
        rear.Body.angularVelocity = front.Body.angularVelocity = radiansPerSecond * Mathf.Rad2Deg;
    }

    public void SetCheckpoint(Vector2 position, float angle)
    {
        checkpoint = position;
        checkpointAngle = angle;
    }

    public void ResetCar()
    {
        Recovering?.Invoke(body.position);
        TurboLevel = Mathf.Floor(TurboLevel);
        TurboActive = false;
        previousRotation = checkpointAngle;
        frontRotation = backRotation = 180;
        frontFlips = backFlips = 0;
        backWheelie = false;
        backWheelieDuration = 0;
        frontWheelie = false;
        frontWheelieDuration = airborneDuration = invertDuration = 0;
        airStuntKinds = 0;
        Skidding = false;
        ResetBody(body, checkpoint, checkpointAngle);
        ResetWheel(rear);
        ResetWheel(front);
        jumping = false;
        jumpQueued = false;
        crashFrames = 0;
        engineRevs = 0;
        Grounded = false;
        Physics2D.SyncTransforms();
    }

    private void ResetWheel(Wheel wheel)
    {
        Vector2 position = checkpoint + (Vector2)(Quaternion.Euler(0, 0, checkpointAngle) * wheel.anchor);
        ResetBody(wheel.axle, position, checkpointAngle);
        ResetBody(wheel.Body, position, wheel.Body.rotation);
    }

    private static void ResetBody(Rigidbody2D rigid, Vector2 position, float angle)
    {
        rigid.position = position;
        rigid.rotation = angle;
        rigid.linearVelocity = Vector2.zero;
        rigid.angularVelocity = 0;
    }
}
