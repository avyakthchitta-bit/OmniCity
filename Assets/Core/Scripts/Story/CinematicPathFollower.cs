
using System.Collections;
using UnityEngine;
using Blocks.Gameplay.Core;

public class CinematicPathFollower : MonoBehaviour
{
    public enum SpeedMode { Constant, EaseInOut }

    [Header("Path")]
    [SerializeField] private CinematicPath path;

    [Header("Movement")]
    [SerializeField] private SpeedMode speedMode = SpeedMode.Constant;
    [SerializeField, Min(0.1f)] private float movementSpeed = 3f;
    [SerializeField, Min(0f)] private float accelerationTime = 1f;
    [SerializeField, Min(0f)] private float decelerationTime = 1f;

    [Header("Rotation")]
    [SerializeField] private bool rotateToPath = true;
    [SerializeField, Min(0f)] private float rotationSpeed = 360f;

    [Header("Player Control")]
    [SerializeField] private bool disableCoreMovement = true;
    [SerializeField] private bool restoreMovementOnComplete = true;

    [Header("Diagnostics")]
    [SerializeField] private bool verboseDiagnostics = true;
    [SerializeField, Min(0.1f)] private float diagnosticInterval = 1f;
    [SerializeField] private float startPositionWarningDistance = 3f;

    private CharacterController characterController;
    private CoreMovement coreMovement;
    private Coroutine movementCoroutine;

    private bool originalMovementState;
    private bool movementStateStored;

    public bool IsMoving { get; private set; }

    private void Awake()
    {
        Log("Awake: follower initialized.");
        DiagnoseSetup();
    }

    private void OnEnable()
    {
        Log("Component enabled.");
    }

    private void OnDisable()
    {
        Log("Component disabled.");

        if (IsMoving)
            StopPath();
    }

    private void DiagnoseSetup()
    {
        Log("========== SETUP DIAGNOSTICS ==========");
        Log($"Object: {name}");
        Log($"Active: {gameObject.activeInHierarchy}");
        Log($"Enabled: {enabled}");

        if (path == null)
        {
            Error("No CinematicPath assigned.");
        }
        else
        {
            Log($"Path: {path.name}");
            Log($"Path enabled: {path.enabled}");
            Log($"Path active: {path.gameObject.activeInHierarchy}");
            Log($"Path length: {path.PathLength:F2}");
            Log($"Path points: {path.Points.Count}");

            if (path.Points.Count < 2)
                Error("Path has fewer than two points.");

            if (path.PathLength <= 0.001f)
                Error("Path length is zero.");

            if (path.Points.Count >= 2)
            {
                Log($"Start: {path.GetPointAtDistance(0f)}");
                Log($"End: {path.GetPointAtDistance(path.PathLength)}");
            }
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player == null)
        {
            Error("No active object with tag Player found.");
        }
        else
        {
            Log($"Player found: {player.name}");
            Log($"Player position: {player.transform.position}");

            CharacterController cc =
                player.GetComponent<CharacterController>();

            CoreMovement movement =
                player.GetComponent<CoreMovement>();

            Log($"CharacterController: {cc != null}");
            Log($"CoreMovement: {movement != null}");

            if (cc != null)
            {
                Log($"Controller enabled: {cc.enabled}");
                Log($"Grounded: {cc.isGrounded}");
                Log($"Radius: {cc.radius}");
                Log($"Height: {cc.height}");
            }

            if (movement != null)
                Log($"Movement enabled: {movement.IsMovementEnabled}");
        }

        Log("========== END DIAGNOSTICS ==========");
    }

    public void StartPath()
    {
        Log("StartPath() called.");

        if (IsMoving)
        {
            Warning("Already moving.");
            return;
        }

        if (!isActiveAndEnabled)
        {
            Error("Follower is disabled.");
            return;
        }

        if (path == null)
        {
            Error("Path reference is missing.");
            return;
        }

        if (path.Points == null || path.Points.Count < 2)
        {
            Error("Path has insufficient points.");
            return;
        }

        if (path.PathLength <= 0.001f)
        {
            Error("Path length is invalid.");
            return;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player == null)
        {
            Error("Player not found.");
            return;
        }

        characterController =
            player.GetComponent<CharacterController>();

        coreMovement =
            player.GetComponent<CoreMovement>();

        if (characterController == null)
        {
            Error("Player has no CharacterController.");
            return;
        }

        if (coreMovement == null)
        {
            Error("Player has no CoreMovement.");
            return;
        }

        if (!characterController.enabled)
        {
            Error("CharacterController is disabled.");
            return;
        }

        float startDistance = Vector3.Distance(
            characterController.transform.position,
            path.GetPointAtDistance(0f)
        );

        Log($"Distance from player to path start: {startDistance:F2}");

        if (startDistance > startPositionWarningDistance)
            Warning("Player is far from path start. Movement may begin diagonally.");

        originalMovementState = coreMovement.IsMovementEnabled;
        movementStateStored = true;

        if (disableCoreMovement)
        {
            coreMovement.IsMovementEnabled = false;
            Log("CoreMovement disabled.");
        }

        Log("Starting movement coroutine.");
        movementCoroutine = StartCoroutine(FollowPath());
    }

