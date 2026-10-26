using UnityEngine;
using Unity.Netcode; // Make sure to include Netcode namespace
using UnityEngine.InputSystem;

public class StrategyCamera : MonoBehaviour {
    [Header("Configuration")]
    public CameraSettings settings;

    [Header("Multiplayer Security")]
    public bool isLocalPlayer = true; 
    public int localPlayerID = 1; // Track which player owns this view

    [Header("Board Constraints")]
    public bool useBounds = true;
    public Vector2 minBounds = new Vector2(-20f, -20f);
    public Vector2 maxBounds = new Vector2(20f, 20f);

    // Internal state variables
    private Vector3 currentAnchorPosition;
    private float targetDistance;
    private float currentDistance;
    private float targetYaw = 0f;
    private float currentYaw = 0f;
    private float targetPitch = 45f;
    private float currentPitch = 45f;

    // Velocity / Momentum trackers for inertia
    private Vector3 panVelocity;
    private float zoomVelocity;
    private float yawVelocity;
    private float pitchVelocity;

    void Start() {
        if (settings == null) {
            Debug.LogError("CameraSettings ScriptableObject is not assigned to the StrategyCamera!");
            enabled = false;
            return;
        }

        // Automatically determine local player ID from Netcode session
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) {
            localPlayerID = NetworkManager.Singleton.IsServer ? 1 : 2;
        }

        // If Player 2, rotate the camera view 180 degrees so their base is at the bottom of their screen
        if (localPlayerID == 2) {
            targetYaw = 180f;
            currentYaw = 180f;
        } else {
            targetYaw = 0f;
            currentYaw = 0f;
        }

        currentDistance = settings.defaultDistance;
        targetDistance = currentDistance;
        currentAnchorPosition = transform.position + (transform.forward * currentDistance);
        
        //currentPitch = settings.defaultPitch; // Ensure this uses your settings or default 45f
        targetPitch = currentPitch;
    }
    void LateUpdate() {
        if (!isLocalPlayer || Keyboard.current == null || Mouse.current == null) return;

        HandlePanInput();
        HandleZoomInput();
        HandleRotationInput();
        
        ApplyInertiaAndMove();
    }

    void HandlePanInput() {
        float moveX = 0f;
        float moveZ = 0f;

        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveZ = 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveZ = -1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX = 1f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX = -1f;

        Vector3 moveDir = new Vector3(moveX, 0f, moveZ).normalized;
        Quaternion yawRotation = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 targetMoveDir = yawRotation * moveDir * settings.panSpeed;

        // Smooth acceleration/deceleration for movement
        panVelocity = Vector3.Lerp(panVelocity, targetMoveDir, settings.panAcceleration * Time.deltaTime);
    }

    void HandleZoomInput() {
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
        // 1. Apply Pan Inertia
        currentAnchorPosition += panVelocity * Time.deltaTime;
        
        // Apply friction if no keys are pressed so it coasts to a stop
        if (panVelocity.sqrMagnitude > 0.001f && 
            !Keyboard.current.wKey.isPressed && !Keyboard.current.sKey.isPressed && 
            !Keyboard.current.aKey.isPressed && !Keyboard.current.dKey.isPressed &&
            !Keyboard.current.upArrowKey.isPressed && !Keyboard.current.downArrowKey.isPressed &&
            !Keyboard.current.leftArrowKey.isPressed && !Keyboard.current.rightArrowKey.isPressed) {
            panVelocity = Vector3.Lerp(panVelocity, Vector3.zero, settings.panDamping * Time.deltaTime);
        }

        // Clamp anchor inside map boundaries
        if (useBounds) {
            currentAnchorPosition.x = Mathf.Clamp(currentAnchorPosition.x, minBounds.x, maxBounds.x);
            currentAnchorPosition.z = Mathf.Clamp(currentAnchorPosition.z, minBounds.y, maxBounds.y);
        }

        // 2. Apply Smooth Damping to Rotation & Zoom (Inertia for mouse interactions)
        currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVelocity, 1f / settings.rotationDamping);
        currentPitch = Mathf.SmoothDampAngle(currentPitch, targetPitch, ref pitchVelocity, 1f / settings.rotationDamping);
        currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref zoomVelocity, 1f / settings.zoomDamping);

        // 3. Compute final transform
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        Vector3 targetPosition = currentAnchorPosition - (rotation * Vector3.forward * currentDistance);

        transform.position = targetPosition;
        transform.rotation = rotation;
    }

    public void FocusOnPosition(Vector3 worldPosition) {
        currentAnchorPosition = new Vector3(worldPosition.x, 0f, worldPosition.z);
        panVelocity = Vector3.zero; // Kill momentum when snapping focus
    }
}