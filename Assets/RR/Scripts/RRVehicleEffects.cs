using UnityEngine;

public class RRVehicleEffects : MonoBehaviour
{
    public RRVehicleController player;
    public RRCameraAndHUD hud;
    public AudioSource engine, tireSound, rocketSound, effectsSound;
    public AudioClip skid, spinSound, splashBig, splashSmall;
    public ParticleSystem splash;
    private float nextSplash, nextFlameFrame;
    private float flameAlpha;
    public int SplashCount { get; private set; }
    public AudioClip explosion, turbo, carTurbo, stunt6, stunt7;
    public AudioClip perfect, combo;
    private int comboFrame = -1;
    public int StuntCuesPlayed { get; private set; }
    public AudioClip LastStuntCue { get; private set; }
    public AudioClip[] highSpeedStuntVoices;
    private int previousHighVoice = -1;
    private float nextHighVoice = 4;
    public ParticleSystem grass;
    public bool asphaltDust;
    public float groundParticleMaxSpeed = 3;
    public SpriteRenderer turboFlame;
    public Sprite[] turboFrames;
    public ParticleSystem recoveryBurst;
    public float enginePitchStart, engineVolume;
    private float nextDust;
    private RRVehicleTurboLight turboLight;
    private bool policeTurboActive;
    internal const float PoliceSirenGain = 1.8f;

    public void SetPoliceLightAnchors(Vector2 red, Vector2 blue, int sortingLayer, int bodyOrder) =>
        turboLight?.SetPoliceAnchors(red, blue, sortingLayer, bodyOrder);

    private void OnEnable()
    {
        turboLight ??= RRVehicleTurboLight.Create(player.body.transform, player.car.bodyGfx, player.car.width, player.car.height);
        player.Recovering += OnRecovery;
        player.Jumped += OnJump;
        player.Stunt += OnStunt;
        player.TurboCharged += OnTurbo;
    }

    private void OnDisable()
    {
        turboLight?.Update(false);
        policeTurboActive = false;
        player.Recovering -= OnRecovery;
        player.Jumped -= OnJump;
        player.Stunt -= OnStunt;
        player.TurboCharged -= OnTurbo;
    }

    private void OnJump()
    {
        grass.transform.position = player.rear.Body.position + Vector2.down * player.rear.collider.radius;
        EmitTireGrass(player.rear.Body.position + Vector2.down * player.rear.collider.radius, 1, 0);
    }

    private void OnStunt(string label)
    {
        // PlayerCar.trackStunts uses dedicated cues for these events, rather than
        // a random driver cheer. A combo supersedes its same-frame perfect landing.
        bool isCombo = label.StartsWith("COMBO");
        bool isPerfect = label == "PERFECT LANDING";
        if (isPerfect && comboFrame == Time.frameCount) return;
        hud.ShowStunt(label);
        if (isCombo || isPerfect)
        {
            if (isCombo) comboFrame = Time.frameCount;
            var cue = isCombo ? combo : perfect;
            if (cue)
            {
                LastStuntCue = cue;
                StuntCuesPlayed++;
                effectsSound.PlayOneShot(cue);
            }
            return;
        }
        var voice = Random.value < .5f ? stunt6 : stunt7;
        if (highSpeedStuntVoices.Length > 1 && Time.timeSinceLevelLoad > nextHighVoice &&
            player.body.linearVelocity.magnitude / RRVehicleController.Scale > 16)
        {
            float roll = Random.value * 3;
            if (roll < 1)
            {
                int index = roll < .3f ? 0 : Random.Range(0, highSpeedStuntVoices.Length);
                if (index == previousHighVoice) index = (index + 1) % highSpeedStuntVoices.Length;
                previousHighVoice = index;
                voice = highSpeedStuntVoices[index];
                nextHighVoice = Time.timeSinceLevelLoad + 4;
            }
        }
        if (voice) effectsSound.PlayOneShot(voice);
    }

    private void OnTurbo(int level)
    {
        if (turbo) effectsSound.PlayOneShot(turbo);
        if (carTurbo && player.car.bodyGfx != "car7" && Random.value < 1f / 3)
            effectsSound.PlayOneShot(carTurbo);
        hud.Shake(level == 1 ? .01f : .005f, level == 1 ? 20 : 5);
    }

