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
    [Header("Настройки графитового стержня (без цвета, 12+ лучей)")]
    public int secondaryRayCount = 12;
    public float secondaryRayLength = 4.5f;
    public float emissionRadius = 5.5f;
    public float ambientHeatPower = 20f;
    public float rodCoolSpeed = 12f;
    public float stopThreshold = 5f;
    public bool isActivated = false;

    private float _emitTimer;
    private LineRenderer[] _secondaryRays;

    protected override void Awake()
    {
        _col = GetComponentInChildren(typeof(Collider)) as Collider;

        // Создаем минимум 12 всенаправленных лучей вторичной эмиссии (без изменения цвета самого стержня)
        int count = Mathf.Max(12, secondaryRayCount);
        _secondaryRays = new LineRenderer[count];

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material rayMat = new Material(shader);
        Color neonViolet = new Color(0.75f, 0.15f, 1.0f, 1.0f) * 2.8f;
        rayMat.color = neonViolet;
        if (rayMat.HasProperty("_BaseColor"))
            rayMat.SetColor("_BaseColor", neonViolet);

        for (int i = 0; i < count; i++)
        {
            GameObject go = new GameObject($"RodSecondaryRay_{i}");
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent(typeof(LineRenderer)) as LineRenderer;
            lr.material = rayMat;
            lr.startWidth = 0.02f;
            lr.endWidth = 0.005f;
            lr.useWorldSpace = true;
            lr.positionCount = 0;

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.85f, 0.25f, 1.0f), 0f),
                    new GradientColorKey(new Color(0.45f, 0.05f, 0.95f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.15f, 1f)
                }
            );
            lr.colorGradient = grad;
            _secondaryRays[i] = lr;
        }
    }

    // Стержень остается в родных цветах модели без цветового отображения заряда
    protected override void UpdateVisual()
    {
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

    private Vector3 GetEmissionOrigin()
    {
        Component[] rends = GetComponentsInChildren(typeof(Renderer));
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i] as Renderer;
            if (r != null && !(r is LineRenderer))
                return new Vector3(r.bounds.center.x, r.bounds.min.y + r.bounds.size.y * 0.65f, r.bounds.center.z);
        }
        return transform.position + Vector3.up * 0.35f;
    }

    protected override void Update()
    {
        if (SimulationCore.Instance == null || SimulationCore.Instance.IsPaused) return;

        float dt = Time.deltaTime * SimulationCore.Instance.TimeScale;

        // Разрядка, когда первичный луч убран
        if (Time.time - _lastHitTime > 0.12f && accumulatedDose > 0f)
        {
            accumulatedDose = Mathf.Max(0f, accumulatedDose - rodCoolSpeed * dt);
        }

        // Когда внутренний заряд опустился до нижнего порога — выключаем излучение
        if (isActivated && accumulatedDose <= stopThreshold)
        {
            isActivated = false;
        }

        Vector3 origin = GetEmissionOrigin();

        // Отрисовка 12 лучей во все стороны (упираются в стенки и проходят через дозиметры)
        if (_secondaryRays != null)
        {
            int count = _secondaryRays.Length;
            for (int i = 0; i < count; i++)
            {
                LineRenderer lr = _secondaryRays[i];
                if (!isActivated)
                {
                    lr.positionCount = 0;
                    continue;
                }

                float angle = (360f / count) * i;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
                float dist = secondaryRayLength;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, secondaryRayLength))
                {
                    if (hit.collider.GetComponentInParent(typeof(SecondaryEmitterRod)) == null &&
                        hit.collider.GetComponentInParent(typeof(BarrierObject)) != null)
                    {
                        dist = hit.distance;
                    }
                }

                lr.positionCount = 2;
                lr.SetPosition(0, origin);
                lr.SetPosition(1, origin + dir * dist);
            }
        }

        if (!isActivated) return;

        // Нагрев соседних дозиметров вокруг стержня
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
        // Выброс 3D-частиц по тем же 12 направлениям
        _emitTimer += dt;
        if (_emitTimer >= 0.06f)
        {
            _emitTimer = 0f;
            int count = _secondaryRays != null ? _secondaryRays.Length : 12;
            for (int i = 0; i < count; i++)
            {
                float angle = (360f / count) * i;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
                SimulationCore.Instance.SpawnParticle(origin, dir * 3.8f, 1.5f);
            }
        }
    }
}