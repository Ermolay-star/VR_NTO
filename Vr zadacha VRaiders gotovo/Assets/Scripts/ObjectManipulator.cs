using System;
using UnityEngine;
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

    private void Awake() => _cam = GetComponent<Camera>();

    private void Update()
    {
        if (Mouse.current == null || _cam == null) return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = _cam.ScreenPointToRay(mousePos);

        // 1. Выбор и начало перетаскивания
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, interactableMask))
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

        // 2. Перетаскивание по плоскости
        if (_isDragging && Mouse.current.leftButton.isPressed && _selected != null)
        {
            if (_dragPlane.Raycast(ray, out float enter))
                _selected.transform.position = ray.GetPoint(enter) + _dragOffset;
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            _isDragging = false;

        // 3. Вращение выбранного объекта (Q / E на клавиатуре или колесико мыши)
        if (_selected != null)
        {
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
            {
                // Вращаем строго вокруг мировой вертикальной оси Y, чтобы модель не заваливалась на бок
                _selected.transform.Rotate(Vector3.up, rotDelta, Space.World);
            }
        }
    }

    private void SelectObject(GameObject obj)
    {
        if (_selected == obj) return;

        if (_selectedRenderer != null && _originalMaterials != null)
            _selectedRenderer.materials = _originalMaterials;

        _selected = obj;
        _selectedRenderer = _selected.GetComponentInChildren<Renderer>();

        if (_selectedRenderer != null && outlineMaterial != null)
        {
            _originalMaterials = _selectedRenderer.sharedMaterials;
            var mats = new Material[_originalMaterials.Length + 1];
            _originalMaterials.CopyTo(mats, 0);
            mats[^1] = outlineMaterial;
            _selectedRenderer.materials = mats;
        }

        OnObjectSelected?.Invoke(_selected);
    }
}
