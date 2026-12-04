using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class ProjectAutoBuilder : EditorWindow
{
    [MenuItem("NTO VR/Собрать проект vr zadacha")]
    public static void BuildFullScene()
    {
        // Удаляем старую сборку, если запускаем повторно
        DestroyExisting("Lab_Platform(Clone)");
        DestroyExisting("Lab_Platform");
        DestroyExisting("SimulationSystem");
        DestroyExisting("DebugUI_Canvas");
        DestroyExisting("EventSystem");

        EnsureLayer("Interactable");
        int interactableLayer = LayerMask.NameToLayer("Interactable");

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");

        // Материал частиц с GPU Instancing и ярким голубым свечением
        var particleMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        particleMat.color = new Color(0.1f, 0.95f, 1f);
        particleMat.EnableKeyword("_EMISSION");
        particleMat.SetColor("_EmissionColor", new Color(0.1f, 0.9f, 1f) * 2.5f);
        particleMat.enableInstancing = true;
        AssetDatabase.CreateAsset(particleMat, "Assets/Materials/ParticleInstanced.mat");

        // Материал обводки при выделении объекта
        var outlineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        outlineMat.color = Color.yellow;
        AssetDatabase.CreateAsset(outlineMat, "Assets/Materials/OutlineMat.mat");

        // Настройка статичной камеры
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 11f, -11f);
            cam.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var manip = cam.gameObject.GetComponent<ObjectManipulator>() ?? cam.gameObject.AddComponent<ObjectManipulator>();
            manip.interactableMask = 1 << interactableLayer;
            manip.outlineMaterial = outlineMat;
        }

        // Установка платформы
        var platformFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Lab_Platform.fbx");
        if (platformFbx != null)
        {
            var plat = (GameObject)PrefabUtility.InstantiatePrefab(platformFbx);
            plat.name = "Lab_Platform";
            plat.transform.position = Vector3.zero;
        }

        // Ядро симуляции + визуализатор линий излучения
        var coreGo = new GameObject("SimulationSystem");
        var core = coreGo.AddComponent<SimulationCore>();
        core.particleMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Particle_Mesh.fbx");
        core.particleMaterial = particleMat;

        coreGo.AddComponent<RadiationRayVisualizer>();

        var presetMgr = coreGo.AddComponent<ScenePresetManager>();
        presetMgr.emitterPrefab = CreatePrefab("Radiation_Emitter", interactableLayer, typeof(RadiationEmitter));
        presetMgr.concretePrefab = CreatePrefab("Concrete_Block", interactableLayer, typeof(BarrierObject));
        presetMgr.leadMagnetPrefab = CreatePrefab("Lead_Shield", interactableLayer, typeof(MagnetField));
        presetMgr.mirrorPrefab = CreatePrefab("Reflection_Mirrorf", interactableLayer, typeof(MirrorObject));
        presetMgr.boxPrefab = CreatePrefab("Containment_Box", interactableLayer, typeof(BarrierObject));
        presetMgr.moderatorPrefab = CreatePrefab("Gas_Moderator", interactableLayer, typeof(ModeratorZone));
        presetMgr.rodPrefab = CreatePrefab("Graphite_Rod", interactableLayer, typeof(SecondaryEmitterRod));
        presetMgr.dosimeterPrefab = CreatePrefab("Dosimeter_Sensor", interactableLayer, typeof(DosimeterSphere));

        // Полный UI с кнопками 3 сцен, паузой, рестартом и подсказками
        BuildFullDebugUI(presetMgr);

        AssetDatabase.SaveAssets();
        Debug.Log("Сборка vr zadacha завершена! Нажмите Ctrl+S для сохранения сцены и Play для запуска.");
    }

    private static GameObject CreatePrefab(string fbxName, int layer, System.Type componentType)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{fbxName}.fbx");
        if (fbx == null) return null;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        SetLayerRecursively(instance, layer);

        // Вычисляем общие границы модели и ставим надежный BoxCollider на корень
        var rends = instance.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            Bounds totalBounds = rends[0].bounds;
            foreach (var r in rends) totalBounds.Encapsulate(r.bounds);

            var box = instance.AddComponent<BoxCollider>();
            box.center = instance.transform.InverseTransformPoint(totalBounds.center);
            box.size = new Vector3(
                totalBounds.size.x / Mathf.Max(0.001f, instance.transform.lossyScale.x),
                totalBounds.size.y / Mathf.Max(0.001f, instance.transform.lossyScale.y),
                totalBounds.size.z / Mathf.Max(0.001f, instance.transform.lossyScale.z)
            );
            if (componentType == typeof(ModeratorZone)) box.isTrigger = true;
        }

        var comp = instance.AddComponent(componentType);
        if (comp is DosimeterSphere dos)
        {
            dos.doseGradient = new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(Color.cyan, 0f),
                    new GradientColorKey(Color.green, 0.35f),
                    new GradientColorKey(Color.yellow, 0.7f),
                    new GradientColorKey(Color.red, 1f)
                }
            };
        }

        string path = $"Assets/Prefabs/{fbxName}_Prefab.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
        DestroyImmediate(instance);
        return prefab;
    }

    private static void BuildFullDebugUI(ScenePresetManager mgr)
    {
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        var canvasGo = new GameObject("DebugUI_Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.AddComponent<ExperimentHintsUI>();

        mgr.fpsStatsText = CreateText(canvasGo.transform, "StatsText", new Vector2(15, -15), new Vector2(380, 60), "FPS: --");
        mgr.selectedTitleText = CreateText(canvasGo.transform, "SelectedText", new Vector2(15, -80), new Vector2(380, 35), "Кликните по объекту для выбора");

        CreateButton(canvasGo.transform, "Сцена 1: Бетон", new Vector2(15, -130), () => mgr.LoadPreset(0));
        CreateButton(canvasGo.transform, "Сцена 2: Зеркало+Магниты", new Vector2(185, -130), () => mgr.LoadPreset(1));
        CreateButton(canvasGo.transform, "Сцена 3: Стержень", new Vector2(355, -130), () => mgr.LoadPreset(2));

        CreateButton(canvasGo.transform, "Пауза / Пуск", new Vector2(15, -175), () => mgr.TogglePause());
        CreateButton(canvasGo.transform, "Рестарт", new Vector2(185, -175), () => mgr.RestartCurrent());
    }

    private static Text CreateText(Transform parent, string name, Vector2 pos, Vector2 size, string content)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 16;
        txt.color = Color.white;
        txt.text = content;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return txt;
    }

    private static void CreateButton(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var btnGo = new GameObject("Btn_" + label);
        btnGo.transform.SetParent(parent, false);
        var img = btnGo.AddComponent<Image>();
        img.color = new Color(0.15f, 0.25f, 0.35f, 0.9f);
        var btn = btnGo.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        var rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(160, 35);

        var txt = CreateText(btnGo.transform, "Label", Vector2.zero, new Vector2(160, 35), label);
        txt.alignment = TextAnchor.MiddleCenter;
        txt.fontSize = 13;
        var trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.anchoredPosition = Vector2.zero; trt.sizeDelta = Vector2.zero;
    }

    private static void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform) SetLayerRecursively(child.gameObject, layer);
    }

    private static void DestroyExisting(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) DestroyImmediate(go);
    }

    private static void EnsureLayer(string layerName)
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            SerializedProperty sp = layers.GetArrayElementAtIndex(i);
            if (sp.stringValue == layerName) return;
            if (string.IsNullOrEmpty(sp.stringValue))
            {
                sp.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return;
            }
        }
    }
}
