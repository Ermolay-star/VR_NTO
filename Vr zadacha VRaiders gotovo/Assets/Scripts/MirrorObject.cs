using UnityEngine;

public class MirrorObject : MonoBehaviour, IPhysicsInteractable
{
    [Header("Состояние прибора")]
    public bool isDeviceEnabled = true;

    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake()
    {
        _col = GetComponentInChildren(typeof(Collider)) as Collider;

        // Вытягиваем коллайдер зеркала строго по МИРОВОЙ вертикали, чтобы поднятый луч никогда не пролетал над ним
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

    // Вычисляет точную нормаль зеркальной плоскости в горизонтальной плоскости (X, Z)
    public Vector3 GetMirrorPlaneNormal(Vector3 incomingVelocity)
    {
        // У плоского зеркала одна горизонтальная ось короткая (толщина рамы), а другая длинная (ширина стекла).
        // Нормаль стекла всегда совпадает с короткой горизонтальной осью!
        Vector3 n = Vector3.forward;

        Component[] rends = GetComponentsInChildren(typeof(Renderer));
        if (rends.Length > 0)
        {
            Renderer r = rends[0] as Renderer;
            if (r != null)
            {
                Vector3 localSize = r.localBounds.size;
                Vector3 axisX = new Vector3(transform.right.x, 0f, transform.right.z);
                Vector3 axisY = new Vector3(transform.up.x, 0f, transform.up.z);
                Vector3 axisZ = new Vector3(transform.forward.x, 0f, transform.forward.z);

                float lenX = axisX.sqrMagnitude > 0.05f ? localSize.x : 99999f;
                float lenY = axisY.sqrMagnitude > 0.05f ? localSize.y : 99999f;
                float lenZ = axisZ.sqrMagnitude > 0.05f ? localSize.z : 99999f;

                if (lenX <= lenY && lenX <= lenZ) n = axisX;
                else if (lenY <= lenX && lenY <= lenZ) n = axisY;
                else n = axisZ;
            }
        }

        if (n.sqrMagnitude < 0.001f) n = Vector3.forward;
        n.Normalize();

        if (Vector3.Dot(incomingVelocity, n) > 0f)
            n = -n;

        return n;
    }

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        if (!isDeviceEnabled)
        {
            particle.Intensity = 0f;
            return true;
        }

        Vector3 normal = GetMirrorPlaneNormal(particle.Velocity);
        particle.Velocity = Vector3.Reflect(particle.Velocity, normal);
        particle.Position = hitPoint + normal * 0.05f;
        return false;
    }
}