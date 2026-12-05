// Assets/Scripts/ModeratorVisual.cs
using UnityEngine;
using UnityEngine.Rendering;

public class ModeratorVisual : MonoBehaviour
{
    private Renderer _gasRenderer;
    private Material _gasMat;
    private float _activity;
    private float _lastAppliedAlpha = -1f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Start()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r.sharedMaterial != null && r.sharedMaterial.color.b > 0.6f)
            {
                _gasRenderer = r;
                break;
            }
        }

        if (_gasRenderer != null)
        {
            _gasMat = _gasRenderer.material;
            // Переключаем URP материал в Transparent, чтобы альфа газа реально работала
            _gasMat.SetFloat("_Surface", 1f);
            _gasMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _gasMat.SetOverrideTag("RenderType", "Transparent");
            _gasMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _gasMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _gasMat.SetInt("_ZWrite", 0);
            _gasMat.renderQueue = 3000;

            ApplyAlpha(0.18f);
        }
    }

    private void OnDestroy()
    {
        if (_gasMat != null)
            Destroy(_gasMat);
    }

    public void NotifyActivity()
    {
        _activity = 1f;
    }

    private void OnTriggerStay(Collider other)
    {
        _activity = 1f;
    }

    private void ApplyAlpha(float alpha)
    {
        Color c = _gasMat.color;
        c.a = alpha;
        _gasMat.color = c;
        if (_gasMat.HasProperty(BaseColorId))
        {
            Color bc = _gasMat.GetColor(BaseColorId);
            bc.a = alpha;
            _gasMat.SetColor(BaseColorId, bc);
        }
        _lastAppliedAlpha = alpha;
    }

    private void Update()
    {
        if (_gasMat == null) return;

        _activity = Mathf.MoveTowards(_activity, 0f, Time.deltaTime * 1.5f);
        float targetAlpha = Mathf.Lerp(0.16f, 0.55f, _activity);
        if (Mathf.Abs(targetAlpha - _lastAppliedAlpha) > 0.004f)
            ApplyAlpha(targetAlpha);
    }
}
