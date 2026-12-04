using UnityEngine;

public class MirrorObject : MonoBehaviour, IPhysicsInteractable
{
    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake() => _col = GetComponent<Collider>();
    private void OnEnable() => SimulationCore.Instance?.RegisterObject(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterObject(this);

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        particle.Velocity = Vector3.Reflect(particle.Velocity, hitNormal);
        particle.Position = hitPoint + hitNormal * 0.02f;
        return false;
    }
}
