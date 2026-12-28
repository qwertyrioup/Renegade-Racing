using UnityEngine;

[DefaultExecutionOrder(10)]
public class RRBirdFlock : MonoBehaviour
{
    public Transform followCamera;
    public Texture2D atlas;
    public float originY, scroll, speed;
    public int quantity;
    public Vector2 start, target;

    private static readonly int[] Flap = { 4,4,5,6,7,0,1,2,3,3,3,2,1,0,7,6,5 };
    private Sprite[] frames;
    private SpriteRenderer[] birds;
    private float[] nextAnimation, animationStart, flapDelay;
    private int[] glideFrame;

    private void Awake()
    {
        frames = new Sprite[8];
        for (int i = 0; i < frames.Length; i++)
            frames[i] = Sprite.Create(atlas, new Rect(i * 8, 0, 8, 8), Vector2.one / 2, 100);
        birds = new SpriteRenderer[quantity];
        nextAnimation = new float[quantity];
        animationStart = new float[quantity];
        flapDelay = new float[quantity];
        glideFrame = new int[quantity];
        for (int i = 0; i < birds.Length; i++)
        {
            var bird = new GameObject("Flash bird");
            bird.transform.SetParent(transform, false);
            bird.transform.localScale = Vector3.one * 2f;
            birds[i] = bird.AddComponent<SpriteRenderer>();
            birds[i].sortingOrder = -490;
            birds[i].color = new Color(1, 1, 1, .5f);
            flapDelay[i] = Random.Range(.008f, .02f);
        }
    }

    private void LateUpdate()
    {
        Vector3 cameraPosition = followCamera.position;
        Vector2 flashScroll = new Vector2(350 - 100 * cameraPosition.x, 200 - originY + 100 * cameraPosition.y);
        float seconds = Time.timeSinceLevelLoad;
        float phaseTime = seconds * speed / Vector2.Distance(start, target);
        float travel = Mathf.PingPong(phaseTime, 1);
        bool right = Mathf.Repeat(phaseTime, 2) < 1;
        Vector2 centre = Vector2.Lerp(start, target, travel);
        for (int i = 0; i < birds.Length; i++)
        {
            float phase = i * 2.39996f;
            Vector2 stage = centre + scroll * flashScroll + new Vector2(
                100 * Mathf.Sin(phase + seconds * .3f), 50 * Mathf.Cos(phase + seconds * .5f));
            birds[i].transform.position = cameraPosition + new Vector3((stage.x - 350) / 100,
                (200 - stage.y) / 100, 10);
            birds[i].flipX = !right;
            if (seconds >= nextAnimation[i])
            {
                bool glide = Random.value < .5f;
                glideFrame[i] = glide ? Random.Range(0, 2) : -1;
                animationStart[i] = seconds;
                nextAnimation[i] = seconds + Random.Range(0, glide ? 3f : 10f);
            }
            int frame = glideFrame[i] >= 0 ? glideFrame[i] :
                Flap[Mathf.FloorToInt((seconds - animationStart[i]) / flapDelay[i]) % Flap.Length];
            birds[i].sprite = frames[frame];
        }
    }

    private void OnDestroy()
    {
        if (frames == null) return;
        foreach (var frame in frames) Destroy(frame);
    }
}
