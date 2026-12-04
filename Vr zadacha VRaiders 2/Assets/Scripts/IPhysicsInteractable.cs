using UnityEngine;

public struct ParticleData
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Intensity;
    public float Charge;
    public float LifeTime;
    public float MaxLifeTime;
    public bool IsActive;
}

public interface IPhysicsInteractable
{
    Bounds WorldBounds { get; }
    bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime);
}
