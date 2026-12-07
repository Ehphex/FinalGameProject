using UnityEngine;
using Unity.Cinemachine;
using System;

public class CameraZoomAndDarkness : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CinemachineCamera virtCamera;
    [SerializeField] private CanvasGroup darknessOverlay; // Optional: full-screen black UI image

    [Header("Camera Zoom and Darkness")]
    [SerializeField] private float farCameraSize = 7f;
    [SerializeField] private float closeCameraSize = 3.5f;
    [Range(0f, 1f)] [SerializeField] private float closenessAmount = 0f; // 0 = far/bright, 1 = close/dark
    [SerializeField] private float maxOverlayAlpha = 0.75f;
    [SerializeField] private float smoothSpeed = 4f;

    private Transform playerTransform;

    private void OnEnable()
    {
        RefreshPlayerandCamera();
    }

    private void RefreshPlayerandCamera()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;

            // Re-bind Cinemachine tracking target when entering a new scene
            if (virtCamera != null)
            {
                virtCamera.Follow = playerTransform;
            }
        }
    }

    private void Update()
    {
        if (virtCamera == null) return;

        float desiredSize = Mathf.Lerp(farCameraSize, closeCameraSize, closenessAmount);
        
        // --- Cinemachine 3.x ---
        float currentSize = virtCamera.Lens.OrthographicSize;
        float newSize = Mathf.Lerp(currentSize, desiredSize, smoothSpeed * Time.deltaTime);
        virtCamera.Lens.OrthographicSize = newSize;

        // Calculate actual zoom progress (0 = far, 1 = zoomed in close)
        float zoomRatio = Mathf.InverseLerp(farCameraSize, closeCameraSize, newSize);

        // darken via full-screen black overlay if assigned
        if (darknessOverlay != null)
        {
            darknessOverlay.alpha = Mathf.Lerp(0f, maxOverlayAlpha, zoomRatio);
        }
    }

    // Call this from another script (e.g. distance to door/enemy or trigger zone) with 0 to 1
    public void SetCloseness(float value)
    {
        closenessAmount = Mathf.Clamp01(value);
    }
}
