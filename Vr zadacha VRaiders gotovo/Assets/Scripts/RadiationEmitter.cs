using UnityEngine;

public class RadiationEmitter : MonoBehaviour
{
    public enum BeamMode { Omnidirectional, Cone, Beam }

    [Header("Настройки излучателя")]
    public BeamMode mode = BeamMode.Cone;
    [Range(5f, 120f)] public float coneAngle = 35f;
    public float emissionRate = 150f;
    public float particleSpeed = 6f;
    public float sourcePower = 12f;

    [Header("Динамическое время жизни частиц")]
    [Range(0.2f, 5f)] public float minParticleLife = 1.0f;
    [Range(0.3f, 8f)] public float maxParticleLife = 2.4f;

    [Header("Точная настройка синей точки дула")]
    public float directionOffsetAngle = 180f;
    [Range(0.1f, 1.0f)] public float nozzleHeightRatio = 0.78f; // Высота синей точки от низа тумбы (0.78 = центр ядра башни)
    [Range(0.0f, 1.0f)] public float nozzleForwardRatio = 0.55f; // Вынос вперед к передней линзе
    public float nozzleExtraY = 0f;

    private float _accumulator;
    private Renderer[] _cachedRenderers;

    private void Awake()
    {
        _cachedRenderers = GetComponentsInChildren<Renderer>(true);
    }

    private void OnEnable()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.RegisterEmitter(this);
    }

    private void OnDisable()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.UnregisterEmitter(this);
    }

    private void Update()
    {
        SimulationCore sim = SimulationCore.Instance;
        if (sim == null || sim.IsPaused) return;

        float dt = Mathf.Min(Time.deltaTime, 0.1f) * sim.TimeScale;
        _accumulator = Mathf.Min(_accumulator + emissionRate * dt, 256f);

        if (_accumulator < 1f) return;

        Vector3 forwardFlat = GetFlatForward();
        Vector3 spawnPos = GetNozzlePosition(forwardFlat);

        float lowLife = Mathf.Min(minParticleLife, maxParticleLife);
        float highLife = Mathf.Max(minParticleLife, maxParticleLife);
        float powerFactor = Mathf.Clamp(sourcePower / 12f, 0.5f, 2f);

        while (_accumulator >= 1f)
        {
            _accumulator -= 1f;
            Vector3 dir = GetEmissionDirection(forwardFlat);
            float dynamicLife = Random.Range(lowLife, highLife) * powerFactor;
            sim.SpawnParticle(spawnPos, dir * particleSpeed, sourcePower, dynamicLife);
        }
    }

    public void SetBeamMode(BeamMode newMode)
    {
        mode = newMode;
    }

    // Возвращает точные координаты синей точки в верхней части излучателя
    public Vector3 GetNozzlePosition()
    {
        return GetNozzlePosition(GetFlatForward());
    }

    private Vector3 GetNozzlePosition(Vector3 forward)
    {
        if (_cachedRenderers == null || _cachedRenderers.Length == 0)
            _cachedRenderers = GetComponentsInChildren<Renderer>(true);

        bool hasBounds = false;
        Bounds b = default;
        for (int i = 0; i < _cachedRenderers.Length; i++)
        {
            Renderer r = _cachedRenderers[i];
            if (r == null) continue;
            if (!hasBounds)
            {
                b = r.bounds;
                hasBounds = true;
            }
            else
            {
                b.Encapsulate(r.bounds);
            }
        }

        if (hasBounds)
        {
            float exactY = b.min.y + b.size.y * nozzleHeightRatio + nozzleExtraY;
            float forwardOffset = Mathf.Max(b.extents.x, b.extents.z) * nozzleForwardRatio;
            return new Vector3(b.center.x, exactY, b.center.z) + forward * forwardOffset;
        }

        return transform.position;
    }

    public Vector3 GetFlatForward()
    {
        Vector3 dir = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (dir.sqrMagnitude < 0.01f)
            dir = new Vector3(transform.up.x, 0f, transform.up.z);
        if (dir.sqrMagnitude < 0.01f)
            dir = Vector3.right;

        dir.Normalize();
        return Quaternion.AngleAxis(directionOffsetAngle, Vector3.up) * dir;
    }

    private Vector3 GetEmissionDirection(Vector3 forwardFlat)
    {
        switch (mode)
        {
            case BeamMode.Beam:
                return forwardFlat;

            case BeamMode.Cone:
                float halfAngle = coneAngle * 0.5f;
                float randomAngle = Random.Range(-halfAngle, halfAngle);
                return Quaternion.AngleAxis(randomAngle, Vector3.up) * forwardFlat;

            default:
                float fullAngle = Random.Range(0f, 360f);
                return Quaternion.AngleAxis(fullAngle, Vector3.up) * Vector3.forward;
        }
    }
}
