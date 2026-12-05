using System;
using UnityEngine;

public class RadiationRayVisualizer : MonoBehaviour
{
    [Header("Настройки ультранеонового луча и частиц")]
    public int rayCount = 15;
    public int maxSteps = 90;
    public float lineWidth = 0.022f;
    public int particlesPerRayPerFrame = 3;

    private LineRenderer[] _lines;
    private Material _rayMat;

    private void Start()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _rayMat = new Material(shader);
        Color ultraVioletHdr = new Color(0.68f, 0.1f, 1.0f, 1.0f) * 3.2f;
        _rayMat.color = ultraVioletHdr;
        if (_rayMat.HasProperty("_BaseColor"))
            _rayMat.SetColor("_BaseColor", ultraVioletHdr);

        _lines = new LineRenderer[rayCount];
        for (int i = 0; i < rayCount; i++)
        {
            GameObject go = new GameObject($"TraceRay_{i}");
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent(typeof(LineRenderer)) as LineRenderer;
            lr.material = _rayMat;
            lr.startWidth = lineWidth;
            lr.endWidth = lineWidth * 0.45f;
            lr.useWorldSpace = true;
            lr.numCornerVertices = 4;

            Gradient grad = new Gradient();
            grad.SetKeys(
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
            lr.colorGradient = grad;
            _lines[i] = lr;
        }
    }

    private void LateUpdate()
    {
        if (_lines == null) return;

        UnityEngine.Object[] allEmitters = FindObjectsByType(typeof(RadiationEmitter), FindObjectsSortMode.None);
        RadiationEmitter emitter = null;
        for (int e = 0; e < allEmitters.Length; e++)
        {
            RadiationEmitter candidate = allEmitters[e] as RadiationEmitter;
            if (candidate != null && candidate.enabled)
            {
                emitter = candidate;
                break;
            }
        }

        if (emitter == null)
        {
            for (int i = 0; i < _lines.Length; i++) _lines[i].positionCount = 0;
            return;
        }

        float platformSize = 16f;
        GameObject plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            Renderer r = plat.GetComponentInChildren(typeof(Renderer)) as Renderer;
            if (r != null)
                platformSize = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
        }

        float stepDist = platformSize / 55f;
        float castRadius = stepDist * 0.45f;
        float dynamicWidth = Mathf.Clamp(platformSize * 0.0042f, 0.005f, 0.05f);

        Vector3 nozzlePos = emitter.GetNozzlePosition();

        UnityEngine.Object[] magnetComps = FindObjectsByType(typeof(MagnetField), FindObjectsSortMode.None);
        UnityEngine.Object[] mirrorComps = FindObjectsByType(typeof(MirrorObject), FindObjectsSortMode.None);

        int activeRays = emitter.mode == RadiationEmitter.BeamMode.Beam ? 1 : rayCount;
        bool isRunning = SimulationCore.Instance != null && !SimulationCore.Instance.IsPaused;
        float simDt = isRunning ? Time.deltaTime * SimulationCore.Instance.TimeScale : 0f;

        Vector3[] pointsBuffer = new Vector3[maxSteps + 2];

