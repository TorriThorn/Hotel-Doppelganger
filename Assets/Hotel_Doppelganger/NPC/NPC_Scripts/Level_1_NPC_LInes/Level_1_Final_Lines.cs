#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// The Getting The Tool / Final Sequence's conversations, added by NPC Dialogue's "Add Final Sequence Lines" menu.
// Calling everyone to the fire unlocks once the Merman has been worked out (Add Accusation Lines); asking Yaroslava
// leads straight into her favour; distracting Murray is a timed conversation. Showing Murray the powder, or accusing
// him while carrying it, starts his reveal, which Add Accusation Lines fills in
public static class FinalSequenceLines
{
    public const string CallId = "call_fire";
    public const string DistractId = "distract";
    public const string SamePowderId = "same_powder";
    private const string CallLine = "Can you come over here for a second?";
    private const string BackText = "I had other questions.";
    private const string Salem = "Salem";
    private const string CalledName = "Called Everyone To The Fire";
    private const float AnswerTime = 8f;

    private static readonly string[] Cast = { "Helena", "James", "Carmela", "Zain", "Murray", "Yaroslava" };

    private delegate void Writer(NPCDialogue npc);

    private static readonly Dictionary<string, Writer> Writers = new Dictionary<string, Writer>(StringComparer.OrdinalIgnoreCase)
    {
        { "Helena", Helena },
        { "James", James },
        { "Carmela", Carmela },
        { "Zain", Zain },
        { "Murray", Murray },
        { "Yaroslava", Yaroslava }
    };

    // False if the NPC Name isn't one of the six, or the lines are already there
    public static bool AddTo(NPCDialogue npc)
    {
        if (npc == null || !Writers.TryGetValue(npc.npcName?.Trim() ?? string.Empty, out Writer write)) return false;
        if (HasLines(npc)) return false;

        write(npc);
        return true;
    }

    private static void Helena(NPCDialogue npc)
    {
        CallOver(npc, "It's too hot, and it stinks over there!");
    }

    private static void Zain(NPCDialogue npc)
    {
        CallOver(npc, "Ugh? Why do you think I ran here?");
    }

    private static void Carmela(NPCDialogue npc)
    {
        CallOver(npc, "I'm already here.");
    }

    private static void James(NPCDialogue npc)
    {
        CallOver(npc, "I'm not hanging out with the riffraff. And it's too hot.", "call_zain");
        Node(npc, "call_zain", "Of course he says that...", "Zain", End("..."));
    }

    private static void Murray(NPCDialogue npc)
    {
        CallOver(npc, "Do you see this suit? It's practically boiling in here already. I'm not going over there.");
        AddDistraction(npc);
        AddAccusation(npc);
    }

    private static void Yaroslava(NPCDialogue npc)
    {
        // Her "Sure." is where she walks to the fire; that walk is wired by hand. Her favour follows straight on
        CallOver(npc, "Sure.", "distract");

        Then(npc, "distract", "You look a little tired there, sonny. Investigation wearing you thin?", "distract_2");
        Then(npc, "distract_2", "This is a delicate process, old lady.", "distract_3", Salem);
        Then(npc, "distract_3", "The only thing delicate is your nonexistent mustache.", "distract_4");
        Then(npc, "distract_4", "(sighs) What do you want, Yaroslava?", "distract_5", Salem);
        Then(npc, "distract_5", "(looking shifty) Can you distract Murray for me? I'll make it worth your while.", "distract_6");

        NPCDialogue.Choice leave = End("...");
        leave.salemThinks = "The heck was that about?";
        Node(npc, "distract_6", "What-?", Salem, leave);

        NPCDialogue murray = FindNpc("Murray");
        if (murray != null) UnityEditor.Events.UnityEventTools.AddStringPersistentListener(leave.onChosen, murray.UnlockChoice, DistractId);

        // After she's pickpocketed Murray. Her start node is switched to "stolen" by hand, once she's done it
        Then(npc, "stolen", "So what happened?", "stolen_2", Salem);
        Then(npc, "stolen_2", "Nothing, sonny.", "stolen_3");
        Then(npc, "stolen_3", "You took something from Murray.", "stolen_4", Salem);
        Then(npc, "stolen_4", "No I didn't.", "stolen_5");
        Then(npc, "stolen_5", "Yes you did.", "stolen_6", "Carmela");
        Then(npc, "stolen_6", "Quiet, you!", "stolen_7");
        Then(npc, "stolen_7", "Give it to me.", "stolen_8", Salem);
        Then(npc, "stolen_8", "What are you gonna do if I don't? Arrest me?", "stolen_9");
        Then(npc, "stolen_9", "...Yes.", "stolen_10", Salem);
        Then(npc, "stolen_10", "(scowls) Just let me use it first...", "stolen_11");
        Then(npc, "stolen_11", "Give it here!", "stolen_12", Salem);
        Then(npc, "stolen_12", "Fine! But you did help, so I promised I'd make it worth your while...", "stolen_13");
        Then(npc, "stolen_13", "Thanks?", "stolen_14", Salem);

        // Its On Chosen is where the contraption goes into the inventory
        NPCDialogue.Choice handOver = End("...");
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(handOver.onChosen, npc.SetStartNode, LevelOneLines.StartNode);
        Node(npc, "stolen_14", "Now get out of here!", "", handOver);
    }

