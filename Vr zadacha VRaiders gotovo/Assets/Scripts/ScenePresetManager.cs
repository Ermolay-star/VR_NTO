using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class ScenePresetManager : MonoBehaviour, ISimulationFacade
{
    public event Action<int> OnPresetLoaded;
    public event Action<string> OnStatusMessage;

    [Header("Префабы из ваших FBX")]
    public GameObject emitterPrefab;
    public GameObject concretePrefab;
    public GameObject leadShieldPrefab;
    public GameObject leadMagnetPrefab;
    public GameObject mirrorPrefab;
    public GameObject boxPrefab;
    public GameObject moderatorPrefab;
    public GameObject rodPrefab;
    public GameObject dosimeterPrefab;

    [Header("Ссылки на UI (передаются в DebugUIController, опционально)")]
    public Text fpsStatsText;
    public Text selectedTitleText;
    public Slider param1Slider;
    public Slider param2Slider;
    public Dropdown sceneDropdown;
    public Dropdown emitterModeDropdown;

    [Header("Поправка поворота из Blender (-90, 0 или 90 по X)")]
    public float blenderFixAngleX = -90f;
    public float dosimeterFixAngleX = 0f;

    private readonly List<GameObject> _spawnedObjects = new List<GameObject>(64);
    private ObjectManipulator _manipulator;
    private ExperimentHintsUI _hintsUI;
    private int _sandboxSpawnCounter = 0;
    private int _currentPresetIndex = 0;

    private Bounds _platformBounds;
    private float _unitScale = 1f;

    public IReadOnlyList<GameObject> SpawnedObjects => _spawnedObjects;
    public int CurrentPresetIndex => _currentPresetIndex;
    public bool IsPaused => SimulationCore.Instance != null && SimulationCore.Instance.IsPaused;
    public float TimeScale => SimulationCore.Instance != null ? SimulationCore.Instance.TimeScale : 1f;

    private void Start()
    {
        _manipulator = FindAnyObjectByType<ObjectManipulator>();
        EnsureEventSystem();
        AttachOptionalUIModule();
        DetectPlatformBounds();
        LoadPreset(0);
    }

    private void EnsureEventSystem()
    {
        EventSystem es = FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            es = esGo.AddComponent<EventSystem>();
        }

        InputSystemUIInputModule uiMod = es.GetComponent<InputSystemUIInputModule>();
        if (uiMod == null)
            uiMod = es.gameObject.AddComponent<InputSystemUIInputModule>();

        if (uiMod.actionsAsset == null)
            uiMod.AssignDefaultActions();
    }

    private void AttachOptionalUIModule()
    {
        GameObject canvasObj = GameObject.Find("DebugUI_Canvas");
        if (canvasObj == null || !canvasObj.activeInHierarchy) return;

        if (canvasObj.GetComponent<GraphicRaycaster>() == null)
            canvasObj.AddComponent<GraphicRaycaster>();

        _hintsUI = canvasObj.GetComponent<ExperimentHintsUI>();

        DebugUIController uiCtrl = canvasObj.GetComponent<DebugUIController>();
        if (uiCtrl == null)
            uiCtrl = canvasObj.AddComponent<DebugUIController>();

        if (uiCtrl.fpsStatsText == null) uiCtrl.fpsStatsText = fpsStatsText;
        if (uiCtrl.selectedTitleText == null) uiCtrl.selectedTitleText = selectedTitleText;
    }

    public RadiationEmitter GetPrimaryEmitter()
    {
        if (SimulationCore.Instance != null && SimulationCore.Instance.Emitters.Count > 0)
            return SimulationCore.Instance.Emitters[0];
        return null;
    }

    public void SetPaused(bool paused)
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.IsPaused = paused;
    }

    public void TogglePause()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.IsPaused = !SimulationCore.Instance.IsPaused;
    }

    public void RestartSimulation()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.ResetSimulation();
    }

    public void RestartCurrent() => RestartSimulation();

    public void SetTimeScale(float scale)
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.TimeScale = Mathf.Clamp(scale, 0.1f, 3f);
    }

    public void SetEmitterBeamMode(RadiationEmitter.BeamMode mode)
    {
        if (SimulationCore.Instance != null)
        {
            IReadOnlyList<RadiationEmitter> emitters = SimulationCore.Instance.Emitters;
            for (int i = 0; i < emitters.Count; i++)
            {
                if (emitters[i] != null)
                    emitters[i].SetBeamMode(mode);
            }
        }
    }

    public void SpawnSandboxItem(string itemKey)
    {
        switch (itemKey)
        {
            case "dosimeter": SpawnSandboxItem(dosimeterPrefab, "Dosimeter"); break;
            case "concrete": SpawnSandboxItem(concretePrefab, "Concrete_Block"); break;
            case "lead": SpawnSandboxItem(leadShieldPrefab, "Lead_Shield"); break;
            case "mirror": SpawnSandboxItem(mirrorPrefab, "Reflection_Mirror"); break;
            case "magnet": SpawnSandboxItem(leadMagnetPrefab, "Electromagnet"); break;
            case "moderator": SpawnSandboxItem(moderatorPrefab, "Gas_Moderator"); break;
            case "rod": SpawnSandboxItem(rodPrefab, "Graphite_Rod"); break;
            case "box": SpawnSandboxItem(boxPrefab, "Containment_Box"); break;
            case "emitter": SpawnSandboxItem(emitterPrefab, "Radiation_Emitter"); break;
        }
    }

    public void SpawnSandboxItem(GameObject prefab, string baseName)
    {
        if (prefab == null) return;
        float offsetX = (_sandboxSpawnCounter % 5 - 2) * 1.1f;
        float offsetZ = ((_sandboxSpawnCounter / 5) % 5 - 2) * 1.1f;
        _sandboxSpawnCounter++;
        Vector3 rot = (prefab == emitterPrefab) ? new Vector3(0, 90, 0) : Vector3.zero;
        GameObject created = SpawnOnPlatform(prefab, new Vector3(offsetX, 0f, offsetZ), rot, Vector3.one, $"{baseName}_{_sandboxSpawnCounter}");
        if (created != null && prefab == leadMagnetPrefab)
        {
            MagnetField mf = created.GetComponent<MagnetField>();
            if (mf != null) mf.magneticFieldB = new Vector3(0f, 6.5f, 0f);
        }
        if (created != null)
            OnStatusMessage?.Invoke($"Добавлено: {created.name}");
    }

    public void DeleteObject(GameObject target)
    {
        if (target == null) return;
        if (_manipulator != null)
            _manipulator.ClearSelection();
        _spawnedObjects.Remove(target);
        Destroy(target);
        OnStatusMessage?.Invoke("Объект удалён");
    }

    public void ClearAllSpawned()
    {
        if (_manipulator != null)
            _manipulator.ClearSelection();

        _sandboxSpawnCounter = 0;

        for (int i = 0; i < _spawnedObjects.Count; i++)
        {
            if (_spawnedObjects[i] != null)
                Destroy(_spawnedObjects[i]);
        }
        _spawnedObjects.Clear();

        if (SimulationCore.Instance != null)
            SimulationCore.Instance.ResetSimulation();
    }

    public void SetSelectedDeviceState(GameObject target, bool turnOn)
    {
        if (target == null)
        {
            OnStatusMessage?.Invoke("Сначала кликните по прибору!");
            return;
        }

        RadiationEmitter emitter = target.GetComponentInParent<RadiationEmitter>();
        if (emitter != null) emitter.enabled = turnOn;

        MagnetField magnet = target.GetComponentInParent<MagnetField>();
        if (magnet != null)
        {
            magnet.enabled = turnOn;
            if (turnOn && magnet.magneticFieldB.sqrMagnitude <= 1e-6f)
                magnet.magneticFieldB = new Vector3(0f, 7f, 0f);
        }

        MirrorObject mirror = target.GetComponentInParent<MirrorObject>();
        if (mirror != null) mirror.isDeviceEnabled = turnOn;

        ModeratorZone mod = target.GetComponentInParent<ModeratorZone>();
        if (mod != null) mod.enabled = turnOn;

        SecondaryEmitterRod rod = target.GetComponentInParent<SecondaryEmitterRod>();
        if (rod != null)
        {
            rod.enabled = turnOn;
            if (!turnOn)
            {
                rod.ResetDose();
                rod.isActivated = false;
            }
        }

        DosimeterSphere dos = target.GetComponentInParent<DosimeterSphere>();
        if (dos != null && !(dos is SecondaryEmitterRod))
            dos.enabled = turnOn;

        OnStatusMessage?.Invoke($"{target.name}: {(turnOn ? "ВКЛЮЧЕН" : "ОТКЛЮЧЕН")}");
    }

    public void RebuildDosimeterGrid(int countX, int countZ, float spacing, float scale)
    {
        for (int i = _spawnedObjects.Count - 1; i >= 0; i--)
        {
            GameObject obj = _spawnedObjects[i];
            if (obj == null)
            {
                _spawnedObjects.RemoveAt(i);
                continue;
            }

            DosimeterSphere d = obj.GetComponent<DosimeterSphere>();
            if (d != null && !(d is SecondaryEmitterRod) && obj.name != "Box_Dosimeter")
            {
                _spawnedObjects.RemoveAt(i);
                Destroy(obj);
            }
        }

        float startX = 1.5f;
        float halfZ = ((countZ - 1) * spacing) * 0.5f;
        Vector3 s = Vector3.one * scale;
        for (int ix = 0; ix < countX; ix++)
        {
            for (int iz = 0; iz < countZ; iz++)
            {
                float x = startX + ix * spacing;
                float z = -halfZ + iz * spacing;
                if (Mathf.Abs(x) <= 7.2f && Mathf.Abs(z) <= 7.2f)
                    SpawnOnPlatform(dosimeterPrefab, new Vector3(x, 0f, z), Vector3.zero, s, "Dosimeter");
            }
        }
    }

    private void DetectPlatformBounds()
    {
        GameObject plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            Renderer[] renderers = plat.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                _platformBounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                        _platformBounds.Encapsulate(renderers[i].bounds);
                }
                _unitScale = Mathf.Min(_platformBounds.size.x, _platformBounds.size.z) / 16f;
                if (_unitScale <= 0.001f) _unitScale = 1f;
                return;
            }
        }
        _platformBounds = new Bounds(Vector3.zero, new Vector3(16f, 0.2f, 16f));
        _unitScale = 1f;
    }

    public void LoadPreset(int index)
    {
        if (_hintsUI != null)
            _hintsUI.ClearActiveHints();

        _currentPresetIndex = index;
        ClearAllSpawned();

        if (index == 0) BuildScene1_Concrete();
        else if (index == 1) BuildScene2_MirrorAndMagnets();
        else if (index == 2) BuildScene3_SecondaryEmission();
        else BuildFreeSandboxMode();

        OnPresetLoaded?.Invoke(index);
    }

    private void BuildFreeSandboxMode()
    {
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter_Main");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent<RadiationEmitter>();
            if (re != null) re.mode = RadiationEmitter.BeamMode.Beam;
        }
        OnStatusMessage?.Invoke("Свободный режим: добавляйте модели справа");
    }

    private GameObject SpawnOnPlatform(GameObject prefab, Vector3 normPos, Vector3 rot, Vector3 scaleMult, string objName)
    {
        if (prefab == null) return null;
        Vector3 worldPos = new Vector3(
            _platformBounds.center.x + normPos.x * _unitScale,
            _platformBounds.max.y + 0.02f,
            _platformBounds.center.z + normPos.z * _unitScale
        );
        float fixX = (prefab == dosimeterPrefab) ? dosimeterFixAngleX : blenderFixAngleX;
        Quaternion baseBlenderFix = Quaternion.Euler(fixX, 0f, 0f);
        GameObject go = Instantiate(prefab, worldPos, Quaternion.Euler(rot) * baseBlenderFix);
        go.transform.localScale = Vector3.Scale(go.transform.localScale, scaleMult);
        go.name = objName;

        Renderer[] rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            }
            float lift = (_platformBounds.max.y + 0.02f) - b.min.y;
            go.transform.position += new Vector3(0f, lift, 0f);
        }

        _spawnedObjects.Add(go);
        return go;
    }

    private void BuildDosimeterGrid(float startX, float endX, float startZ, float endZ, float step)
    {
        for (float x = startX; x <= endX; x += step)
            for (float z = startZ; z <= endZ; z += step)
                SpawnOnPlatform(dosimeterPrefab, new Vector3(x, 0f, z), Vector3.zero, Vector3.one, "Dosimeter");
    }

    private void BuildScene1_Concrete()
    {
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent<RadiationEmitter>();
            if (re != null)
            {
                re.mode = RadiationEmitter.BeamMode.Cone;
                re.coneAngle = 85f; // Покрывает все три блока разной толщины одновременно
            }
        }
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, -3f), Vector3.zero, new Vector3(0.4f, 1f, 1f), "Concrete_Thin");
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, 0f), Vector3.zero, new Vector3(0.9f, 1f, 1f), "Concrete_Medium");
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, 3f), Vector3.zero, new Vector3(1.6f, 1f, 1f), "Concrete_Thick");
        BuildDosimeterGrid(1.5f, 6.5f, -4.5f, 4.5f, 1.5f);
    }

    private void BuildScene2_MirrorAndMagnets()
    {
        // Поворот 0° по Y -> луч идёт строго по +Z в сторону Mirror_45 (-5, 2.5)
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5f, 0f, -4.5f), Vector3.zero, Vector3.one, "Emitter");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent<RadiationEmitter>();
            if (re != null) re.mode = RadiationEmitter.BeamMode.Beam;
        }

        SpawnOnPlatform(mirrorPrefab, new Vector3(-5f, 0f, 2.5f), new Vector3(0, 135, 0), Vector3.one, "Mirror_45");

        GameObject m1 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(0.5f, 0f, 1.0f), Vector3.zero, Vector3.one, "Magnet_Active");
        if (m1 != null)
        {
            MagnetField mf = m1.GetComponent<MagnetField>();
            if (mf != null)
            {
                mf.magneticFieldB = new Vector3(0, -1.05f, 0);
                mf.radius = 5.0f;
            }
        }

        GameObject m2 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(3.5f, 0f, 5.5f), Vector3.zero, Vector3.one, "Magnet_Off_1");
        if (m2 != null)
        {
            MagnetField mf = m2.GetComponent<MagnetField>();
            if (mf != null)
            {
                mf.magneticFieldB = new Vector3(0, 7f, 0);
                mf.enabled = false;
            }
        }

        GameObject m3 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(5.8f, 0f, 5.5f), Vector3.zero, Vector3.one, "Magnet_Off_2");
        if (m3 != null)
        {
            MagnetField mf = m3.GetComponent<MagnetField>();
            if (mf != null)
            {
                mf.magneticFieldB = new Vector3(0, 7f, 0);
                mf.enabled = false;
            }
        }

        if (leadShieldPrefab != null)
            SpawnOnPlatform(leadShieldPrefab, new Vector3(-1f, 0f, -3.5f), Vector3.zero, Vector3.one, "Lead_Shield");

        // Закрытая с 5 сторон коробка открыта навстречу искривлённому магнитом потоку, дозиметр по центру внутри
        GameObject box = SpawnOnPlatform(boxPrefab, new Vector3(4.5f, 0f, -2.5f), new Vector3(0, 135, 0), Vector3.one * 1.15f, "Containment_Box");
        GameObject boxDos = SpawnOnPlatform(dosimeterPrefab, new Vector3(4.5f, 0f, -2.5f), Vector3.zero, Vector3.one * 0.95f, "Box_Dosimeter");
        if (box != null && boxDos != null)
        {
            Renderer boxRend = box.GetComponentInChildren<Renderer>();
            Renderer dosRend = boxDos.GetComponentInChildren<Renderer>();
            if (boxRend != null && dosRend != null)
            {
                Vector3 c = boxRend.bounds.center;
                Vector3 dc = dosRend.bounds.center;
                boxDos.transform.position += new Vector3(c.x - dc.x, 0f, c.z - dc.z);
            }
        }
    }

    private void BuildScene3_SecondaryEmission()
    {
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent<RadiationEmitter>();
            if (re != null) re.mode = RadiationEmitter.BeamMode.Beam;
        }
        SpawnOnPlatform(moderatorPrefab, new Vector3(-2f, 0f, 0f), Vector3.zero, Vector3.one, "Gas_Moderator");
        SpawnOnPlatform(rodPrefab, new Vector3(1.5f, 0f, 0f), Vector3.zero, Vector3.one, "Graphite_Rod");

        for (float x = 0.5f; x <= 5.5f; x += 2f)
        {
            for (float z = -4f; z <= 4f; z += 2f)
            {
                if (Mathf.Abs(x - 1.5f) < 0.9f && Mathf.Abs(z) < 0.9f) continue;
                SpawnOnPlatform(dosimeterPrefab, new Vector3(x, 0f, z), Vector3.zero, Vector3.one, "Dosimeter");
            }
        }
    }

    public GameObject SpawnGhostPreview(GameObject prefab, Vector3 normPos, Vector3 rot, Vector3 scaleMult, Material ghostMat)
    {
        if (prefab == null) return null;
        Vector3 worldPos = new Vector3(
            _platformBounds.center.x + normPos.x * _unitScale,
            _platformBounds.max.y + 0.02f,
            _platformBounds.center.z + normPos.z * _unitScale
        );
        float fixX = (prefab == dosimeterPrefab) ? dosimeterFixAngleX : blenderFixAngleX;
        Quaternion baseBlenderFix = Quaternion.Euler(fixX, 0f, 0f);
        GameObject ghost = Instantiate(prefab, worldPos, Quaternion.Euler(rot) * baseBlenderFix);
        ghost.name = "GhostPreview_" + prefab.name;
        ghost.layer = 0;
        ghost.transform.localScale = Vector3.Scale(ghost.transform.localScale, scaleMult);

        Collider[] cols = ghost.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);

        MonoBehaviour[] scripts = ghost.GetComponentsInChildren<MonoBehaviour>();
        for (int i = 0; i < scripts.Length; i++) Destroy(scripts[i]);

        Renderer[] rends = ghost.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer rend = rends[i];
            if (rend != null)
            {
                Material[] mats = new Material[rend.sharedMaterials.Length];
                for (int j = 0; j < mats.Length; j++) mats[j] = ghostMat;
                rend.materials = mats;
            }
        }

        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            }
            float lift = (_platformBounds.max.y + 0.02f) - b.min.y;
            ghost.transform.position += new Vector3(0f, lift, 0f);
        }

        return ghost;
    }
}
