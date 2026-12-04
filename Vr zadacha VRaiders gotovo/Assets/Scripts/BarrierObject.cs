using UnityEngine;

public class BarrierObject : MonoBehaviour, IPhysicsInteractable
{
    public enum BarrierType { SolidOpaque, ExponentialAttenuation }

    [Header("Настройки преграды")]
    public BarrierType type = BarrierType.ExponentialAttenuation;
    [Range(0.1f, 10f)] public float density = 3.5f;
    [Range(0.1f, 5f)] public float thickness = 1.0f;

    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake()
    {
        _col = GetComponentInChildren(typeof(Collider)) as Collider;

        // Вытягиваем коллайдеры строго по МИРОВОЙ вертикали (вверх), учитывая поворот -90° из Blender
        Vector3 localUp = transform.InverseTransformDirection(Vector3.up);
        Component[] boxes = GetComponentsInChildren(typeof(BoxCollider));
        for (int i = 0; i < boxes.Length; i++)
        {
            BoxCollider box = boxes[i] as BoxCollider;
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

    private void OnEnable() => SimulationCore.Instance?.RegisterObject(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterObject(this);

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        if (type == BarrierType.SolidOpaque)
        {
            particle.Intensity = 0f;
            return true;
        }

        float realThickness = thickness * Mathf.Max(0.2f, transform.localScale.x);
        float attenuation = Mathf.Exp(-density * realThickness * 2.2f);
        particle.Intensity *= attenuation;

        if (particle.Intensity < 1.2f)
        {
            particle.Intensity = 0f;
            return true;
        }

        particle.Position = hitPoint + particle.Velocity.normalized * 0.05f;
        return false;
    }
}
