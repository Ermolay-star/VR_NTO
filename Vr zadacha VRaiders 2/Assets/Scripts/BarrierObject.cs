using UnityEngine;

public class BarrierObject : MonoBehaviour, IPhysicsInteractable
{
    public enum BarrierType { SolidOpaque, ExponentialAttenuation }

    [Header("Настройки преграды")]
    public BarrierType type = BarrierType.ExponentialAttenuation;
    [Range(0.1f, 10f)] public float density = 1.5f;
    [Range(0.1f, 5f)] public float thickness = 0.5f;

    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake() => _col = GetComponent<Collider>();
    private void OnEnable() => SimulationCore.Instance?.RegisterObject(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterObject(this);

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        if (type == BarrierType.SolidOpaque)
        {
            particle.Intensity = 0f;
            return true;
        }

        float attenuation = Mathf.Exp(-density * thickness);
        particle.Intensity *= attenuation;
        particle.Position += particle.Velocity.normalized * 0.05f;
        return particle.Intensity < 0.01f;
    }
}

