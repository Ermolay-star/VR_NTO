using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Отдельный UI-модуль дебаг-панели. Общается с симуляцией исключительно через SimulationCore/ISimulationFacade события и интерфейс.
/// Отключение объекта с этим скриптом не нарушает работу симуляции.
/// </summary>
public class DebugUIController : MonoBehaviour
{
    [Header("Ссылки на текстовые поля (опционально)")]
    public Text fpsStatsText;
    public Text selectedTitleText;

    private ISimulationFacade _facade;
    private GameObject _selectedObj;
    private GameObject _sandboxPanel;
    private GameObject _inspectorPanel;
    private GameObject _selectedSection;

    // Слайдеры излучателя и глобальной скорости
    private Slider _timeScaleSlider;
    private Text _timeScaleLabel;
    private Slider _powerSlider;
    private Text _powerLabel;
    private Slider _speedSlider;
    private Text _speedLabel;
    private Slider _coneSlider;
    private Text _coneLabel;
    private Slider _lifeSlider;
    private Text _lifeLabel;
    private Slider _rateSlider;
    private Text _rateLabel;

    // Динамические слайдеры выбранного объекта
    private Text _selProp1Label;
    private Slider _selProp1Slider;
    private GameObject _selProp1Row;
    private Text _selProp2Label;
    private Slider _selProp2Slider;
    private GameObject _selProp2Row;
    private Text _selScaleLabel;
    private Slider _selScaleSlider;

    // Сетка дозиметров
    private Slider _gridCountSlider;
    private Text _gridCountLabel;
    private Slider _gridSpacingSlider;
    private Text _gridSpacingLabel;
    private Slider _gridScaleSlider;
    private Text _gridScaleLabel;

    private float _fpsTimer;
    private int _frameCount;
    private SimulationStats _latestStats;
    private bool _hasStats;
    private bool _suppressCallbacks;

    private Font _uiFont;

    private void Start()
    {
        _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _facade = FindAnyObjectByType<ScenePresetManager>();

        if (fpsStatsText == null)
        {
            Transform tf = FindChildRecursive(transform, "StatsText");
            if (tf != null) fpsStatsText = tf.GetComponent<Text>();
        }
        if (selectedTitleText == null)
        {
            Transform tf = FindChildRecursive(transform, "SelectedText");
            if (tf != null) selectedTitleText = tf.GetComponent<Text>();
        }

        BuildOrEnsurePanels();
        BindButtons();

        if (SimulationCore.Instance != null)
            SimulationCore.Instance.OnDetailedStatsUpdated += HandleStatsUpdated;
        ObjectManipulator.OnObjectSelected += HandleObjectSelected;

        if (_facade != null)
        {
            _facade.OnPresetLoaded += HandlePresetLoaded;
            _facade.OnStatusMessage += HandleStatusMessage;
            HandlePresetLoaded(_facade.CurrentPresetIndex);
        }

        RefreshEmitterSliders();
    }

    private void OnDestroy()
    {
        if (SimulationCore.Instance != null)
            SimulationCore.Instance.OnDetailedStatsUpdated -= HandleStatsUpdated;
        ObjectManipulator.OnObjectSelected -= HandleObjectSelected;

        if (_facade != null)
        {
            _facade.OnPresetLoaded -= HandlePresetLoaded;
            _facade.OnStatusMessage -= HandleStatusMessage;
        }
    }

    private void HandleStatsUpdated(SimulationStats stats)
    {
        _latestStats = stats;
        _hasStats = true;
    }

    private void HandleStatusMessage(string msg)
    {
        if (selectedTitleText != null)
            selectedTitleText.text = msg;
    }

    private void HandlePresetLoaded(int presetIndex)
    {
        if (_sandboxPanel != null)
            _sandboxPanel.SetActive(presetIndex == 3);
        RefreshEmitterSliders();
        RefreshSelectedObjectSliders();
    }

    private void HandleObjectSelected(GameObject obj)
    {
        _selectedObj = obj;
        if (selectedTitleText != null)
            selectedTitleText.text = obj != null ? $"Выбрано: {obj.name}" : "Кликните по объекту";
        RefreshSelectedObjectSliders();
    }

