using System;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class SceneTransition : MonoBehaviour
{
    public SceneAsset TargetScene;
    public string TargetPoint;
    public Vector2 ArrivalOffset;

    void Start()
    {
        if (_receivingPoint != gameObject.name) return;
        _receivingPoint = null;

        var player = FindAnyObjectByType<PlayerController>();
        player.transform.position = transform.position + (Vector3)ArrivalOffset;
    }

    public void Transfer()
    {
        SceneManager.LoadScene(TargetScene.name);
        if (!String.IsNullOrEmpty(TargetPoint)) _receivingPoint = TargetPoint;
    }

    [AutoStaticsCleanup] protected static string _receivingPoint = null;
}