    private IEnumerator FollowPath()
    {
        IsMoving = true;

        float distance = 0f;
        float elapsed = 0f;
        float diagnosticTimer = 0f;

        float totalLength = path.PathLength;
        float effectiveSpeed = Mathf.Max(0.1f, movementSpeed);

        Log($"Movement started. Path length: {totalLength:F2}");

        while (distance < totalLength)
        {
            if (characterController == null ||
                !characterController.enabled)
            {
                Error("CharacterController became unavailable.");
                FinishPath(false);
                yield break;
            }

            float deltaTime = Time.deltaTime;

            if (deltaTime <= 0f)
            {
                yield return null;
                continue;
            }

            float speed = effectiveSpeed;

            if (speedMode == SpeedMode.EaseInOut)
            {
                float acceleration = accelerationTime > 0f
                    ? Mathf.SmoothStep(
                        0f, 1f,
                        Mathf.Clamp01(elapsed / accelerationTime))
                    : 1f;

                float remaining = totalLength - distance;

                float deceleration = decelerationTime > 0f
                    ? Mathf.SmoothStep(
                        0f, 1f,
                        Mathf.Clamp01(
                            remaining /
                            Mathf.Max(0.01f,
                                effectiveSpeed * decelerationTime)))
                    : 1f;

                speed *= Mathf.Min(acceleration, deceleration);
            }

            distance = Mathf.Min(
                distance + speed * deltaTime,
                totalLength
            );

            Vector3 targetPosition =
                path.GetPointAtDistance(distance);

            Vector3 direction =
                path.GetDirectionAtDistance(distance);

            if (rotateToPath && direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation =
                    Quaternion.LookRotation(direction, Vector3.up);

                characterController.transform.rotation =
                    Quaternion.RotateTowards(
                        characterController.transform.rotation,
                        targetRotation,
                        rotationSpeed * deltaTime
                    );
            }

            Vector3 previousPosition =
                characterController.transform.position;

            Vector3 movement =
                targetPosition - previousPosition;

            CollisionFlags collision =
                characterController.Move(movement);

            Vector3 actualMovement =
                characterController.transform.position - previousPosition;

            elapsed += deltaTime;
            diagnosticTimer += deltaTime;

            if (verboseDiagnostics &&
                diagnosticTimer >= diagnosticInterval)
            {
                diagnosticTimer = 0f;

                Log(
                    $"Progress {distance:F1}/{totalLength:F1} | " +
                    $"Speed {speed:F2} | " +
                    $"Position {characterController.transform.position} | " +
                    $"Grounded {characterController.isGrounded} | " +
                    $"Collision {collision}"
                );

                if (actualMovement.magnitude < 0.001f &&
                    movement.magnitude > 0.05f)
                {
                    Warning(
                        "Player appears blocked. Check terrain, " +
                        "obstacles and CharacterController collision settings."
                    );
                }
            }

            if (totalLength - distance <= 0.02f)
                break;

            yield return null;
        }

        if (characterController != null &&
            characterController.enabled)
        {
            Vector3 finalPosition =
                path.GetPointAtDistance(totalLength);

            characterController.Move(
                finalPosition - characterController.transform.position
            );
        }

        FinishPath(true);
    }

    private void FinishPath(bool completed)
    {
        IsMoving = false;
        movementCoroutine = null;

        if (movementStateStored && coreMovement != null)
        {
            if (!completed || restoreMovementOnComplete)
            {
                coreMovement.IsMovementEnabled =
                    originalMovementState;

                Log("Original player movement state restored.");
            }
        }

        movementStateStored = false;

        if (completed)
            Log("SUCCESS: Path completed!");
        else
            Warning("Path interrupted.");
    }

    public void StopPath()
    {
        Log("StopPath() called.");

        if (movementCoroutine != null)
        {
            StopCoroutine(movementCoroutine);
            movementCoroutine = null;
        }

        if (movementStateStored && coreMovement != null)
        {
            coreMovement.IsMovementEnabled =
                originalMovementState;
        }

        movementStateStored = false;
        IsMoving = false;

        Log("Movement stopped.");
    }

    private void Log(string message)
    {
        if (verboseDiagnostics)
            Debug.Log($"[CinematicPathFollower] {message}", this);
    }

    private void Warning(string message)
    {
        Debug.LogWarning($"[CinematicPathFollower] {message}", this);
    }

    private void Error(string message)
    {
        Debug.LogError($"[CinematicPathFollower] {message}", this);
    }
}