        for (int i = 0; i < _lines.Length; i++)
        {
            LineRenderer lr = _lines[i];
            if (i >= activeRays)
            {
                lr.positionCount = 0;
                continue;
            }

            lr.startWidth = dynamicWidth;
            lr.endWidth = dynamicWidth * 0.45f;

            Vector3 dir = ComputeRayDirection(emitter, i, activeRays);
            Vector3 pos = nozzlePos;
            Vector3 vel = dir * emitter.particleSpeed;
            float basePower = emitter.sourcePower;
            float traveledDist = 0f;

            int pointCount = 0;
            pointsBuffer[pointCount++] = pos;
            Collider lastIgnoredCollider = null;
            MirrorObject lastReflectedMirror = null;

            for (int step = 0; step < maxSteps; step++)
            {
                float dt = stepDist / Mathf.Max(0.15f, vel.magnitude);

                Vector3 accel = Vector3.zero;
                for (int m = 0; m < magnetComps.Length; m++)
                {
                    MagnetField mf = magnetComps[m] as MagnetField;
                    if (mf != null && mf.enabled)
                        accel += mf.GetLorentzAcceleration(pos, vel, 1f);
                }
                vel += accel * dt;

                Vector3 move = vel * dt;
                float dist = move.magnitude;
                traveledDist += dist;

                float normR = traveledDist / Mathf.Max(0.1f, platformSize * 0.25f);
                float currentIntensity = basePower / (1f + normR * normR * 0.35f);

                bool stopped = false;
                bool reflectedThisStep = false;

                if (dist > 0.00001f)
                {
                    RaycastHit[] hits = Physics.SphereCastAll(pos, castRadius, move.normalized, dist);
                    if (hits.Length > 0)
                    {
                        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                        for (int h = 0; h < hits.Length; h++)
                        {
                            RaycastHit hit = hits[h];
                            if (hit.collider == lastIgnoredCollider) continue;
                            if (hit.collider.GetComponentInParent(typeof(RadiationEmitter)) != null) continue;
                            if (hit.collider.gameObject.name == "Lab_Platform") continue;

                            Vector3 exactHitPoint = hit.distance > 0f ? hit.point : pos + move.normalized * (dist * 0.5f);

                            MirrorObject mirror = hit.collider.GetComponentInParent(typeof(MirrorObject)) as MirrorObject;
                            if (mirror != null && mirror != lastReflectedMirror)
                            {
                                pointsBuffer[pointCount++] = exactHitPoint;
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

                            BarrierObject barrier = hit.collider.GetComponentInParent(typeof(BarrierObject)) as BarrierObject;
                            if (barrier != null)
                            {
                                pointsBuffer[pointCount++] = exactHitPoint;
                                if (barrier.type == BarrierObject.BarrierType.SolidOpaque)
                                {
                                    stopped = true;
                                    break;
                                }

                                float realThickness = barrier.thickness * Mathf.Max(0.2f, barrier.transform.localScale.x);
                                basePower *= Mathf.Exp(-barrier.density * realThickness * 2.2f);
                                if (basePower < 2.2f)
                                {
                                    stopped = true;
                                    break;
                                }

                                pos = exactHitPoint + move.normalized * (stepDist * 0.6f);
                                lastIgnoredCollider = hit.collider;
                                break;
                            }

                            ModeratorZone modZone = hit.collider.GetComponentInParent(typeof(ModeratorZone)) as ModeratorZone;
                            if (modZone != null)
                            {
                                if (modZone.enabled)
                                    vel *= Mathf.Clamp(modZone.slowdownFactor, 0.35f, 0.95f);
                                lastIgnoredCollider = hit.collider;
                                continue;
                            }

                            SecondaryEmitterRod rod = hit.collider.GetComponentInParent(typeof(SecondaryEmitterRod)) as SecondaryEmitterRod;
                            if (rod != null)
                            {
                                pointsBuffer[pointCount++] = exactHitPoint;
                                if (simDt > 0f && rod.enabled)
                                    rod.RegisterRayHit(currentIntensity, simDt);
                                stopped = true;
                                break;
                            }

                            DosimeterSphere dosimeter = hit.collider.GetComponentInParent(typeof(DosimeterSphere)) as DosimeterSphere;
                            if (dosimeter != null)
                            {
                                pointsBuffer[pointCount++] = exactHitPoint;
                                if (simDt > 0f && dosimeter.enabled)
                                    dosimeter.RegisterRayHit(currentIntensity, simDt);
                                lastIgnoredCollider = hit.collider;
                            }
                        }
                    }
                    if (!stopped && !reflectedThisStep && mirrorComps != null)
                    {
                        Vector3 nextPos = pos + move;
                        for (int m = 0; m < mirrorComps.Length; m++)
                        {
                            MirrorObject mirror = mirrorComps[m] as MirrorObject;
                            if (mirror == null || mirror == lastReflectedMirror) continue;
                            Bounds mb = mirror.WorldBounds;
                            Vector3 checkPt = new Vector3(nextPos.x, mb.center.y, nextPos.z);
                            Bounds expanded = new Bounds(mb.center, mb.size + new Vector3(castRadius * 2f, 10f, castRadius * 2f));
                            if (expanded.Contains(checkPt))
                            {
                                Vector3 hitPt = new Vector3(nextPos.x, pos.y, nextPos.z);
                                pointsBuffer[pointCount++] = hitPt;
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
                    if (pointCount < pointsBuffer.Length)
                        pointsBuffer[pointCount++] = pos;
                }
            }
            lr.positionCount = pointCount;
            for (int p = 0; p < pointCount; p++)
                lr.SetPosition(p, pointsBuffer[p]);
            if (isRunning && pointCount > 1)
            {
                int spawnCount = emitter.mode == RadiationEmitter.BeamMode.Beam ? particlesPerRayPerFrame * 4 : particlesPerRayPerFrame;
                for (int s = 0; s < spawnCount; s++)
                {
                    int segIdx = UnityEngine.Random.Range(0, pointCount - 1);
                    float t = UnityEngine.Random.value;
                    Vector3 pA = pointsBuffer[segIdx];
                    Vector3 pB = pointsBuffer[segIdx + 1];
                    Vector3 segVec = pB - pA;
                    if (segVec.sqrMagnitude < 0.00001f) continue;
                    Vector3 spawnPt = Vector3.Lerp(pA, pB, t) + UnityEngine.Random.insideUnitSphere * 0.025f;
                    Vector3 partVel = segVec.normalized * (emitter.particleSpeed * 1.15f);
                    float shortLife = Mathf.Clamp(segVec.magnitude / Mathf.Max(0.5f, emitter.particleSpeed), 0.12f, 0.45f);
                    SimulationCore.Instance.SpawnParticle(spawnPt, partVel, emitter.sourcePower, shortLife);
                }
            }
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