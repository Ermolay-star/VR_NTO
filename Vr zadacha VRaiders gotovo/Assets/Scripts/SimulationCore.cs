using System;
using UnityEngine;

public struct ParticleData
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Intensity;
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

public class SimulationCore : MonoBehaviour
{
    public static SimulationCore Instance { get; private set; }

    public event Action<int, int> OnStatsUpdated;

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

    private IPhysicsInteractable[] _interactables = new IPhysicsInteractable[512];
    private int _interactableCount = 0;
    private MagnetField[] _magnets = new MagnetField[128];
    private int _magnetCount = 0;

    private void Awake()
    {
        Instance = this;
        _particles = new ParticleData[maxParticles];
        _matrices = new Matrix4x4[maxParticles];

        // Если меш не назначен — берем встроенный минимальный квад/икосферу
        if (particleMesh == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            MeshFilter mf = tmp.GetComponent(typeof(MeshFilter)) as MeshFilter;
            if (mf != null) particleMesh = mf.sharedMesh;
            Destroy(tmp);
        }
    }

    public void RegisterObject(IPhysicsInteractable obj)
    {
        for (int i = 0; i < _interactableCount; i++)
            if (_interactables[i] == obj) return;
        if (_interactableCount < _interactables.Length)
            _interactables[_interactableCount++] = obj;
    }

    public void UnregisterObject(IPhysicsInteractable obj)
    {
        for (int i = 0; i < _interactableCount; i++)
        {
            if (_interactables[i] == obj)
            {
                _interactables[i] = _interactables[_interactableCount - 1];
                _interactables[_interactableCount - 1] = null;
                _interactableCount--;
                return;
            }
        }
    }

    public void RegisterMagnet(MagnetField m)
    {
        for (int i = 0; i < _magnetCount; i++)
            if (_magnets[i] == m) return;
        if (_magnetCount < _magnets.Length)
            _magnets[_magnetCount++] = m;
    }

    public void UnregisterMagnet(MagnetField m)
    {
        for (int i = 0; i < _magnetCount; i++)
        {
            if (_magnets[i] == m)
            {
                _magnets[i] = _magnets[_magnetCount - 1];
                _magnets[_magnetCount - 1] = null;
                _magnetCount--;
                return;
            }
        }
    }

    // Быстрый циклический спавн за O(1) для максимального FPS при тысячах частиц
    public void SpawnParticle(Vector3 pos, Vector3 vel, float initialIntensity, float maxLife = 1.4f, float charge = 1f)
    {
        for (int attempt = 0; attempt < 32; attempt++)
        {
            int idx = _searchCursor;
            _searchCursor = (_searchCursor + 1) % maxParticles;

            if (!_particles[idx].IsActive)
            {
                _particles[idx] = new ParticleData
                {
                    Position = pos,
                    Velocity = vel,
                    Intensity = initialIntensity,
                    Charge = charge,
                    LifeTime = 0f,
                    MaxLifeTime = maxLife,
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

            ref ParticleData p = ref _particles[i];
            if (dt > 0f)
            {
                p.LifeTime += dt;
                if (p.LifeTime >= p.MaxLifeTime || p.Intensity <= 0.05f)
                {
                    p.IsActive = false;
                    continue;
                }

                // Сила Лоренца от включенных электромагнитов
                Vector3 totalAccel = Vector3.zero;
                for (int m = 0; m < _magnetCount; m++)
                {
                    if (_magnets[m] != null && _magnets[m].enabled)
                        totalAccel += _magnets[m].GetLorentzAcceleration(p.Position, p.Velocity, p.Charge);
                }
                p.Velocity += totalAccel * dt;

                Vector3 step = p.Velocity * dt;
                float dist = step.magnitude;
                if (dist > 0.0001f && Physics.Raycast(p.Position, step.normalized, out RaycastHit hit, dist))
                {
                    IPhysicsInteractable interactable = hit.collider.GetComponentInParent(typeof(IPhysicsInteractable)) as IPhysicsInteractable;
                    if (interactable != null && interactable.Interact(ref p, hit.point, hit.normal, dt))
                    {
                        p.IsActive = false;
                        continue;
                    }
                }

                p.Position += step;
            }

            // Самый компактный масштаб частиц для плотного потока и высокого FPS
            float lifeFade = 1f - (p.LifeTime / Mathf.Max(0.05f, p.MaxLifeTime));
            float scale = Mathf.Clamp(minParticleScale + (maxParticleScale - minParticleScale) * lifeFade * (p.Intensity / 12f), minParticleScale, maxParticleScale);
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

        OnStatsUpdated?.Invoke(activeCount, _interactableCount + _magnetCount);
    }

    public void ResetSimulation()
    {
        for (int i = 0; i < maxParticles; i++) _particles[i].IsActive = false;
        for (int i = 0; i < _interactableCount; i++)
        {
            if (_interactables[i] is DosimeterSphere d) d.ResetDose();
            if (_interactables[i] is SecondaryEmitterRod r) r.isActivated = false;
        }
    }
}
