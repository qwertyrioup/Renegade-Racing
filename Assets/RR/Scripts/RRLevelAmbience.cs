using UnityEngine;

public class RRLevelAmbience : MonoBehaviour
{
    public AudioSource source;
    public AudioClip[] clips;
    public float minimumDelay, randomDelay;
    public bool lightning;

    private float nextSound, flashStart, flashDuration;

    private void Start()
    {
        if (randomDelay > 0) Schedule();
        else
        {
            source.clip = clips[Random.Range(0, clips.Length)];
            source.loop = true;
            source.Play();
        }
    }

    private void Schedule() => nextSound = Time.time + minimumDelay + Random.value * randomDelay;

    private void Update()
    {
        if (randomDelay <= 0 || Time.time < nextSound) return;
        source.PlayOneShot(clips[Random.Range(0, clips.Length)]);
        if (lightning)
        {
            flashStart = Time.time;
            flashDuration = Random.value;
        }
        Schedule();
    }

    private void OnGUI()
    {
        if (flashDuration <= 0 || Event.current.type != EventType.Repaint) return;
        float alpha = 1 - (Time.time - flashStart) / flashDuration;
        if (alpha <= 0) return;
        Color previous = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
