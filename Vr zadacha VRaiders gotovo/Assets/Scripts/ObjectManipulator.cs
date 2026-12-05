using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class ObjectManipulator : MonoBehaviour
{
    public static event Action<GameObject> OnObjectSelected;

    public LayerMask interactableMask;
    public Material outlineMaterial;
    public float keyboardRotateSpeed = 90f; // Градусов в секунду при удержании Q / E
    public float scrollRotateStep = 15f;     // Шаг поворота колесиком мыши

    private Camera _cam;
    private GameObject _selected;
    private Renderer _selectedRenderer;
    private Material[] _originalMaterials;
    private Plane _dragPlane;
    private Vector3 _dragOffset;
    private bool _isDragging;
    private Bounds _platformBounds;
    private bool _hasPlatformBounds;

    private void Awake() => _cam = GetComponent<Camera>();

    private void Start()
    {
        GameObject plat = GameObject.Find("Lab_Platform");
        if (plat != null)
        {
            Renderer[] rends = plat.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                _platformBounds = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                    if (rends[i] != null) _platformBounds.Encapsulate(rends[i].bounds);
                _hasPlatformBounds = true;
            }
        }
    }

    private void Update()
    {
        if (Mouse.current == null || _cam == null) return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = _cam.ScreenPointToRay(mousePos);

        // 1. Выбор и начало перетаскивания (игнорируем клики по UI)
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!pointerOverUI && Physics.Raycast(ray, out RaycastHit hit, 200f, interactableMask))
            {
                Transform root = hit.collider.transform;
                while (root.parent != null && root.parent.gameObject.layer == hit.collider.gameObject.layer)
                    root = root.parent;

                SelectObject(root.gameObject);
                _dragPlane = new Plane(Vector3.up, _selected.transform.position);
                if (_dragPlane.Raycast(ray, out float enter))
                    _dragOffset = _selected.transform.position - ray.GetPoint(enter);
                _isDragging = true;
            }
        }

        // 2. Перетаскивание по плоскости в пределах платформы
        if (_isDragging && Mouse.current.leftButton.isPressed && _selected != null)
        {
            if (_dragPlane.Raycast(ray, out float enter))
            {
                Vector3 nextPos = ray.GetPoint(enter) + _dragOffset;
                if (_hasPlatformBounds)
                {
                    nextPos.x = Mathf.Clamp(nextPos.x, _platformBounds.min.x + 0.4f, _platformBounds.max.x - 0.4f);
                    nextPos.z = Mathf.Clamp(nextPos.z, _platformBounds.min.z + 0.4f, _platformBounds.max.z - 0.4f);
                }
                _selected.transform.position = nextPos;
            }
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            _isDragging = false;

        // 3. Вращение и удаление выбранного объекта
        if (_selected != null)
        {
            if (Keyboard.current != null && Keyboard.current.deleteKey.wasPressedThisFrame)
            {
                ScenePresetManager mgr = FindAnyObjectByType<ScenePresetManager>();
                if (mgr != null)
                {
                    GameObject toDelete = _selected;
                    mgr.DeleteObject(toDelete);
                    return;
                }
            }

            float rotDelta = 0f;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.qKey.isPressed || Keyboard.current.aKey.isPressed)
                    rotDelta -= keyboardRotateSpeed * Time.unscaledDeltaTime;
                if (Keyboard.current.eKey.isPressed || Keyboard.current.dKey.isPressed)
                    rotDelta += keyboardRotateSpeed * Time.unscaledDeltaTime;
            }

            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                rotDelta += Mathf.Sign(scrollY) * scrollRotateStep;
            }

            if (!Mathf.Approximately(rotDelta, 0f))
                _selected.transform.Rotate(Vector3.up, rotDelta, Space.World);
        }
    }

    public void ClearSelection()
    {
        if (_selectedRenderer != null && _originalMaterials != null)
            _selectedRenderer.materials = _originalMaterials;

        _selected = null;
        _selectedRenderer = null;
        _originalMaterials = null;
        _isDragging = false;
        OnObjectSelected?.Invoke(null);
    }

    private void SelectObject(GameObject obj)
    {
        if (_selected == obj) return;

        if (_selectedRenderer != null && _originalMaterials != null)
            _selectedRenderer.materials = _originalMaterials;

        _selected = obj;
        _selectedRenderer = _selected != null ? _selected.GetComponentInChildren<Renderer>() : null;

        if (_selectedRenderer != null && outlineMaterial != null)
        {
            _originalMaterials = _selectedRenderer.sharedMaterials;
            var mats = new Material[_originalMaterials.Length + 1];
            _originalMaterials.CopyTo(mats, 0);
            mats[mats.Length - 1] = outlineMaterial;
            _selectedRenderer.materials = mats;
        }
        else
        {
            _originalMaterials = null;
        }

        OnObjectSelected?.Invoke(_selected);
    }
}
