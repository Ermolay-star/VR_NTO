// Assets/Scripts/ObjectManipulator.cs
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class ObjectManipulator : MonoBehaviour
{
    public static event Action<GameObject> OnObjectSelected;

    public LayerMask interactableMask;
    public Material outlineMaterial;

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

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, interactableMask))
            {
                // Берем корневой объект префаба со слоем Interactable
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

        if (_isDragging && Mouse.current.leftButton.isPressed && _selected != null)
        {
            if (_dragPlane.Raycast(ray, out float enter))
                _selected.transform.position = ray.GetPoint(enter) + _dragOffset;
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            _isDragging = false;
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
