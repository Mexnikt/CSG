using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class StrategyCamera : MonoBehaviour {
    [Header("Configuration")]
    public CameraSettings settings;

    [Header("Start Positions (world space, on the board)")]
    [Tooltip("Where Player 1's view is centered at start (e.g. near their base)")]
    public Vector3 player1StartAnchor = new Vector3(0f, 0f, -10f);
    [Tooltip("Where Player 2's view is centered at start (e.g. near their base)")]
    public Vector3 player2StartAnchor = new Vector3(0f, 0f, 10f);

    [Header("Debug / Offline")]
    public int localPlayerID = 1;

    [Header("Board Constraints")]
    public bool useBounds = true;
    public Vector2 minBounds = new Vector2(-20f, -20f);
    public Vector2 maxBounds = new Vector2(20f, 20f);

    // Internal state
    private Vector3 currentAnchorPosition;
    private float targetDistance, currentDistance;
    private float targetYaw, currentYaw;
    private float targetPitch, currentPitch;

    // Momentum
    private Vector3 panVelocity;
    private float zoomVelocity, yawVelocity, pitchVelocity;

    void Start() {
        if (settings == null) {
            Debug.LogError("CameraSettings is not assigned to the StrategyCamera!");
            enabled = false;
            return;
        }

        currentDistance = settings.defaultDistance;
        targetDistance = currentDistance;
        currentPitch = settings.defaultPitch;
        targetPitch = currentPitch;

        SetPlayerPerspective(DetermineLocalPlayerID());
    }

    int DetermineLocalPlayerID() {
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening) {
            return nm.LocalClientId == NetworkManager.ServerClientId ? 1 : 2;
        }
        return localPlayerID;
    }

    public void SetPlayerPerspective(int playerID) {
        localPlayerID = playerID;

        float yaw = (playerID == 2) ? 180f : 0f;
        targetYaw = yaw;
        currentYaw = yaw;
        yawVelocity = 0f;
        panVelocity = Vector3.zero;

        currentAnchorPosition = (playerID == 2) ? player2StartAnchor : player1StartAnchor;

        ApplyTransform();
        Debug.Log($"[Camera] Player {playerID}, yaw {yaw}, anchor {currentAnchorPosition}, position {transform.position}");
    }

    void ApplyTransform() {
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        transform.position = currentAnchorPosition - (rotation * Vector3.forward * currentDistance);
        transform.rotation = rotation;
    }

    void LateUpdate() {
        if (GameMenuUI.IsOpen || Keyboard.current == null || Mouse.current == null) return;

        HandlePanInput();
        HandleZoomInput();
        HandleRotationInput();
        ApplyInertiaAndMove();
    }

    void HandlePanInput() {
        float moveX = 0f, moveZ = 0f;

        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveZ = 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveZ = -1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX = 1f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX = -1f;

        Vector3 moveDir = new Vector3(moveX, 0f, moveZ).normalized;
        Quaternion yawRotation = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 targetMoveDir = yawRotation * moveDir * settings.panSpeed;

        bool hasInput = moveDir.sqrMagnitude > 0f;
        float rate = hasInput ? settings.panAcceleration : settings.panDamping;
        float zoomScale = currentDistance / settings.defaultDistance;
        panVelocity = Vector3.Lerp(panVelocity, targetMoveDir * zoomScale, rate * Time.deltaTime);
    }

    void HandleZoomInput() {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Vector2 scrollValue = Mouse.current.scroll.ReadValue();
        if (scrollValue.y != 0) {
            float scrollDelta = Mathf.Clamp(scrollValue.y, -1f, 1f);
            targetDistance -= scrollDelta * settings.zoomSpeed;
            targetDistance = Mathf.Clamp(targetDistance, settings.minDistance, settings.maxDistance);
        }
    }

    void HandleRotationInput() {
        if (Mouse.current.rightButton.isPressed) {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            targetYaw += mouseDelta.x * settings.rotationSpeed;
            targetPitch -= mouseDelta.y * settings.rotationSpeed;
            targetPitch = Mathf.Clamp(targetPitch, settings.minPitch, settings.maxPitch);
        }
    }

    void ApplyInertiaAndMove() {
        currentAnchorPosition += panVelocity * Time.deltaTime;

        if (useBounds) {
            currentAnchorPosition.x = Mathf.Clamp(currentAnchorPosition.x, minBounds.x, maxBounds.x);
            currentAnchorPosition.z = Mathf.Clamp(currentAnchorPosition.z, minBounds.y, maxBounds.y);
        }

        currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVelocity, 1f / settings.rotationDamping);
        currentPitch = Mathf.SmoothDampAngle(currentPitch, targetPitch, ref pitchVelocity, 1f / settings.rotationDamping);
        currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref zoomVelocity, 1f / settings.zoomDamping);

        ApplyTransform();
    }

    public void FocusOnPosition(Vector3 worldPosition) {
        currentAnchorPosition = new Vector3(worldPosition.x, 0f, worldPosition.z);
        panVelocity = Vector3.zero;
    }
}