#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// The Getting The Tool / Final Sequence's conversations, added by NPC Dialogue's "Add Final Sequence Lines" menu.
// Calling everyone to the fire unlocks once Carmela has seen the dried scale; asking all six sends Yaroslava over
// with her favour; distracting Murray is a timed conversation; and the accusation is three items presented in turn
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

        // Showing her the dried scale is the last step of the previous sequence, so it opens this one
        NPCDialogue.Choice huff = FirstChoice(npc.GetNode("scale_huff"));
        if (huff == null) return;
        if (huff.onChosen == null) huff.onChosen = new UnityEvent();
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(huff.onChosen, npc.UnlockForEveryone, CallId);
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
        // Her "Sure." is where she walks to the fire; that walk is wired by hand
        CallOver(npc, "Sure.");

        // Once all six have been asked, she comes over on her own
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

        SetUpApproach(npc);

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

        NPCDialogue.Choice giveUp = End("...");
        giveUp.greyAfterChosen = false;
        giveUp.salemThinks = "That got me nowhere. Maybe if I get him talking about his business...";
        Node(npc, "quiz_lose", "Hm. I'm afraid I have more pressing matters than idle chatter, detective.", "", giveUp);

        // Opened by Yaroslava's getaway, once she's lifted the contraption
        Then(npc, "lecture_end", "...and that's why nobody opens a sardine tin they didn't pack themselves. Listen to me, talking your ear off.", "lecture_leave");
        NPCDialogue.Choice leave = End("...");
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(leave.onChosen, npc.LockChoice, DistractId);
        Node(npc, "lecture_leave", "I better get going.", Salem, leave);
    }

    // Three items shown in turn, each unlocking the next, then the push toward the fire
    private static void AddAccusation(NPCDialogue npc)
    {
        Grabbable tin = FindItem("sardine");
        Grabbable powderTool = FindItem("powder");
        Grabbable scale = FindItem("scale");

        // Showing him the contraption after comparing the powders
        NPCDialogue.Choice start = End("...");
        start.salemThinks = "Time to lay it all out. The sardine tin first.";
        Lock(start, npc, SamePowderId);
        Unlock(start, npc, "accuse_1");
        Present(npc, powderTool, SamePowderId, "Look familiar?", "H-How did you get that?", "accuse_pockets");
        Then(npc, "accuse_pockets", "You need to watch your pockets. Why do you have this?", "accuse_concern", Salem);
        Then(npc, "accuse_concern", "That's... I... well... That's none of your concern, detective!", "accuse_see");
        Node(npc, "accuse_see", "We'll see about that.", Salem, start);

        // Evidence 1: the sardine tin and Zain
        NPCDialogue.Choice watch = End("...");
        watch.salemThinks = "Now the contraption. Show him what it makes.";
        Lock(watch, npc, "accuse_1");
        Unlock(watch, npc, "accuse_2");
        Present(npc, tin, "accuse_1",
            "Your greatest product is caviar and sardines and fish. It would make it easy for you to smuggle drugs into those tins.",
            "I don't know what you're talking about. No one in this hotel would know about such illicit activities.", "",
            Ask("But Zain does. He has a huge debt to the mafia selling these drugs, and he seems afraid of you, in particular.", "accuse_watch"));
        Node(npc, "accuse_watch", "He was stealing my watch!", "", watch);

        // Evidence 2: the contraption and the sardine tin. His reaction to the dried scale is set aside, so
        // showing it next opens evidence 3
        NPCDialogue.Choice silent = End("...");
        silent.salemThinks = "And the scale. Where it comes from is the whole point.";
        Lock(silent, npc, "accuse_2");
        Lock(silent, npc, FishScaleReturnLines.DriedId);
        Unlock(silent, npc, "accuse_3");
        Present(npc, powderTool, "accuse_2",
            "This tool, your tool, converts the weird scale into the powder. The same powder in one of the sardine tins.",
            "...", "",
            Ask("You have this tool because you are making drugs to sell, as it's your mafia's greatest asset.", "accuse_silent"));
        Node(npc, "accuse_silent", "...", "", silent);

        // Evidence 3: the fish scale and the fire. Its last choice starts dragging him over, wired by hand
        NPCDialogue.Choice grab = End("(Grab him)");
        Lock(grab, npc, "accuse_3");
        Present(npc, scale, "accuse_3",
            "To make the drugs, though, you need access to this particular fish scale. Where does it come from?",
            "...I don't know.", "",
            Ask("I think you do. (Point to the Merman in the bestiary) This is a merman scale. It dries out near excessive heat. And you won't stand near the fire...", "accuse_merman"));
        Node(npc, "accuse_merman", "A merman?! P-Preposterous! You have no proof.", "",
            Ask("Then stand near the fire!", "drag_stop"));
        Then(npc, "drag_stop", "STOP! What are you doing?", "drag_warm");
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

    // Yaroslava walks up and opens her conversation herself, once everyone has been asked
    private static void SetUpApproach(NPCDialogue npc)
    {
        NPCFollowPlayer follow = npc.GetComponentInParent<NPCFollowPlayer>();
        if (follow == null) follow = npc.GetComponentInChildren<NPCFollowPlayer>();
        if (follow == null) follow = UnityEditor.Undo.AddComponent<NPCFollowPlayer>(npc.gameObject);

        var serialized = new UnityEditor.SerializedObject(follow);
        serialized.FindProperty("style").enumValueIndex = (int)NPCFollowPlayer.Style.Approach;
        serialized.FindProperty("distance").floatValue = 1.8f;
        serialized.FindProperty("conversationNode").stringValue = "distract";
        serialized.FindProperty("startOnSceneStart").boolValue = false;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameCondition called = FindOrMakeCalled();
        if (called.onAllDone == null) called.onAllDone = new UnityEvent();
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(called.onAllDone, follow.StartFollowing);
        UnityEditor.EditorUtility.SetDirty(called);
        UnityEditor.EditorUtility.SetDirty(follow);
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
