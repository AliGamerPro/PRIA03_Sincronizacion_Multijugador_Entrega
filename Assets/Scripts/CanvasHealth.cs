using UnityEngine;

public class CanvasHealth : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (targetCamera == null) return;

        transform.LookAt(targetCamera.transform);
        transform.Rotate(0f, 180f, 0f);
    }
}
