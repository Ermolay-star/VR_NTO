// Assets/Scripts/ModeratorVisual.cs
using UnityEngine;

public class ModeratorVisual : MonoBehaviour
{
    private Renderer _gasRenderer;
    private Material _gasMat;
    private float _activity;

    private void Start()
    {
        // Находим внутренний голубой меш (обычно самый большой по объему внутри каркаса или по имени)
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r.sharedMaterial != null && r.sharedMaterial.color.b > 0.6f)
            {
                _gasRenderer = r;
                break;
            }
        }

        if (_gasRenderer != null)
        {
            _gasMat = _gasRenderer.material;
            // Делаем газ внутри почти прозрачным в покое
            Color c = _gasMat.color;
            c.a = 0.08f;
            _gasMat.color = c;
        }
    }

    private void OnTriggerStay(Collider other)
    {
        _activity = 1f;
    }

    private void Update()
    {
        if (_gasMat == null) return;

        // При прохождении частиц газ плавно разгорается, затем затухает
        _activity = Mathf.MoveTowards(_activity, 0f, Time.deltaTime * 1.5f);
        Color c = _gasMat.color;
        c.a = Mathf.Lerp(0.06f, 0.45f, _activity);
        _gasMat.color = c;
    }
}

