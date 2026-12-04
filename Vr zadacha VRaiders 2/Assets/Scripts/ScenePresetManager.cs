// Assets/Scripts/ScenePresetManager.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScenePresetManager : MonoBehaviour
{
    [Header("Префабы из ваших FBX (заполняются автоматически)")]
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
    private GameObject _currentSelected;
    private float _fpsTimer;
    private int _frameCount;

    private void Start()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.OnStatsUpdated += UpdateSimStats;
        ObjectManipulator.OnObjectSelected += OnObjectSelected;

        if (sceneDropdown != null)
            sceneDropdown.onValueChanged.AddListener(LoadPreset);
        if (emitterModeDropdown != null)
            emitterModeDropdown.onValueChanged.AddListener(ChangeEmitterMode);

        LoadPreset(0);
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

    public void SetTimeScale(float scale)
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.TimeScale = scale;
    }

    public void RestartCurrent()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.ResetSimulation();
    }

    private void ChangeEmitterMode(int modeIndex)
    {
        var emitter = FindFirstObjectByType<RadiationEmitter>();
        if (emitter != null)
            emitter.mode = (RadiationEmitter.BeamMode)modeIndex;
    }

    private void OnObjectSelected(GameObject obj)
    {
        _currentSelected = obj;
        if (selectedTitleText != null)
            selectedTitleText.text = obj != null ? $"Выбрано: {obj.name}" : "Ничего не выбрано";

        if (param1Slider == null) return;
        param1Slider.onValueChanged.RemoveAllListeners();

        if (obj.TryGetComponent<BarrierObject>(out var barrier))
        {
            param1Slider.minValue = 0.1f; param1Slider.maxValue = 5f;
            param1Slider.value = barrier.density;
            param1Slider.onValueChanged.AddListener(v => barrier.density = v);
        }
        else if (obj.TryGetComponent<MagnetField>(out var magnet))
        {
            param1Slider.minValue = -15f; param1Slider.maxValue = 15f;
            param1Slider.value = magnet.magneticFieldB.y;
            param1Slider.onValueChanged.AddListener(v => magnet.magneticFieldB = new Vector3(0, v, 0));
        }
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

    private GameObject Spawn(GameObject prefab, Vector3 pos, Vector3 rot, Vector3 scale, string objName)
    {
        if (prefab == null) return null;
        var go = Instantiate(prefab, pos, Quaternion.Euler(rot));
        go.transform.localScale = scale;
        go.name = objName;
        _spawnedObjects.Add(go);
        return go;
    }

    private void BuildDosimeterGrid(float startX, float endX, float startZ, float endZ, float step)
    {
        for (float x = startX; x <= endX; x += step)
            for (float z = startZ; z <= endZ; z += step)
                Spawn(dosimeterPrefab, new Vector3(x, 0.4f, z), Vector3.zero, Vector3.one * 0.6f, "Dosimeter");
    }

    // Сцена 1: Конус + 3 бетонных блока разной толщины
    private void BuildScene1_Concrete()
    {
        var em = Spawn(emitterPrefab, new Vector3(-6f, 0.5f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null) em.GetComponent<RadiationEmitter>().mode = RadiationEmitter.BeamMode.Cone;

        Spawn(concretePrefab, new Vector3(-1.5f, 0.5f, -3f), Vector3.zero, new Vector3(0.3f, 1.5f, 2.2f), "Concrete_Thin");
        Spawn(concretePrefab, new Vector3(-1.5f, 0.5f, 0f), Vector3.zero, new Vector3(0.8f, 1.5f, 2.2f), "Concrete_Medium");
        Spawn(concretePrefab, new Vector3(-1.5f, 0.5f, 3f), Vector3.zero, new Vector3(1.6f, 1.5f, 2.2f), "Concrete_Thick");

        BuildDosimeterGrid(1.5f, 7.5f, -4.5f, 4.5f, 1.5f);
    }

    // Сцена 2: Зеркало под 45° + 3 магнита (1 активный) + закрытая коробка
    private void BuildScene2_MirrorAndMagnets()
    {
        var em = Spawn(emitterPrefab, new Vector3(-5f, 0.5f, -4f), Vector3.zero, Vector3.one, "Emitter");
        if (em != null) em.GetComponent<RadiationEmitter>().mode = RadiationEmitter.BeamMode.Beam;

        Spawn(mirrorPrefab, new Vector3(-5f, 0.5f, 2f), new Vector3(0, 45, 0), Vector3.one, "Mirror_45");

        var m1 = Spawn(leadMagnetPrefab, new Vector3(-1f, 0.5f, 2.5f), Vector3.zero, Vector3.one, "Magnet_Active");
        if (m1 != null) m1.GetComponent<MagnetField>().magneticFieldB = new Vector3(0, 6f, 0);

        var m2 = Spawn(leadMagnetPrefab, new Vector3(-7f, 0.5f, 6f), Vector3.zero, Vector3.one, "Magnet_Off_1");
        if (m2 != null) m2.GetComponent<MagnetField>().magneticFieldB = Vector3.zero;

        var m3 = Spawn(leadMagnetPrefab, new Vector3(-4f, 0.5f, 6f), Vector3.zero, Vector3.one, "Magnet_Off_2");
        if (m3 != null) m3.GetComponent<MagnetField>().magneticFieldB = Vector3.zero;

        Spawn(boxPrefab, new Vector3(4f, 0.5f, -1f), new Vector3(0, -90, 0), Vector3.one, "Containment_Box");
        Spawn(dosimeterPrefab, new Vector3(4f, 0.5f, -1f), Vector3.zero, Vector3.one * 0.5f, "Box_Dosimeter");
    }

    // Сцена 3: Замедлитель + графитовый стержень (вторичная эмиссия)
    private void BuildScene3_SecondaryEmission()
    {
        var em = Spawn(emitterPrefab, new Vector3(-6f, 0.5f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null) em.GetComponent<RadiationEmitter>().mode = RadiationEmitter.BeamMode.Beam;

        Spawn(moderatorPrefab, new Vector3(-2.5f, 0.5f, 0f), Vector3.zero, Vector3.one * 1.5f, "Gas_Moderator");
        Spawn(rodPrefab, new Vector3(1.5f, 0.5f, 0f), Vector3.zero, Vector3.one, "Graphite_Rod");

        BuildDosimeterGrid(-1f, 5f, -4f, 4f, 2f);
    }
}
