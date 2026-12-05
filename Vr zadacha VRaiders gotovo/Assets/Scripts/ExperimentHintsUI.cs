using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ExperimentHintsUI : MonoBehaviour
{
    private Text _hintText;
    private int _currentTipIndex;
    private bool _hintsDisabled = true;
    private float _checkTimer;

    private Material _ghostGreenMat;
    private ScenePresetManager _presetManager;
    private readonly List<GhostTarget> _activeGhosts = new List<GhostTarget>(4);

    private class GhostTarget
    {
        public GameObject GhostObject;
        public string RequiredNameContains;
        public Vector3 TargetPos;
    }

    private struct ExperimentTip
    {
        public int SceneIndex; // 0 = Сцена 1, 1 = Сцена 2, 2 = Сцена 3
        public string TitleAndText;
        public (string prefabKey, string nameMatch, Vector3 normPos, Vector3 rot, Vector3 scale)[] Targets;
    }

    private ExperimentTip[] _tips;

    private void Start()
    {
        _presetManager = FindAnyObjectByType<ScenePresetManager>();
        CreateGhostMaterial();
        InitTips();
        BuildHintPanel();
        SetNoHintsMode();
    }

    private void OnDestroy()
    {
        ClearGhosts();
        if (_ghostGreenMat != null)
            Destroy(_ghostGreenMat);
    }

    private void CreateGhostMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");

        _ghostGreenMat = new Material(shader);
        Color ghostCol = new Color(0.1f, 1f, 0.3f, 0.35f);
        _ghostGreenMat.color = ghostCol;
        if (_ghostGreenMat.HasProperty("_BaseColor"))
            _ghostGreenMat.SetColor("_BaseColor", ghostCol);

        _ghostGreenMat.SetFloat("_Surface", 1f);
        _ghostGreenMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _ghostGreenMat.SetOverrideTag("RenderType", "Transparent");
        _ghostGreenMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _ghostGreenMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _ghostGreenMat.SetInt("_ZWrite", 0);
        _ghostGreenMat.renderQueue = 3000;
    }

    private void InitTips()
    {
        _tips = new[]
        {
            new ExperimentTip
            {
                SceneIndex = 0, // Сцена 1: Бетон
                TitleAndText = "<b>Эксперимент 1 (Сцена 1): Радиационная тень</b>\nПеретащите толстый бетонный блок на зеленый силуэт ближе к излучателю — тень на сетке дозиметров станет шире.",
                Targets = new[]
                {
                    ("concrete", "Concrete_Thick", new Vector3(-3.2f, 0f, 0f), Vector3.zero, new Vector3(1.6f, 1f, 1f))
                }
            },
            new ExperimentTip
            {
                SceneIndex = 1, // Сцена 2: Зеркало и магниты
                TitleAndText = "<b>Эксперимент 2 (Сцена 2): Магнитная ловушка</b>\nПеретащите свободный магнит из угла на зеленый силуэт у луча, чтобы дополнительно искривить поток.",
                Targets = new[]
                {
                    ("magnet", "Magnet_Off", new Vector3(1.2f, 0f, 1.5f), Vector3.zero, Vector3.one)
                }
            },
            new ExperimentTip
            {
                SceneIndex = 1, // Сцена 2: Зеркало и магниты
                TitleAndText = "<b>Эксперимент 3 (Сцена 2): Смещение отражения</b>\nПередвиньте зеркало на зеленый силуэт, чтобы изменить точку падения отраженного луча.",
                Targets = new[]
                {
                    ("mirror", "Mirror_45", new Vector3(-3.5f, 0f, 2f), new Vector3(0, 45, 0), Vector3.one)
                }
            },
            new ExperimentTip
            {
                SceneIndex = 2, // Сцена 3: Вторичная эмиссия
                TitleAndText = "<b>Эксперимент 4 (Сцена 3): Ускоренный нагрев стержня</b>\nСдвиньте газовый замедлитель в сторону на зеленое место — стержень быстрее накопит критическую дозу.",
                Targets = new[]
                {
                    ("moderator", "Gas_Moderator", new Vector3(-2f, 0f, 3.5f), Vector3.zero, Vector3.one)
                }
            }
        };
    }

    private void BuildHintPanel()
    {
        var panelGo = new GameObject("HintsPanel");
        panelGo.transform.SetParent(transform, false);

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.12f, 0.18f, 0.88f);

        // Размещаем в правом нижнем углу, чтобы не перекрывать SandboxSpawnPanel в правом верхнем углу
        var rt = panelGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1, 0);
        rt.anchorMax = new Vector2(1, 0);
        rt.pivot = new Vector2(1, 0);
        rt.anchoredPosition = new Vector2(-15, 15);
        rt.sizeDelta = new Vector2(360, 155);

        var textGo = new GameObject("HintText");
        textGo.transform.SetParent(panelGo.transform, false);
        _hintText = textGo.AddComponent<Text>();
        _hintText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _hintText.fontSize = 13;
        _hintText.color = new Color(0.9f, 0.95f, 1f);
        _hintText.supportRichText = true;

        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(12, 42);
        trt.offsetMax = new Vector2(-12, -10);

        CreateNavButton(panelGo.transform, "<- Назад", new Vector2(12, 8), 95, () =>
        {
            if (_hintsDisabled) ShowTip(0);
            else ShowTip((_currentTipIndex - 1 + _tips.Length) % _tips.Length);
        });

        CreateNavButton(panelGo.transform, "Без подсказок", new Vector2(115, 8), 130, SetNoHintsMode);

        CreateNavButton(panelGo.transform, "Вперед ->", new Vector2(253, 8), 95, () =>
        {
            if (_hintsDisabled) ShowTip(0);
            else ShowTip((_currentTipIndex + 1) % _tips.Length);
        });
    }

    private void CreateNavButton(Transform parent, string label, Vector2 anchoredPos, float width, UnityEngine.Events.UnityAction onClick)
    {
        var btnGo = new GameObject("Btn_" + label);
        btnGo.transform.SetParent(parent, false);
        var img = btnGo.AddComponent<Image>();
        img.color = new Color(0.2f, 0.45f, 0.65f, 1f);

        var btn = btnGo.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        var rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(width, 26);

        var txtGo = new GameObject("Label");
        txtGo.transform.SetParent(btnGo.transform, false);
        var txt = txtGo.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 12;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = Color.white;
        txt.text = label;
        txt.raycastTarget = false;

        var trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
    }

    public void SetNoHintsMode()
    {
        _hintsDisabled = true;
        ClearGhosts();
        if (_hintText != null)
            _hintText.text = "<b>Режим свободного эксперимента</b>\nПодсказки и зеленые метки скрыты.\nНажмите <b>«Вперед ->»</b>, чтобы открыть идеи опытов.";
    }

    public void ClearActiveHints()
    {
        ClearGhosts();
    }

    private void ShowTip(int index)
    {
        _hintsDisabled = false;
        _currentTipIndex = index;
        ClearGhosts();

        var tip = _tips[_currentTipIndex];
        if (_presetManager == null)
            _presetManager = FindAnyObjectByType<ScenePresetManager>();
        if (_presetManager == null) return;

        _presetManager.LoadPreset(tip.SceneIndex);

        if (_hintText != null)
            _hintText.text = $"[{_currentTipIndex + 1}/{_tips.Length}] {tip.TitleAndText}";

        foreach (var t in tip.Targets)
        {
            GameObject prefab = GetPrefabByKey(_presetManager, t.prefabKey);
            if (prefab == null) continue;

            GameObject ghost = _presetManager.SpawnGhostPreview(prefab, t.normPos, t.rot, t.scale, _ghostGreenMat);
            if (ghost != null)
            {
                _activeGhosts.Add(new GhostTarget
                {
                    GhostObject = ghost,
                    RequiredNameContains = t.nameMatch,
                    TargetPos = ghost.transform.position
                });
            }
        }
    }

    private GameObject GetPrefabByKey(ScenePresetManager mgr, string key)
    {
        return key switch
        {
            "concrete" => mgr.concretePrefab,
            "magnet" => mgr.leadMagnetPrefab,
            "moderator" => mgr.moderatorPrefab,
            "mirror" => mgr.mirrorPrefab,
            "box" => mgr.boxPrefab,
            "rod" => mgr.rodPrefab,
            _ => null
        };
    }

    private void Update()
    {
        if (_activeGhosts.Count == 0) return;

        _checkTimer += Time.unscaledDeltaTime;
        if (_checkTimer < 0.15f) return;
        _checkTimer = 0f;

        if (_presetManager == null) return;
        IReadOnlyList<GameObject> spawned = _presetManager.SpawnedObjects;

        for (int i = _activeGhosts.Count - 1; i >= 0; i--)
        {
            var g = _activeGhosts[i];
            if (g.GhostObject == null)
            {
                _activeGhosts.RemoveAt(i);
                continue;
            }

            bool placed = false;
            for (int s = 0; s < spawned.Count; s++)
            {
                GameObject obj = spawned[s];
                if (obj == null || obj == g.GhostObject) continue;
                if (obj.name.Contains(g.RequiredNameContains))
                {
                    Vector3 p = obj.transform.position;
                    float dx = p.x - g.TargetPos.x;
                    float dz = p.z - g.TargetPos.z;
                    if (dx * dx + dz * dz < 0.64f)
                    {
                        placed = true;
                        break;
                    }
                }
            }

            if (placed)
            {
                Destroy(g.GhostObject);
                _activeGhosts.RemoveAt(i);
                if (_activeGhosts.Count == 0 && _hintText != null)
                    _hintText.text += "\n<color=#4CFF66><b>✓ Отлично! Объект установлен на место.</b></color>";
            }
        }
    }

    private void ClearGhosts()
    {
        for (int i = 0; i < _activeGhosts.Count; i++)
        {
            if (_activeGhosts[i].GhostObject != null)
                Destroy(_activeGhosts[i].GhostObject);
        }
        _activeGhosts.Clear();
    }
}
