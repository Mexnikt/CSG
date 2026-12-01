using UnityEngine;

[CreateAssetMenu(fileName = "NewCameraSettings", menuName = "StrategyGame/Camera Settings")]
public class CameraSettings : ScriptableObject {
    [Header("Movement (WASD & Panning)")]
    public float panSpeed = 20f;
    public float panAcceleration = 15f;
    public float panDamping = 10f; // How fast it comes to a stop

    [Header("Zoom Settings")]
    public float defaultDistance = 15f;
    public float minDistance = 5f;
    public float maxDistance = 35f;
    public float zoomSpeed = 4f;
    public float zoomDamping = 12f;

    [Header("Rotation Settings")]
    public float rotationSpeed = 0.25f;
    public float rotationDamping = 15f;
    public float minPitch = 20f;
    public float maxPitch = 70f;
    public float defaultPitch = 45f;
}