    // A timed conversation: wrong answers or running out of time end it, and the player can simply try again
    private static void AddDistraction(NPCDialogue npc)
    {
        npc.eventDialogue.Add(new NPCDialogue.EventDialogue
        {
            unlockId = DistractId,
            text = "Murray, I have a couple more questions for you.",
            npcReply = "",
            backText = "",
            nextNode = "quiz_1",
            greyAfterChosen = false
        });

        Timed(npc, "quiz_1", "Ask away.",
            Retry("Why do you keep watching Zain?", "quiz_lose"),
            Retry("Are you sure you don't want to relax by the fire?", "quiz_lose"),
            Retry("What is your biggest selling product?", "quiz_2"));
        Timed(npc, "quiz_2", "Why, packaged caviar! Customers love my unique branding.",
            Retry("Packaged? That can't be that good.", "quiz_lose"),
            Retry("What about fish with unusual scales?", "quiz_lose"),
            Retry("Caviar? You must be by the waterfront a lot then.", "quiz_3"));
        Timed(npc, "quiz_3", "Of course! We have a premium spot with the clearest waters and freshest fish.",
            Retry("You work a lot with fish, huh?", "quiz_lose"),
            Retry("You ever put anything else in those packages?", "quiz_lose"),
            Retry("How do you package fish so that they remain fresh?", "quiz_win"));

        // Its On Chosen starts the lecture and Yaroslava's pickpocketing, wired by hand
        Node(npc, "quiz_win", "Oh, let me tell you...", "", End("(Nod along)"));

        NPCDialogue.Choice giveUp = End(GiveUpText);
        giveUp.greyAfterChosen = false;
        giveUp.salemThinks = GiveUpThought;
        Node(npc, "quiz_lose", LoseLine, "", giveUp);

        // Opened by Yaroslava's getaway, once she's lifted the contraption
        Then(npc, "lecture_end", "...and that's why nobody opens a sardine tin they didn't pack themselves. Listen to me, talking your ear off.", "lecture_leave");
        NPCDialogue.Choice leave = End("...");
        leave.salemThinks = PleasedThought;
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(leave.onChosen, npc.LockChoice, DistractId);
        Node(npc, "lecture_leave", "I better get going.", Salem, leave);
    }

    private const string LoseLine = "Detective, don't you have better things to do than ask trivial questions?";
    private const string GiveUpText = "Well, there goes that.";
    private const string GiveUpThought = "Yaroslava looks even more grumpy now.";
    private const string PleasedThought = "Yaroslava looks pleased with herself.";

    // Brings an existing distraction up to the latest wording, keeping anything wired to it
    public static void SyncDistraction(NPCDialogue npc)
    {
        NPCDialogue.Node lose = npc.GetNode("quiz_lose");
        NPCDialogue.Choice giveUp = FirstChoice(lose);
        if (lose != null) lose.npcText = LoseLine;
        if (giveUp != null)
        {
            giveUp.text = GiveUpText;
            giveUp.salemThinks = GiveUpThought;
        }

        NPCDialogue.Choice leave = FirstChoice(npc.GetNode("lecture_leave"));
        if (leave != null) leave.salemThinks = PleasedThought;
    }

