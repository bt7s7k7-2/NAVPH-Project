using UnityEngine;

public class PlayerCameraFollow : MonoBehaviour
{
    public Transform FollowTarget;
    public float MaxDistance = 0.0f;
    public RigidbodyConstraints2D Constraints;
    [Tooltip("Optional map background SpriteRenderer used to clamp the camera so it cannot see beyond the map edges.")]
    public SpriteRenderer MapBounds;

    private Camera _camera;

    void Awake()
    {
        _camera = GetComponentInChildren<Camera>();
    }

    void Start()
    {
        UpdateCameraPosition(snap: true);
    }

    void LateUpdate()
    {
        UpdateCameraPosition(snap: false);
    }

    public void SnapToTarget()
    {
        UpdateCameraPosition(snap: true);
    }

    private void UpdateCameraPosition(bool snap)
    {
        if (FollowTarget == null) return;

        var originalPosition = transform.position;
        Vector3 resultPosition;
        if (snap || MaxDistance <= 0f)
        {
            resultPosition = new Vector3(FollowTarget.position.x, FollowTarget.position.y, originalPosition.z);
        }
        else
        {
            var error = originalPosition - FollowTarget.position;
            resultPosition = FollowTarget.position + Vector3.ClampMagnitude(error, MaxDistance);
            resultPosition.z = originalPosition.z;
        }

        if (Constraints.HasFlag(RigidbodyConstraints2D.FreezePositionX)) resultPosition.x = originalPosition.x;
        if (Constraints.HasFlag(RigidbodyConstraints2D.FreezePositionY)) resultPosition.y = originalPosition.y;

        if (MapBounds != null && _camera != null)
        {
            var bounds = MapBounds.bounds;
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;

            if (!Constraints.HasFlag(RigidbodyConstraints2D.FreezePositionX))
            {
                float minX = bounds.min.x + halfWidth;
                float maxX = bounds.max.x - halfWidth;
                resultPosition.x = minX <= maxX
                    ? Mathf.Clamp(resultPosition.x, minX, maxX)
                    : bounds.center.x;
            }

            if (!Constraints.HasFlag(RigidbodyConstraints2D.FreezePositionY))
            {
                float minY = bounds.min.y + halfHeight;
                float maxY = bounds.max.y - halfHeight;
                resultPosition.y = minY <= maxY
                    ? Mathf.Clamp(resultPosition.y, minY, maxY)
                    : bounds.center.y;
            }
        }

        transform.position = resultPosition;
    }
}
