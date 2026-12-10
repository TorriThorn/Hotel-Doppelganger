#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// The updated script's accusations, added by NPC Dialogue's "Add Accusation Lines" menu. Run it on all six after the
// Final Sequence Lines. Catching Carmela's Siren lie leads to working out the Merman in the journal, which opens the
// Merman accusation on everyone and calling everyone to the fire. Accusing Helena is a Game Over. Murray's reveal is
// three Contradictions in a row, ending with him dragged to the fire. Older versions of these lines are replaced
public static class AccusationLines
{
    public const string AccuseId = "accuse_merman";
    public const string AccuseLine = "You are a merman, hiding in plain sight, and are under arrest for the murder of Geno Jones.";
    private const string MoreProof = "I need more proof.";
    private const string Salem = "Salem";
    private const string WrongPair = "(It needs to contradict.)";

    private const string SirenName = "Carmela Siren Lie";
    private const string DeductionName = "Which Monster Did Carmela See";
    private const string SupplyName = "Murray Supply Lie";
    private const string CoastName = "Murray Coast Lie";
    private const string FireName = "Murray Fire Proof";
    private const string GameOverName = "Wrong Accusation Game Over";

    private const string CarmelaConfession =
        "...Fine. I saw scales like that once, on the sea coast. They belong to a Siren. It was a strange sight, seeing a creature like that, singing all night. Its scales were greenish-blue like this one.";

    private const string MurrayStatement =
        "Fine. The tool is mine, yes. I use it to [grind the supply to powder] and sell it to customers through [sardine tins]. I'm a [businessman], detective, not a saint. [I don't know what the supply actually is]. It comes [prepackaged]. I only grind and ship it. [From a distributor inland].";

    private const string DetectiveNotes =
        "• [Zain knows about the drug powder]. Has a huge debt to the mafia selling these drugs\n" +
        "• [Strange smell in room], especially on the fireplace side\n" +
        "• [Murray's business is selling sardines] and other fish in tins\n" +
        "• [Zain is scared of Murray] -> Possible shakedown?\n" +
        "• [Helena, James, and Murray are avoiding the fireplace]\n" +
        "• [Strange tool converts Merman fish scales to drug powder]\n" +
        "• [Murray is avoiding the fireplace]";

    private const string MermanEntry =
        "Aquatic creatures that [live near coastal cities]. They [sneak into people's homes] and eat them alive. They [appear human during the day] and only reveal their true nature at night. Have the upper head/body of a fish and the lower body of a man. Like their siren cousins, they [sing but only at night]. Has [greenish-blue scales]. Susceptible to [perfume] and drying out in extreme heat ([fire dries out the best]).";

    private delegate void Writer(NPCDialogue npc);

    private static readonly Dictionary<string, Writer> Writers = new Dictionary<string, Writer>(StringComparer.OrdinalIgnoreCase)
    {
        { "Helena", Helena },
        { "James", npc => Dismiss(npc, "Are you mad?") },
        { "Carmela", Carmela },
        { "Zain", npc => Dismiss(npc, "Huh???") },
        { "Murray", Murray },
        { "Yaroslava", npc => Dismiss(npc, "*Snorts*") }
    };

    // False if the NPC Name isn't one of the six, or the lines are already there
    public static bool AddTo(NPCDialogue npc)
    {
        if (npc == null || !Writers.TryGetValue(npc.npcName?.Trim() ?? string.Empty, out Writer write)) return false;
        if (HasLines(npc)) return false;

        write(npc);
        return true;
    }

    // Everyone but Helena brushes it off
    private static void Dismiss(NPCDialogue npc, string reply)
    {
        npc.eventDialogue.Add(new NPCDialogue.EventDialogue
        {
            unlockId = AccuseId,
            text = AccuseLine,
            npcReply = reply,
            backText = "",
            choices = new List<NPCDialogue.Choice> { End(MoreProof) }
        });
    }

    // She's the wrong monster, and the last thing Salem hears. Her Wendigo art is swapped in by hand
    private static void Helena(NPCDialogue npc)
    {
        NPCDialogue.Choice last = End("...");
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(last.onChosen, FindOrMakeGameOver().Play);

        npc.eventDialogue.Add(new NPCDialogue.EventDialogue
        {
            unlockId = AccuseId,
            text = AccuseLine,
            npcReply = "Detective, how could you be so wrong?",
            backText = "",
            choices = new List<NPCDialogue.Choice> { last }
        });
    }

