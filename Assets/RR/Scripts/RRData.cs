using System;
using UnityEngine;

// Serialized directly from the user's Renegade Racing SWF XML resources.
[Serializable] public class RRPoint { public float x, y; }
[Serializable] public class RRTerrain { public string layer, material, gfx; public bool visualOnly; public RRPoint[] points; public float lineSize, friction; public string[] lineTextures; public Color tint; }
[Serializable] public class RRScenery { public string gfx, layer; public float x, y, width, height; public int variant; public float angle; public bool reverse; public Color tint; }
[Serializable] public class RRBackground { public string gfx, layer; public float scroll, width, height; }
[Serializable] public class RRWater { public float x, y, width, height; }
[Serializable] public class RRAIStart { public float x, y; public int carType; }
[Serializable] public class RRLevelData {
    public int index;
    public string title;
    public RRPoint spawn;
    public RRTerrain[] terrain;
    public RRScenery[] scenery;
    public RRBackground[] backgrounds;
    public RRWater[] water;
    public RRAIStart[] opponents;
    public RRPoint finish;
    public RRPoint[] coins;
    public float gravity;
}
[Serializable] public class RRCarList { public RRCarData[] cars; }
[Serializable] public class RRCarData {
    public float statsTurbo;
    public string name, bodyGfx, backWheelGfx, frontWheelGfx;
    public float width, height, backX, backY, frontX, frontY, backRadius, frontRadius;
    public float velocity, maxVelocity, jumpPower, angularVelocity, suspensionFrequency;
    public float suspensionDamping, brakeMultiplier, wheelFriction;
    public float bodyDensity, bodyFriction, bodyFrictionWheelCollision, bodyAngularDamping;
    public float bodyAngularDampingWheelCollisionMultiplier, airResistance;
    public float backWheelDensity, frontWheelDensity, axilRadius, suspensionDepth;
    public float wheelAngularDamping, wheelFreeWheelAngularDamping, reverseMultiplier, oneWheelMultiplier;
    public float angularVelocityMax, angularVelocityWheelCollisionMultiplier, frontWheelieAngleMax, backWheelieAngleMax;
    public float gripMultiplier, engineSoundVelocityMultiplier;
    public Vector2[] vertices;
}
