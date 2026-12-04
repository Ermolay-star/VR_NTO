using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class ProjectAutoBuilder : EditorWindow
{
    [MenuItem("NTO VR/Собрать проект vr zadacha")]
    public static void BuildFullScene()
    {
        DestroyExisting("Lab_Platform(Clone)");
        DestroyExisting("Lab_Platform");
        DestroyExisting("SimulationSystem");
        DestroyExisting("DebugUI_Canvas");
        DestroyExisting("EventSystem");
        DestroyExisting("UltraNeon_PostProcess");

        EnsureLayer("Interactable");
        int interactableLayer = LayerMask.NameToLayer("Interactable");

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");

        var particleMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        particleMat.color = new Color(0.75f, 0.15f, 1.0f);
        particleMat.EnableKeyword("_EMISSION");
        particleMat.SetColor("_EmissionColor", new Color(0.75f, 0.15f, 1.0f) * 3.8f);
        particleMat.enableInstancing = true;
        AssetDatabase.CreateAsset(particleMat, "Assets/Materials/ParticleInstanced.mat");

        var outlineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        outlineMat.color = new Color(1f, 0.42f, 0f);
        AssetDatabase.CreateAsset(outlineMat, "Assets/Materials/OutlineMat.mat");

        SetupNeonBloom();

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 11f, -11f);
            cam.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            ObjectManipulator manip = cam.gameObject.GetComponent(typeof(ObjectManipulator)) as ObjectManipulator;
            if (manip == null) manip = cam.gameObject.AddComponent(typeof(ObjectManipulator)) as ObjectManipulator;
            manip.interactableMask = 1 << interactableLayer;
            manip.outlineMaterial = outlineMat;

            UniversalAdditionalCameraData camData = cam.GetComponent(typeof(UniversalAdditionalCameraData)) as UniversalAdditionalCameraData;
            if (camData != null) camData.renderPostProcessing = true;
        }

        GameObject platformFbx = AssetDatabase.LoadAssetAtPath("Assets/Models/Lab_Platform.fbx", typeof(GameObject)) as GameObject;
        if (platformFbx != null)
        {
            GameObject plat = (GameObject)PrefabUtility.InstantiatePrefab(platformFbx);
            plat.name = "Lab_Platform";
            plat.transform.position = Vector3.zero;
        }

        GameObject coreGo = new GameObject("SimulationSystem");
        SimulationCore core = coreGo.AddComponent(typeof(SimulationCore)) as SimulationCore;
        core.particleMesh = AssetDatabase.LoadAssetAtPath("Assets/Models/Particle_Mesh.fbx", typeof(Mesh)) as Mesh;
        core.particleMaterial = particleMat;

        coreGo.AddComponent(typeof(RadiationRayVisualizer));

        ScenePresetManager presetMgr = coreGo.AddComponent(typeof(ScenePresetManager)) as ScenePresetManager;
        presetMgr.emitterPrefab = CreatePrefab("Radiation_Emitter", interactableLayer, typeof(RadiationEmitter));
        presetMgr.concretePrefab = CreatePrefab("Concrete_Block", interactableLayer, typeof(BarrierObject));

        GameObject leadShieldPrefab = CreatePrefab("Lead_Shield", interactableLayer, typeof(BarrierObject));
        GameObject electromagnetPrefab = CreatePrefab("Electromagnet", interactableLayer, typeof(MagnetField));
        presetMgr.leadShieldPrefab = leadShieldPrefab;
        presetMgr.leadMagnetPrefab = electromagnetPrefab != null ? electromagnetPrefab : leadShieldPrefab;

        GameObject mirrorPrefab = CreatePrefab("Reflection_Mirrorf", interactableLayer, typeof(MirrorObject));
        if (mirrorPrefab == null) mirrorPrefab = CreatePrefab("Reflection_Mirror", interactableLayer, typeof(MirrorObject));
        presetMgr.mirrorPrefab = mirrorPrefab;

        presetMgr.boxPrefab = CreatePrefab("Containment_Box", interactableLayer, typeof(BarrierObject));
        presetMgr.moderatorPrefab = CreatePrefab("Gas_Moderator", interactableLayer, typeof(ModeratorZone));
        presetMgr.rodPrefab = CreatePrefab("Graphite_Rod", interactableLayer, typeof(SecondaryEmitterRod));

        GameObject dosStandPrefab = CreatePrefab("Dosimeter_Stand", interactableLayer, typeof(DosimeterSphere));
        if (dosStandPrefab == null) dosStandPrefab = CreatePrefab("Dosimeter_Sensor", interactableLayer, typeof(DosimeterSphere));
        presetMgr.dosimeterPrefab = dosStandPrefab;

        BuildFullDebugUI(presetMgr);

        AssetDatabase.SaveAssets();
        Debug.Log("Сборка с отражением зеркала и кнопками Вкл/Выкл приборов завершена!");
    }

    private static void SetupNeonBloom()
    {
        GameObject volGo = new GameObject("UltraNeon_PostProcess");
        Volume vol = volGo.AddComponent(typeof(Volume)) as Volume;
        vol.isGlobal = true;

        VolumeProfile profile = ScriptableObject.CreateInstance(typeof(VolumeProfile)) as VolumeProfile;
        Bloom bloom = profile.Add(typeof(Bloom), true) as Bloom;
        if (bloom != null)
        {
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.85f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;
        }

        AssetDatabase.CreateAsset(profile, "Assets/Materials/NeonBloomProfile.asset");
        vol.profile = profile;
    }

    private static GameObject CreatePrefab(string fbxName, int layer, System.Type componentType)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath($"Assets/Models/{fbxName}.fbx", typeof(GameObject)) as GameObject;
        if (fbx == null) return null;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        SetLayerRecursively(instance, layer);

        Component[] rends = instance.GetComponentsInChildren(typeof(Renderer));
        if (rends.Length > 0)
        {
            Renderer first = rends[0] as Renderer;
            Bounds totalBounds = first.bounds;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i] as Renderer;
                if (r != null) totalBounds.Encapsulate(r.bounds);
            }

            Vector3 c = instance.transform.InverseTransformPoint(totalBounds.center);
            Vector3 s = new Vector3(
                totalBounds.size.x / Mathf.Max(0.001f, instance.transform.lossyScale.x),
                totalBounds.size.y / Mathf.Max(0.001f, instance.transform.lossyScale.y),
                totalBounds.size.z / Mathf.Max(0.001f, instance.transform.lossyScale.z)
            );

            if (fbxName == "Containment_Box")
            {
                float t = 0.12f;
                AddWallCollider(instance, c + new Vector3(0, -s.y * 0.45f, 0), new Vector3(s.x, s.y * t, s.z));
                AddWallCollider(instance, c + new Vector3(0, s.y * 0.45f, 0), new Vector3(s.x, s.y * t, s.z));
                AddWallCollider(instance, c + new Vector3(-s.x * 0.45f, 0, 0), new Vector3(s.x * t, s.y, s.z));
                AddWallCollider(instance, c + new Vector3(s.x * 0.45f, 0, 0), new Vector3(s.x * t, s.y, s.z));
                AddWallCollider(instance, c + new Vector3(0, 0, -s.z * 0.45f), new Vector3(s.x, s.y, s.z * t));
            }
            else
            {
                BoxCollider box = instance.AddComponent(typeof(BoxCollider)) as BoxCollider;
                box.center = c;
                box.size = s;
                if (componentType == typeof(ModeratorZone)) box.isTrigger = true;
            }
        }

        Component comp = instance.AddComponent(componentType);

        if (comp is BarrierObject barrier)
        {
            if (fbxName == "Lead_Shield" || fbxName == "Containment_Box")
                barrier.type = BarrierObject.BarrierType.SolidOpaque;
        }

        if (comp is DosimeterSphere dos)
        {
            dos.doseGradient = new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(new Color(0f, 0.9f, 1f), 0f),
                    new GradientColorKey(Color.green, 0.35f),
                    new GradientColorKey(Color.yellow, 0.7f),
                    new GradientColorKey(Color.red, 1f)
                }
            };
        }

        string path = $"Assets/Prefabs/{fbxName}_Prefab.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
        DestroyImmediate(instance);
        return prefab;
    }

    private static void AddWallCollider(GameObject target, Vector3 center, Vector3 size)
    {
        BoxCollider box = target.AddComponent(typeof(BoxCollider)) as BoxCollider;
        box.center = center;
        box.size = size;
    }

    private static void BuildFullDebugUI(ScenePresetManager mgr)
    {
        GameObject es = new GameObject("EventSystem");
        es.AddComponent(typeof(EventSystem));
        es.AddComponent(typeof(InputSystemUIInputModule));

        GameObject canvasGo = new GameObject("DebugUI_Canvas");
        Canvas canvas = canvasGo.AddComponent(typeof(Canvas)) as Canvas;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent(typeof(CanvasScaler));
        canvasGo.AddComponent(typeof(GraphicRaycaster));
        canvasGo.AddComponent(typeof(ExperimentHintsUI));
        mgr.fpsStatsText = CreateText(canvasGo.transform, "StatsText", new Vector2(15, -15), new Vector2(380, 60), "FPS: --");
        mgr.selectedTitleText = CreateText(canvasGo.transform, "SelectedText", new Vector2(15, -80), new Vector2(380, 35), "Кликните по объекту для выбора");
        CreateButton(canvasGo.transform, "Сцена 1: Бетон", new Vector2(15, -125), 160, () => mgr.LoadPreset(0));
        CreateButton(canvasGo.transform, "Сцена 2: Зеркало+Магниты", new Vector2(185, -125), 170, () => mgr.LoadPreset(1));
        CreateButton(canvasGo.transform, "Сцена 3: Стержень", new Vector2(365, -125), 160, () => mgr.LoadPreset(2));
        CreateButton(canvasGo.transform, "Режим: Луч", new Vector2(15, -170), 160, () => { });
        CreateButton(canvasGo.transform, "Режим: Конус", new Vector2(185, -170), 170, () => { });
        CreateButton(canvasGo.transform, "Режим: Всенапр.", new Vector2(365, -170), 160, () => { });
        CreateButton(canvasGo.transform, "Пауза / Пуск", new Vector2(15, -215), 160, () => mgr.TogglePause());
        CreateButton(canvasGo.transform, "Рестарт", new Vector2(185, -215), 170, () => mgr.RestartCurrent());
        // Новые кнопки включения и отключения выбранного прибора
        CreateButton(canvasGo.transform, "Вкл. прибор", new Vector2(15, -260), 160, () => { });
        CreateButton(canvasGo.transform, "Выкл. прибор", new Vector2(185, -260), 170, () => { });
    }
    private static Text CreateText(Transform parent, string name, Vector2 pos, Vector2 size, string content)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text txt = go.AddComponent(typeof(Text)) as Text;
        txt.font = Resources.GetBuiltinResource(typeof(Font), "LegacyRuntime.ttf") as Font;
        txt.fontSize = 16;
        txt.color = Color.white;
        txt.text = content;
        RectTransform rt = go.GetComponent(typeof(RectTransform)) as RectTransform;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return txt;
    }
    private static void CreateButton(Transform parent, string label, Vector2 pos, float width, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGo = new GameObject("Btn_" + label);
        btnGo.transform.SetParent(parent, false);
        Image img = btnGo.AddComponent(typeof(Image)) as Image;
        img.color = new Color(0.15f, 0.25f, 0.35f, 0.9f);
        Button btn = btnGo.AddComponent(typeof(Button)) as Button;
        btn.onClick.AddListener(onClick);
        RectTransform rt = btnGo.GetComponent(typeof(RectTransform)) as RectTransform;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 35);
        Text txt = CreateText(btnGo.transform, "Label", Vector2.zero, new Vector2(width, 35), label);
        txt.alignment = TextAnchor.MiddleCenter;
        txt.fontSize = 13;
        RectTransform trt = txt.GetComponent(typeof(RectTransform)) as RectTransform;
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
        GameObject go = GameObject.Find(name);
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