    private void Update()
    {
        _frameCount++;
        _fpsTimer += Time.unscaledDeltaTime;
        if (_fpsTimer >= 0.5f && fpsStatsText != null)
        {
            float fps = _frameCount / _fpsTimer;
            float cpuMs = _hasStats ? _latestStats.CpuFrameMs : (_fpsTimer / _frameCount) * 1000f;
            float gpuMs = _hasStats ? _latestStats.GpuFrameMs : 0f;
            int particles = _hasStats ? _latestStats.ActiveParticles : 0;
            int objects = _hasStats ? _latestStats.TrackedObjects : 0;

            string gpuStr = gpuMs > 0.01f ? $"{gpuMs:F1} ms" : "н/д";
            fpsStatsText.text = $"FPS: {fps:F0} | CPU: {cpuMs:F1} ms | GPU: {gpuStr}\nЧастиц: {particles} | Объектов: {objects}";
            _frameCount = 0;
            _fpsTimer = 0f;
        }
    }

    private void BuildOrEnsurePanels()
    {
        EnsureTopButton("Btn_Свободный режим", "Свободный режим", new Vector2(535, -125), 165, new Color(0.35f, 0.18f, 0.52f, 0.95f));
        EnsureTopButton("Btn_Вкл. прибор", "Вкл. прибор", new Vector2(365, -215), 160, new Color(0.12f, 0.42f, 0.25f, 0.95f));
        EnsureTopButton("Btn_Выкл. прибор", "Выкл. прибор", new Vector2(535, -215), 165, new Color(0.48f, 0.16f, 0.16f, 0.95f));

        Transform sandboxTf = FindChildRecursive(transform, "SandboxSpawnPanel");
        _sandboxPanel = sandboxTf != null ? sandboxTf.gameObject : BuildSandboxPalettePanel();

        Transform inspTf = FindChildRecursive(transform, "InspectorSidePanel");
        _inspectorPanel = inspTf != null ? inspTf.gameObject : BuildInspectorSidePanel();
    }

    private void EnsureTopButton(string objName, string label, Vector2 pos, float width, Color bgColor)
    {
        Transform existing = FindChildRecursive(transform, objName);
        if (existing != null)
        {
            RectTransform ert = existing.GetComponent<RectTransform>();
            if (ert != null)
            {
                ert.anchoredPosition = pos;
                ert.sizeDelta = new Vector2(width, 35);
            }
            return;
        }

        GameObject btnGo = new GameObject(objName);
        btnGo.transform.SetParent(transform, false);
        Image img = btnGo.AddComponent<Image>();
        img.color = bgColor;
        btnGo.AddComponent<Button>();

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 35);