    // Showing him the powder starts the reveal. What follows his "none of your concern" comes from Add Accusation Lines
    private static void AddAccusation(NPCDialogue npc)
    {
        Grabbable powderTool = FindItem("powder");
        Present(npc, powderTool, SamePowderId, "Look familiar?", "H-How did you get that?", "accuse_pockets");
        Then(npc, "accuse_pockets", "You need to watch your pockets. Why do you have this?", "accuse_concern", Salem);
        Node(npc, "accuse_concern", "That's... I... well... That's none of your concern, detective!", "");

        // Its last choice starts dragging him over, wired by hand
        NPCDialogue.Choice grab = End("(Grab him)");
        Then(npc, "drag_stop", "STOP! What are you doing, detective?!", "drag_warm");
        Node(npc, "drag_warm", "Getting you to warm up!", Salem, grab);

        // After he's changed and run from the fire. His start node is switched to "arrest" by hand
        Then(npc, "arrest", "You are under arrest!", "arrest_2", Salem);
        Then(npc, "arrest_2", "Damn it, detective! I did not kill Geno! He was a great client of mine! He invented that tool and gave it to me in good business!", "arrest_3");
        Then(npc, "arrest_3", "Good business can always fall through, fish man. Enough to chase after and kill your clients. Zain would know.", "arrest_4", Salem);
        Then(npc, "arrest_4", "HMPF! Did you even see the body? Does it look like I can split someone in half? I have fins, detective. Fins!", "arrest_5");
        Then(npc, "arrest_5", "So why does Geno's body have your scale?", "arrest_6", Salem);

        // Its On Chosen ends the level, wired by hand
        Node(npc, "arrest_6", "(calming down) *Sigh* Okay, listen. Let me tell you what really happened tonight...", "", End("..."));
    }

    // Every NPC's answer to being called to the fire ticks them off the list
    private static void CallOver(NPCDialogue npc, string reply, string next = "")
    {
        var entry = new NPCDialogue.EventDialogue
        {
            unlockId = CallId,
            showInNode = LevelOneLines.StartNode,
            text = CallLine,
            npcReply = reply,
            backText = string.IsNullOrEmpty(next) ? BackText : "",
            nextNode = next,
            onChosen = new UnityEvent()
        };
        npc.eventDialogue.Add(entry);

        GameCondition called = FindOrMakeCalled();
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(entry.onChosen, called.Done, npc.npcName.Trim());
        UnityEditor.EditorUtility.SetDirty(called);
        HideOnceAsked(npc, entry);
    }

    // Once they've answered, the line goes away for them instead of staying greyed out. It's also kept to their
    // usual opening, so it can't turn up partway through other questioning
    private static bool HideOnceAsked(NPCDialogue npc, NPCDialogue.EventDialogue entry)
    {
        bool changed = false;
        if (string.IsNullOrWhiteSpace(entry.showInNode))
        {
            entry.showInNode = LevelOneLines.StartNode;
            changed = true;
        }

        if (entry.onChosen == null) entry.onChosen = new UnityEvent();

        for (int i = 0; i < entry.onChosen.GetPersistentEventCount(); i++)
        {
            if (entry.onChosen.GetPersistentTarget(i) == npc && entry.onChosen.GetPersistentMethodName(i) == nameof(NPCDialogue.LockChoice)) return changed;
        }

        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(entry.onChosen, npc.LockChoice, CallId);
        return true;
    }

    // For scenes whose lines were added before this, fixes every NPC at once
    [UnityEditor.MenuItem("CONTEXT/NPCDialogue/Hide Come Over Line Once Asked")]
    private static void HideCallLines(UnityEditor.MenuCommand command)
    {
        int fixedCount = 0;
        foreach (NPCDialogue npc in UnityEngine.Object.FindObjectsByType<NPCDialogue>(FindObjectsInactive.Include))
        {
            foreach (NPCDialogue.EventDialogue entry in npc.eventDialogue)
            {
                if (entry == null || entry.text != CallLine) continue;

                UnityEditor.Undo.RecordObject(npc, "Hide Come Over Line Once Asked");
                if (!HideOnceAsked(npc, entry)) continue;

                UnityEditor.EditorUtility.SetDirty(npc);
                fixedCount++;
            }
        }

        UnityEditor.EditorUtility.DisplayDialog("Hide Come Over Line Once Asked", fixedCount + " NPC(s) updated.", "OK");
    }

