using UnityEngine;

public class DeviceVisualFeedback : MonoBehaviour
{
    [Header("Визуальный отклик прибора")]
    public bool rotateWhenActive = false;
    public Vector3 rotationSpeed = new Vector3(0f, 45f, 0f);
    public bool pulseEmissionWithDose = true;

    private Renderer _rend;
    private DosimeterSphere _dosimeter;
    private MaterialPropertyBlock _propBlock;

    private void Awake()
    {
        _rend = GetComponentInChildren<Renderer>();
        _dosimeter = GetComponent<DosimeterSphere>();
        _propBlock = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (SimulationCore.Instance != null && SimulationCore.Instance.IsPaused) return;

        // Плавное вращение рабочих элементов (например, головки излучателя)
        if (rotateWhenActive)
            transform.Rotate(rotationSpeed * Time.deltaTime, Space.Self);

        // Пульсация свечения (Emission) пропорционально накопленной дозе радиации
        if (pulseEmissionWithDose && _rend != null && _dosimeter != null)
        {
            float ratio = Mathf.Clamp01(_dosimeter.accumulatedDose / _dosimeter.maxVisualDose);
            if (ratio > 0.01f)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.25f * ratio;
                Color baseCol = _dosimeter.doseGradient.Evaluate(ratio);
                _rend.GetPropertyBlock(_propBlock);
                _propBlock.SetColor("_BaseColor", baseCol);
                _propBlock.SetColor("_EmissionColor", baseCol * (ratio * 2.5f * pulse));
                _rend.SetPropertyBlock(_propBlock);
            }
        }
    }
}

