using UnityEngine;

public class ModeratorZone : MonoBehaviour, IPhysicsInteractable
{
    [Range(0.1f, 0.99f)] public float slowdownFactor = 0.5f;
    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake() => _col = GetComponent<Collider>();
    private void OnEnable() => SimulationCore.Instance?.RegisterObject(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterObject(this);

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        particle.Velocity *= Mathf.Pow(slowdownFactor, deltaTime);
        return false;
    }
}