    private void Update()
    {
        bool police = player.car.bodyGfx == "car7";
        bool usingPoliceTurbo = police && player.TurboActive;
        if (usingPoliceTurbo && !policeTurboActive && carTurbo && effectsSound)
            effectsSound.PlayOneShot(carTurbo, PoliceSirenGain);
        policeTurboActive = usingPoliceTurbo;
        turboLight?.Update(police ? usingPoliceTurbo : player.TurboLevel > 0);
        float dt = Time.deltaTime;
        float speed = player.body.linearVelocity.magnitude / RRVehicleController.Scale;
        float glow = Mathf.Clamp01(speed * .1f);
        flameAlpha = player.TurboActive ? glow : flameAlpha * Mathf.Pow(.85f, dt * 30);
        turboFlame.enabled = flameAlpha > .01f;
        turboFlame.color = new Color(1, 1, 1, flameAlpha);
        if (turboFlame.enabled && Time.time >= nextFlameFrame)
        {
            turboFlame.sprite = turboFrames[Random.Range(0, turboFrames.Length)];
            nextFlameFrame = Time.time + 1f / 30;
        }
        rocketSound.volume = player.TurboActive
            ? Mathf.MoveTowards(rocketSound.volume, glow, 2.4f * dt)
            : rocketSound.volume / (1 + 7.5f * dt);
        engine.pitch = enginePitchStart + player.EngineRevs;
        engine.volume = Mathf.MoveTowards(engine.volume, engineVolume, .3f * dt);

        float spin = Mathf.Abs(player.rear.Body.angularVelocity) * Mathf.Deg2Rad;
        bool spinning = spin > .1f;
        float amount = spinning ? (spin - speed * .75f) / 20 : speed / 28;
        if (!player.Skidding)
        {
            tireSound.volume /= 1 + 4 * dt;
            return;
        }

        AudioClip clip = spinning ? spinSound : skid;
        if (clip && tireSound.clip != clip)
        {
            tireSound.clip = clip;
            tireSound.volume = 0;
            tireSound.Play();
        }
        float rise = spinning ? amount * .07f : speed * .005f;
        tireSound.volume = Mathf.Clamp01(tireSound.volume + Mathf.Max(0, rise) * 30 * dt);
        if (amount <= .25f || Time.time < nextDust) return;
        nextDust = Time.time + 2f / 30;
        EmitTireGrass(player.rear.Body.position + Vector2.down * player.rear.collider.radius, amount, 0);
    }

    public void EmitTireGrass(Vector2 contact, float speedScale, float angle)
    {
        Quaternion rotation = Quaternion.Euler(0, 0, angle);
        for (int i = 0; i < 5; i++)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = contact + (Vector2)(rotation * new Vector2(Random.Range(-.16f, .16f), Random.Range(0f, .04f))),
                velocity = rotation * (new Vector2(Random.Range(-1f, 1f),
                    Random.Range(.5f, groundParticleMaxSpeed)) * speedScale)
            };
            grass.Emit(particle, 1);
        }
    }

    public void Splash(Vector2 position, bool wheel)
    {
        if (Time.time < nextSplash) return;
        nextSplash = Time.time + .12f;
        SplashCount++;
        var sound = wheel ? splashBig : splashSmall;
        if (sound) effectsSound.PlayOneShot(sound);
        for (int i = 0; i < 32; i++)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = new Vector2(Random.Range(-1f, 1f), Random.Range(2f, 4f))
            };
            splash.Emit(particle, 1);
        }
    }
    private void OnRecovery(Vector2 crashPosition)
    {
        for (int i = 0; i < 12; i++)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = crashPosition + new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(-.75f, .75f)),
                velocity = new Vector2(Random.Range(-.4f, .4f), Random.Range(-.4f, .4f))
            };
            recoveryBurst.Emit(particle, 1);
        }
        if (explosion) effectsSound.PlayOneShot(explosion);
        flameAlpha = 0;
        rocketSound.volume = 0;
        tireSound.volume = 0;
        hud.RecoveryEffect();
    }
}
