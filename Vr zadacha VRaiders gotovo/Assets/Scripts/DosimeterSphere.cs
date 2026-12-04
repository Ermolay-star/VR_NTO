using UnityEngine;

public class DosimeterSphere : MonoBehaviour, IPhysicsInteractable
{
    [Header("Настройки дозиметра")]
    public float accumulatedDose = 0f;
    public float maxVisualDose = 100f;
    public float heatSpeed = 35f;
    public Gradient doseGradient;

    protected Material _sphereMat;
    protected Collider _col;
    protected float _lastHitTime = -10f;

    public Bounds WorldBounds => _col != null ? _col.bounds : new Bounds(transform.position, Vector3.one);

    protected void EnsureGradient()
    {
        if (doseGradient == null || doseGradient.colorKeys == null || doseGradient.colorKeys.Length <= 1)
        {
            doseGradient = new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(new Color(0f, 0.85f, 1f), 0f),
                    new GradientColorKey(Color.green, 0.35f),
                    new GradientColorKey(Color.yellow, 0.7f),
                    new GradientColorKey(Color.red, 1f)
                },
                alphaKeys = new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                }
            };
        }
    }

    protected virtual void Awake()
    {
        EnsureGradient();
        _col = GetComponentInChildren(typeof(Collider)) as Collider;

        Component[] rends = GetComponentsInChildren(typeof(Renderer));
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i] as Renderer;
            if (r == null) continue;

            Material[] mats = r.materials;
            for (int m = 0; m < mats.Length; m++)
            {
                string matName = mats[m].name.ToLower();
                if (mats[m].IsKeywordEnabled("_EMISSION") || matName.Contains("glow") || matName.Contains("core") || matName.Contains("sphere") || matName.Contains("neon") || mats[m].color.b > 0.6f)
                {
                    _sphereMat = mats[m];
                    break;
                }
            }
            if (_sphereMat == null && mats.Length > 1)
                _sphereMat = mats[1];
            else if (_sphereMat == null && mats.Length == 1 && rends.Length == 1)
                _sphereMat = mats[0];

            if (_sphereMat != null) break;
        }

        UpdateVisual();
    }

    private void OnEnable() => SimulationCore.Instance?.RegisterObject(this);
    private void OnDisable() => SimulationCore.Instance?.UnregisterObject(this);

    public virtual void RegisterRayHit(float intensity, float dt)
    {
        _lastHitTime = Time.time;
        accumulatedDose = Mathf.Min(maxVisualDose, accumulatedDose + heatSpeed * (intensity / 10f) * dt);
        UpdateVisual();
    }

    public virtual bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        RegisterRayHit(particle.Intensity, deltaTime);
        return false;
    }

    protected virtual void Update()
    {
        if (SimulationCore.Instance != null && SimulationCore.Instance.IsPaused) return;

        if (Time.time - _lastHitTime > 0.12f && accumulatedDose > 0f)
        {
            float coolSpeed = heatSpeed * 0.1f;
            accumulatedDose = Mathf.Max(0f, accumulatedDose - coolSpeed * Time.deltaTime * SimulationCore.Instance.TimeScale);
            UpdateVisual();
        }
    }

    protected virtual void UpdateVisual()
    {
        EnsureGradient();
        if (_sphereMat == null) return;

        float ratio = Mathf.Clamp01(accumulatedDose / maxVisualDose);
        Color col = doseGradient.Evaluate(ratio);
        _sphereMat.color = col;
        if (_sphereMat.HasProperty("_BaseColor"))
            _sphereMat.SetColor("_BaseColor", col);
        if (_sphereMat.HasProperty("_EmissionColor"))
        {
            _sphereMat.EnableKeyword("_EMISSION");
            _sphereMat.SetColor("_EmissionColor", col * (ratio * 2.2f));
        }
    }

    public void ResetDose()
    {
        accumulatedDose = 0f;
        UpdateVisual();
    }
}

public class SecondaryEmitterRod : DosimeterSphere
{
    [Header("Настройки графитового стержня")]
    public float emissionRadius = 5.5f;
    public float ambientHeatPower = 20f;
    public float rodCoolSpeed = 12f;
    public float stopThreshold = 5f;
    public bool isActivated = false;

    private float _emitTimer;
    private Material[] _rodMaterials;
    private LineRenderer _chargeRing;
    private Material _ringMat;

