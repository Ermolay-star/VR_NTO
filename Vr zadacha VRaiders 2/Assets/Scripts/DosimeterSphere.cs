using UnityEngine;

public class DosimeterSphere : MonoBehaviour, IPhysicsInteractable
{
    public float accumulatedDose = 0f;
    public float maxVisualDose = 100f;
    public Gradient doseGradient;

    private Renderer _rend;
    private Collider _col;
    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    private void Awake()
    {
        _rend = GetComponent<Renderer>();
        _col = GetComponent<Collider>();
    }

    private void OnEnable() => SimulationCore.Instance?.RegisterObject(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterObject(this);

    public virtual bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        accumulatedDose += particle.Intensity;
        UpdateVisual();
        return false;
    }

    protected virtual void UpdateVisual()
    {
        if (_rend != null && doseGradient != null)
            _rend.material.color = doseGradient.Evaluate(Mathf.Clamp01(accumulatedDose / maxVisualDose));
    }

    public void ResetDose()
    {
        accumulatedDose = 0f;
        UpdateVisual();
    }
}

public class SecondaryEmitterRod : DosimeterSphere
{
    public float criticalDose = 50f;
    public bool isActivated = false;
    private float _emitTimer;

    public override bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        accumulatedDose += particle.Intensity;
        UpdateVisual();
        if (!isActivated && accumulatedDose >= criticalDose)
            isActivated = true;
        return true;
    }

    private void Update()
    {
        if (!isActivated || SimulationCore.Instance == null || SimulationCore.Instance.IsPaused) return;
        _emitTimer += Time.deltaTime * SimulationCore.Instance.TimeScale;
        if (_emitTimer >= 0.05f)
        {
            _emitTimer = 0f;
            for (int i = 0; i < 6; i++)
                SimulationCore.Instance.SpawnParticle(transform.position, Random.onUnitSphere * 4f, 0.8f);
        }
    }
}
