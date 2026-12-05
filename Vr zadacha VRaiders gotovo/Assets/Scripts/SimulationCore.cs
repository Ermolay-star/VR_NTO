using System;
using System.Collections.Generic;
using UnityEngine;

public struct ParticleData
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Intensity;
    public float BaseIntensity;
    public float TraveledDistance;
    public float Charge;
    public float LifeTime;
    public float MaxLifeTime;
    public bool IsActive;
}

public interface IPhysicsInteractable
{
    Bounds WorldBounds { get; }
    bool Interact(ref ParticleData particle, Vector3 hitPoint, Vector3 hitNormal, float deltaTime);
}

public struct SimulationStats
{
    public int ActiveParticles;
    public int TrackedObjects;
    public float CpuFrameMs;
    public float GpuFrameMs;
}

[DefaultExecutionOrder(-100)]
public class SimulationCore : MonoBehaviour
{
    public static SimulationCore Instance { get; private set; }

    public event Action<int, int> OnStatsUpdated;
    public event Action<SimulationStats> OnDetailedStatsUpdated;

    [Header("Рендеринг частиц (GPU Instancing)")]
    public Mesh particleMesh;
    public Material particleMaterial;
    public int maxParticles = 12000;
    public float minParticleScale = 0.008f;
    public float maxParticleScale = 0.024f;

    [Header("Параметры симуляции")]
    public bool IsPaused { get; set; }
    [Range(0.1f, 3f)] public float TimeScale = 1f;

    private ParticleData[] _particles;
    private Matrix4x4[] _matrices;
    private int _searchCursor = 0;

    private readonly List<IPhysicsInteractable> _interactables = new List<IPhysicsInteractable>(64);
    private readonly List<MagnetField> _magnets = new List<MagnetField>(16);
    private readonly List<ModeratorZone> _moderators = new List<ModeratorZone>(16);
    private readonly List<RadiationEmitter> _emitters = new List<RadiationEmitter>(8);
    private readonly List<DosimeterSphere> _dosimeters = new List<DosimeterSphere>(64);
    private readonly List<MirrorObject> _mirrors = new List<MirrorObject>(16);
    private readonly Dictionary<Collider, IPhysicsInteractable> _colliderCache = new Dictionary<Collider, IPhysicsInteractable>(128);

    private Material _cachedMaterial;
    private RenderParams _renderParams;
    private int _lastActiveCount;
    private readonly FrameTiming[] _frameTimings = new FrameTiming[1];

    public IReadOnlyList<IPhysicsInteractable> Interactables => _interactables;
    public IReadOnlyList<MagnetField> Magnets => _magnets;
    public IReadOnlyList<ModeratorZone> Moderators => _moderators;
    public IReadOnlyList<RadiationEmitter> Emitters => _emitters;
    public IReadOnlyList<DosimeterSphere> Dosimeters => _dosimeters;
    public IReadOnlyList<MirrorObject> Mirrors => _mirrors;
    public int LastActiveCount => _lastActiveCount;
    public int RegisteredObjectCount => _interactables.Count + _magnets.Count;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        maxParticles = Mathf.Max(1, maxParticles);
        _particles = new ParticleData[maxParticles];
        _matrices = new Matrix4x4[maxParticles];

        if (particleMesh == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            MeshFilter mf = tmp.GetComponent(typeof(MeshFilter)) as MeshFilter;
            if (mf != null) particleMesh = mf.sharedMesh;
            Destroy(tmp);
        }