    protected override void Awake()
    {
        EnsureGradient();
        _col = GetComponentInChildren(typeof(Collider)) as Collider;

        Component[] rends = GetComponentsInChildren(typeof(Renderer));
        System.Collections.ArrayList matList = new System.Collections.ArrayList();

        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i] as Renderer;
            if (r == null) continue;
            Material[] mats = r.materials;
            for (int m = 0; m < mats.Length; m++)
            {
                Color c = mats[m].HasProperty("_BaseColor") ? mats[m].GetColor("_BaseColor") : mats[m].color;
                float brightness = (c.r + c.g + c.b) / 3f;
                if (mats.Length == 1 || brightness > 0.25f || mats[m].IsKeywordEnabled("_EMISSION"))
                {
                    matList.Add(mats[m]);
                }
            }
        }

        _rodMaterials = new Material[matList.Count];
        for (int i = 0; i < matList.Count; i++)
            _rodMaterials[i] = matList[i] as Material;

        CreateChargeIndicatorRing();
        UpdateVisual();
    }

    private void CreateChargeIndicatorRing()
    {
        GameObject ringGo = new GameObject("RodChargeIndicatorRing");
        ringGo.transform.SetParent(transform, false);

        _chargeRing = ringGo.AddComponent(typeof(LineRenderer)) as LineRenderer;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _ringMat = new Material(shader);
        _chargeRing.material = _ringMat;
        _chargeRing.useWorldSpace = true;
        _chargeRing.loop = true;
        _chargeRing.startWidth = 0.065f;
        _chargeRing.endWidth = 0.065f;
        _chargeRing.positionCount = 36;
    }

    private void RefreshRingPositions()
    {
        if (_chargeRing == null) return;

        float radius = 0.65f;
        float ringY = transform.position.y + 0.08f;

        Component[] rends = GetComponentsInChildren(typeof(Renderer));
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i] as Renderer;
            if (r != null && !(r is LineRenderer))
            {
                radius = Mathf.Max(0.35f, Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) * 1.45f);
                ringY = r.bounds.min.y + 0.05f;
                break;
            }
        }

        int segments = _chargeRing.positionCount;
        for (int i = 0; i < segments; i++)
        {
            float angle = (Mathf.PI * 2f * i) / segments;
            Vector3 pt = new Vector3(
                transform.position.x + Mathf.Cos(angle) * radius,
                ringY,
                transform.position.z + Mathf.Sin(angle) * radius
            );
            _chargeRing.SetPosition(i, pt);
        }
    }

    protected override void UpdateVisual()
    {
        float ratio = Mathf.Clamp01(accumulatedDose / maxVisualDose);
        bool isChargingNow = (Time.time - _lastHitTime) <= 0.15f;

        // Горит ярко-красным сразу, как только энергия пополняется от луча (или пока активна вторичная эмиссия)
        Color col = (isChargingNow || isActivated)
            ? new Color(1f, 0.08f, 0.05f)
            : Color.Lerp(new Color(0f, 0.85f, 1f), new Color(1f, 0.08f, 0.05f), ratio);

        float glowBoost = (isChargingNow || isActivated) ? 3.2f : (0.6f + ratio * 2.2f);

        if (_rodMaterials != null)
        {
            for (int i = 0; i < _rodMaterials.Length; i++)
            {
                Material mat = _rodMaterials[i];
                if (mat == null) continue;

                mat.color = col;
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * glowBoost);
                }
            }
        }

        if (_ringMat != null)
        {
            Color hdrCol = col * (glowBoost * 1.1f);
            _ringMat.color = hdrCol;
            if (_ringMat.HasProperty("_BaseColor"))
                _ringMat.SetColor("_BaseColor", hdrCol);
        }
    }

    public override void RegisterRayHit(float intensity, float dt)
    {
        if (intensity < 2.5f) return;

        base.RegisterRayHit(intensity, dt);

        if (!isActivated && accumulatedDose >= maxVisualDose * 0.98f)
        {
            isActivated = true;
        }
    }

    public override bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        if (particle.Intensity >= 2.5f)
            RegisterRayHit(particle.Intensity, deltaTime);

        return true;
    }

    protected override void Update()
    {
        RefreshRingPositions();

        if (SimulationCore.Instance == null || SimulationCore.Instance.IsPaused) return;

        float dt = Time.deltaTime * SimulationCore.Instance.TimeScale;

        if (Time.time - _lastHitTime > 0.12f && accumulatedDose > 0f)
        {
            accumulatedDose = Mathf.Max(0f, accumulatedDose - rodCoolSpeed * dt);
        }

        if (isActivated && accumulatedDose <= stopThreshold)
        {
            isActivated = false;
        }

        UpdateVisual();

        if (!isActivated) return;
        UnityEngine.Object[] allDosimeters = FindObjectsByType(typeof(DosimeterSphere), FindObjectsSortMode.None);
        for (int i = 0; i < allDosimeters.Length; i++)
        {
            DosimeterSphere dos = allDosimeters[i] as DosimeterSphere;
            if (dos == null || dos == this || dos is SecondaryEmitterRod) continue;
            float dist = Vector3.Distance(
            new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(dos.transform.position.x, 0f, dos.transform.position.z)
            );
            if (dist <= emissionRadius)
            {
                float falloff = 1f - (dist / emissionRadius);
                dos.RegisterRayHit(ambientHeatPower * falloff, dt);
            }
        }
        _emitTimer += dt;
        if (_emitTimer >= 0.05f)
        {
            _emitTimer = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
                SimulationCore.Instance.SpawnParticle(transform.position + Vector3.up * 0.2f, dir * 3.8f, 1.5f);
            }
        }
    }
}