    private static GameCondition FindOrMakeCalled()
    {
        foreach (GameCondition existing in UnityEngine.Object.FindObjectsByType<GameCondition>(FindObjectsInactive.Include))
        {
            if (existing.name == CalledName) return existing;
        }

        var made = new GameObject(CalledName).AddComponent<GameCondition>();
        UnityEditor.Undo.RegisterCreatedObjectUndo(made.gameObject, "Add " + CalledName);

        var serialized = new UnityEditor.SerializedObject(made);
        UnityEditor.SerializedProperty steps = serialized.FindProperty("steps");
        steps.ClearArray();
        for (int i = 0; i < Cast.Length; i++)
        {
            steps.InsertArrayElementAtIndex(i);
            steps.GetArrayElementAtIndex(i).stringValue = Cast[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return made;
    }

    // Accusing Murray while carrying the finished contraption shows it to him and starts his reveal, the same as
    // presenting it. Without it he still brushes the accusation off
    public static bool AddAccuseWithTool(NPCDialogue murray)
    {
        NPCDialogue.EventDialogue accuse = murray.eventDialogue.Find(entry => entry != null && entry.text == AccusationLines.AccuseLine && entry.requiredItem == null);
        Grabbable powderTool = FindItem("powder");
        if (accuse == null || powderTool == null) return false;

        accuse.ifCarrying = powderTool;
        accuse.ifCarryingNode = "accuse_tool";

        murray.nodes.RemoveAll(node => node != null && (node.id == "accuse_tool" || node.id == "accuse_tool_2" || node.id == "accuse_tool_3"));
        Then(murray, "accuse_tool", "A merman? P-Preposterous! On what grounds, detective?", "accuse_tool_2");
        Then(murray, "accuse_tool_2", "On these grounds. Look familiar?", "accuse_tool_3", Salem);
        Then(murray, "accuse_tool_3", "H-How did you get that?", "accuse_pockets");
        return true;
    }

    // Brings a scene whose lines were added before these changes up to date: asking Yaroslava over goes straight into
    // her favour instead of waiting for all six, and accusing Murray with the contraption starts his reveal
    [UnityEditor.MenuItem("CONTEXT/NPCDialogue/Update Yaroslava And Murray Shortcuts")]
    private static void UpdateShortcuts(UnityEditor.MenuCommand command)
    {
        string report = "";

        NPCDialogue yaroslava = FindNpc("Yaroslava");
        NPCDialogue.EventDialogue call = yaroslava != null ? yaroslava.eventDialogue.Find(entry => entry != null && entry.text == CallLine) : null;
        if (call != null)
        {
            UnityEditor.Undo.RecordObject(yaroslava, "Update Yaroslava And Murray Shortcuts");
            call.nextNode = "distract";
            call.backText = "";
            UnityEditor.EditorUtility.SetDirty(yaroslava);
            int removed = StopWaitingForEveryone(yaroslava);
            report += "Yaroslava: her favour now follows \"Sure.\" (" + removed + " old trigger(s) removed).\n";
        }
        else report += "Yaroslava: no \"come over\" line found. Run Add Final Sequence Lines first.\n";

        NPCDialogue murray = FindNpc("Murray");
        if (murray != null)
        {
            UnityEditor.Undo.RecordObject(murray, "Update Yaroslava And Murray Shortcuts");
            bool added = AddAccuseWithTool(murray);
            UnityEditor.EditorUtility.SetDirty(murray);
            report += added ? "Murray: accusing him while carrying the contraption now starts his reveal.\n"
                            : "Murray: no accusation line or no item with \"powder\" in its name found. Run Add Accusation Lines first.\n";
        }

        UnityEditor.EditorUtility.DisplayDialog("Update Yaroslava And Murray Shortcuts", report, "OK");
    }

    // Yaroslava's "Can you come over here for a second?" is the only way into her favour, and it used to vanish the
    // moment it was asked. If the plan then went wrong, the player could never start it again. Now it stays until
    // the plan has worked (Murray's lecture ends), losing Murray's quiz never locks the distraction, and the Getting
    // The Tool chapter in Chapter Skip unlocks the line for everyone
    [UnityEditor.MenuItem("CONTEXT/NPCDialogue/Fix Yaroslava's Plan Soft Lock")]
    private static void FixYaroslavaPlan(UnityEditor.MenuCommand command)
    {
        const string title = "Fix Yaroslava's Plan Soft Lock";
        NPCDialogue yaroslava = FindNpc("Yaroslava");
        NPCDialogue murray = FindNpc("Murray");
        if (yaroslava == null || murray == null)
        {
            UnityEditor.EditorUtility.DisplayDialog(title, "Couldn't find an NPC named " + (yaroslava == null ? "Yaroslava" : "Murray") + ".", "OK");
            return;
        }

        UnityEditor.Undo.RecordObject(yaroslava, title);
        UnityEditor.Undo.RecordObject(murray, title);
        var report = new List<string>();

        // 1. Her come over line no longer hides itself when asked
        int unhidden = 0;
        foreach (NPCDialogue.EventDialogue entry in yaroslava.eventDialogue)
        {
            if (entry == null || entry.text != CallLine) continue;

            entry.greyAfterChosen = false;
            unhidden += RemoveRows(entry.onChosen, yaroslava, nameof(NPCDialogue.LockChoice));
        }
        report.Add(unhidden > 0
            ? "Yaroslava: \"" + CallLine + "\" stays until her plan has worked (" + unhidden + " hiding row(s) removed)."
            : "Yaroslava: her \"" + CallLine + "\" line had nothing hiding it.");

        // 2. Hidden only once the plan has worked
        NPCDialogue.Choice lectureOver = FirstChoice(murray.GetNode("lecture_leave"));
        if (lectureOver == null) report.Add("Murray: no lecture_leave node found, so Yaroslava's line is never hidden. Run Add Final Sequence Lines first.");
        else if (HasRow(lectureOver.onChosen, yaroslava, nameof(NPCDialogue.LockChoice))) report.Add("Murray: lecture_leave already hides Yaroslava's line.");
        else
        {
            Lock(lectureOver, yaroslava, CallId);
            report.Add("Murray: when his lecture ends (lecture_leave), Yaroslava's line is hidden.");
        }

        // 3. A lost quiz can always be tried again
        NPCDialogue.Choice giveUp = FirstChoice(murray.GetNode("quiz_lose"));
        int relocks = giveUp != null ? RemoveRows(giveUp.onChosen, murray, nameof(NPCDialogue.LockChoice)) : 0;
        if (giveUp != null) giveUp.greyAfterChosen = false;
        report.Add(relocks > 0
            ? "Murray: losing the quiz no longer locks the distraction (" + relocks + " row(s) removed)."
            : "Murray: losing the quiz already leaves the distraction open.");

        NPCDialogue.EventDialogue distract = murray.eventDialogue.Find(entry => entry != null && entry.unlockId == DistractId);
        if (distract != null) distract.greyAfterChosen = false;

        UnityEditor.EditorUtility.SetDirty(yaroslava);
        UnityEditor.EditorUtility.SetDirty(murray);

        ChapterSkip skip = UnityEngine.Object.FindAnyObjectByType<ChapterSkip>(FindObjectsInactive.Include);
        report.Add(skip != null ? skip.MakeToolChapterUnlockCalls(yaroslava, CallId) : "Chapter Skip: none in this scene.");

        UnityEditor.EditorUtility.DisplayDialog(title, string.Join("\n\n", report), "OK");
    }

    // Removes every row calling that method on that object, e.g. every LockChoice on Yaroslava
    private static int RemoveRows(UnityEvent rows, UnityEngine.Object target, string method)
    {
        if (rows == null) return 0;

        int removed = 0;
        for (int i = rows.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            if (rows.GetPersistentTarget(i) != target || rows.GetPersistentMethodName(i) != method) continue;

            UnityEditor.Events.UnityEventTools.RemovePersistentListener(rows, i);
            removed++;
        }
        return removed;
    }

    private static bool HasRow(UnityEvent rows, UnityEngine.Object target, string method)
    {
        if (rows == null) return false;
        for (int i = 0; i < rows.GetPersistentEventCount(); i++)
        {
            if (rows.GetPersistentTarget(i) == target && rows.GetPersistentMethodName(i) == method) return true;
        }
        return false;
    }

    // Takes out the old "once everyone's been asked, Yaroslava walks up" trigger so her favour can't play twice
    private static int StopWaitingForEveryone(NPCDialogue yaroslava)
    {
        int removed = 0;
        foreach (GameCondition called in UnityEngine.Object.FindObjectsByType<GameCondition>(FindObjectsInactive.Include))
        {
            if (called.name != CalledName || called.onAllDone == null) continue;

            UnityEditor.Undo.RecordObject(called, "Update Yaroslava And Murray Shortcuts");
            for (int i = called.onAllDone.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                if (!(called.onAllDone.GetPersistentTarget(i) is NPCFollowPlayer follow)) continue;
                if (follow.GetComponentInChildren<NPCDialogue>() != yaroslava && follow.GetComponentInParent<NPCDialogue>() != yaroslava) continue;

                UnityEditor.Events.UnityEventTools.RemovePersistentListener(called.onAllDone, i);
                removed++;
            }
            UnityEditor.EditorUtility.SetDirty(called);
        }
        return removed;
    }

    private static void Present(NPCDialogue npc, Grabbable item, string unlockId, string says, string reply, string next,
        params NPCDialogue.Choice[] choices)
    {
        npc.eventDialogue.Add(new NPCDialogue.EventDialogue
        {
            mainReaction = true,
            unlockId = unlockId,
            text = says,
            requiredItem = item,
            npcReply = reply,
            backText = "",
            nextNode = next,
            choices = new List<NPCDialogue.Choice>(choices)
        });
    }

    private static void Lock(NPCDialogue.Choice choice, NPCDialogue npc, string id) =>
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(choice.onChosen, npc.LockChoice, id);

    private static void Unlock(NPCDialogue.Choice choice, NPCDialogue npc, string id) =>
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(choice.onChosen, npc.UnlockChoice, id);

    private static void Timed(NPCDialogue npc, string id, string says, params NPCDialogue.Choice[] choices)
    {
        npc.nodes.Add(new NPCDialogue.Node
        {
            id = id,
            npcText = says,
            timeLimit = AnswerTime,
            timeoutNode = "quiz_lose",
            choices = new List<NPCDialogue.Choice>(choices)
        });
    }

    private static void Node(NPCDialogue npc, string id, string says, string speaker, params NPCDialogue.Choice[] choices)
    {
        npc.nodes.Add(new NPCDialogue.Node
        {
            id = id,
            npcText = says,
            speaker = speaker,
            choices = new List<NPCDialogue.Choice>(choices)
        });
    }

    // Two lines in a row with nothing for Salem to choose in between
    private static void Then(NPCDialogue npc, string id, string says, string next, string speaker = "")
    {
        npc.nodes.Add(new NPCDialogue.Node
        {
            id = id,
            npcText = says,
            speaker = speaker,
            thenNode = next
        });
    }

    private static NPCDialogue.Choice Ask(string text, string next) =>
        new NPCDialogue.Choice { text = text, nextNode = next, onChosen = new UnityEvent() };

    // A quiz answer that stays pickable, so a lost round can be played again the same way
    private static NPCDialogue.Choice Retry(string text, string next) =>
        new NPCDialogue.Choice { text = text, nextNode = next, greyAfterChosen = false, onChosen = new UnityEvent() };

    private static NPCDialogue.Choice End(string text) =>
        new NPCDialogue.Choice { text = text, endConversation = true, onChosen = new UnityEvent() };

    private static NPCDialogue.Choice FirstChoice(NPCDialogue.Node node) =>
        node != null && node.choices != null && node.choices.Count > 0 ? node.choices[0] : null;

    private static bool HasLines(NPCDialogue npc)
    {
        foreach (NPCDialogue.EventDialogue entry in npc.eventDialogue)
        {
            if (entry != null && entry.text == CallLine) return true;
        }
        return false;
    }

    // By Item Name, e.g. "sardine" finds the Sardine Tin
    private static Grabbable FindItem(string part)
    {
        foreach (Grabbable item in UnityEngine.Object.FindObjectsByType<Grabbable>(FindObjectsInactive.Include))
        {
            if (item.DisplayName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return item;
        }
        return null;
    }

    private static NPCDialogue FindNpc(string npcName)
    {
        foreach (NPCDialogue npc in UnityEngine.Object.FindObjectsByType<NPCDialogue>(FindObjectsInactive.Include))
        {
            if (string.Equals(npc.npcName?.Trim(), npcName, StringComparison.OrdinalIgnoreCase)) return npc;
        }
        return null;
    }
}
#endif
