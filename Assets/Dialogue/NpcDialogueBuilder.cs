using System;
using System.Collections.Generic;

/// <summary>
/// A single dialogue line with either a linear Next node, branching Choices, or an OnContinue action.
/// </summary>
public class SimpleDialogueNode
{
    public string Text;
    public SimpleDialogueNode Next;
    public List<SimpleDialogueChoice> Choices;
    public Action OnContinue;
}

public class SimpleDialogueChoice
{
    public string Text;
    public Action OnSelected;
    public SimpleDialogueNode Next;
}

/// <summary>
/// Builds the simple task -> puzzle -> snitch/don't-snitch dialogue flow for each NPC.
/// The 4th puzzle (Matching Button Eye / Loom) is intentionally not launched yet.
/// </summary>
public static class NpcDialogueBuilder
{
    public static bool TryBuild(string label, out string characterKey, out string displayName, out SimpleDialogueNode root)
    {
        switch (label)
        {
            case "npc_jar":
                characterKey = "jar";
                displayName = "JAR";
                root = BuildJarDialogue();
                return true;

            case "npc_pin":
                characterKey = "pin";
                displayName = "PIN";
                root = BuildPinDialogue();
                return true;

            case "npc_zip":
                characterKey = "zip";
                displayName = "ZIP";
                root = BuildZipDialogue();
                return true;

            case "npc_loom":
                characterKey = "loom";
                displayName = "LOOM";
                root = BuildLoomDialogue();
                return true;

            default:
                characterKey = null;
                displayName = null;
                root = null;
                return false;
        }
    }

    private static SimpleDialogueNode BuildJarDialogue()
    {
        var stage = GameProgress.GetNpcStage("jar");

        if (stage == GameProgress.NpcStage.NotStarted)
        {
            return new SimpleDialogueNode
            {
                Text = "Hey! My buttons got all mixed up. Can you sort them back into the jar?",
                Choices = new List<SimpleDialogueChoice>
                {
                    new SimpleDialogueChoice
                    {
                        Text = "Accept",
                        // The puzzle itself is started from the table at home
                        OnSelected = () => GameProgress.SetNpcStage("jar", GameProgress.NpcStage.Accepted),
                        Next = new SimpleDialogueNode
                        {
                            Text = "Great! Take the jar home and sort them on your table. No two-hole ones!"
                        }
                    },
                    new SimpleDialogueChoice
                    {
                        Text = "Maybe later",
                        Next = new SimpleDialogueNode
                        {
                            Text = "Alright, I'll be waiting here."
                        }
                    }
                }
            };
        }

        if (stage == GameProgress.NpcStage.Accepted)
        {
            return new SimpleDialogueNode
            {
                Text = "My buttons won't sort themselves. Use the table at your house."
            };
        }

        if (stage == GameProgress.NpcStage.PuzzleCompleted)
        {
            return new SimpleDialogueNode
            {
                Text = "Thanks for sorting my buttons! That was a huge help.",
                Next = new SimpleDialogueNode
                {
                    Text = "You should head down the path and see if Pin needs a hand.",
                    OnContinue = () => GameProgress.SetNpcStage("jar", GameProgress.NpcStage.Finished)
                }
            };
        }

        return new SimpleDialogueNode
        {
            Text = "Thanks again for sorting my buttons!"
        };
    }

    private static SimpleDialogueNode BuildPinDialogue()
    {
        var stage = GameProgress.GetNpcStage("pin");

        if (stage == GameProgress.NpcStage.NotStarted)
        {
            return new SimpleDialogueNode
            {
                Text = "Hey! I need this fabric cut to match the template. Can you help me out?",
                Choices = new List<SimpleDialogueChoice>
                {
                    new SimpleDialogueChoice
                    {
                        Text = "Accept",
                        Next = new SimpleDialogueNode
                        {
                            Text = "Awesome! Trace the shape carefully.",
                            OnContinue = () => GameProgress.StartPuzzleForNpc("pin", "CutoutShape")
                        }
                    },
                    new SimpleDialogueChoice
                    {
                        Text = "Maybe later",
                        Next = new SimpleDialogueNode
                        {
                            Text = "No problem, come back when you're ready."
                        }
                    }
                }
            };
        }

        if (stage == GameProgress.NpcStage.PuzzleCompleted)
        {
            return new SimpleDialogueNode
            {
                Text = "Nice work on the cutout! Say... what was Jar up to back there?",
                Choices = new List<SimpleDialogueChoice>
                {
                    new SimpleDialogueChoice
                    {
                        Text = "Snitch",
                        OnSelected = () =>
                        {
                            GameProgress.RecordSnitchChoice("jar", true);
                            GameProgress.SetNpcStage("pin", GameProgress.NpcStage.Finished);
                        },
                        Next = new SimpleDialogueNode
                        {
                            Text = "Heh, interesting. Good to know what Jar is doing."
                        }
                    },
                    new SimpleDialogueChoice
                    {
                        Text = "Don't snitch",
                        OnSelected = () =>
                        {
                            GameProgress.RecordSnitchChoice("jar", false);
                            GameProgress.SetNpcStage("pin", GameProgress.NpcStage.Finished);
                        },
                        Next = new SimpleDialogueNode
                        {
                            Text = "Keeping quiet, huh? Fair enough."
                        }
                    }
                }
            };
        }

        return new SimpleDialogueNode
        {
            Text = GameProgress.DidSnitchOn("jar")
                ? "Thanks for the cutout, and for the tip about Jar."
                : "Thanks again for helping with the cutout!"
        };
    }

