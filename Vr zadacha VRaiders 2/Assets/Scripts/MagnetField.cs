using UnityEngine;

public class MagnetField : MonoBehaviour
{
    public Vector3 magneticFieldB = new Vector3(0, 5f, 0);
    public float radius = 3f;

    private void OnEnable() => SimulationCore.Instance?.RegisterMagnet(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterMagnet(this);

    public Vector3 GetLorentzAcceleration(Vector3 particlePos, Vector3 velocity, float charge)
    {
        float dist = Vector3.Distance(transform.position, particlePos);
        if (dist > radius || Mathf.Approximately(magneticFieldB.sqrMagnitude, 0f)) return Vector3.zero;

        float falloff = 1f - (dist / radius);
        return charge * Vector3.Cross(velocity, magneticFieldB * falloff);
    }
}

