using System;
using System.Collections.Generic;
using UnityEngine;

public class SimulationCore : MonoBehaviour
{
    public static SimulationCore Instance { get; private set; }

    public event Action<int, int> OnStatsUpdated;

    [Header("Рендеринг частиц (GPU Instancing)")]
    public Mesh particleMesh;
    public Material particleMaterial;
    public int maxParticles = 5000;

    [Header("Параметры симуляции")]
    public bool IsPaused { get; set; }
    [Range(0.1f, 3f)] public float TimeScale = 1f;

    private ParticleData[] _particles;
    private Matrix4x4[] _matrices;
    private readonly List<IPhysicsInteractable> _interactables = new();
    private readonly List<MagnetField> _magnets = new();

    private void Awake()
    {
        Instance = this;
        _particles = new ParticleData[maxParticles];
        _matrices = new Matrix4x4[maxParticles];
    }

    public void RegisterObject(IPhysicsInteractable obj)
    {
        if (!_interactables.Contains(obj)) _interactables.Add(obj);
    }

    public void UnregisterObject(IPhysicsInteractable obj) => _interactables.Remove(obj);

    public void RegisterMagnet(MagnetField m)
    {
        if (!_magnets.Contains(m)) _magnets.Add(m);
    }

    public void UnregisterMagnet(MagnetField m) => _magnets.Remove(m);

    public void SpawnParticle(Vector3 pos, Vector3 vel, float initialIntensity, float charge = 1f)
    {
        for (int i = 0; i < maxParticles; i++)
        {
            if (!_particles[i].IsActive)
            {
                _particles[i] = new ParticleData
                {
                    Position = pos,
                    Velocity = vel,
                    Intensity = initialIntensity,
                    Charge = charge,
                    LifeTime = 0f,
                    MaxLifeTime = UnityEngine.Random.Range(3f, 6f),
                    IsActive = true
                };
                return;
            }
        }
    }

    private void Update()
    {
        float dt = IsPaused ? 0f : Time.deltaTime * TimeScale;
        int activeCount = 0;

        for (int i = 0; i < maxParticles; i++)
        {
            if (!_particles[i].IsActive) continue;

            ref var p = ref _particles[i];
            if (dt > 0f)
            {
                p.LifeTime += dt;
                if (p.LifeTime >= p.MaxLifeTime || p.Intensity <= 0.01f)
                {
                    p.IsActive = false;
                    continue;
                }

                Vector3 totalAccel = Vector3.zero;
                foreach (var magnet in _magnets)
                    totalAccel += magnet.GetLorentzAcceleration(p.Position, p.Velocity, p.Charge);
                p.Velocity += totalAccel * dt;

                Vector3 step = p.Velocity * dt;
                float dist = step.magnitude;
                if (dist > 0f && Physics.Raycast(p.Position, step.normalized, out RaycastHit hit, dist))
                {
                    var interactable = hit.collider.GetComponent<IPhysicsInteractable>();
                    if (interactable != null && interactable.Interact(ref p, hit.point, hit.normal, dt))
                    {
                        p.IsActive = false;
                        continue;
                    }
                }

                p.Position += step;
            }

            float scale = Mathf.Clamp(0.08f * p.Intensity, 0.02f, 0.15f);
            _matrices[activeCount] = Matrix4x4.TRS(p.Position, Quaternion.identity, Vector3.one * scale);
            activeCount++;
        }

        if (activeCount > 0 && particleMesh != null && particleMaterial != null)
        {
            RenderParams rp = new RenderParams(particleMaterial);
            for (int offset = 0; offset < activeCount; offset += 1023)
            {
                int batchSize = Mathf.Min(1023, activeCount - offset);
                Graphics.RenderMeshInstanced(rp, particleMesh, 0, _matrices, batchSize, offset);
            }
        }

        OnStatsUpdated?.Invoke(activeCount, _interactables.Count + _magnets.Count);
    }

    public void ResetSimulation()
    {
        for (int i = 0; i < maxParticles; i++) _particles[i].IsActive = false;
        foreach (var obj in _interactables)
        {
            if (obj is DosimeterSphere d) d.ResetDose();
            if (obj is SecondaryEmitterRod r) r.isActivated = false;
        }
    }
}