    private static SimpleDialogueNode BuildZipDialogue()
    {
        var stage = GameProgress.GetNpcStage("zip");

        if (stage == GameProgress.NpcStage.NotStarted)
        {
            return new SimpleDialogueNode
            {
                Text = "My zipper is stuck and my stitching came loose. Can you patch me up?",
                Choices = new List<SimpleDialogueChoice>
                {
                    new SimpleDialogueChoice
                    {
                        Text = "Accept",
                        Next = new SimpleDialogueNode
                        {
                            Text = "Thanks! Follow the stitch patterns on the page.",
                            OnContinue = () => GameProgress.StartPuzzleForNpc("zip", "Stuck Zipper")
                        }
                    },
                    new SimpleDialogueChoice
                    {
                        Text = "Maybe later",
                        Next = new SimpleDialogueNode
                        {
                            Text = "Alright, I'll hang tight here."
                        }
                    }
                }
            };
        }

        if (stage == GameProgress.NpcStage.PuzzleCompleted)
        {
            return new SimpleDialogueNode
            {
                Text = "Much better, thanks! By the way... what was Pin up to earlier?",
                Choices = new List<SimpleDialogueChoice>
                {
                    new SimpleDialogueChoice
                    {
                        Text = "Snitch",
                        OnSelected = () =>
                        {
                            GameProgress.RecordSnitchChoice("pin", true);
                            GameProgress.SetNpcStage("zip", GameProgress.NpcStage.Finished);
                        },
                        Next = new SimpleDialogueNode
                        {
                            Text = "Whoa, really? I knew Pin was hiding something."
                        }
                    },
                    new SimpleDialogueChoice
                    {
                        Text = "Don't snitch",
                        OnSelected = () =>
                        {
                            GameProgress.RecordSnitchChoice("pin", false);
                            GameProgress.SetNpcStage("zip", GameProgress.NpcStage.Finished);
                        },
                        Next = new SimpleDialogueNode
                        {
                            Text = "Fair enough, I respect loyalty."
                        }
                    }
                }
            };
        }

        return new SimpleDialogueNode
        {
            Text = GameProgress.DidSnitchOn("pin")
                ? "Thanks for fixing me up—and for telling me about Pin."
                : "Thanks again for stitching me back up!"
        };
    }

    private static SimpleDialogueNode BuildLoomDialogue()
    {
        var stage = GameProgress.GetNpcStage("loom");
        bool zipDone = GameProgress.GetNpcStage("zip") != GameProgress.NpcStage.NotStarted;

        if (!zipDone)
        {
            return new SimpleDialogueNode
            {
                Text = "My task isn't ready just yet. Go help the others first!"
            };
        }

        if (stage != GameProgress.NpcStage.Finished)
        {
            return new SimpleDialogueNode
            {
                Text = "My task isn't ready yet, but since you just saw Zip... what was Zip up to?",
                Choices = new List<SimpleDialogueChoice>
                {
                    new SimpleDialogueChoice
                    {
                        Text = "Snitch",
                        OnSelected = () =>
                        {
                            GameProgress.RecordSnitchChoice("zip", true);
                            GameProgress.SetNpcStage("loom", GameProgress.NpcStage.Finished);
                        },
                        Next = new SimpleDialogueNode
                        {
                            Text = "Oh, really? That's good to know."
                        }
                    },
                    new SimpleDialogueChoice
                    {
                        Text = "Don't snitch",
                        OnSelected = () =>
                        {
                            GameProgress.RecordSnitchChoice("zip", false);
                            GameProgress.SetNpcStage("loom", GameProgress.NpcStage.Finished);
                        },
                        Next = new SimpleDialogueNode
                        {
                            Text = "Tight-lipped, I see. Alright then."
                        }
                    }
                }
            };
        }

        return new SimpleDialogueNode
        {
            Text = "My task still isn't ready yet—check back later!"
        };
    }
}
