using System.Collections.Generic;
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
    protected bool _visualDirty = true;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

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
        _col = GetComponentInChildren<Collider>();

        Renderer[] rends = GetComponentsInChildren<Renderer>();
        Renderer matchedRenderer = null;
        int matchedMatIdx = -1;

        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;

            Material[] sharedMats = r.sharedMaterials;
            for (int m = 0; m < sharedMats.Length; m++)
            {
                Material mat = sharedMats[m];
                if (mat == null) continue;
                string matName = mat.name.ToLowerInvariant();
                if (mat.IsKeywordEnabled("_EMISSION") || matName.Contains("glow") || matName.Contains("core") || matName.Contains("sphere") || matName.Contains("neon") || mat.color.b > 0.6f)
                {
                    matchedRenderer = r;
                    matchedMatIdx = m;
                    break;
                }
            }

            if (matchedRenderer == null && sharedMats.Length > 1)
            {
                matchedRenderer = r;
                matchedMatIdx = 1;
            }
            else if (matchedRenderer == null && sharedMats.Length == 1 && rends.Length == 1)
            {
                matchedRenderer = r;
                matchedMatIdx = 0;
            }

            if (matchedRenderer != null) break;
        }

        if (matchedRenderer != null && matchedMatIdx >= 0)
        {
            Material[] instMats = matchedRenderer.materials;
            if (matchedMatIdx < instMats.Length)
                _sphereMat = instMats[matchedMatIdx];
        }

        UpdateVisual();
    }

    protected virtual void OnDestroy()
    {
        if (_sphereMat != null)
            Destroy(_sphereMat);
    }

    protected virtual void OnEnable()
    {
        if (SimulationCore.Instance != null)
        {
            SimulationCore.Instance.RegisterObject(this);
            SimulationCore.Instance.RegisterDosimeter(this);
        }
    }

    protected virtual void OnDisable()
    {
        if (SimulationCore.Instance != null)
        {
            SimulationCore.Instance.UnregisterObject(this);
            SimulationCore.Instance.UnregisterDosimeter(this);
        }
    }

    public virtual void RegisterRayHit(float intensity, float dt)
    {
        _lastHitTime = Time.time;
        float nextDose = Mathf.Min(maxVisualDose, accumulatedDose + heatSpeed * (intensity * 0.1f) * dt);
        if (!Mathf.Approximately(nextDose, accumulatedDose))
        {
            accumulatedDose = nextDose;
            _visualDirty = true;
        }
    }

    public virtual bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        RegisterRayHit(particle.Intensity, deltaTime);
        return false;
    }

    protected virtual void Update()
    {
        SimulationCore sim = SimulationCore.Instance;
        if (sim == null || sim.IsPaused) return;

        if (Time.time - _lastHitTime > 0.12f && accumulatedDose > 0f)
        {
            float coolSpeed = heatSpeed * 0.1f;
            float dt = Mathf.Min(Time.deltaTime, 0.1f) * sim.TimeScale;
            accumulatedDose = Mathf.Max(0f, accumulatedDose - coolSpeed * dt);
            _visualDirty = true;
        }
    }

    protected virtual void LateUpdate()
    {
        if (_visualDirty)
        {
            _visualDirty = false;
            UpdateVisual();
        }
    }

    protected virtual void UpdateVisual()
    {
        EnsureGradient();
        if (_sphereMat == null) return;

        float ratio = maxVisualDose > 0.0001f ? Mathf.Clamp01(accumulatedDose / maxVisualDose) : 0f;
        Color col = doseGradient.Evaluate(ratio);
        _sphereMat.color = col;
        if (_sphereMat.HasProperty(BaseColorId))
            _sphereMat.SetColor(BaseColorId, col);
        if (_sphereMat.HasProperty(EmissionColorId))
        {
            _sphereMat.EnableKeyword("_EMISSION");
            _sphereMat.SetColor(EmissionColorId, col * (ratio * 2.2f));
        }
    }

    public void ResetDose()
    {
        accumulatedDose = 0f;
        _visualDirty = false;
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
    private Vector3[] _rayDirs;
    private Material _rayMat;
    private Renderer _bodyRenderer;

    protected override void Awake()
    {
        _col = GetComponentInChildren<Collider>();

        Renderer[] rends = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] != null && !(rends[i] is LineRenderer))
            {
                _bodyRenderer = rends[i];
                break;
            }
        }

        int count = Mathf.Max(12, secondaryRayCount);
        _secondaryRays = new LineRenderer[count];
        _rayDirs = new Vector3[count];

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _rayMat = new Material(shader);
        Color neonViolet = new Color(0.75f, 0.15f, 1.0f, 1.0f) * 2.8f;
        _rayMat.color = neonViolet;
        if (_rayMat.HasProperty("_BaseColor"))
            _rayMat.SetColor("_BaseColor", neonViolet);

        for (int i = 0; i < count; i++)
        {
            float angle = (360f / count) * i;
            _rayDirs[i] = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;

            GameObject go = new GameObject($"RodSecondaryRay_{i}");
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = _rayMat;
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

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_rayMat != null)
            Destroy(_rayMat);
    }

    protected override void UpdateVisual()
    {
    }

    public override void RegisterRayHit(float intensity, float dt)
    {
        if (intensity < 2.5f) return;

        base.RegisterRayHit(intensity, dt);

        if (!isActivated && accumulatedDose >= maxVisualDose * 0.98f)
            isActivated = true;
    }

    public override bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime)
    {
        if (particle.Intensity >= 2.5f)
            RegisterRayHit(particle.Intensity, deltaTime);

        return true;
    }

    private Vector3 GetEmissionOrigin()
    {
        if (_bodyRenderer != null)
        {
            Bounds b = _bodyRenderer.bounds;
            return new Vector3(b.center.x, b.min.y + b.size.y * 0.65f, b.center.z);
        }
        return transform.position + Vector3.up * 0.35f;
    }

    protected override void Update()
    {
        SimulationCore sim = SimulationCore.Instance;
        if (sim == null || sim.IsPaused) return;

        float dt = Mathf.Min(Time.deltaTime, 0.1f) * sim.TimeScale;

        if (Time.time - _lastHitTime > 0.12f && accumulatedDose > 0f)
            accumulatedDose = Mathf.Max(0f, accumulatedDose - rodCoolSpeed * dt);

        if (isActivated && accumulatedDose <= stopThreshold)
            isActivated = false;

        Vector3 origin = GetEmissionOrigin();

        if (_secondaryRays != null)
        {
            int count = _secondaryRays.Length;
            for (int i = 0; i < count; i++)
            {
                LineRenderer lr = _secondaryRays[i];
                if (lr == null) continue;

                if (!isActivated)
                {
                    if (lr.positionCount != 0) lr.positionCount = 0;
                    continue;
                }

                Vector3 dir = _rayDirs[i];
                float dist = secondaryRayLength;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, secondaryRayLength))
                {
                    if (hit.collider.GetComponentInParent<SecondaryEmitterRod>() == null &&
                        hit.collider.GetComponentInParent<BarrierObject>() != null)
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

        IReadOnlyList<DosimeterSphere> allDosimeters = sim.Dosimeters;
        float radiusSq = emissionRadius * emissionRadius;

        for (int i = 0; i < allDosimeters.Count; i++)
        {
            DosimeterSphere dos = allDosimeters[i];
            if (dos == null || dos == this || dos is SecondaryEmitterRod || !dos.enabled) continue;

            float dx = transform.position.x - dos.transform.position.x;
            float dz = transform.position.z - dos.transform.position.z;
            float distSq = dx * dx + dz * dz;

            if (distSq <= radiusSq)
            {
                float attenuation = 1f;
                Vector3 dosTarget = new Vector3(dos.transform.position.x, origin.y, dos.transform.position.z);
                if (Physics.Linecast(origin, dosTarget, out RaycastHit barrierHit))
                {
                    BarrierObject barrier = barrierHit.collider.GetComponentInParent<BarrierObject>();
                    if (barrier != null)
                    {
                        attenuation = barrier.GetTransmissionFactor();
                        if (attenuation < 0.05f)
                            continue;
                    }
                }

                float dist = Mathf.Sqrt(distSq);
                float falloff = 1f - (dist / emissionRadius);
                dos.RegisterRayHit(ambientHeatPower * falloff * attenuation, dt);
            }
        }

        _emitTimer += dt;
        if (_emitTimer >= 0.06f)
        {
            _emitTimer = 0f;
            int count = _rayDirs != null ? _rayDirs.Length : 12;
            for (int i = 0; i < count; i++)
                sim.SpawnParticle(origin, _rayDirs[i] * 3.8f, 1.5f);
        }
    }
}
