// Assets/Editor/ProjectAutoBuilder.cs
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class ProjectAutoBuilder : EditorWindow
{
    [MenuItem("NTO VR/Собрать проект vr zadacha")]
    public static void BuildFullScene()
    {
        // 1. Создаем слой Interactable
        EnsureLayer("Interactable");
        int interactableLayer = LayerMask.NameToLayer("Interactable");

        // 2. Создаем материалы (с GPU Instancing для частиц)
        AssetDatabase.CreateFolder("Assets", "Materials");
        AssetDatabase.CreateFolder("Assets", "Prefabs");

        var particleMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        particleMat.color = new Color(0.1f, 0.95f, 1f);
        particleMat.enableInstancing = true;
        AssetDatabase.CreateAsset(particleMat, "Assets/Materials/ParticleInstanced.mat");

        var outlineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        outlineMat.color = Color.yellow;
        AssetDatabase.CreateAsset(outlineMat, "Assets/Materials/OutlineMat.mat");

        // 3. Настраиваем камеру и свет
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 12f, -12f);
            cam.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var manip = cam.gameObject.GetComponent<ObjectManipulator>() ?? cam.gameObject.AddComponent<ObjectManipulator>();
            manip.interactableMask = 1 << interactableLayer;
            manip.outlineMaterial = outlineMat;
        }

        // 4. Ставим платформу Lab_Platform.fbx
        var platformFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Lab_Platform.fbx");
        if (platformFbx != null)
        {
            var plat = (GameObject)PrefabUtility.InstantiatePrefab(platformFbx);
            plat.transform.position = Vector3.zero;
        }

        // 5. Создаем ядро симуляции
        var coreGo = new GameObject("SimulationSystem");
        var core = coreGo.AddComponent<SimulationCore>();
        var particleFbx = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Particle_Mesh.fbx");
        core.particleMesh = particleFbx;
        core.particleMaterial = particleMat;

        var presetMgr = coreGo.AddComponent<ScenePresetManager>();
        presetMgr.emitterPrefab = CreatePrefab("Radiation_Emitter", interactableLayer, typeof(RadiationEmitter));
        presetMgr.concretePrefab = CreatePrefab("Concrete_Block", interactableLayer, typeof(BarrierObject));
        presetMgr.leadMagnetPrefab = CreatePrefab("Lead_Shield", interactableLayer, typeof(MagnetField));
        presetMgr.mirrorPrefab = CreatePrefab("Reflection_Mirrorf", interactableLayer, typeof(MirrorObject));
        presetMgr.boxPrefab = CreatePrefab("Containment_Box", interactableLayer, typeof(BarrierObject));
        presetMgr.moderatorPrefab = CreatePrefab("Gas_Moderator", interactableLayer, typeof(ModeratorZone));
        presetMgr.rodPrefab = CreatePrefab("Graphite_Rod", interactableLayer, typeof(SecondaryEmitterRod));
        presetMgr.dosimeterPrefab = CreatePrefab("Dosimeter_Sensor", interactableLayer, typeof(DosimeterSphere));

        // 6. Генерируем базовый Canvas UI
        BuildDebugUI(presetMgr);

        AssetDatabase.SaveAssets();
        Debug.Log("Сцена vr zadacha успешно собрана! Нажмите Play для запуска.");
    }

    private static GameObject CreatePrefab(string fbxName, int layer, System.Type componentType)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{fbxName}.fbx");
        if (fbx == null)
        {
            Debug.LogWarning($"Не найден файл Assets/Models/{fbxName}.fbx");
            return null;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        instance.layer = layer;
        if (instance.GetComponent<Collider>() == null)
        {
            var col = instance.AddComponent<BoxCollider>();
            if (componentType == typeof(ModeratorZone)) col.isTrigger = true;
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

    private static void BuildDebugUI(ScenePresetManager mgr)
    {
        var canvasGo = new GameObject("DebugUI_Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        // Панель статистики слева сверху
        var statsGo = new GameObject("StatsText");
        statsGo.transform.SetParent(canvasGo.transform, false);
        var statsText = statsGo.AddComponent<Text>();
        statsText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        statsText.fontSize = 18;
        statsText.color = Color.white;
        var rt = statsGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(15, -15);
        rt.sizeDelta = new Vector2(400, 80);
        mgr.fpsStatsText = statsText;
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

