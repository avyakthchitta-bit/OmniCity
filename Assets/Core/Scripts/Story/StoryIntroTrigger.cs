
using UnityEngine;

public class StoryIntroTrigger : MonoBehaviour
{
    [Header("Cinematic")]
    [SerializeField] private CinematicPathFollower pathFollower;

    [Header("Trigger Settings")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool triggerOnlyOnce = true;

    [Header("Diagnostics")]
    [SerializeField] private bool verboseDiagnostics = true;

    private bool hasTriggered;

    private void Awake()
    {
        Log("Trigger initialized.");

        Collider triggerCollider = GetComponent<Collider>();

        if (triggerCollider == null)
        {
            Error("No Collider found on this GameObject.");
        }
        else
        {
            Log($"Collider type: {triggerCollider.GetType().Name}");
            Log($"Is Trigger: {triggerCollider.isTrigger}");

            if (!triggerCollider.isTrigger)
                Error("Collider Is Trigger is not enabled.");
        }

        if (pathFollower == null)
            Error("Path Follower reference is missing.");
        else
            Log($"Path Follower assigned: {pathFollower.name}");
    }

    private void OnTriggerEnter(Collider other)
    {
        Log(
            $"Entered by {other.name}, tag: {other.tag}"
        );

        if (triggerOnlyOnce && hasTriggered)
        {
            Log("Already triggered. Ignoring.");
            return;
        }

        if (!other.CompareTag(playerTag))
        {
            Log($"Not the player. Expected tag: {playerTag}");
            return;
        }

        Log("Player detected!");

        if (pathFollower == null)
        {
            Error("Cannot start: Path Follower is not assigned.");
            return;
        }

        pathFollower.StartPath();

        if (pathFollower.IsMoving)
        {
            hasTriggered = true;
            Log("Cinematic successfully started.");
        }
        else
        {
            Error("Cinematic failed to start. Check follower diagnostics.");
        }
    }

    private void Log(string message)
    {
        if (verboseDiagnostics)
            Debug.Log($"[StoryIntroTrigger] {message}", this);
    }

    private void Error(string message)
    {
        Debug.LogError($"[StoryIntroTrigger] {message}", this);
    }
}