        if (particleMaterial != null)
        {
            _cachedMaterial = particleMaterial;
            _renderParams = new RenderParams(particleMaterial);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void RegisterObject(IPhysicsInteractable obj)
    {
        if (obj == null || _interactables.Contains(obj)) return;
        _interactables.Add(obj);
        if (obj is MirrorObject mirror && !_mirrors.Contains(mirror))
            _mirrors.Add(mirror);
        if (obj is ModeratorZone mod && !_moderators.Contains(mod))
            _moderators.Add(mod);
    }

    public void UnregisterObject(IPhysicsInteractable obj)
    {
        if (obj == null) return;
        int idx = _interactables.IndexOf(obj);
        if (idx >= 0)
        {
            int last = _interactables.Count - 1;
            _interactables[idx] = _interactables[last];
            _interactables.RemoveAt(last);
        }

        if (obj is MirrorObject mirror)
        {
            int mIdx = _mirrors.IndexOf(mirror);
            if (mIdx >= 0)
            {
                int last = _mirrors.Count - 1;
                _mirrors[mIdx] = _mirrors[last];
                _mirrors.RemoveAt(last);
            }
        }

        if (obj is ModeratorZone mod)
        {
            int zIdx = _moderators.IndexOf(mod);
            if (zIdx >= 0)
            {
                int last = _moderators.Count - 1;
                _moderators[zIdx] = _moderators[last];
                _moderators.RemoveAt(last);
            }
        }

        _colliderCache.Clear();
    }

    public void RegisterMagnet(MagnetField m)
    {
        if (m == null || _magnets.Contains(m)) return;
        _magnets.Add(m);
    }

    public void UnregisterMagnet(MagnetField m)
    {
        if (m == null) return;
        int idx = _magnets.IndexOf(m);
        if (idx >= 0)
        {
            int last = _magnets.Count - 1;
            _magnets[idx] = _magnets[last];
            _magnets.RemoveAt(last);
        }
    }

    public void RegisterEmitter(RadiationEmitter emitter)
    {
        if (emitter == null || _emitters.Contains(emitter)) return;
        _emitters.Add(emitter);
    }

    public void UnregisterEmitter(RadiationEmitter emitter)
    {
        if (emitter == null) return;
        int idx = _emitters.IndexOf(emitter);
        if (idx >= 0)
        {
            int last = _emitters.Count - 1;
            _emitters[idx] = _emitters[last];
            _emitters.RemoveAt(last);
        }
    }

    public void RegisterDosimeter(DosimeterSphere dosimeter)
    {
        if (dosimeter == null || _dosimeters.Contains(dosimeter)) return;
        _dosimeters.Add(dosimeter);
    }

    public void UnregisterDosimeter(DosimeterSphere dosimeter)
    {
        if (dosimeter == null) return;
        int idx = _dosimeters.IndexOf(dosimeter);
        if (idx >= 0)
        {
            int last = _dosimeters.Count - 1;
            _dosimeters[idx] = _dosimeters[last];
            _dosimeters.RemoveAt(last);
        }
    }

    // Быстрый циклический спавн за O(1) с индивидуальным динамическим временем жизни
    public void SpawnParticle(Vector3 pos, Vector3 vel, float initialIntensity, float maxLife = 1.4f, float charge = 1f)
    {
        if (_particles == null) return;

        for (int attempt = 0; attempt < 64; attempt++)
        {
            int idx = _searchCursor;
            _searchCursor++;
            if (_searchCursor >= maxParticles) _searchCursor = 0;

            if (!_particles[idx].IsActive)
            {
                _particles[idx] = new ParticleData
                {
                    Position = pos,
                    Velocity = vel,
                    Intensity = initialIntensity,
                    BaseIntensity = initialIntensity,
                    TraveledDistance = 0f,
                    Charge = charge,
                    LifeTime = 0f,
                    MaxLifeTime = Mathf.Max(0.05f, maxLife),
                    IsActive = true
                };
                return;
            }
        }
    }

    private IPhysicsInteractable ResolveInteractable(Collider col)
    {
        if (col == null) return null;

        if (_colliderCache.TryGetValue(col, out IPhysicsInteractable cached))
        {
            if (cached is UnityEngine.Object uo && uo == null)
                _colliderCache.Remove(col);
            else
                return cached;
        }

        IPhysicsInteractable found = col.GetComponentInParent(typeof(IPhysicsInteractable)) as IPhysicsInteractable;
        _colliderCache[col] = found;
        return found;
    }

    private void Update()
    {
        float dt = IsPaused ? 0f : Mathf.Min(Time.deltaTime, 0.1f) * TimeScale;
        int activeCount = 0;
        int magnetCount = _magnets.Count;
        int modCount = _moderators.Count;
        float scaleRange = maxParticleScale - minParticleScale;

        for (int i = 0; i < maxParticles; i++)
        {
            if (!_particles[i].IsActive) continue;

            ref ParticleData p = ref _particles[i];
            if (dt > 0f)
            {
                p.LifeTime += dt;
                if (p.LifeTime >= p.MaxLifeTime || p.Intensity <= 0.05f)
                {
                    p.IsActive = false;
                    continue;
                }

                // Непрерывное замедление внутри газовых замедлителей
                for (int z = 0; z < modCount; z++)
                {
                    ModeratorZone mod = _moderators[z];
                    if (mod != null && mod.enabled && mod.ContainsPoint(p.Position))
                    {
                        p.Velocity *= Mathf.Pow(mod.slowdownFactor, dt);
                        mod.NotifyVisual();
                    }
                }

                // Сила Лоренца от включенных электромагнитов
                if (magnetCount > 0)
                {
                    Vector3 totalAccel = Vector3.zero;
                    for (int m = 0; m < magnetCount; m++)
                    {
                        MagnetField mf = _magnets[m];
                        if (mf != null && mf.enabled)
                            totalAccel += mf.GetLorentzAcceleration(p.Position, p.Velocity, p.Charge);
                    }
                    p.Velocity += totalAccel * dt;
                }

                Vector3 step = p.Velocity * dt;
                float dist = step.magnitude;
                if (dist > 0.0001f)
                {
                    p.TraveledDistance += dist;
                    // Закон обратных квадратов (интенсивность падает пропорционально 1 / (1 + k * r^2))
                    float normR = p.TraveledDistance * 0.25f;
                    p.Intensity = p.BaseIntensity / (1f + normR * normR * 0.35f);

                    if (Physics.Raycast(p.Position, step / dist, out RaycastHit hit, dist))
                    {
                        IPhysicsInteractable interactable = ResolveInteractable(hit.collider);
                        if (interactable != null && interactable.Interact(ref p, hit.point, hit.normal, dt))
                        {
                            p.IsActive = false;
                            continue;
                        }
                    }
                }

                p.Position += step;
            }

            float lifeFade = 1f - (p.LifeTime / Mathf.Max(0.05f, p.MaxLifeTime));
            float scale = Mathf.Clamp(minParticleScale + scaleRange * lifeFade * (p.Intensity * 0.083333336f), minParticleScale, maxParticleScale);
            _matrices[activeCount] = new Matrix4x4(
                new Vector4(scale, 0f, 0f, 0f),
                new Vector4(0f, scale, 0f, 0f),
                new Vector4(0f, 0f, scale, 0f),
                new Vector4(p.Position.x, p.Position.y, p.Position.z, 1f)
            );
            activeCount++;
        }

        _lastActiveCount = activeCount;

        if (activeCount > 0 && particleMesh != null && particleMaterial != null)
        {
            if (_cachedMaterial != particleMaterial)
            {
                _cachedMaterial = particleMaterial;
                _renderParams = new RenderParams(particleMaterial);
            }

            for (int offset = 0; offset < activeCount; offset += 1023)
            {
                int batchSize = Mathf.Min(1023, activeCount - offset);
                Graphics.RenderMeshInstanced(_renderParams, particleMesh, 0, _matrices, batchSize, offset);
            }
        }

        int objCount = _interactables.Count + magnetCount;
        OnStatsUpdated?.Invoke(activeCount, objCount);

        if (OnDetailedStatsUpdated != null)
        {
            FrameTimingManager.CaptureFrameTimings();
            uint count = FrameTimingManager.GetLatestTimings(1, _frameTimings);
            float cpuMs = count > 0 && _frameTimings[0].cpuFrameTime > 0.0
                ? (float)_frameTimings[0].cpuFrameTime
                : Time.unscaledDeltaTime * 1000f;
            float gpuMs = count > 0 ? (float)_frameTimings[0].gpuFrameTime : 0f;

            OnDetailedStatsUpdated.Invoke(new SimulationStats
            {
                ActiveParticles = activeCount,
                TrackedObjects = objCount,
                CpuFrameMs = cpuMs,
                GpuFrameMs = gpuMs
            });
        }
    }

    public void ResetSimulation()
    {
        if (_particles != null)
        {
            for (int i = 0; i < maxParticles; i++)
                _particles[i].IsActive = false;
        }
        _searchCursor = 0;
        _lastActiveCount = 0;
        _colliderCache.Clear();

        for (int i = 0; i < _interactables.Count; i++)
        {
            if (_interactables[i] is DosimeterSphere d)
            {
                d.ResetDose();
                if (d is SecondaryEmitterRod r) r.isActivated = false;
            }
        }
    }
}