    private static void Carmela(NPCDialogue npc)
    {
        Dismiss(npc, "I don't want anything to do with those creatures!");
        ShortenDriedScaleReaction(npc);

        // Accuse2: her confession, and the journal's Siren entry that gives the lie away
        Contradiction siren = FindOrMakePuzzle(SirenName, out bool newSiren);
        siren.SetUp(
            new Contradiction.Statement("Carmela",
                "...Fine. I saw scales like that once, on the [sea coast]. They belong to a [Siren]. It was a strange sight, seeing a creature like that, [singing all night]. Its scales were [greenish-blue] like this one.",
                "greenish-blue") { portrait = npc.DialoguePortrait },
            new Contradiction.Statement("Monster Journal: Siren",
                "Aquatic creatures of deadly beauty. They sing ghostly songs to [lure sailors off their ships] and feed on their corpses. Have the upper body of a woman and the lower body of a fish. Have [silver scales]. Can hear them [singing both day and night]. Susceptible to sound disruptions and freezing.",
                "silver scales"),
            "(Sirens have silver scales. The one she saw was greenish-blue...)");
        if (newSiren) PickUpAt(siren, npc, "siren_lie");
        UnityEditor.EditorUtility.SetDirty(siren);

        NPCDialogue.Choice notes = End("A siren, huh...? Let me look at my notes.");
        Lock(notes, npc, FishScaleReturnLines.ConfessId);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(notes.onChosen, siren.Open);
        npc.eventDialogue.Add(new NPCDialogue.EventDialogue
        {
            unlockId = FishScaleReturnLines.ConfessId,
            text = "You definitely know something about this scale, and the monster it comes from. Confess.",
            npcReply = CarmelaConfession,
            backText = "",
            choices = new List<NPCDialogue.Choice> { notes }
        });

        // Deduction1: waits for the journal to be opened, then picks out the Merman
        Contradiction deduction = MakeDeduction(npc);
        NPCDialogue.Choice done = End("...");
        done.salemThinks = "If it's not a siren, then it should be... I need to look at the journal and figure this out, now.";
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(done.onChosen, npc.SetStartNode, LevelOneLines.StartNode);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(done.onChosen, deduction.OpenWhenJournalOpens);

        Then(npc, "siren_lie", "Sirens have silver scales, so this one can't belong to them. Why are you lying?", "siren_done", Salem);
        Node(npc, "siren_done", "Ugh, fine! It's not a siren. But you don't want to deal with the monster it belongs to, detective. At least I certainly don't, so I'm done here.", "", done);
    }

    // Her reaction to the dried scale now stops at "...Nothing.", which opens the accusation
    private static void ShortenDriedScaleReaction(NPCDialogue npc)
    {
        foreach (NPCDialogue.EventDialogue entry in npc.eventDialogue)
        {
            if (entry == null || entry.requiredItem == null || entry.npcReply == null || !entry.npcReply.Contains("I knew it")) continue;

            entry.npcReply = "(gasps) I knew it.";
            if (entry.choices.Count == 0) entry.choices.Add(Ask("Knew what?", "scale_nothing"));
            else entry.choices[0].nextNode = "scale_nothing";
        }

        foreach (string old in new[] { "scale_knew", "scale_mine", "scale_no", "scale_huff", "scale_nothing" }) RemoveNode(npc, old);
        Node(npc, "scale_nothing", "(hesitant) ...Nothing.", "", FishScaleReturnLines.NothingChoice(npc));
    }

    private static Contradiction MakeDeduction(NPCDialogue carmela)
    {
        Contradiction deduction = FindOrMakePuzzle(DeductionName, out bool made);
        deduction.SetUp(
            new Contradiction.Statement("Monster Journal: Marid",
                "Water Jinn of rebellious nature. Can create [storms of massive destruction], sometimes on the level of typhoons or hurricanes. Shapeshifts between humanoid, scaled serpent, and ghostly creature. Has [greenish-blue scales]. Always leaves a [water trail] in their wake. [Awful singing voice] to annoy their victims. Susceptible to strong binding magic and freezing.",
                ""),
            new Contradiction.Statement("Monster Journal: Merman",
                "Aquatic creatures that ravage [coastal towns] by sneaking into people's homes, stealing their food, and eating them alive. They [appear human during the day] and only reveal their true nature at night. Have the upper head/body of a fish and the lower body of a man. Like their siren cousins, they [sing but only at night]. Has [greenish-blue scales]. Susceptible to [perfume] and drying out in extreme heat.",
                ""),
            "!!! Carmela saw a Merman! We've got a Merman in this room!");
        deduction.SetUpText("Which monster did Carmela see?",
            "Carmela: \"...singing all night. Its scales were greenish-blue like this one.\"   Click the details that match what she saw.",
            "MERMAN");

        const string sameScales = "(The creature Carmela saw had greenish-blue scales, but so do other monsters.)";
        deduction.SetUpClues("(That's not relevant.)",
            new Contradiction.Clue("greenish-blue scales", sameScales, Contradiction.ClueSide.Left),
            new Contradiction.Clue("Awful singing voice", "(Well, there goes that.)", Contradiction.ClueSide.Left),
            new Contradiction.Clue("sing but only at night", "(Carmela did say she saw the creature singing all night, but sirens can do that too.)", Contradiction.ClueSide.Right, true),
            new Contradiction.Clue("greenish-blue scales", sameScales, Contradiction.ClueSide.Right, true));

        // Knowing it's a Merman opens the accusation on everyone, and the test at the fire
        if (made)
        {
            UnityEditor.Events.UnityEventTools.AddStringPersistentListener(deduction.onSolved, carmela.UnlockForEveryone, AccuseId);
            UnityEditor.Events.UnityEventTools.AddStringPersistentListener(deduction.onSolved, carmela.UnlockForEveryone, FinalSequenceLines.CallId);

            DetectiveThoughts thoughts = FindFirst<DetectiveThoughts>();
            if (thoughts != null) UnityEditor.Events.UnityEventTools.AddStringPersistentListener(deduction.onSolved, thoughts.Say, "I need to be careful of who I accuse.");
        }
        UnityEditor.EditorUtility.SetDirty(deduction);
        return deduction;
    }

