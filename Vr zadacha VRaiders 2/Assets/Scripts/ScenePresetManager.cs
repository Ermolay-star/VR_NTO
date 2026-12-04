using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScenePresetManager : MonoBehaviour
{
    [Header("Префабы из ваших FBX")]
    public GameObject emitterPrefab;
    public GameObject concretePrefab;
    public GameObject leadMagnetPrefab;
    public GameObject mirrorPrefab;
    public GameObject boxPrefab;
    public GameObject moderatorPrefab;
    public GameObject rodPrefab;
    public GameObject dosimeterPrefab;

    [Header("Ссылки на UI")]
    public Text fpsStatsText;
    public Text selectedTitleText;
    public Slider param1Slider;
    public Slider param2Slider;
    public Dropdown sceneDropdown;
    public Dropdown emitterModeDropdown;

    private readonly List<GameObject> _spawnedObjects = new();
    private Bounds _platformBounds;
    private float _unitScale = 1f;
    private float _fpsTimer;
    private int _frameCount;

    private void Start()
    {
        DetectPlatformBounds();

        if (SimulationCore.Instance != null)
            SimulationCore.Instance.OnStatsUpdated += UpdateSimStats;
        ObjectManipulator.OnObjectSelected += OnObjectSelected;

        if (sceneDropdown != null)
            sceneDropdown.onValueChanged.AddListener(LoadPreset);
        if (emitterModeDropdown != null)
            emitterModeDropdown.onValueChanged.AddListener(ChangeEmitterMode);

        LoadPreset(0);
    }

    private void DetectPlatformBounds()
    {
        var plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            var renderers = plat.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                _platformBounds = renderers[0].bounds;
                foreach (var r in renderers) _platformBounds.Encapsulate(r.bounds);
                _unitScale = Mathf.Min(_platformBounds.size.x, _platformBounds.size.z) / 16f;
                if (_unitScale <= 0.001f) _unitScale = 1f;
                return;
            }
        }
        _platformBounds = new Bounds(Vector3.zero, new Vector3(16f, 0.2f, 16f));
        _unitScale = 1f;
    }

    private void OnDestroy()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.OnStatsUpdated -= UpdateSimStats;
        ObjectManipulator.OnObjectSelected -= OnObjectSelected;
    }

    private void Update()
    {
        _frameCount++;
        _fpsTimer += Time.unscaledDeltaTime;
        if (_fpsTimer >= 0.5f && fpsStatsText != null)
        {
            float fps = _frameCount / _fpsTimer;
            float cpuMs = Time.unscaledDeltaTime * 1000f;
            fpsStatsText.text = $"FPS: {fps:F0} | CPU frame: {cpuMs:F1} ms";
            _frameCount = 0;
            _fpsTimer = 0f;
        }
    }

    private void UpdateSimStats(int particles, int objects)
    {
        if (fpsStatsText != null && fpsStatsText.text.Contains("|"))
        {
            string basePart = fpsStatsText.text.Split('\n')[0];
            fpsStatsText.text = $"{basePart}\nЧастиц: {particles} | Объектов: {objects}";
        }
    }

    public void TogglePause()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.IsPaused = !SimulationCore.Instance.IsPaused;
    }

    public void RestartCurrent()
    {
        SimulationCore.Instance?.ResetSimulation();
    }

    private void ChangeEmitterMode(int modeIndex)
    {
        var emitter = FindFirstObjectByType<RadiationEmitter>();
        if (emitter != null)
            emitter.mode = (RadiationEmitter.BeamMode)modeIndex;
    }

    private void OnObjectSelected(GameObject obj)
    {
        if (selectedTitleText != null)
            selectedTitleText.text = obj != null ? $"Выбрано: {obj.name}" : "Кликните по объекту";
    }

    public void LoadPreset(int index)
    {
        foreach (var go in _spawnedObjects)
            if (go != null) Destroy(go);
        _spawnedObjects.Clear();
        SimulationCore.Instance?.ResetSimulation();

        if (index == 0) BuildScene1_Concrete();
        else if (index == 1) BuildScene2_MirrorAndMagnets();
        else BuildScene3_SecondaryEmission();
    }

    private GameObject SpawnOnPlatform(GameObject prefab, Vector3 normPos, Vector3 rot, Vector3 scaleMult, string objName)
    {
        if (prefab == null) return null;

        Vector3 worldPos = new Vector3(
            _platformBounds.center.x + normPos.x * _unitScale,
            _platformBounds.max.y + 0.02f,
            _platformBounds.center.z + normPos.z * _unitScale
        );

        var go = Instantiate(prefab, worldPos, Quaternion.Euler(rot));
        go.transform.localScale = Vector3.Scale(go.transform.localScale, scaleMult);
        go.name = objName;

        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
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
        var em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null) em.GetComponent<RadiationEmitter>().mode = RadiationEmitter.BeamMode.Cone;

        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, -3f), Vector3.zero, new Vector3(0.4f, 1f, 1f), "Concrete_Thin");
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, 0f), Vector3.zero, new Vector3(0.9f, 1f, 1f), "Concrete_Medium");
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, 3f), Vector3.zero, new Vector3(1.6f, 1f, 1f), "Concrete_Thick");

        BuildDosimeterGrid(1.5f, 6.5f, -4.5f, 4.5f, 1.5f);
    }

    private void BuildScene2_MirrorAndMagnets()
    {
        var em = SpawnOnPlatform(emitterPrefab, new Vector3(-5f, 0f, -4f), Vector3.zero, Vector3.one, "Emitter");
        if (em != null) em.GetComponent<RadiationEmitter>().mode = RadiationEmitter.BeamMode.Beam;

        SpawnOnPlatform(mirrorPrefab, new Vector3(-5f, 0f, 2f), new Vector3(0, 45, 0), Vector3.one, "Mirror_45");

        var m1 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(-1f, 0f, 2.5f), Vector3.zero, Vector3.one, "Magnet_Active");
        if (m1 != null) m1.GetComponent<MagnetField>().magneticFieldB = new Vector3(0, 6f, 0);

        var m2 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(-6.5f, 0f, 5.5f), Vector3.zero, Vector3.one, "Magnet_Off_1");
        if (m2 != null) m2.GetComponent<MagnetField>().magneticFieldB = Vector3.zero;

        var m3 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(-3.5f, 0f, 5.5f), Vector3.zero, Vector3.one, "Magnet_Off_2");
        if (m3 != null) m3.GetComponent<MagnetField>().magneticFieldB = Vector3.zero;

        SpawnOnPlatform(boxPrefab, new Vector3(4f, 0f, -1f), new Vector3(0, -90, 0), Vector3.one, "Containment_Box");
        SpawnOnPlatform(dosimeterPrefab, new Vector3(4f, 0f, -1f), Vector3.zero, Vector3.one * 0.7f, "Box_Dosimeter");
    }

    private void BuildScene3_SecondaryEmission()
    {
        var em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null) em.GetComponent<RadiationEmitter>().mode = RadiationEmitter.BeamMode.Beam;

        SpawnOnPlatform(moderatorPrefab, new Vector3(-2f, 0f, 0f), Vector3.zero, Vector3.one, "Gas_Moderator");
        SpawnOnPlatform(rodPrefab, new Vector3(1.5f, 0f, 0f), Vector3.zero, Vector3.one, "Graphite_Rod");

        BuildDosimeterGrid(-1f, 5f, -4f, 4f, 2f);
    }

    // Создает полупрозрачную зеленую копию модели без физики и коллайдеров для подсказок
    public GameObject SpawnGhostPreview(GameObject prefab, Vector3 normPos, Vector3 rot, Vector3 scaleMult, Material ghostMat)
    {
        if (prefab == null) return null;

        Vector3 worldPos = new Vector3(
            _platformBounds.center.x + normPos.x * _unitScale,
            _platformBounds.max.y + 0.02f,
            _platformBounds.center.z + normPos.z * _unitScale
        );

        var ghost = Instantiate(prefab, worldPos, Quaternion.Euler(rot));
        ghost.name = "GhostPreview_" + prefab.name;
        ghost.layer = 0;
        ghost.transform.localScale = Vector3.Scale(ghost.transform.localScale, scaleMult);

        foreach (var col in ghost.GetComponentsInChildren<Collider>()) Destroy(col);
        foreach (var mb in ghost.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);

        foreach (var rend in ghost.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[rend.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
            rend.materials = mats;
        }

        var rends = ghost.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            float lift = (_platformBounds.max.y + 0.02f) - b.min.y;
            ghost.transform.position += new Vector3(0f, lift, 0f);
        }

        return ghost;
    }
}
