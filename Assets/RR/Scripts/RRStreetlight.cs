using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class RRStreetlight : MonoBehaviour
{
    public float framesPerSecond;
    public string sequence;
    private SpriteRenderer beam;

    private void Awake() => beam = GetComponent<SpriteRenderer>();

    private void Update()
    {
        int frame = (int)(Time.timeSinceLevelLoad * framesPerSecond) % sequence.Length;
        beam.enabled = sequence[frame] == '0';
    }
}