    private static void Murray(NPCDialogue npc)
    {
        Dismiss(npc, "Did you hit your head?");
        FinalSequenceLines.SyncDistraction(npc);
        FinalSequenceLines.AddAccuseWithTool(npc);

        // The old evidence-by-evidence accusation goes
        npc.eventDialogue.RemoveAll(entry => entry != null && (entry.unlockId == "accuse_1" || entry.unlockId == "accuse_2" || entry.unlockId == "accuse_3"));
        foreach (string old in new[] { "accuse_see", "accuse_watch", "accuse_silent", "accuse_merman" }) RemoveNode(npc, old);

        NPCDialogue.Node concern = npc.GetNode("accuse_concern");
        if (concern == null) return;

        // "Explain yourself." leads to his two answers; asking both lets Salem call out the lie
        concern.thenNode = "";
        concern.choices = new List<NPCDialogue.Choice> { Ask("Explain yourself.", "supply") };

        const string what = "And what is the supply?";
        const string where = "Where do you get the supply?";
        const string dontKnow = "I-I don't know what the supply is. It comes prepackaged. I only grind and ship it.";
        const string inland = "From a distributor inland.";
        Node(npc, "supply", "Fine. The tool is mine, yes. I use it to grind the supply to powder and sell it to customers through sardine tins. I'm a businessman, detective, not a saint.", "",
            Ask(what, "supply_what"), Ask(where, "supply_where"));
        Node(npc, "supply_what", dontKnow, "", Ask(where, "supply_where_2"));
        Node(npc, "supply_where", inland, "", Ask(what, "supply_what_2"));

        Contradiction supplyLie = FindOrMakePuzzle(SupplyName, out bool newSupply);
        supplyLie.SetUp(new Contradiction.Statement("Murray", MurrayStatement, "I don't know what the supply actually is") { portrait = npc.DialoguePortrait },
            new Contradiction.Statement("Detective Notes", DetectiveNotes, "Strange tool converts Merman fish scales to drug powder"),
            "You said you don't know what the supply is. But this tool is yours and specifically made to grind these fish scales. There's no way you don't know that the supply is this fish scale.");
        supplyLie.SetUpText("He knows about the scales", "First, I need to show that he knows about the Mermen scales.", "CONTRADICTION", WrongPair);
        if (newSupply) PickUpAt(supplyLie, npc, "lie_dot");
        UnityEditor.EditorUtility.SetDirty(supplyLie);

        Node(npc, "supply_what_2", dontKnow, "", Prove(npc, supplyLie));
        Node(npc, "supply_where_2", inland, "", Prove(npc, supplyLie));

        // The second contradiction: inland against where Mermen live
        Contradiction coastLie = FindOrMakePuzzle(CoastName, out bool newCoast);
        coastLie.SetUp(new Contradiction.Statement("Murray", MurrayStatement, "From a distributor inland") { portrait = npc.DialoguePortrait },
            new Contradiction.Statement("Monster Journal: Merman", MermanEntry, "live near coastal cities"),
            "You said your distributor is inland, but these scales come from a merman, who lives near water on coastlines. And your restaurant business is on the coast...");
        coastLie.SetUpText("Where the scales come from", "Now, I need to catch the lie that Murray doesn't know about Mermen and where they come from.", "CONTRADICTION", WrongPair);
        if (newCoast) PickUpAt(coastLie, npc, "lie_say");
        UnityEditor.EditorUtility.SetDirty(coastLie);

        NPCDialogue.Choice next = End("...");
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(next.onChosen, coastLie.Open);
        Node(npc, "lie_dot", "...", "", next);

        // The accusation itself, then the proof that sends him to the fire
        Contradiction fireProof = FindOrMakePuzzle(FireName, out bool newFire);
        fireProof.SetUp(new Contradiction.Statement("Monster Journal: Merman", MermanEntry, "fire dries out the best"),
            new Contradiction.Statement("Detective Notes", DetectiveNotes, "Murray is avoiding the fireplace"),
            "Stand near the fire, old man!");
        fireProof.SetUpText("The dried fish scale gives him away", "The scale dried out by the fire. Connect what the journal says to what Murray's been doing.", "PROOF", WrongPair);
        if (newFire) PickUpAt(fireProof, npc, "drag_stop");
        UnityEditor.EditorUtility.SetDirty(fireProof);

        NPCDialogue.Choice scale = End("The dried fish scale gives you away.");
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(scale.onChosen, fireProof.Open);
        Node(npc, "lie_say", "What are you trying to say, detective?", "", Ask(AccuseLine, "reveal_proof"));
        Node(npc, "reveal_proof", "A merman? P-Preposterous! You have no proof!", "", scale);

        // Kept from the Final Sequence, so the drag wired to "(Grab him)" still works
        NPCDialogue.Node stop = npc.GetNode("drag_stop");
        if (stop != null) stop.npcText = "STOP! What are you doing, detective?!";
    }