        CreateLabel(btnGo.transform, "Label", label, 13, TextAnchor.MiddleCenter, Color.white);
    }

    private GameObject BuildInspectorSidePanel()
    {
        GameObject panel = new GameObject("InspectorSidePanel");
        panel.transform.SetParent(transform, false);
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.07f, 0.10f, 0.15f, 0.88f);

        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(15, -260);
        rt.sizeDelta = new Vector2(280, 445);

        float y = -8f;
        AddSectionTitle(panel.transform, "ПАРАМЕТРЫ СИМУЛЯЦИИ", ref y);
        (_timeScaleLabel, _timeScaleSlider) = AddSliderRow(panel.transform, "Скорость симуляции: 1.0x", 0.1f, 3f, 1f, ref y, val =>
        {
            if (_suppressCallbacks || _facade == null) return;
            _facade.SetTimeScale(val);
            _timeScaleLabel.text = $"Скорость симуляции: {val:F1}x";
        });

        (_powerLabel, _powerSlider) = AddSliderRow(panel.transform, "Мощность излучателя: 12", 2f, 30f, 12f, ref y, val =>
        {
            if (_suppressCallbacks || _facade == null) return;
            RadiationEmitter em = _facade.GetPrimaryEmitter();
            if (em != null) em.sourcePower = val;
            _powerLabel.text = $"Мощность излучателя: {val:F0}";
        });

        (_speedLabel, _speedSlider) = AddSliderRow(panel.transform, "Скорость частиц: 6.0", 2f, 15f, 6f, ref y, val =>
        {
            if (_suppressCallbacks || _facade == null) return;
            RadiationEmitter em = _facade.GetPrimaryEmitter();
            if (em != null) em.particleSpeed = val;
            _speedLabel.text = $"Скорость частиц: {val:F1}";
        });

        (_coneLabel, _coneSlider) = AddSliderRow(panel.transform, "Угол конуса: 35°", 5f, 120f, 35f, ref y, val =>
        {
            if (_suppressCallbacks || _facade == null) return;
            RadiationEmitter em = _facade.GetPrimaryEmitter();
            if (em != null) em.coneAngle = val;
            _coneLabel.text = $"Угол конуса: {val:F0}°";
        });

        (_lifeLabel, _lifeSlider) = AddSliderRow(panel.transform, "Время жизни: 1.7с", 0.4f, 4f, 1.7f, ref y, val =>
        {
            if (_suppressCallbacks || _facade == null) return;
            RadiationEmitter em = _facade.GetPrimaryEmitter();
            if (em != null)
            {
                em.minParticleLife = val * 0.7f;
                em.maxParticleLife = val * 1.3f;
            }
            _lifeLabel.text = $"Время жизни: {val:F1}с";
        });

        (_rateLabel, _rateSlider) = AddSliderRow(panel.transform, "Частота спавна: 150", 20f, 400f, 150f, ref y, val =>
        {
            if (_suppressCallbacks || _facade == null) return;
            RadiationEmitter em = _facade.GetPrimaryEmitter();
            if (em != null) em.emissionRate = val;
            _rateLabel.text = $"Частота спавна: {val:F0}";
        });

        // Блок сетки дозиметров сразу под параметрами симуляции (чтобы не было пустого окна)
        AddSectionTitle(panel.transform, "СЕТКА ДОЗИМЕТРОВ", ref y);
        (_gridCountLabel, _gridCountSlider) = AddSliderRow(panel.transform, "Сетка: 4x4", 1f, 7f, 4f, ref y, _ => ApplyDosimeterGrid());
        _gridCountSlider.wholeNumbers = true;
        (_gridSpacingLabel, _gridSpacingSlider) = AddSliderRow(panel.transform, "Шаг: 1.5", 0.8f, 3.0f, 1.5f, ref y, _ => ApplyDosimeterGrid());
        (_gridScaleLabel, _gridScaleSlider) = AddSliderRow(panel.transform, "Размер сфер: 1.0x", 0.4f, 1.8f, 1.0f, ref y, _ => ApplyDosimeterGrid());

        // Блок свойств выбранного объекта внизу панели
        _selectedSection = new GameObject("SelectedObjectSection");
        _selectedSection.transform.SetParent(panel.transform, false);
        RectTransform srt = _selectedSection.AddComponent<RectTransform>();
        srt.anchorMin = new Vector2(0, 1);
        srt.anchorMax = new Vector2(1, 1);
        srt.pivot = new Vector2(0.5f, 1);
        srt.anchoredPosition = new Vector2(0, y);
        srt.sizeDelta = new Vector2(0, 145);

        float sy = -4f;
        AddSectionTitle(_selectedSection.transform, "ВЫБРАННЫЙ ОБЪЕКТ", ref sy);

        var r1 = AddSliderRow(_selectedSection.transform, "Параметр 1", 0.1f, 10f, 1f, ref sy, OnSelProp1Changed);
        _selProp1Label = r1.Item1;
        _selProp1Slider = r1.Item2;
        _selProp1Row = _selProp1Slider.transform.parent.gameObject;

        var r2 = AddSliderRow(_selectedSection.transform, "Параметр 2", 0.1f, 10f, 1f, ref sy, OnSelProp2Changed);
        _selProp2Label = r2.Item1;
        _selProp2Slider = r2.Item2;
        _selProp2Row = _selProp2Slider.transform.parent.gameObject;

        (_selScaleLabel, _selScaleSlider) = AddSliderRow(_selectedSection.transform, "Размер: 1.0x", 0.3f, 2.5f, 1f, ref sy, val =>
        {
            if (_suppressCallbacks || _selectedObj == null) return;
            _selectedObj.transform.localScale = Vector3.one * val;
            _selScaleLabel.text = $"Размер: {val:F1}x";
        });

        CreateSmallButton(_selectedSection.transform, "Btn_DeleteSelected", "Удалить объект (Del)", new Vector2(12, sy), 256, new Color(0.55f, 0.15f, 0.15f, 0.95f), () =>
        {
            if (_facade != null && _selectedObj != null)
            {
                _facade.DeleteObject(_selectedObj);
                _selectedObj = null;
                RefreshSelectedObjectSliders();
            }
        });
        _selectedSection.SetActive(false);

        rt.sizeDelta = new Vector2(280, Mathf.Abs(y) + 12f);
        return panel;
    }

    private void ApplyDosimeterGrid()
    {
        if (_suppressCallbacks || _facade == null) return;
        int n = Mathf.RoundToInt(_gridCountSlider.value);
        float spacing = _gridSpacingSlider.value;
        float scale = _gridScaleSlider.value;
        _gridCountLabel.text = $"Сетка: {n}x{n}";
        _gridSpacingLabel.text = $"Шаг: {spacing:F1}";
        _gridScaleLabel.text = $"Размер сфер: {scale:F1}x";
        _facade.RebuildDosimeterGrid(n, n, spacing, scale);
    }

    private void OnSelProp1Changed(float val)
    {
        if (_suppressCallbacks || _selectedObj == null) return;
        BarrierObject b = _selectedObj.GetComponentInParent<BarrierObject>();
        if (b != null)
        {
            b.density = val;
            _selProp1Label.text = $"Плотность: {val:F1}";
            return;
        }
        MagnetField m = _selectedObj.GetComponentInParent<MagnetField>();
        if (m != null)
        {
            m.magneticFieldB = new Vector3(0f, val, 0f);
            _selProp1Label.text = $"Сила магнита B: {val:F1}";
            return;
        }
        SecondaryEmitterRod rod = _selectedObj.GetComponentInParent<SecondaryEmitterRod>();
        if (rod != null)
        {
            rod.emissionRadius = val;
            _selProp1Label.text = $"Радиус эмиссии: {val:F1}";
        }
    }

    private void OnSelProp2Changed(float val)
    {
        if (_suppressCallbacks || _selectedObj == null) return;
        BarrierObject b = _selectedObj.GetComponentInParent<BarrierObject>();
        if (b != null)
        {
            b.thickness = val;
            _selProp2Label.text = $"Толщина: {val:F1}";
            return;
        }
        MagnetField m = _selectedObj.GetComponentInParent<MagnetField>();
        if (m != null)
        {
            m.radius = val;
            _selProp2Label.text = $"Радиус поля: {val:F1}";
            return;
        }
        ModeratorZone mod = _selectedObj.GetComponentInParent<ModeratorZone>();
        if (mod != null)
        {
            mod.slowdownFactor = val;
            _selProp2Label.text = $"Замедление: {val:F2}";
        }
    }

    private void RefreshEmitterSliders()
    {
        if (_facade == null || _timeScaleSlider == null) return;
        _suppressCallbacks = true;

        _timeScaleSlider.value = _facade.TimeScale;
        _timeScaleLabel.text = $"Скорость симуляции: {_facade.TimeScale:F1}x";

        RadiationEmitter em = _facade.GetPrimaryEmitter();
        if (em != null)
        {
            _powerSlider.value = em.sourcePower;
            _powerLabel.text = $"Мощность излучателя: {em.sourcePower:F0}";
            _speedSlider.value = em.particleSpeed;
            _speedLabel.text = $"Скорость частиц: {em.particleSpeed:F1}";
            _coneSlider.value = em.coneAngle;
            _coneLabel.text = $"Угол конуса: {em.coneAngle:F0}°";
            float avgLife = (em.minParticleLife + em.maxParticleLife) * 0.5f;
            _lifeSlider.value = avgLife;
            _lifeLabel.text = $"Время жизни: {avgLife:F1}с";
            _rateSlider.value = em.emissionRate;
            _rateLabel.text = $"Частота спавна: {em.emissionRate:F0}";
        }

        _suppressCallbacks = false;
    }

    private void RefreshSelectedObjectSliders()
    {
        if (_selectedSection == null) return;
        if (_selectedObj == null)
        {
            _selectedSection.SetActive(false);
            if (_inspectorPanel != null)
            {
                RectTransform prt = _inspectorPanel.GetComponent<RectTransform>();
                if (prt != null) prt.sizeDelta = new Vector2(280, 325);
            }
            return;
        }

        _suppressCallbacks = true;
        _selectedSection.SetActive(true);
        if (_inspectorPanel != null)
        {
            RectTransform prt = _inspectorPanel.GetComponent<RectTransform>();
            if (prt != null) prt.sizeDelta = new Vector2(280, 470);
        }

        float avgScale = (_selectedObj.transform.localScale.x + _selectedObj.transform.localScale.y + _selectedObj.transform.localScale.z) / 3f;
        _selScaleSlider.value = Mathf.Clamp(avgScale, _selScaleSlider.minValue, _selScaleSlider.maxValue);
        _selScaleLabel.text = $"Размер: {avgScale:F1}x";

        BarrierObject b = _selectedObj.GetComponentInParent<BarrierObject>();
        MagnetField m = _selectedObj.GetComponentInParent<MagnetField>();
        ModeratorZone mod = _selectedObj.GetComponentInParent<ModeratorZone>();
        SecondaryEmitterRod rod = _selectedObj.GetComponentInParent<SecondaryEmitterRod>();

        if (b != null)
        {
            _selProp1Row.SetActive(true);
            _selProp1Slider.minValue = 0.1f; _selProp1Slider.maxValue = 10f;
            _selProp1Slider.value = b.density;
            _selProp1Label.text = $"Плотность: {b.density:F1}";

            _selProp2Row.SetActive(true);
            _selProp2Slider.minValue = 0.1f; _selProp2Slider.maxValue = 5f;
            _selProp2Slider.value = b.thickness;
            _selProp2Label.text = $"Толщина: {b.thickness:F1}";
        }
        else if (m != null)
        {
            _selProp1Row.SetActive(true);
            _selProp1Slider.minValue = -15f; _selProp1Slider.maxValue = 15f;
            _selProp1Slider.value = m.magneticFieldB.y;
            _selProp1Label.text = $"Сила магнита B: {m.magneticFieldB.y:F1}";

            _selProp2Row.SetActive(true);
            _selProp2Slider.minValue = 1f; _selProp2Slider.maxValue = 8f;
            _selProp2Slider.value = m.radius;
            _selProp2Label.text = $"Радиус поля: {m.radius:F1}";
        }
        else if (mod != null)
        {
            _selProp1Row.SetActive(false);
            _selProp2Row.SetActive(true);
            _selProp2Slider.minValue = 0.1f; _selProp2Slider.maxValue = 0.99f;
            _selProp2Slider.value = mod.slowdownFactor;
            _selProp2Label.text = $"Замедление: {mod.slowdownFactor:F2}";
        }
        else if (rod != null)
        {
            _selProp1Row.SetActive(true);
            _selProp1Slider.minValue = 1f; _selProp1Slider.maxValue = 10f;
            _selProp1Slider.value = rod.emissionRadius;
            _selProp1Label.text = $"Радиус эмиссии: {rod.emissionRadius:F1}";
            _selProp2Row.SetActive(false);
        }
        else
        {
            _selProp1Row.SetActive(false);
            _selProp2Row.SetActive(false);
        }

        _suppressCallbacks = false;
    }

    private GameObject BuildSandboxPalettePanel()
    {
        GameObject panel = new GameObject("SandboxSpawnPanel");
        panel.transform.SetParent(transform, false);

        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.11f, 0.16f, 0.92f);

        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(-15, -15);
        rt.sizeDelta = new Vector2(225, 455);

        GameObject titleGo = new GameObject("Title");
        titleGo.transform.SetParent(panel.transform, false);
        Text title = titleGo.AddComponent<Text>();
        title.font = _uiFont;
        title.fontSize = 14;
        title.fontStyle = FontStyle.Bold;
        title.color = new Color(0.75f, 0.45f, 1f);
        title.alignment = TextAnchor.MiddleCenter;
        title.text = "КОНСТРУКТОР СЦЕНЫ";
        RectTransform trt = titleGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1);
        trt.pivot = new Vector2(0.5f, 1); trt.anchoredPosition = new Vector2(0, -8);
        trt.sizeDelta = new Vector2(0, 28);

        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Dosimeter", "+ Дозиметр-стенд", -42, new Color(0.16f, 0.30f, 0.45f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Concrete", "+ Бетонный блок", -82, new Color(0.22f, 0.26f, 0.32f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Lead", "+ Глухой экран (Свинец)", -122, new Color(0.22f, 0.26f, 0.32f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Mirror", "+ Отражающее зеркало", -162, new Color(0.16f, 0.34f, 0.42f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Magnet", "+ Электромагнит", -202, new Color(0.32f, 0.20f, 0.45f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Moderator", "+ Камера замедлителя", -242, new Color(0.16f, 0.36f, 0.34f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Rod", "+ Графитовый стержень", -282, new Color(0.36f, 0.24f, 0.16f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Box", "+ Защитный бокс", -322, new Color(0.22f, 0.26f, 0.32f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Spawn_Emitter", "+ Излучатель", -362, new Color(0.28f, 0.16f, 0.48f, 0.95f));
        CreatePanelSpawnButton(panel.transform, "Btn_Sandbox_Clear", "Очистить всё", -410, new Color(0.55f, 0.15f, 0.15f, 0.95f));

        panel.SetActive(false);
        return panel;
    }

    private void BindButtons()
    {
        if (_facade == null) return;

        BindButton("Btn_Сцена 1: Бетон", () => _facade.LoadPreset(0));
        BindButton("Btn_Сцена 2: Зеркало+Магниты", () => _facade.LoadPreset(1));
        BindButton("Btn_Сцена 3: Стержень", () => _facade.LoadPreset(2));
        BindButton("Btn_Свободный режим", () => _facade.LoadPreset(3));

        BindButton("Btn_Режим: Луч", () => _facade.SetEmitterBeamMode(RadiationEmitter.BeamMode.Beam));
        BindButton("Btn_Режим: Конус", () => _facade.SetEmitterBeamMode(RadiationEmitter.BeamMode.Cone));
        BindButton("Btn_Режим: Всенапр.", () => _facade.SetEmitterBeamMode(RadiationEmitter.BeamMode.Omnidirectional));

        BindButton("Btn_Пауза / Пуск", () => _facade.TogglePause());
        BindButton("Btn_Рестарт", () => _facade.RestartSimulation());
        BindButton("Btn_Вкл. прибор", () => _facade.SetSelectedDeviceState(_selectedObj, true));
        BindButton("Btn_Выкл. прибор", () => _facade.SetSelectedDeviceState(_selectedObj, false));

        BindButton("Btn_Spawn_Dosimeter", () => _facade.SpawnSandboxItem("dosimeter"));
        BindButton("Btn_Spawn_Concrete", () => _facade.SpawnSandboxItem("concrete"));
        BindButton("Btn_Spawn_Lead", () => _facade.SpawnSandboxItem("lead"));
        BindButton("Btn_Spawn_Mirror", () => _facade.SpawnSandboxItem("mirror"));
        BindButton("Btn_Spawn_Magnet", () => _facade.SpawnSandboxItem("magnet"));
        BindButton("Btn_Spawn_Moderator", () => _facade.SpawnSandboxItem("moderator"));
        BindButton("Btn_Spawn_Rod", () => _facade.SpawnSandboxItem("rod"));
        BindButton("Btn_Spawn_Box", () => _facade.SpawnSandboxItem("box"));
        BindButton("Btn_Spawn_Emitter", () => _facade.SpawnSandboxItem("emitter"));
        BindButton("Btn_Sandbox_Clear", () => _facade.ClearAllSpawned());
    }

    private void BindButton(string buttonName, UnityEngine.Events.UnityAction action)
    {
        Transform found = FindChildRecursive(transform, buttonName);
        if (found != null)
        {
            Button btn = found.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(action);
            }
        }
    }

    private void AddSectionTitle(Transform parent, string title, ref float y)
    {
        GameObject go = new GameObject("Sec_" + title);
        go.transform.SetParent(parent, false);
        Text txt = go.AddComponent<Text>();
        txt.font = _uiFont;
        txt.fontSize = 11;
        txt.fontStyle = FontStyle.Bold;
        txt.color = new Color(0.55f, 0.85f, 1f);
        txt.text = title;
        txt.raycastTarget = false;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(12, y);
        rt.sizeDelta = new Vector2(-24, 16);
        y -= 18f;
    }

    private (Text, Slider) AddSliderRow(Transform parent, string labelText, float min, float max, float initial, ref float y, UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject row = new GameObject("Row_" + labelText);
        row.transform.SetParent(parent, false);
        RectTransform rrt = row.AddComponent<RectTransform>();
        rrt.anchorMin = new Vector2(0, 1); rrt.anchorMax = new Vector2(1, 1);
        rrt.pivot = new Vector2(0.5f, 1);
        rrt.anchoredPosition = new Vector2(0, y);
        rrt.sizeDelta = new Vector2(0, 30);

        GameObject lblGo = new GameObject("Label");
        lblGo.transform.SetParent(row.transform, false);
        Text lbl = lblGo.AddComponent<Text>();
        lbl.font = _uiFont;
        lbl.fontSize = 11;
        lbl.color = Color.white;
        lbl.text = labelText;
        lbl.raycastTarget = false;
        RectTransform lrt = lblGo.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1);
        lrt.pivot = new Vector2(0, 1);
        lrt.anchoredPosition = new Vector2(12, 0);
        lrt.sizeDelta = new Vector2(-24, 14);

        GameObject slGo = new GameObject("Slider");
        slGo.transform.SetParent(row.transform, false);
        RectTransform slRt = slGo.AddComponent<RectTransform>();
        slRt.anchorMin = new Vector2(0, 1); slRt.anchorMax = new Vector2(1, 1);
        slRt.pivot = new Vector2(0.5f, 1);
        slRt.anchoredPosition = new Vector2(0, -15);
        slRt.sizeDelta = new Vector2(-24, 13);

        Image bg = slGo.AddComponent<Image>();
        bg.color = new Color(0.18f, 0.24f, 0.32f, 1f);

        GameObject fillArea = new GameObject("Fill Area");
        fillArea.transform.SetParent(slGo.transform, false);
        RectTransform faRt = fillArea.AddComponent<RectTransform>();
        faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
        faRt.sizeDelta = Vector2.zero;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(fillArea.transform, false);
        Image fillImg = fill.AddComponent<Image>();
        fillImg.color = new Color(0.35f, 0.72f, 1f, 1f);
        RectTransform fillRt = fill.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.sizeDelta = Vector2.zero;

        GameObject handleArea = new GameObject("Handle Slide Area");
        handleArea.transform.SetParent(slGo.transform, false);
        RectTransform haRt = handleArea.AddComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one;
        haRt.sizeDelta = new Vector2(-10, 0);

        GameObject handle = new GameObject("Handle");
        handle.transform.SetParent(handleArea.transform, false);
        Image handleImg = handle.AddComponent<Image>();
        handleImg.color = Color.white;
        RectTransform hRt = handle.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0.5f, 0.5f);
        hRt.anchorMax = new Vector2(0.5f, 0.5f);
        hRt.sizeDelta = new Vector2(8, 2);

        Slider slider = slGo.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = hRt;
        slider.targetGraphic = handleImg;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = Mathf.Clamp(initial, min, max);
        slider.onValueChanged.AddListener(onChanged);

        y -= 32f;
        return (lbl, slider);
    }

    private void CreatePanelSpawnButton(Transform parent, string objName, string label, float posY, Color bgColor)
    {
        GameObject btnGo = new GameObject(objName);
        btnGo.transform.SetParent(parent, false);
        Image img = btnGo.AddComponent<Image>();
        img.color = bgColor;
        btnGo.AddComponent<Button>();

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1); rt.anchorMax = new Vector2(0.5f, 1);
        rt.pivot = new Vector2(0.5f, 1); rt.anchoredPosition = new Vector2(0, posY);
        rt.sizeDelta = new Vector2(200, 32);

        CreateLabel(btnGo.transform, "Label", label, 12, TextAnchor.MiddleCenter, Color.white);
    }

    private void CreateSmallButton(Transform parent, string objName, string label, Vector2 pos, float width, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGo = new GameObject(objName);
        btnGo.transform.SetParent(parent, false);
        Image img = btnGo.AddComponent<Image>();
        img.color = bgColor;
        Button btn = btnGo.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 24);

        CreateLabel(btnGo.transform, "Label", label, 11, TextAnchor.MiddleCenter, Color.white);
    }

    private void CreateLabel(Transform parent, string name, string text, int size, TextAnchor align, Color color)
    {
        GameObject txtGo = new GameObject(name);
        txtGo.transform.SetParent(parent, false);
        Text txt = txtGo.AddComponent<Text>();
        txt.font = _uiFont;
        txt.fontSize = size;
        txt.color = color;
        txt.alignment = align;
        txt.text = text;
        txt.raycastTarget = false;

        RectTransform trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.anchoredPosition = Vector2.zero; trt.sizeDelta = Vector2.zero;
    }

    private static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform res = FindChildRecursive(parent.GetChild(i), name);
            if (res != null) return res;
        }
        return null;
    }
}
