using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

// For testing: a number key asks to jump to that chapter, then fades out, restarts the scene and fades back in
// there, with the menu and intro skipped. The keys only work once Chapter Skip is turned on in Settings ? Experimental,
// and not during a conversation, where the number keys pick what to say. Each chapter's event sets up only what changes since the one before;
// jumping to a chapter runs every chapter's event up to and including it, in order, so the story arrives there
// the way it would in play
[AddComponentMenu("Game/Debug/Chapter Skip")]
public class ChapterSkip : MonoBehaviour
{
    [Serializable]
    public class Chapter
    {
        [DisplayAs("Name")]
        public string name;

        [DisplayAs("Put The Player Here (optional)")]
        public Transform playerSpot;

        // What has happened between the previous chapter and this one, e.g. items given, lines unlocked, NPCs moved
        [DisplayAs("Set Up Since The Last Chapter")]
        public UnityEvent onReached = new UnityEvent();

        // Runs once anything the rows above set going has played out, e.g. stopping a conversation that a light
        // flicker starts when it ends
        [DisplayAs("Then, Once Things Settle")]
        public UnityEvent onSettled = new UnityEvent();

        public Chapter() { }

        public Chapter(string name) => this.name = name;
    }

    private static readonly Key[] NumberKeys =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
    };

    // Above everything, including the startup notice
    private const int SortingOrder = 500;
    private const float FadeTime = 0.4f;
    private const float MaxSettleWait = 6f;

    private static RectOffset BoxPadding => new RectOffset(32, 32, 26, 22);

    // Survives the scene reload, so the fresh scene knows where to go
    private static int pendingChapter = -1;

    // Kept across the reload, so the screen stays black from fading out until the chapter is ready
    private static Canvas fadeCanvas;
    private static Image fadeImage;

    [Header("Chapters")]
    // Key 1 is the first chapter, key 2 the second, and so on
    [SerializeField]
    private List<Chapter> chapters = new List<Chapter>
    {
        new Chapter("Start Of Level 1 (after the intro)"),
        new Chapter("Fish Scale Sequence"),
        new Chapter("Sardine Tin Sequence"),
        new Chapter("Blackout (Zain's panic)"),
        new Chapter("Recover Fish Scale Sequence"),
        new Chapter("Carmela's Accusation And The Merman"),
        new Chapter("Getting The Tool"),
        new Chapter("Murray's Reveal")
    };

    [Header("Keys")]
    // On, the number keys only jump while Shift is held, in case a number key is used for something else
    [DisplayAs("Hold Shift")]
    [SerializeField] private bool needShift;

    // Whether the keys work before anyone changes it in Settings. Once changed there, that choice is remembered
    [DisplayAs("On Until Changed In Settings")]
    [SerializeField] private bool onByDefault;

    // Extra time with the screen black before Then, Once Things Settle runs. Light flickers are always waited for
    [DisplayAs("Extra Settle Time (seconds)", Min = 0f)]
    [SerializeField] private float settleTime = 0.5f;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Main Menu (optional)")]
    [SerializeField] private MainMenu menu;

    [DisplayAs("Intro Cutscene (optional)")]
    [SerializeField] private IntroCutscene intro;

    [DisplayAs("Player (optional)")]
    [SerializeField] private FirstPersonController player;

    private readonly MenuStyle style = new MenuStyle();
    private readonly List<Image> borders = new List<Image>();
    private MenuList buttons;
    private Canvas confirmCanvas;
    private Text confirmText;
    private Text confirmNote;
    private int asking = NotAsking;
    private Action afterTurnOn;
    private float previousTimeScale = 1f;
    private PlayerDialogue dialogue;

    public static bool IsSkipping { get; private set; }

    // The question box is up, so menus underneath leave the mouse alone
    public static bool IsAsking { get; private set; }

    private const int NotAsking = -1;
    private const int AskingToTurnOn = -2;
    private const string WarningTitle = "Turn on Chapter Skip?";
    private const string WarningNote = "Chapter Skip is an experimental testing tool. Jumping between chapters can leave the story " +
        "half set up, with missing conversation options or no way forward. Only turn it on if you're happy to restart the game " +
        "if something breaks.";
    private const string SkipNote = "The scene restarts and everything up to this chapter is set up. Progress since then is lost.";

    // Turned on and off by the Settings menu's Experimental page
    public bool KeysOn { get; set; }

    // For the Settings menu, so the row says which keys to press
    public string KeyHint => needShift ? "Shift + 1-" + Mathf.Min(chapters.Count, NumberKeys.Length) : "1-" + Mathf.Min(chapters.Count, NumberKeys.Length);

    // Statics outlive play sessions in the editor
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSkip()
    {
        pendingChapter = -1;
        IsSkipping = false;
        IsAsking = false;
        fadeCanvas = null;
        fadeImage = null;
    }

    private void Awake()
    {
        if (menu == null) menu = FindAnyObjectByType<MainMenu>();
        if (intro == null) intro = FindAnyObjectByType<IntroCutscene>();
        if (player == null) player = FindAnyObjectByType<FirstPersonController>();
        dialogue = FindAnyObjectByType<PlayerDialogue>();
        KeysOn = onByDefault;
    }

    private void Start()
    {
        if (pendingChapter < 0)
        {
            // A jump that couldn't happen leaves nothing covering the screen
            SetFade(0f);
            return;
        }

        int target = Mathf.Min(pendingChapter, chapters.Count - 1);
        pendingChapter = -1;
        StartCoroutine(SkipTo(target));
    }

    private void OnDestroy()
    {
        if (asking != NotAsking) Time.timeScale = previousTimeScale;
        IsAsking = false;
        if (confirmCanvas != null) Destroy(confirmCanvas.gameObject);
    }

    private void Update()
    {
        if (asking != NotAsking)
        {
            UpdateConfirm();
            return;
        }
        if (IsSkipping || !KeysOn) return;
        if (dialogue != null && dialogue.IsTalking) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (needShift && !keyboard.leftShiftKey.isPressed && !keyboard.rightShiftKey.isPressed) return;

        for (int i = 0; i < NumberKeys.Length && i < chapters.Count; i++)
        {
            if (!keyboard[NumberKeys[i]].wasPressedThisFrame) continue;

            Ask(i);
            return;
        }
    }

    // For UnityEvents or buttons. Counts from 0, so 0 is the first chapter. Skips the question
    public void JumpTo(int chapter)
    {
        if (chapter < 0 || chapter >= chapters.Count || IsSkipping) return;
        StartCoroutine(FadeOutAndLoad(chapter));
    }

    // For the Settings menu: warns that skipping can break the story before the keys are turned on
    public void AskToTurnOn(Action turnedOn)
    {
        afterTurnOn = turnedOn;
        ShowQuestion(AskingToTurnOn, WarningTitle, WarningNote);
    }

    // Pauses the game and asks first, so a stray key press doesn't throw away a playthrough
    private void Ask(int chapter)
    {
        ShowQuestion(chapter, "Skip to chapter " + (chapter + 1) + ": " + chapters[chapter].name + "?", SkipNote);
    }

    private void ShowQuestion(int question, string title, string note)
    {
        if (confirmCanvas == null) BuildConfirm();

        asking = question;
        IsAsking = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        confirmText.text = title;
        confirmNote.text = note;
        confirmCanvas.gameObject.SetActive(true);

        Mouse mouse = Mouse.current;
        buttons.Reset(mouse != null ? mouse.position.ReadValue() : Vector2.zero);
        buttons.MarkDirty();
        buttons.Refresh();
    }

    private void UpdateConfirm()
    {
        if (player != null) player.InputLocked = true;
        FirstPersonController.SetCursorLocked(false);

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        buttons.HandleInput(mouse);
        if (asking != NotAsking) buttons.Refresh();
    }

    private void Confirm()
    {
        int chapter = asking;
        CloseConfirm(false);

        if (chapter != AskingToTurnOn)
        {
            JumpTo(chapter);
            return;
        }

        KeysOn = true;
        afterTurnOn?.Invoke();
        afterTurnOn = null;
    }

    // Turning it on is asked from the Settings menu, which stays open behind
    private void Cancel()
    {
        bool fromMenu = asking == AskingToTurnOn;
        afterTurnOn = null;
        CloseConfirm(!fromMenu);
    }

    private void CloseConfirm(bool backToGame)
    {
        asking = NotAsking;
        IsAsking = false;
        confirmCanvas.gameObject.SetActive(false);
        Time.timeScale = previousTimeScale;
        if (!backToGame) return;

        // Hands the controls back unless something else, like a conversation, still has them
        bool busy = IntroCutscene.IsPlaying || (menu != null && menu.IsOpen) || Journal.Get().IsOpen;
        if (busy || (dialogue != null && dialogue.IsBusy)) return;
        if (player != null) player.InputLocked = false;
        FirstPersonController.SetCursorLocked(true);
    }

    private IEnumerator FadeOutAndLoad(int chapter)
    {
        IsSkipping = true;
        Time.timeScale = 1f;
        for (float time = 0f; time < FadeTime; time += Time.unscaledDeltaTime)
        {
            SetFade(time / FadeTime);
            yield return null;
        }
        SetFade(1f);

        pendingChapter = chapter;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Starts the game as if Start was clicked, plays through the intro at once, then sets up each chapter in turn
    private IEnumerator SkipTo(int target)
    {
        IsSkipping = true;
        SetFade(1f);

        // Every other Start has run by now, so the menu is up and the intro is listening for it
        yield return null;
        if (intro != null) intro.SkipAll();
        if (menu != null && menu.IsOpen) menu.StartGame();

        if (intro != null)
        {
            for (float waited = 0f; IntroCutscene.IsPlaying && waited < MaxSettleWait; waited += Time.unscaledDeltaTime) yield return null;
            yield return null;
        }

        // Nothing should still be paused by the menu or the intro
        Time.timeScale = 1f;

        // A row that breaks shouldn't leave the screen black, so its error waits until the fade back in
        Exception failed = null;
        for (int i = 0; i <= target; i++)
        {
            failed = Run(chapters[i].onReached) ?? failed;
            if (chapters[i].playerSpot != null) MovePlayer(chapters[i].playerSpot);
        }

        // Light flickers set off above finish first, since their On Finished often starts things, like a conversation
        yield return new WaitForSecondsRealtime(settleTime);
        for (float waited = 0f; AnyFlickerRunning() && waited < MaxSettleWait; waited += Time.unscaledDeltaTime) yield return null;
        yield return null;
        for (int i = 0; i <= target; i++) failed = Run(chapters[i].onSettled) ?? failed;

        // Anyone sent walking somewhere is put straight there, a couple of times over in case one move leads to another
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (NPCPatrol walker in FindObjectsByType<NPCPatrol>(FindObjectsInactive.Exclude)) walker.ArriveNow();
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.2f);
        for (float time = 0f; time < FadeTime; time += Time.unscaledDeltaTime)
        {
            SetFade(1f - time / FadeTime);
            yield return null;
        }
        SetFade(0f);
        IsSkipping = false;

        if (failed != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
    }

    private static Exception Run(UnityEvent rows)
    {
        try
        {
            rows?.Invoke();
            return null;
        }
        catch (Exception error)
        {
            return error;
        }
    }

    private static bool AnyFlickerRunning()
    {
        foreach (LightFlicker flicker in FindObjectsByType<LightFlicker>(FindObjectsInactive.Exclude))
        {
            if (flicker.IsRunning) return true;
        }
        return false;
    }

    private static void SetFade(float amount)
    {
        if (fadeCanvas == null)
        {
            if (amount <= 0f) return;

            fadeCanvas = RuntimeUI.CreateCanvas("Chapter Skip Fade", SortingOrder);
            DontDestroyOnLoad(fadeCanvas.gameObject);
            fadeImage = RuntimeUI.CreateImage("Black", fadeCanvas.transform, Color.black);
            RuntimeUI.Stretch(fadeImage.rectTransform);
        }

        fadeImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(amount));
        fadeCanvas.gameObject.SetActive(amount > 0f);
    }

    private void BuildConfirm()
    {
        style.ButtonTextSize = 28;
        style.Text = new Color(0.6f, 0.58f, 0.54f);
        style.SelectedText = Color.black;
        style.SelectedBack = new Color(0.85f, 0.83f, 0.78f);
        style.Shadow = new Color(0f, 0f, 0f, 0.9f);
        buttons = new MenuList(style);

        confirmCanvas = RuntimeUI.CreateCanvas("Chapter Skip UI", SortingOrder - 1);
        Image shade = RuntimeUI.CreateImage("Shade", confirmCanvas.transform, new Color(0f, 0f, 0f, 0.6f));
        RuntimeUI.Stretch(shade.rectTransform);

        RectTransform column = RuntimeUI.CreateCenteredColumn("Content", confirmCanvas.transform, 0f);
        Image box = RuntimeUI.CreateBox("Box", column, 640f, new Color(0f, 0f, 0f, 0.92f),
            new Color(0.85f, 0.83f, 0.78f, 0.5f), BoxPadding, 10f, borders);

        confirmText = RuntimeUI.CreateText("Question", box.transform, null, 30, new Color(0.85f, 0.83f, 0.78f),
            TextAnchor.MiddleCenter, style.Shadow, out _);
        confirmNote = RuntimeUI.CreateText("Note", box.transform, null, 22, style.Text, TextAnchor.MiddleCenter, style.Shadow, out _);

        buttons.AddButton(box.transform, () => asking == AskingToTurnOn ? "Turn On" : "Skip", Confirm);
        buttons.AddButton(box.transform, () => "Cancel", Cancel);
        confirmCanvas.gameObject.SetActive(false);
    }

    // The character controller would undo a straight move, so it's switched off for the jump
    private void MovePlayer(Transform spot)
    {
        if (player == null) return;

        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = spot.position;
        if (controller != null) controller.enabled = true;
    }