    // Calling out the lie opens the first Contradiction. Neither the powder nor the plain accusation can start it again
    private static NPCDialogue.Choice Prove(NPCDialogue npc, Contradiction supplyLie)
    {
        NPCDialogue.Choice prove = End("You are lying, con-man. I'll show you two contradictions to prove it.");
        Lock(prove, npc, FinalSequenceLines.SamePowderId);
        Lock(prove, npc, AccuseId);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(prove.onChosen, supplyLie.Open);
        return prove;
    }

    // Talks straight on from the solved puzzle, and opens there again if the player walks away mid-reveal
    private static void PickUpAt(Contradiction puzzle, NPCDialogue npc, string node)
    {
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(puzzle.onSolved, npc.SetStartNode, node);
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(puzzle.onSolved, npc.TalkToPlayerAt, node);
    }

    private static Contradiction FindOrMakePuzzle(string puzzleName, out bool made)
    {
        made = false;
        foreach (Contradiction existing in UnityEngine.Object.FindObjectsByType<Contradiction>(FindObjectsInactive.Include))
        {
            if (existing.name == puzzleName)
            {
                UnityEditor.Undo.RecordObject(existing, "Add Accusation Lines");
                return existing;
            }
        }

        made = true;
        var puzzle = new GameObject(puzzleName).AddComponent<Contradiction>();
        UnityEditor.Undo.RegisterCreatedObjectUndo(puzzle.gameObject, "Add " + puzzleName);
        if (puzzle.onSolved == null) puzzle.onSolved = new UnityEvent();
        return puzzle;
    }

    private static GameOver FindOrMakeGameOver()
    {
        GameOver existing = FindFirst<GameOver>();
        if (existing != null) return existing;

        var made = new GameObject(GameOverName).AddComponent<GameOver>();
        UnityEditor.Undo.RegisterCreatedObjectUndo(made.gameObject, "Add " + GameOverName);
        return made;
    }

    private static T FindFirst<T>() where T : UnityEngine.Object
    {
        T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
        return found.Length > 0 ? found[0] : null;
    }

    private static void RemoveNode(NPCDialogue npc, string id) =>
        npc.nodes.RemoveAll(node => node != null && string.Equals(node.id?.Trim(), id, StringComparison.OrdinalIgnoreCase));

    private static void Lock(NPCDialogue.Choice choice, NPCDialogue npc, string id) =>
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(choice.onChosen, npc.LockChoice, id);

    private static void Node(NPCDialogue npc, string id, string says, string speaker, params NPCDialogue.Choice[] choices)
    {
        RemoveNode(npc, id);
        npc.nodes.Add(new NPCDialogue.Node
        {
            id = id,
            npcText = says,
            speaker = speaker,
            choices = new List<NPCDialogue.Choice>(choices)
        });
    }

    private static void Then(NPCDialogue npc, string id, string says, string next, string speaker = "")
    {
        RemoveNode(npc, id);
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

    private static NPCDialogue.Choice End(string text) =>
        new NPCDialogue.Choice { text = text, endConversation = true, onChosen = new UnityEvent() };

    private static bool HasLines(NPCDialogue npc)
    {
        foreach (NPCDialogue.EventDialogue entry in npc.eventDialogue)
        {
            if (entry != null && entry.text == AccuseLine) return true;
        }
        return false;
    }
}
#endif