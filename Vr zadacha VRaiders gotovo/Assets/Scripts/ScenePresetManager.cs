using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class ScenePresetManager : MonoBehaviour
{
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

    [Header("Ссылки на UI")]
    public Text fpsStatsText;
    public Text selectedTitleText;
    public Slider param1Slider;
    public Slider param2Slider;
    public Dropdown sceneDropdown;
    public Dropdown emitterModeDropdown;

    [Header("Поправка поворота из Blender (-90, 0 или 90 по X)")]
    public float blenderFixAngleX = -90f;
    public float dosimeterFixAngleX = 0f;

    private GameObject[] _spawnedObjects = new GameObject[256];
    private int _spawnedCount = 0;
    private GameObject _currentSelectedObj;
    private GameObject _sandboxPanel;
    private int _sandboxSpawnCounter = 0;

    private Bounds _platformBounds;
    private float _unitScale = 1f;
    private float _fpsTimer;
    private int _frameCount;

    private void Start()
    {
        EnsureEventSystem();
        EnsureRuntimeUI();
        BindUIButtons();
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

    private void EnsureEventSystem()
    {
        EventSystem es = FindFirstObjectByType(typeof(EventSystem)) as EventSystem;
        if (es == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            es = esGo.AddComponent(typeof(EventSystem)) as EventSystem;
        }

        InputSystemUIInputModule uiMod = es.GetComponent(typeof(InputSystemUIInputModule)) as InputSystemUIInputModule;
        if (uiMod == null)
            uiMod = es.gameObject.AddComponent(typeof(InputSystemUIInputModule)) as InputSystemUIInputModule;

        if (uiMod.actionsAsset == null)
            uiMod.AssignDefaultActions();

        GameObject canvasObj = GameObject.Find("DebugUI_Canvas");
        if (canvasObj != null && canvasObj.GetComponent(typeof(GraphicRaycaster)) == null)
            canvasObj.AddComponent(typeof(GraphicRaycaster));
    }

    private void EnsureRuntimeUI()
    {
        GameObject canvasObj = GameObject.Find("DebugUI_Canvas");
        if (canvasObj == null) return;

        if (GameObject.Find("Btn_Свободный режим") == null)
            CreateRuntimeButton(canvasObj.transform, "Btn_Свободный режим", "Свободный режим", new Vector2(535, -125), 165, new Color(0.35f, 0.18f, 0.52f, 0.95f));

        if (GameObject.Find("Btn_Вкл. прибор") == null)
            CreateRuntimeButton(canvasObj.transform, "Btn_Вкл. прибор", "Вкл. прибор", new Vector2(15, -260), 160, new Color(0.12f, 0.42f, 0.25f, 0.95f));

        if (GameObject.Find("Btn_Выкл. прибор") == null)
            CreateRuntimeButton(canvasObj.transform, "Btn_Выкл. прибор", "Выкл. прибор", new Vector2(185, -260), 170, new Color(0.48f, 0.16f, 0.16f, 0.95f));

        _sandboxPanel = GameObject.Find("SandboxSpawnPanel");
        if (_sandboxPanel == null)
            BuildSandboxPalettePanel(canvasObj.transform);
    }

    private void BuildSandboxPalettePanel(Transform canvasTransform)
    {
        _sandboxPanel = new GameObject("SandboxSpawnPanel");
        _sandboxPanel.transform.SetParent(canvasTransform, false);

        Image bg = _sandboxPanel.AddComponent(typeof(Image)) as Image;
        bg.color = new Color(0.08f, 0.11f, 0.16f, 0.92f);

        RectTransform rt = _sandboxPanel.GetComponent(typeof(RectTransform)) as RectTransform;
        rt.anchorMin = new Vector2(1, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(-15, -15);
        rt.sizeDelta = new Vector2(225, 460);

        GameObject titleGo = new GameObject("Title");
        titleGo.transform.SetParent(_sandboxPanel.transform, false);
        Text title = titleGo.AddComponent(typeof(Text)) as Text;
        title.font = Resources.GetBuiltinResource(typeof(Font), "LegacyRuntime.ttf") as Font;
        title.fontSize = 14;
        title.fontStyle = FontStyle.Bold;
        title.color = new Color(0.75f, 0.45f, 1f);
        title.alignment = TextAnchor.MiddleCenter;
        title.text = "КОНСТРУКТОР СЦЕНЫ";
        RectTransform trt = titleGo.GetComponent(typeof(RectTransform)) as RectTransform;
        trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1);
        trt.pivot = new Vector2(0.5f, 1); trt.anchoredPosition = new Vector2(0, -8);
        trt.sizeDelta = new Vector2(0, 28);

        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Dosimeter", "+ Дозиметр-стенд", -42, new Color(0.16f, 0.30f, 0.45f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Concrete", "+ Бетонный блок", -82, new Color(0.22f, 0.26f, 0.32f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Lead", "+ Глухой экран (Свинец)", -122, new Color(0.22f, 0.26f, 0.32f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Mirror", "+ Отражающее зеркало", -162, new Color(0.16f, 0.34f, 0.42f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Magnet", "+ Электромагнит", -202, new Color(0.32f, 0.20f, 0.45f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Moderator", "+ Камера замедлителя", -242, new Color(0.16f, 0.36f, 0.34f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Rod", "+ Графитовый стержень", -282, new Color(0.36f, 0.24f, 0.16f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Box", "+ Защитный бокс", -322, new Color(0.22f, 0.26f, 0.32f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Spawn_Emitter", "+ Излучатель", -362, new Color(0.28f, 0.16f, 0.48f, 0.95f));
        CreatePanelSpawnButton(_sandboxPanel.transform, "Btn_Sandbox_Clear", "Очистить всё", -410, new Color(0.55f, 0.15f, 0.15f, 0.95f));

        _sandboxPanel.SetActive(false);
    }

    private void CreatePanelSpawnButton(Transform parent, string objName, string label, float posY, Color bgColor)
    {
        GameObject btnGo = new GameObject(objName);
        btnGo.transform.SetParent(parent, false);
        Image img = btnGo.AddComponent(typeof(Image)) as Image;
        img.color = bgColor;
        btnGo.AddComponent(typeof(Button));

        RectTransform rt = btnGo.GetComponent(typeof(RectTransform)) as RectTransform;
        rt.anchorMin = new Vector2(0.5f, 1); rt.anchorMax = new Vector2(0.5f, 1);
        rt.pivot = new Vector2(0.5f, 1); rt.anchoredPosition = new Vector2(0, posY);
        rt.sizeDelta = new Vector2(200, 32);

        GameObject txtGo = new GameObject("Label");
        txtGo.transform.SetParent(btnGo.transform, false);
        Text txt = txtGo.AddComponent(typeof(Text)) as Text;
        txt.font = Resources.GetBuiltinResource(typeof(Font), "LegacyRuntime.ttf") as Font;
        txt.fontSize = 12;
        txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.text = label;
        txt.raycastTarget = false;

        RectTransform trt = txtGo.GetComponent(typeof(RectTransform)) as RectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.anchoredPosition = Vector2.zero; trt.sizeDelta = Vector2.zero;
    }

    private void CreateRuntimeButton(Transform parent, string objName, string label, Vector2 pos, float width, Color bgColor)
    {
        GameObject btnGo = new GameObject(objName);
        btnGo.transform.SetParent(parent, false);
        Image img = btnGo.AddComponent(typeof(Image)) as Image;
        img.color = bgColor;
        btnGo.AddComponent(typeof(Button));

        RectTransform rt = btnGo.GetComponent(typeof(RectTransform)) as RectTransform;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 35);

        GameObject txtGo = new GameObject("Label");
        txtGo.transform.SetParent(btnGo.transform, false);
        Text txt = txtGo.AddComponent(typeof(Text)) as Text;
        txt.font = Resources.GetBuiltinResource(typeof(Font), "LegacyRuntime.ttf") as Font;
        txt.fontSize = 13;
        txt.color = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.text = label;
        txt.raycastTarget = false;

        RectTransform trt = txtGo.GetComponent(typeof(RectTransform)) as RectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.anchoredPosition = Vector2.zero; trt.sizeDelta = Vector2.zero;
    }

    private void BindUIButtons()
    {
        BindButton("Btn_Сцена 1: Бетон", () => LoadPreset(0));
        BindButton("Btn_Сцена 2: Зеркало+Магниты", () => LoadPreset(1));
        BindButton("Btn_Сцена 3: Стержень", () => LoadPreset(2));
        BindButton("Btn_Свободный режим", () => LoadPreset(3));

        BindButton("Btn_Режим: Луч", () => SetEmitterBeamMode(RadiationEmitter.BeamMode.Beam));
        BindButton("Btn_Режим: Конус", () => SetEmitterBeamMode(RadiationEmitter.BeamMode.Cone));
        BindButton("Btn_Режим: Всенапр.", () => SetEmitterBeamMode(RadiationEmitter.BeamMode.Omnidirectional));

        BindButton("Btn_Пауза / Пуск", TogglePause);
        BindButton("Btn_Рестарт", RestartCurrent);

        BindButton("Btn_Вкл. прибор", () => SetSelectedDeviceState(true));
        BindButton("Btn_Выкл. прибор", () => SetSelectedDeviceState(false));
        BindButton("Btn_Spawn_Dosimeter", () => SpawnSandboxItem(dosimeterPrefab, "Dosimeter"));
        BindButton("Btn_Spawn_Concrete", () => SpawnSandboxItem(concretePrefab, "Concrete_Block"));
        BindButton("Btn_Spawn_Lead", () => SpawnSandboxItem(leadShieldPrefab, "Lead_Shield"));
        BindButton("Btn_Spawn_Mirror", () => SpawnSandboxItem(mirrorPrefab, "Reflection_Mirror"));
        BindButton("Btn_Spawn_Magnet", () => SpawnSandboxItem(leadMagnetPrefab, "Electromagnet"));
        BindButton("Btn_Spawn_Moderator", () => SpawnSandboxItem(moderatorPrefab, "Gas_Moderator"));
        BindButton("Btn_Spawn_Rod", () => SpawnSandboxItem(rodPrefab, "Graphite_Rod"));
        BindButton("Btn_Spawn_Box", () => SpawnSandboxItem(boxPrefab, "Containment_Box"));
        BindButton("Btn_Spawn_Emitter", () => SpawnSandboxItem(emitterPrefab, "Radiation_Emitter"));
        BindButton("Btn_Sandbox_Clear", ClearAllSpawned);
    }
    private void BindButton(string buttonName, UnityEngine.Events.UnityAction action)
    {
        GameObject canvasObj = GameObject.Find("DebugUI_Canvas");
        if (canvasObj == null) return;
        Transform found = FindChildRecursive(canvasObj.transform, buttonName);
        if (found != null)
        {
            Button btn = found.GetComponent(typeof(Button)) as Button;
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(action);
            }
        }
    }
    private Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform res = FindChildRecursive(parent.GetChild(i), name);
            if (res != null) return res;
        }
        return null;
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
            MagnetField mf = created.GetComponent(typeof(MagnetField)) as MagnetField;
            if (mf != null) mf.magneticFieldB = new Vector3(0f, 6.5f, 0f);
        }
        if (selectedTitleText != null && created != null)
            selectedTitleText.text = $"Добавлено: {created.name}";
    }
    public void ClearAllSpawned()
    {
        _currentSelectedObj = null;
        _sandboxSpawnCounter = 0;
        for (int i = 0; i < _spawnedCount; i++)
        {
            if (_spawnedObjects[i] != null)
                Destroy(_spawnedObjects[i]);
            _spawnedObjects[i] = null;
        }
        _spawnedCount = 0;
        SimulationCore.Instance?.ResetSimulation();
    }
    public void SetSelectedDeviceState(bool turnOn)
    {
        if (_currentSelectedObj == null)
        {
            if (selectedTitleText != null)
                selectedTitleText.text = "Сначала кликните по прибору!";
            return;
        }
        RadiationEmitter emitter = _currentSelectedObj.GetComponentInParent(typeof(RadiationEmitter)) as RadiationEmitter;
        if (emitter != null) emitter.enabled = turnOn;
        MagnetField magnet = _currentSelectedObj.GetComponentInParent(typeof(MagnetField)) as MagnetField;
        if (magnet != null)
        {
            magnet.enabled = turnOn;
            magnet.magneticFieldB = turnOn ? new Vector3(0, 7f, 0) : Vector3.zero;
        }
        MirrorObject mirror = _currentSelectedObj.GetComponentInParent(typeof(MirrorObject)) as MirrorObject;
        if (mirror != null) mirror.isDeviceEnabled = turnOn;
        ModeratorZone mod = _currentSelectedObj.GetComponentInParent(typeof(ModeratorZone)) as ModeratorZone;
        if (mod != null) mod.enabled = turnOn;
        SecondaryEmitterRod rod = _currentSelectedObj.GetComponentInParent(typeof(SecondaryEmitterRod)) as SecondaryEmitterRod;
        if (rod != null)
        {
            rod.enabled = turnOn;
            if (!turnOn) rod.ResetDose();
        }
        DosimeterSphere dos = _currentSelectedObj.GetComponentInParent(typeof(DosimeterSphere)) as DosimeterSphere;
        if (dos != null) dos.enabled = turnOn;
        if (selectedTitleText != null)
            selectedTitleText.text = $"{_currentSelectedObj.name}: {(turnOn ? "ВКЛЮЧЕН" : "ОТКЛЮЧЕН")}";
    }
    private void SetEmitterBeamMode(RadiationEmitter.BeamMode mode)
    {
        UnityEngine.Object[] emitters = FindObjectsByType(typeof(RadiationEmitter), FindObjectsSortMode.None);
        for (int i = 0; i < emitters.Length; i++)
        {
            RadiationEmitter emitter = emitters[i] as RadiationEmitter;
            if (emitter != null)
                emitter.SetBeamMode(mode);
        }
    }
    private void DetectPlatformBounds()
    {
        GameObject plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            Component[] renderers = plat.GetComponentsInChildren(typeof(Renderer));
            if (renderers.Length > 0)
            {
                Renderer first = renderers[0] as Renderer;
                _platformBounds = first.bounds;
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i] as Renderer;
                    if (r != null) _platformBounds.Encapsulate(r.bounds);
                }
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
        SetEmitterBeamMode((RadiationEmitter.BeamMode)modeIndex);
    }
    private void OnObjectSelected(GameObject obj)
    {
        _currentSelectedObj = obj;
        if (selectedTitleText != null)
            selectedTitleText.text = obj != null ? $"Выбрано: {obj.name}" : "Кликните по объекту";
    }
    public void LoadPreset(int index)
    {
        ClearAllSpawned();
        if (_sandboxPanel != null)
            _sandboxPanel.SetActive(index == 3);
        if (index == 0) BuildScene1_Concrete();
        else if (index == 1) BuildScene2_MirrorAndMagnets();
        else if (index == 2) BuildScene3_SecondaryEmission();
        else BuildFreeSandboxMode();
    }
    private void BuildFreeSandboxMode()
    {
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter_Main");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent(typeof(RadiationEmitter)) as RadiationEmitter;
            if (re != null) re.mode = RadiationEmitter.BeamMode.Beam;
        }
        if (selectedTitleText != null)
            selectedTitleText.text = "Свободный режим: добавляйте модели справа";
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
        Component[] rends = go.GetComponentsInChildren(typeof(Renderer));
        if (rends.Length > 0)
        {
            Renderer first = rends[0] as Renderer;
            Bounds b = first.bounds;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i] as Renderer;
                if (r != null) b.Encapsulate(r.bounds);
            }
            float lift = (_platformBounds.max.y + 0.02f) - b.min.y;
            go.transform.position += new Vector3(0f, lift, 0f);
        }
        if (_spawnedCount < _spawnedObjects.Length)
        {
            _spawnedObjects[_spawnedCount] = go;
            _spawnedCount++;
        }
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
            RadiationEmitter re = em.GetComponent(typeof(RadiationEmitter)) as RadiationEmitter;
            if (re != null) re.mode = RadiationEmitter.BeamMode.Cone;
        }
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, -3f), Vector3.zero, new Vector3(0.4f, 1f, 1f), "Concrete_Thin");
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, 0f), Vector3.zero, new Vector3(0.9f, 1f, 1f), "Concrete_Medium");
        SpawnOnPlatform(concretePrefab, new Vector3(-1.5f, 0f, 3f), Vector3.zero, new Vector3(1.6f, 1f, 1f), "Concrete_Thick");
        BuildDosimeterGrid(1.5f, 6.5f, -4.5f, 4.5f, 1.5f);
    }
    private void BuildScene2_MirrorAndMagnets()
    {
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5f, 0f, -4.5f), new Vector3(0, 180, 0), Vector3.one, "Emitter");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent(typeof(RadiationEmitter)) as RadiationEmitter;
            if (re != null) re.mode = RadiationEmitter.BeamMode.Beam;
        }
        SpawnOnPlatform(mirrorPrefab, new Vector3(-5f, 0f, 2.5f), new Vector3(0, 135, 0), Vector3.one, "Mirror_45");
        GameObject m1 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(-0.5f, 0f, 2.5f), Vector3.zero, Vector3.one, "Magnet_Active");
        if (m1 != null)
        {
            MagnetField mf = m1.GetComponent(typeof(MagnetField)) as MagnetField;
            if (mf != null) mf.magneticFieldB = new Vector3(0, 7f, 0);
        }
        GameObject m2 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(3.5f, 0f, 5.5f), Vector3.zero, Vector3.one, "Magnet_Off_1");
        if (m2 != null)
        {
            MagnetField mf = m2.GetComponent(typeof(MagnetField)) as MagnetField;
            if (mf != null)
            {
                mf.magneticFieldB = Vector3.zero;
                mf.enabled = false;
            }
        }
        GameObject m3 = SpawnOnPlatform(leadMagnetPrefab, new Vector3(5.8f, 0f, 5.5f), Vector3.zero, Vector3.one, "Magnet_Off_2");
        if (m3 != null)
        {
            MagnetField mf = m3.GetComponent(typeof(MagnetField)) as MagnetField;
            if (mf != null)
            {
                mf.magneticFieldB = Vector3.zero;
                mf.enabled = false;
            }
        }
        if (leadShieldPrefab != null)
            SpawnOnPlatform(leadShieldPrefab, new Vector3(-1f, 0f, -3.5f), Vector3.zero, Vector3.one, "Lead_Shield");
        SpawnOnPlatform(boxPrefab, new Vector3(4.5f, 0f, -2.5f), new Vector3(0, 35, 0), Vector3.one, "Containment_Box");
        SpawnOnPlatform(dosimeterPrefab, new Vector3(4.5f, 0f, -2.5f), Vector3.zero, Vector3.one * 0.8f, "Box_Dosimeter");
    }
    private void BuildScene3_SecondaryEmission()
    {
        GameObject em = SpawnOnPlatform(emitterPrefab, new Vector3(-5.5f, 0f, 0f), new Vector3(0, 90, 0), Vector3.one, "Emitter");
        if (em != null)
        {
            RadiationEmitter re = em.GetComponent(typeof(RadiationEmitter)) as RadiationEmitter;
            if (re != null) re.mode = RadiationEmitter.BeamMode.Beam;
        }
        SpawnOnPlatform(moderatorPrefab, new Vector3(-2f, 0f, 0f), Vector3.zero, Vector3.one, "Gas_Moderator");
        SpawnOnPlatform(rodPrefab, new Vector3(1.5f, 0f, 0f), Vector3.zero, Vector3.one, "Graphite_Rod");
        BuildDosimeterGrid(-1f, 5f, -4f, 4f, 2f);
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
        Component[] cols = ghost.GetComponentsInChildren(typeof(Collider));
        for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
        Component[] scripts = ghost.GetComponentsInChildren(typeof(MonoBehaviour));
        for (int i = 0; i < scripts.Length; i++) Destroy(scripts[i]);
        Component[] rends = ghost.GetComponentsInChildren(typeof(Renderer));
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer rend = rends[i] as Renderer;
            if (rend != null)
            {
                Material[] mats = new Material[rend.sharedMaterials.Length];
                for (int j = 0; j < mats.Length; j++) mats[j] = ghostMat;
                rend.materials = mats;
            }
        }
        if (rends.Length > 0)
        {
            Renderer first = rends[0] as Renderer;
            Bounds b = first.bounds;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i] as Renderer;
                if (r != null) b.Encapsulate(r.bounds);
            }
            float lift = (_platformBounds.max.y + 0.02f) - b.min.y;
            ghost.transform.position += new Vector3(0f, lift, 0f);
        }
        return ghost;
    }
}