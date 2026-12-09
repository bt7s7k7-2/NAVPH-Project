using UnityEngine;

/// <summary>
/// A place in the world where an accepted NPC task is played, like the table at home for Jar's
/// buttons. It is only there while the task is accepted and its puzzle is not solved yet.
/// </summary>
public class PuzzleSpot : MonoBehaviour
{
    public string Npc = "jar";
    public string PuzzleScene = "Button Sorting";

    void Start()
    {
        gameObject.SetActive(GameProgress.GetNpcStage(Npc) == GameProgress.NpcStage.Accepted);
    }

    public void StartPuzzle()
    {
        GameProgress.StartPuzzleForNpc(Npc, PuzzleScene);
    }
}
