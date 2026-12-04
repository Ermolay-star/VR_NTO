using UnityEngine;

public class RadiationEmitter : MonoBehaviour
{
    public enum BeamMode { Omnidirectional, Cone, Beam }

    public BeamMode mode = BeamMode.Cone;
    [Range(5f, 90f)] public float coneAngle = 30f;
    public float emissionRate = 120f;
    public float particleSpeed = 6f;
    public float sourcePower = 10f;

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
            SimulationCore.Instance.SpawnParticle(transform.position + dir * 0.4f, dir * particleSpeed, sourcePower);
        }
    }

    private Vector3 GetEmissionDirection()
    {
        switch (mode)
        {
            case BeamMode.Beam:
                return transform.forward;
            case BeamMode.Cone:
                Vector2 rnd = Random.insideUnitCircle * Mathf.Tan(coneAngle * 0.5f * Mathf.Deg2Rad);
                return (transform.forward + transform.right * rnd.x + transform.up * rnd.y).normalized;
            default:
                return Random.onUnitSphere;
        }
    }
}
