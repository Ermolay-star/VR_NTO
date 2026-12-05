using UnityEngine;

public class BarrierObject : MonoBehaviour, IPhysicsInteractable
{
    public enum BarrierType { SolidOpaque, ExponentialAttenuation }

    [Header("Настройки преграды")]
    public BarrierType type = BarrierType.ExponentialAttenuation;
    [Range(0.1f, 10f)] public float density = 2.5f;
    [Range(0.1f, 5f)] public float thickness = 1.0f;

    public const float AttenuationScale = 0.55f;

    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake()
    {
        _col = GetComponentInChildren<Collider>();

        // Вытягиваем коллайдеры строго по МИРОВОЙ вертикали (вверх), учитывая поворот -90° из Blender
        Vector3 localUp = transform.InverseTransformDirection(Vector3.up);
        BoxCollider[] boxes = GetComponentsInChildren<BoxCollider>();
        for (int i = 0; i < boxes.Length; i++)
        {
            BoxCollider box = boxes[i];
            if (box != null)
            {
                Vector3 sz = box.size;
                if (Mathf.Abs(localUp.x) > 0.5f) sz.x *= 5.0f;
                else if (Mathf.Abs(localUp.y) > 0.5f) sz.y *= 5.0f;
                else sz.z *= 5.0f;
                box.size = sz;
            }
        }
    }

    private void OnEnable()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.RegisterObject(this);
    }

    private void OnDisable()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.UnregisterObject(this);
    }

    public float GetTransmissionFactor()
    {
        if (type == BarrierType.SolidOpaque) return 0f;
        // Префабы из Blender имеют базовый localScale = 100
        float normScaleX = transform.localScale.x > 10f ? transform.localScale.x * 0.01f : transform.localScale.x;
        float realThickness = thickness * Mathf.Max(0.2f, normScaleX);
        return Mathf.Exp(-density * realThickness * AttenuationScale);
    }

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        if (type == BarrierType.SolidOpaque)
        {
            particle.Intensity = 0f;
            particle.BaseIntensity = 0f;
            return true;
        }

        float attenuation = GetTransmissionFactor();
        particle.BaseIntensity *= attenuation;
        particle.Intensity *= attenuation;

        if (particle.Intensity < 0.8f)
        {
            particle.Intensity = 0f;
            particle.BaseIntensity = 0f;
            return true;
        }

        if (particle.Velocity.sqrMagnitude > 0.0001f)
            particle.Position = hitPoint + particle.Velocity.normalized * 0.05f;
        return false;
    }
}
