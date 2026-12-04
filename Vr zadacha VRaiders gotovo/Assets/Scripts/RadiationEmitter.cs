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

    [Header("Точная настройка синей точки дула")]
    public float directionOffsetAngle = 180f;
    [Range(0.1f, 1.0f)] public float nozzleHeightRatio = 0.78f; // Высота синей точки от низа тумбы (0.78 = центр ядра башни)
    [Range(0.0f, 1.0f)] public float nozzleForwardRatio = 0.55f; // Вынос вперед к передней линзе
    public float nozzleExtraY = 0f;

    private float _accumulator;

    private void Update()
    {
        if (SimulationCore.Instance == null || SimulationCore.Instance.IsPaused) return;

        float dt = Time.deltaTime * SimulationCore.Instance.TimeScale;
        _accumulator += emissionRate * dt;

        while (_accumulator >= 1f)
        {
            _accumulator -= 1f;
            Vector3 dir = GetEmissionDirection();
            Vector3 spawnPos = GetNozzlePosition();
            SimulationCore.Instance.SpawnParticle(spawnPos, dir * particleSpeed, sourcePower);
        }
    }

    public void SetBeamMode(BeamMode newMode)
    {
        mode = newMode;
    }

    // Возвращает точные координаты синей точки в верхней части излучателя
    public Vector3 GetNozzlePosition()
    {
        Component[] rends = GetComponentsInChildren(typeof(Renderer));
        if (rends.Length > 0)
        {
            Renderer first = rends[0] as Renderer;
            Bounds b = first.bounds;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i] as Renderer;
                if (r != null) b.Encapsulate(r.bounds);
            }

            Vector3 forward = GetFlatForward();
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

    private Vector3 GetEmissionDirection()
    {
        Vector3 forwardFlat = GetFlatForward();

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