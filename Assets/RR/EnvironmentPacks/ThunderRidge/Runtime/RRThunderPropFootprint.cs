using UnityEngine;

// Opaque source-art foot samples, in the sprite's local coordinates. Kept in
// the scene so acceptance checks can compare visible feet with actual terrain.
public sealed class RRThunderPropFootprint : MonoBehaviour
{
    public Vector2[] contacts;
}
