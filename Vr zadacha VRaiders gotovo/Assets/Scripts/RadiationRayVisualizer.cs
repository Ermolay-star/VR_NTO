using System.Collections.Generic;
using UnityEngine;

public class RadiationRayVisualizer : MonoBehaviour
{
    [Header("Настройки ультранеонового луча и частиц")]
    public int rayCount = 15;
    public int maxSteps = 120;
    public float lineWidth = 0.022f;
    public int particlesPerRayPerFrame = 3;

    private readonly List<LineRenderer> _linePool = new List<LineRenderer>(32);
    private Material _rayMat;
    private Gradient _rayGradient;
    private float _cachedPlatformSize = 16f;
    private bool _platformSizeCached;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[32];
    private Vector3[] _pointsBuffer;

    private void Start()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _rayMat = new Material(shader);
        Color ultraVioletHdr = new Color(0.68f, 0.1f, 1.0f, 1.0f) * 3.2f;
        _rayMat.color = ultraVioletHdr;
        if (_rayMat.HasProperty("_BaseColor"))
            _rayMat.SetColor("_BaseColor", ultraVioletHdr);

        _rayGradient = new Gradient();
        _rayGradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.85f, 0.25f, 1.0f), 0f),
                new GradientColorKey(new Color(0.45f, 0.05f, 0.95f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1.0f, 0f),
                new GradientAlphaKey(0.25f, 1f)
            }
        );

        _pointsBuffer = new Vector3[Mathf.Max(4, maxSteps + 2)];
        EnsureLinePoolSize(Mathf.Max(1, rayCount));
        CachePlatformSize();
    }

    private void OnDestroy()
    {
        if (_rayMat != null)
            Destroy(_rayMat);
    }

    private void CachePlatformSize()
    {
        if (_platformSizeCached) return;
        GameObject plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            Renderer r = plat.GetComponentInChildren<Renderer>();
            if (r != null)
                _cachedPlatformSize = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
        }
        _platformSizeCached = true;
    }

    private void EnsureLinePoolSize(int requiredCount)
    {
        while (_linePool.Count < requiredCount)
        {
            GameObject go = new GameObject($"TraceRay_{_linePool.Count}");
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = _rayMat;
            lr.startWidth = lineWidth;
            lr.endWidth = lineWidth * 0.45f;
            lr.useWorldSpace = true;
            lr.numCornerVertices = 4;
            lr.colorGradient = _rayGradient;
            lr.positionCount = 0;
            _linePool.Add(lr);
        }
    }

    private void LateUpdate()
    {
        SimulationCore sim = SimulationCore.Instance;
        if (sim == null) return;

        IReadOnlyList<RadiationEmitter> emitters = sim.Emitters;
        int totalRequiredRays = 0;
        for (int e = 0; e < emitters.Count; e++)
        {
            RadiationEmitter em = emitters[e];
            if (em != null && em.enabled)
                totalRequiredRays += (em.mode == RadiationEmitter.BeamMode.Beam) ? 1 : Mathf.Max(1, rayCount);
        }

        if (totalRequiredRays == 0)
        {
            for (int i = 0; i < _linePool.Count; i++)
            {
                if (_linePool[i].positionCount != 0)
                    _linePool[i].positionCount = 0;
            }
            return;
        }

        EnsureLinePoolSize(totalRequiredRays);

        if (_pointsBuffer == null || _pointsBuffer.Length < maxSteps + 2)
            _pointsBuffer = new Vector3[Mathf.Max(4, maxSteps + 2)];

        float platformSize = _cachedPlatformSize;
        float stepDist = platformSize / 55f;
        float castRadius = stepDist * 0.45f;
        float dynamicWidth = Mathf.Clamp(platformSize * 0.0042f, 0.005f, 0.05f);

        IReadOnlyList<MagnetField> magnetComps = sim.Magnets;
        IReadOnlyList<MirrorObject> mirrorComps = sim.Mirrors;

        bool isRunning = !sim.IsPaused;
        float simDt = isRunning ? Mathf.Min(Time.deltaTime, 0.1f) * sim.TimeScale : 0f;

        int lineCursor = 0;

        for (int e = 0; e < emitters.Count; e++)
        {
            RadiationEmitter emitter = emitters[e];
            if (emitter == null || !emitter.enabled) continue;

            int activeRays = emitter.mode == RadiationEmitter.BeamMode.Beam ? 1 : Mathf.Max(1, rayCount);
            Vector3 nozzlePos = emitter.GetNozzlePosition();

            for (int i = 0; i < activeRays; i++)
            {
                LineRenderer lr = _linePool[lineCursor++];
                lr.startWidth = dynamicWidth;
                lr.endWidth = dynamicWidth * 0.45f;

                TraceSingleRay(
                    emitter,
                    nozzlePos,
                    i,
                    activeRays,
                    lr,
                    sim,
                    magnetComps,
                    mirrorComps,
                    platformSize,
                    stepDist,
                    castRadius,
                    isRunning,
                    simDt
                );
            }
        }

        for (int i = lineCursor; i < _linePool.Count; i++)
        {
            if (_linePool[i].positionCount != 0)
                _linePool[i].positionCount = 0;
        }
    }

    private void TraceSingleRay(
        RadiationEmitter emitter,
        Vector3 nozzlePos,
        int rayIndex,
        int activeRays,
        LineRenderer lr,
        SimulationCore sim,
        IReadOnlyList<MagnetField> magnetComps,
        IReadOnlyList<MirrorObject> mirrorComps,
        float platformSize,
        float stepDist,
        float castRadius,
        bool isRunning,
        float simDt)
    {
        Vector3 dir = ComputeRayDirection(emitter, rayIndex, activeRays);
        Vector3 pos = nozzlePos;
        Vector3 vel = dir * emitter.particleSpeed;
        float basePower = emitter.sourcePower;
        float traveledDist = 0f;

        int pointCount = 0;
        AddPoint(ref pointCount, pos);
        Collider lastIgnoredCollider = null;
        MirrorObject lastReflectedMirror = null;

        int magnetCount = magnetComps.Count;
        int mirrorCount = mirrorComps.Count;
        float invNormScale = 1f / Mathf.Max(0.1f, platformSize * 0.25f);

        for (int step = 0; step < maxSteps; step++)
        {
            float speed = Mathf.Max(0.15f, vel.magnitude);
            float dt = stepDist / speed;

            if (magnetCount > 0)
            {
                Vector3 accel = Vector3.zero;
                for (int m = 0; m < magnetCount; m++)
                {
                    MagnetField mf = magnetComps[m];
                    if (mf != null && mf.enabled)
                        accel += mf.GetLorentzAcceleration(pos, vel, 1f);
                }
                vel += accel * dt;
            }

            Vector3 move = vel * dt;
            float dist = move.magnitude;
            traveledDist += dist;

            float normR = traveledDist * invNormScale;
            float currentIntensity = basePower / (1f + normR * normR * 0.35f);

            bool stopped = false;
            bool reflectedThisStep = false;

            if (dist > 0.00001f)
            {
                Vector3 moveDir = move / dist;
                int hitCount = Physics.SphereCastNonAlloc(pos, castRadius, moveDir, _hitBuffer, dist);

                if (hitCount > 0)
                {
                    SortHitsByDistance(_hitBuffer, hitCount);

                    for (int h = 0; h < hitCount; h++)
                    {
                        RaycastHit hit = _hitBuffer[h];
                        if (hit.collider == lastIgnoredCollider) continue;
                        if (hit.collider.gameObject.name == "Lab_Platform") continue;
                        if (hit.collider.GetComponentInParent<RadiationEmitter>() != null) continue;

                        Vector3 exactHitPoint = hit.distance > 0f ? hit.point : pos + moveDir * (dist * 0.5f);

                        MirrorObject mirror = hit.collider.GetComponentInParent<MirrorObject>();
                        if (mirror != null && mirror != lastReflectedMirror)
                        {
                            AddPoint(ref pointCount, exactHitPoint);
                            if (!mirror.isDeviceEnabled)
                            {
                                stopped = true;
                                break;
                            }

                            Vector3 mirrorNormal = mirror.GetMirrorPlaneNormal(vel);
                            vel = Vector3.Reflect(vel, mirrorNormal);
                            pos = exactHitPoint + mirrorNormal * (stepDist * 0.45f);
                            lastIgnoredCollider = hit.collider;
                            lastReflectedMirror = mirror;
                            reflectedThisStep = true;
                            break;
                        }

                        BarrierObject barrier = hit.collider.GetComponentInParent<BarrierObject>();
                        if (barrier != null)
                        {
                            AddPoint(ref pointCount, exactHitPoint);
                            float transmission = barrier.GetTransmissionFactor();
                            if (transmission <= 0f)
                            {
                                stopped = true;
                                break;
                            }

                            basePower *= transmission;
                            if (basePower < 1.2f)
                            {
                                stopped = true;
                                break;
                            }

                            pos = exactHitPoint + moveDir * (stepDist * 0.6f);
                            lastIgnoredCollider = hit.collider;
                            break;
                        }

                        ModeratorZone modZone = hit.collider.GetComponentInParent<ModeratorZone>();
                        if (modZone != null)
                        {
                            if (modZone.enabled)
                            {
                                vel *= Mathf.Clamp(modZone.slowdownFactor, 0.35f, 0.95f);
                                modZone.NotifyVisual();
                            }
                            lastIgnoredCollider = hit.collider;
                            continue;
                        }

                        SecondaryEmitterRod rod = hit.collider.GetComponentInParent<SecondaryEmitterRod>();
                        if (rod != null)
                        {
                            AddPoint(ref pointCount, exactHitPoint);
                            if (simDt > 0f && rod.enabled)
                                rod.RegisterRayHit(currentIntensity, simDt);
                            stopped = true;
                            break;
                        }

                        DosimeterSphere dosimeter = hit.collider.GetComponentInParent<DosimeterSphere>();
                        if (dosimeter != null)
                        {
                            AddPoint(ref pointCount, exactHitPoint);
                            if (simDt > 0f && dosimeter.enabled)
                                dosimeter.RegisterRayHit(currentIntensity, simDt);
                            lastIgnoredCollider = hit.collider;
                        }
                    }
                }

                if (!stopped && !reflectedThisStep && mirrorCount > 0)
                {
                    Vector3 nextPos = pos + move;
                    float castRadiusSq = castRadius * castRadius;
                    for (int m = 0; m < mirrorCount; m++)
                    {
                        MirrorObject mirror = mirrorComps[m];
                        if (mirror == null || !mirror.enabled || mirror == lastReflectedMirror) continue;

                        Collider col = mirror.PrimaryCollider;
                        if (col == null) continue;

                        Vector3 checkPt = new Vector3(nextPos.x, col.bounds.center.y, nextPos.z);
                        Vector3 closest = col.ClosestPoint(checkPt);
                        if ((closest - checkPt).sqrMagnitude <= castRadiusSq)
                        {
                            Vector3 hitPt = new Vector3(nextPos.x, pos.y, nextPos.z);
                            AddPoint(ref pointCount, hitPt);
                            if (!mirror.isDeviceEnabled)
                            {
                                stopped = true;
                                break;
                            }

                            Vector3 mirrorNormal = mirror.GetMirrorPlaneNormal(vel);
                            vel = Vector3.Reflect(vel, mirrorNormal);
                            pos = hitPt + mirrorNormal * (stepDist * 0.45f);
                            lastReflectedMirror = mirror;
                            reflectedThisStep = true;
                            break;
                        }
                    }
                }
            }

            if (stopped) break;

            if (!reflectedThisStep)
            {
                pos += move;
                if (!AddPoint(ref pointCount, pos))
                    break;
            }
        }

        lr.positionCount = pointCount;
        if (pointCount > 0)
            lr.SetPositions(_pointsBuffer);

        if (isRunning && pointCount > 1)
        {
            int spawnCount = emitter.mode == RadiationEmitter.BeamMode.Beam
                ? particlesPerRayPerFrame * 4
                : particlesPerRayPerFrame;

            for (int s = 0; s < spawnCount; s++)
            {
                int segIdx = Random.Range(0, pointCount - 1);
                float t = Random.value;
                Vector3 pA = _pointsBuffer[segIdx];
                Vector3 pB = _pointsBuffer[segIdx + 1];
                Vector3 segVec = pB - pA;
                float segSqr = segVec.sqrMagnitude;
                if (segSqr < 0.00001f) continue;

                float segLen = Mathf.Sqrt(segSqr);
                Vector3 spawnPt = Vector3.Lerp(pA, pB, t) + Random.insideUnitSphere * 0.025f;
                Vector3 partVel = (segVec / segLen) * (emitter.particleSpeed * 1.15f);
                float shortLife = Mathf.Clamp(segLen / Mathf.Max(0.5f, emitter.particleSpeed), 0.12f, 0.45f);
                sim.SpawnParticle(spawnPt, partVel, emitter.sourcePower, shortLife);
            }
        }
    }

    private bool AddPoint(ref int pointCount, Vector3 pt)
    {
        if (pointCount >= _pointsBuffer.Length)
            return false;
        _pointsBuffer[pointCount++] = pt;
        return true;
    }

    private static void SortHitsByDistance(RaycastHit[] hits, int count)
    {
        for (int i = 1; i < count; i++)
        {
            RaycastHit key = hits[i];
            int j = i - 1;
            while (j >= 0 && hits[j].distance > key.distance)
            {
                hits[j + 1] = hits[j];
                j--;
            }
            hits[j + 1] = key;
        }
    }

    private Vector3 ComputeRayDirection(RadiationEmitter emitter, int index, int total)
    {
        Vector3 forwardFlat = emitter.GetFlatForward();
        if (emitter.mode == RadiationEmitter.BeamMode.Beam)
            return forwardFlat;

        float t = total > 1 ? (float)index / (total - 1) - 0.5f : 0f;
        if (emitter.mode == RadiationEmitter.BeamMode.Cone)
        {
            float angle = t * emitter.coneAngle;
            return Quaternion.AngleAxis(angle, Vector3.up) * forwardFlat;
        }

        float fullAngle = (360f / total) * index;
        return Quaternion.AngleAxis(fullAngle, Vector3.up) * Vector3.forward;
    }
}