#if UNITY_EDITOR
    // Fills in the rows that only need items and dialogue ids. Chapter 2 gets everyone onto their Level 1 lines,
    // added to whatever is there already. Chapters 4, 6, 7 and 8 are only filled while still empty. The rest depend
    // on how the scene's own events are wired, so they're added by hand
    [ContextMenu("Fill In Level 1 Rows")]
    private void FillInRows()
    {
        UnityEditor.Undo.RecordObject(this, "Fill In Level 1 Rows");
        Journal journal = FindAnyObjectByType<Journal>(FindObjectsInactive.Include);
        NPCDialogue carmela = FindNpc("Carmela");
        NPCDialogue murray = FindNpc("Murray");
        Grabbable tin = FindItem("sardine");
        Grabbable scale = FindItem("scale");
        Grabbable powder = FindItem("powder");

        // Level 0's lines give way to Level 1's once the investigation starts
        if (chapters.Count > 1)
        {
            if (chapters[1].onReached == null) chapters[1].onReached = new UnityEvent();
            foreach (NPCDialogue npc in FindObjectsByType<NPCDialogue>(FindObjectsInactive.Include))
            {
                if (!HasRow(chapters[1].onReached, npc, nameof(NPCDialogue.SetStartNode)))
                    UnityEditor.Events.UnityEventTools.AddStringPersistentListener(chapters[1].onReached, npc.SetStartNode, LevelOneLines.StartNode);
            }
        }

        UnityEvent blackout = EmptyChapter(3);
        if (blackout != null) GiveItem(blackout, journal, tin);

        UnityEvent accusation = EmptyChapter(5);
        if (accusation != null)
        {
            GiveItem(accusation, journal, scale);
            HeatReaction heat = scale != null ? scale.GetComponent<HeatReaction>() : null;
            if (heat != null) UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(accusation, heat.Dry);
            if (carmela != null)
            {
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(accusation, carmela.SetStartNode, LevelOneLines.StartNode);
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(accusation, carmela.UnlockChoice, FishScaleReturnLines.ConfessId);
            }
        }

        UnityEvent tool = EmptyChapter(6);
        if (tool != null && carmela != null)
        {
            UnityEditor.Events.UnityEventTools.AddStringPersistentListener(tool, carmela.UnlockForEveryone, AccusationLines.AccuseId);
            UnityEditor.Events.UnityEventTools.AddStringPersistentListener(tool, carmela.UnlockForEveryone, FinalSequenceLines.CallId);
        }

        UnityEvent reveal = EmptyChapter(7);
        if (reveal != null)
        {
            GiveItem(reveal, journal, powder);

            // Everyone was already called over to the fire by now
            if (murray != null) UnityEditor.Events.UnityEventTools.AddStringPersistentListener(reveal, murray.LockForEveryone, FinalSequenceLines.CallId);
            if (murray != null)
            {
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(reveal, murray.UnlockChoice, FinalSequenceLines.SamePowderId);
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(reveal, murray.LockChoice, FinalSequenceLines.DistractId);
            }
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }

    // For NPC Dialogue's Fix Yaroslava's Plan Soft Lock: the Getting The Tool chapter unlocks everyone's "come over"
    // line, and nothing before it hides Yaroslava's. Says what it did
    public string MakeToolChapterUnlockCalls(NPCDialogue yaroslava, string callId)
    {
        int tool = chapters.FindIndex(chapter => chapter != null && chapter.name != null && chapter.name.IndexOf("Tool", StringComparison.OrdinalIgnoreCase) >= 0);
        if (tool < 0) return "Chapter Skip: no chapter with \"Tool\" in its name, so nothing changed there.";

        UnityEditor.Undo.RecordObject(this, "Fix Yaroslava's Plan Soft Lock");
        if (chapters[tool].onReached == null) chapters[tool].onReached = new UnityEvent();

        string report = "Chapter Skip (chapter " + (tool + 1) + ", " + chapters[tool].name + "): ";
        if (HasRow(chapters[tool].onReached, yaroslava, nameof(NPCDialogue.UnlockChoice))) report += "already unlocks Yaroslava's line.";
        else
        {
            UnityEditor.Events.UnityEventTools.AddStringPersistentListener(chapters[tool].onReached, yaroslava.UnlockChoice, callId);
            report += "now unlocks Yaroslava's line.";
        }

        int hiding = 0;
        for (int i = 0; i <= tool; i++)
        {
            foreach (UnityEvent rows in new[] { chapters[i].onReached, chapters[i].onSettled })
            {
                if (rows == null) continue;
                for (int row = 0; row < rows.GetPersistentEventCount(); row++)
                {
                    UnityEngine.Object target = rows.GetPersistentTarget(row);
                    string method = rows.GetPersistentMethodName(row);
                    if ((target == yaroslava && method == nameof(NPCDialogue.LockChoice)) || method == nameof(NPCDialogue.LockForEveryone)) hiding++;
                }
            }
        }
        if (hiding > 0) report += " Check " + hiding + " Lock row(s) in chapters 1 to " + (tool + 1) + ": if one locks call_fire, delete it.";

        UnityEditor.EditorUtility.SetDirty(this);
        return report;
    }

    private static bool HasRow(UnityEvent rows, UnityEngine.Object target, string method)
    {
        for (int i = 0; i < rows.GetPersistentEventCount(); i++)
        {
            if (rows.GetPersistentTarget(i) == target && rows.GetPersistentMethodName(i) == method) return true;
        }
        return false;
    }

    private UnityEvent EmptyChapter(int index)
    {
        if (index >= chapters.Count) return null;
        if (chapters[index].onReached == null) chapters[index].onReached = new UnityEvent();
        return chapters[index].onReached.GetPersistentEventCount() == 0 ? chapters[index].onReached : null;
    }

    // Into the inventory, and out of the room so there aren't two of it
    private static void GiveItem(UnityEvent chapter, Journal journal, Grabbable item)
    {
        if (journal == null || item == null) return;
        UnityEditor.Events.UnityEventTools.AddObjectPersistentListener(chapter, journal.AddItem, item);
        UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(chapter, item.gameObject.SetActive, false);
    }

    private static Grabbable FindItem(string part)
    {
        foreach (Grabbable item in FindObjectsByType<Grabbable>(FindObjectsInactive.Include))
        {
            if (item.DisplayName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return item;
        }
        return null;
    }

    private static NPCDialogue FindNpc(string npcName)
    {
        foreach (NPCDialogue npc in FindObjectsByType<NPCDialogue>(FindObjectsInactive.Include))
        {
            if (string.Equals(npc.npcName?.Trim(), npcName, StringComparison.OrdinalIgnoreCase)) return npc;
        }
        return null;
    }
#endif
}
