using System.Collections.Generic;
using UnityEngine;

public class RadiationRayVisualizer : MonoBehaviour
{
    [Header("Настройки линий излучения")]
    public int rayCount = 15;
    public int maxSteps = 80;
    public float lineWidth = 0.02f;

    private readonly List<LineRenderer> _lines = new();
    private Material _rayMat;

    private void Start()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _rayMat = new Material(shader);
        _rayMat.color = new Color(0.15f, 0.95f, 1f, 0.9f);

        for (int i = 0; i < rayCount; i++)
        {
            var go = new GameObject($"TraceRay_{i}");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = _rayMat;
            lr.startWidth = lineWidth;
            lr.endWidth = lineWidth * 0.4f;
            lr.useWorldSpace = true;
            lr.numCornerVertices = 4;

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.2f, 1f, 1f), 0f), new GradientColorKey(new Color(0.1f, 0.6f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.15f, 1f) }
            );
            lr.colorGradient = grad;
            _lines.Add(lr);
        }
    }

    private void LateUpdate()
    {
        var emitter = FindFirstObjectByType<RadiationEmitter>();
        if (emitter == null)
        {
            foreach (var lr in _lines) lr.positionCount = 0;
            return;
        }

        // Определяем реальный масштаб платформы и высоту центра объектов
        float platformSize = 16f;
        float targetY = emitter.transform.position.y;
        var plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            var r = plat.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                platformSize = Mathf.Max(r.bounds.size.x, r.bounds.size.z);
                targetY = r.bounds.max.y + (platformSize * 0.02f); // Высота строго на уровне середины блоков
            }
        }

        float stepDist = platformSize / 50f;
        float dynamicWidth = Mathf.Clamp(platformSize * 0.004f, 0.005f, 0.05f);

        var magnets = FindObjectsByType<MagnetField>(FindObjectsSortMode.None);
        int activeRays = emitter.mode == RadiationEmitter.BeamMode.Beam ? 1 : rayCount;

        for (int i = 0; i < _lines.Count; i++)
        {
            var lr = _lines[i];
            if (i >= activeRays)
            {
                lr.positionCount = 0;
                continue;
            }

            lr.startWidth = dynamicWidth;
            lr.endWidth = dynamicWidth * 0.4f;

            Vector3 dir = GetDeterministicDirection(emitter, i, activeRays);
            dir.y = 0f;
            dir.Normalize();

            Vector3 pos = new Vector3(emitter.transform.position.x, targetY, emitter.transform.position.z) + dir * (stepDist * 1.2f);
            Vector3 vel = dir * emitter.particleSpeed;
            float intensity = emitter.sourcePower;

            List<Vector3> points = new() { pos };

            for (int step = 0; step < maxSteps; step++)
            {
                float dt = stepDist / Mathf.Max(0.1f, vel.magnitude);

                // Сила Лоренца от магнитов
                Vector3 accel = Vector3.zero;
                foreach (var m in magnets)
                    accel += m.GetLorentzAcceleration(pos, vel, 1f);
                vel += accel * dt;

                Vector3 move = vel * dt;
                float dist = move.magnitude;

                if (dist > 0.00001f && Physics.Raycast(pos, move.normalized, out RaycastHit hit, dist))
                {
                    // Игнорируем сам излучатель и пол
                    if (hit.collider.GetComponentInParent<RadiationEmitter>() == null && hit.collider.gameObject.name != "Lab_Platform")
                    {
                        points.Add(hit.point);

                        // 1. Зеркало отражения
                        if (hit.collider.GetComponentInParent<MirrorObject>() != null)
                        {
                            Vector3 refl = Vector3.Reflect(vel, hit.normal);
                            refl.y = 0f;
                            vel = refl.normalized * vel.magnitude;
                            pos = hit.point + hit.normal * (stepDist * 0.2f);
                            continue;
                        }

                        // 2. Бетонный блок / Свинцовый экран
                        var barrier = hit.collider.GetComponentInParent<BarrierObject>();
                        if (barrier != null)
                        {
                            if (barrier.type == BarrierObject.BarrierType.SolidOpaque)
                                break;

                            // Учитываем реальную ширину блока на сцене
                            float realThickness = barrier.thickness * (barrier.transform.localScale.x);
                            intensity *= Mathf.Exp(-barrier.density * realThickness * 2.5f);
                            if (intensity < 1.5f) break; // Луч погас внутри толстого блока!

                            pos = hit.point + move.normalized * (stepDist * 0.5f);
                            continue;
                        }

                        // 3. Графитовый стержень поглощает первичный луч
                        if (hit.collider.GetComponentInParent<SecondaryEmitterRod>() != null)
                            break;
                    }
                }

                pos += move;
                points.Add(pos);
            }

            lr.positionCount = points.Count;
            lr.SetPositions(points.ToArray());
        }
    }

    private Vector3 GetDeterministicDirection(RadiationEmitter emitter, int index, int total)
    {
        if (emitter.mode == RadiationEmitter.BeamMode.Beam)
            return emitter.transform.forward;

        float t = total > 1 ? (float)index / (total - 1) - 0.5f : 0f;

        if (emitter.mode == RadiationEmitter.BeamMode.Cone)
        {
            float angle = t * emitter.coneAngle;
            return Quaternion.AngleAxis(angle, Vector3.up) * emitter.transform.forward;
        }

        float fullAngle = (360f / total) * index;
        return Quaternion.AngleAxis(fullAngle, Vector3.up) * emitter.transform.forward;
    }
}
