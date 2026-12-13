using UnityEngine;

/// <summary>
/// Launches the Matching Button Eye minigame directly on a specific hanging plushie
/// and configures where to return in the overworld when backing out or finishing.
/// </summary>
public class HangingPlushieTrigger : MonoBehaviour
{
    [Tooltip("0 = Plush 1 (left), 1 = Plush 2 (middle), 2 = Plush 3 (right)")]
    public int PlushIndex = 0;

    public string TargetScene = "Matching Button Eye";
    public string ReturnScene = "Outside";
    public string ReturnPoint;

    public void InspectPlushie()
    {
        var returnPoint = string.IsNullOrEmpty(ReturnPoint) ? gameObject.name : ReturnPoint;
        MatchingButtonEyeGame.SetPendingInspect(PlushIndex, ReturnScene, returnPoint);
        SceneTransition.TransferTo(TargetScene);
    }
}
