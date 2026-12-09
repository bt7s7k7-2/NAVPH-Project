using UnityEngine;

/// <summary>
/// Keeps a tiled LineRenderer's dash spacing consistent even when the LineRenderer
/// uses local space under a scaled parent Transform.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class DashedLineStyle : MonoBehaviour
{
    public float DashesPerUnit = 1.25f;

    void Awake()
    {
        var lr = GetComponent<LineRenderer>();
        float scaleCompensation = 1f;
        if (!lr.useWorldSpace)
        {
            var lossy = lr.transform.lossyScale;
            scaleCompensation = Mathf.Max(0.01f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y)) * 0.5f);
        }

        lr.textureMode = LineTextureMode.Tile;
        lr.textureScale = new Vector2(Mathf.Max(0.1f, DashesPerUnit * scaleCompensation), 1f);
    }
}
