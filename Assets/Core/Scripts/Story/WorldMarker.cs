
using UnityEngine;

public class WorldMarker : MonoBehaviour
{
    [Header("Bobbing")]
    [SerializeField] private float bobHeight = 0.25f;
    [SerializeField] private float bobSpeed = 2f;

    [Header("Rotation")]
    [SerializeField] private bool rotate;
    [SerializeField] private float rotationSpeed = 30f;

    private Vector3 startPosition;

    private void Start()
    {
        startPosition = transform.position;
    }

    private void Update()
    {
        // Vertical floating animation
        float offset = Mathf.Sin(Time.time * bobSpeed) * bobHeight;

        transform.position = startPosition + Vector3.up * offset;

        // Optional rotation
        if (rotate)
        {
            transform.Rotate(
                Vector3.up,
                rotationSpeed * Time.deltaTime,
                Space.World
            );
        }
    }

    public void Show()
    {
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
