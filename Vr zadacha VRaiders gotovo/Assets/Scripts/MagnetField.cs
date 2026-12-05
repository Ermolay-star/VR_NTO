using UnityEngine;

public class MagnetField : MonoBehaviour
{
    public Vector3 magneticFieldB = new Vector3(0, 5f, 0);
    public float radius = 3f;

    private void OnEnable()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.RegisterMagnet(this);
    }

    private void OnDisable()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.UnregisterMagnet(this);
    }

    public Vector3 GetLorentzAcceleration(Vector3 particlePos, Vector3 velocity, float charge)
    {
        if (radius <= 0.0001f || magneticFieldB.sqrMagnitude <= 1e-8f)
            return Vector3.zero;

        float dx = particlePos.x - transform.position.x;
        float dz = particlePos.z - transform.position.z;
        float sqrDist = dx * dx + dz * dz;
        float rSq = radius * radius;
        if (sqrDist > rSq)
            return Vector3.zero;

        float dist = Mathf.Sqrt(sqrDist);
        float falloff = 1f - (dist / radius);
        return charge * Vector3.Cross(velocity, magneticFieldB * falloff);
    }
}
