using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class RRSourceAnimation : MonoBehaviour
{
    public Sprite[] frames;
    public int[] sequence;
    public float framesPerSecond;
    public bool loop;
    public SpriteRenderer target;
    public int CurrentFrame { get; private set; }
    private SpriteRenderer art;
    private float elapsed;

    private void Awake()
    {
        art = target ? target : GetComponent<SpriteRenderer>();
        Advance(0);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        Advance((int)(elapsed * framesPerSecond));
    }

    private void Advance(int index)
    {
        if (sequence == null || sequence.Length == 0 || frames == null || frames.Length == 0) return;
        index = loop ? index % sequence.Length : Mathf.Min(index, sequence.Length - 1);
        CurrentFrame = Mathf.Clamp(sequence[index], 0, frames.Length - 1);
        art.sprite = frames[CurrentFrame];
    }
}
