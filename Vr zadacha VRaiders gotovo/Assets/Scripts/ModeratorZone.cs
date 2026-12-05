using UnityEngine;

public class ModeratorZone : MonoBehaviour, IPhysicsInteractable
{
    [Range(0.1f, 0.99f)] public float slowdownFactor = 0.5f;
    private Collider _col;
    private ModeratorVisual _visual;

    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake()
    {
        _col = GetComponent<Collider>();
        _visual = GetComponentInChildren<ModeratorVisual>();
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

    public bool ContainsPoint(Vector3 point)
    {
        if (_col == null) return false;
        if (!_col.bounds.Contains(point)) return false;
        Vector3 closest = _col.ClosestPoint(point);
        return (closest - point).sqrMagnitude < 1e-5f;
    }

    public void NotifyVisual()
    {
        if (_visual != null)
            _visual.NotifyActivity();
    }

    public bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        particle.Velocity *= Mathf.Pow(slowdownFactor, deltaTime);
        NotifyVisual();
        return false;
    }
}
