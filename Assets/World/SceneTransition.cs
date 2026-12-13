using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads the target scene on demand. Can optionally link with another <c>SceneTransition</c>
/// component in the target scene to which the player will be moved, e.g. linking inside and outside
/// of the same door.
/// </summary>
public partial class SceneTransition : MonoBehaviour
{
    public string TargetScene;
    /// <summary>
    /// <c>SceneTransition</c> component in the target scene to link to (game object name).
    /// </summary>
    public string TargetPoint;
    /// <summary>
    /// When the player arrives to this transition from a linked transition, you can use this field
    /// to offset the arrival position so they don't arrive inside a wall.
    /// </summary>
    public Vector2 ArrivalOffset;
    public UnityEvent OnArrival;

    void Start()
    {
        if (_receivingPoint != gameObject.name) return;
        _receivingPoint = null;

        HandleArrival();
    }

    public void HandleArrival()
    {
        var player = FindAnyObjectByType<PlayerController>();
        player.transform.position = transform.position + (Vector3)ArrivalOffset;
        OnArrival.Invoke();
    }

    public void Transfer()
    {
        TransferTo(TargetScene, TargetPoint);
    }

    public static void TransferTo(string targetScene, string targetPoint = null)
    {
        if (!String.IsNullOrEmpty(targetPoint)) _receivingPoint = targetPoint;
        SceneManager.LoadScene(targetScene);
    }

    public async void TransferAfterDelay(float delay)
    {
        await Awaitable.WaitForSecondsAsync(delay);
        Transfer();
    }

    [AutoStaticsCleanup] protected static string _receivingPoint = null;
}
