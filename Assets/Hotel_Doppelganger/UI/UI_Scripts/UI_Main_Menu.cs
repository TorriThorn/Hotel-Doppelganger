using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

// Title screen with Start, How To Play, Settings and Credits. Settings are grouped into sections, each on its own page:
// Controls, Display, Audio, Gameplay, and Experimental (Chapter Skip, when the scene has one). They're saved between
// sessions, and Settings can also be opened mid-game with its key (` by default). The old Playtest tuning pages (walk speed, grab
// reach, NPC timings and so on) are still there for testing, hidden unless Show Tuning Pages is on.
// Builds its own UI at runtime
[AddComponentMenu("Game/UI/Main Menu")]
public class MainMenu : MonoBehaviour
{
    private enum Page
    {
        Main,
        Tutorial,
        Credits,
        Settings,
        Section
    }

    [Serializable]
    public class Credit
    {
        [DisplayAs("Name")]
        public string name;

        [DisplayAs("Roles")]
        public string roles;

        public Credit() { }

        public Credit(string name, string roles)
        {
            this.name = name;
            this.roles = roles;
        }
    }

    [Serializable]
    public class AssetCredit
    {
        [DisplayAs("Asset")]
        public string title;

        [DisplayAs("Made By")]
        public string author;

        [DisplayAs("License")]
        public string license = "CC Attribution";

        [DisplayAs("From")]
        public string source = "Sketchfab";

        public AssetCredit() { }

        public AssetCredit(string title, string author)
        {
            this.title = title;
            this.author = author;
        }
    }

    private sealed class SettingsSection
    {
        public string Title;
        public bool Saved;
        public readonly List<MenuSetting> Settings = new List<MenuSetting>();
        public GameObject Root;
        public MenuList List;
        public Text TitleText;
    }

    // Above the dialogue box
    private const int SortingOrder = 200;

    private static readonly int[] FrameRates = { 30, 60, 120, 144, -1 };
    private static readonly string[] FrameRateNames = { "30", "60", "120", "144", "Unlimited" };

    // Multiples of the scene's own value, which counts as Normal
    private static readonly string[] TextSpeedNames = { "Slow", "Normal", "Fast", "Faster" };
    private static readonly float[] TextSpeeds = { 0.6f, 1f, 1.6f, 2.5f };
    private static readonly string[] TurnSpeedNames = { "Slow", "Normal", "Fast" };
    private static readonly float[] TurnSpeeds = { 0.5f, 1f, 2f };

    private const string SaveKeyPrefix = "Settings/";

    private const string NewCreditsTitle = "Credits";
    // The page title before the roll had its own team heading
    private const string OldCreditsTitle = "Meet The Team";
    private const int CreditsFadeEdge = 60;
    private const float CreditsWheelStep = 60f;

    // Bump when the controls change, so scenes saved with older How To Play text get the new text once
    private const int HowToPlayVersion = 2;

    // [Brackets] mark a key and are drawn in the title color. A line starting with # is a heading
    private const string NewTutorialText =
        "# Moving\n" +
        "[WASD]  Walk\n" +
        "[Shift]  Sprint\n" +
        "[Mouse]  Look around\n" +
        "[`]  Settings\n" +
        "\n" +
        "# Investigating\n" +
        "[Left Click]  Pick up, open or use things\n" +
        "[Left Click] while holding  Put item in inventory\n" +
        "[Right Mouse] while holding  Turn it\n" +
        "[Scroll] while holding  Move it closer or further away\n" +
        "[Tab]  Journal: your inventory and the bestiary\n" +
        "\n" +
        "# Talking\n" +
        "[E] or [Left Click]  Talk to someone\n" +
        "[Left Click] or [1-9]  Pick what to say\n" +
        "[Space] or [Left Click]  Skip to the end of a line\n" +
        "[Tab]  Leave a conversation";

    // Scenes saved before the rename still hold these
    private const string OldName = "Playtest";
    private const string NewName = "Settings";

    private static RectOffset ButtonsBoxPadding => new RectOffset(16, 16, 14, 14);
    private static RectOffset TutorialBoxPadding => new RectOffset(36, 36, 28, 24);
    private static RectOffset SettingsBoxPadding => new RectOffset(28, 28, 24, 20);

    [Header("Menu")]
    [DisplayAs("Game Title")]
    [SerializeField] private string gameTitle = "My Game";

    [DisplayAs("Start Button Text")]
    [SerializeField] private string startText = "Start";

    [DisplayAs("Tutorial Button Text")]
    [SerializeField] private string tutorialButtonText = "How To Play";

    // Empty: the menu sits over this scene and just closes. Filled in: Start loads that scene instead
    [Header("Starting The Game")]
    [DisplayAs("Scene To Load (optional)")]
    [SerializeField] private string sceneToLoad = "";

    [DisplayAs("Pause Game Behind Menu")]
    [SerializeField] private bool pauseWhileOpen = true;

    [Header("How To Play Page")]
    [DisplayAs("Page Title")]
    [SerializeField] private string tutorialTitle = "How To Play";

    // Put a key in [brackets] to color it, and start a line with # to make it a heading
    [DisplayAs("Page Text", Lines = 12)]
    [SerializeField]
    private string tutorialText = NewTutorialText;

    [DisplayAs("Back Button Text")]
    [SerializeField] private string backText = "Back";

    // Which How To Play text the scene was saved with. Missing from older scenes, so it reads 0 there
    [HideInInspector]
    [SerializeField] private int howToPlayVersion;

    [Header("Credits Page")]
    [DisplayAs("Show Credits Button")]
    [SerializeField] private bool showCreditsButton = true;

    [DisplayAs("Credits Button Text", ShowIf = nameof(showCreditsButton))]
    [SerializeField] private string creditsButtonText = "Credits";

    [DisplayAs("Credits Page Title")]
    [SerializeField] private string creditsTitle = NewCreditsTitle;

    [DisplayAs("Team Header")]
    [SerializeField] private string teamHeader = "The Team";

    // One row each, the name in the title color and the roles after it
    [SerializeField]
    private List<Credit> credits = new List<Credit>
    {
        new Credit("Torri", "Programmer, Technical Director"),
        new Credit("Varunha", "3D/2D Artist and Animator, Music/Sound, Graphic Designer"),
        new Credit("Autumn", "2D Artist, Asset Manager, Music/Sound"),
        new Credit("Yasmina", "2D Artist & Animator"),
        new Credit("Aaron", "Environment Design, Modeling, Texturing"),
        new Credit("Laila", "Script Writer, Team Lead"),
        new Credit("Lily", "Additional Contributor")
    };

    [DisplayAs("Line Under The Names (optional)")]
    [SerializeField] private string creditsFooter = "Fall 2026-2027";

    // Assets the team didn't make, rolled after the team. CC Attribution means they must be credited
    [DisplayAs("Models Header")]
    [SerializeField] private string assetsTitle = "3D Models";

    // One row each: the asset's title and who made it, with the license and where it's from underneath
    [SerializeField]
    private List<AssetCredit> assetCredits = new List<AssetCredit>
    {
        new AssetCredit("Character (Type Detective)", "LokitoBlu"),
        new AssetCredit("Wine Bottle", "Sean Thomas"),
        new AssetCredit("Light Switch", "Jimmy Johansson"),
        new AssetCredit("Scrunched Paper", "abdillaamy"),
        new AssetCredit("logs", "_dark_alice_"),
        new AssetCredit("Very low poly sand pile", "st4lwart")
    };

    // The credits sit in a window this tall, and the mouse wheel scrolls through them
    [DisplayAs("Credits Window Height", Min = 100f)]
    [SerializeField] private float creditsViewHeight = 620f;

    [Header("Settings")]
    [DisplayAs("Show Settings Button")]
    [SerializeField] private bool showPlaytestButton = true;

    [DisplayAs("Settings Button Text", ShowIf = nameof(showPlaytestButton))]
    [SerializeField] private string playtestButtonText = NewName;

    [DisplayAs("Open During Play")]
    [SerializeField] private bool allowInGamePlaytest = true;

    // Not Esc: browsers use it to leave fullscreen, e.g. on itch.io, so it would open Settings at the same time
    [DisplayAs("Open And Close Key", ShowIf = nameof(allowInGamePlaytest))]
    [SerializeField] private Key settingsKey = Key.Backquote;

    [DisplayAs("Settings Page Title")]
    [SerializeField] private string playtestTitle = NewName;

    // Off, every setting goes back to how the scene has it each time the game starts
    [DisplayAs("Remember Settings Between Sessions")]
    [SerializeField] private bool saveSettings = true;

    // The old Playtest pages for tuning the game: walk speed, gravity, grab reach, talk distance, NPC timings, game speed.
    // Listed under the usual settings when on. Never saved, so testers always start from the scene's values
    [DisplayAs("Show Tuning Pages (for testing)")]
    [SerializeField] private bool showTuning;

    [DisplayAs("Reset Page Button Text")]
    [SerializeField] private string resetText = "Reset To Defaults";

    [DisplayAs("Reset Everything Button Text")]
    [SerializeField] private string resetAllText = "Reset Everything";

    [Foldout("Look")]
    [DisplayAs("Font (optional)")]
    [SerializeField] private Font font;

    [DisplayAs("Background Image (optional)")]
    [SerializeField] private Sprite backgroundImage;

    [DisplayAs("Darken Image", Min = 0f, Max = 1f)]
    [SerializeField] private float imageDarken = 0.35f;

    [DisplayAs("Background Tint (no image, or opened in game)")]
    [SerializeField] private Color backgroundColor = new Color(0.02f, 0.02f, 0.02f, 0.85f);

    [DisplayAs("Title Color")]
    [SerializeField] private Color titleColor = new Color(0.85f, 0.83f, 0.78f);

    [DisplayAs("Text Color")]
    [SerializeField] private Color textColor = new Color(0.85f, 0.83f, 0.78f);

    [DisplayAs("Button Text Color")]
    [SerializeField] private Color buttonColor = new Color(0.6f, 0.58f, 0.54f);

    [DisplayAs("Highlighted Button Text")]
    [SerializeField] private Color selectedTextColor = Color.black;

    [DisplayAs("Highlighted Button Background")]
    [SerializeField] private Color selectedBackColor = new Color(0.85f, 0.83f, 0.78f);

    [DisplayAs("Slider Track Color")]
    [SerializeField] private Color trackColor = new Color(0.25f, 0.24f, 0.22f);

    [DisplayAs("Box Color")]
    [SerializeField] private Color boxColor = new Color(0f, 0f, 0f, 0.92f);

    [DisplayAs("Box Border")]
    [SerializeField] private Color borderColor = new Color(0.85f, 0.83f, 0.78f, 0.5f);

    [DisplayAs("Text Shadow Color")]
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.9f);

    [Foldout("Sizes (as on a 1080p screen)")]
    [DisplayAs("Title Text Size", Min = 1f)]
    [SerializeField] private int titleSize = 72;

    [DisplayAs("Button Text Size", Min = 1f)]
    [SerializeField] private int buttonSize = 32;

    [DisplayAs("Page Title Text Size", Min = 1f)]
    [SerializeField] private int pageTitleSize = 40;

    [DisplayAs("Page Text Size", Min = 1f)]
    [SerializeField] private int pageTextSize = 28;

    // Names are this size, and the roles under them a little smaller
    [DisplayAs("Credits Text Size", Min = 1f)]
    [SerializeField] private int creditsTextSize = 36;

    [DisplayAs("Settings Text Size", Min = 1f)]
    [SerializeField] private int settingTextSize = 24;

    [DisplayAs("Buttons Box Width", Min = 0f)]
    [SerializeField] private float buttonsWidth = 420f;

    // Moves the title and buttons down from the middle of the screen, e.g. to clear a title drawn into the background
    [DisplayAs("Move Main Menu Down By")]
    [SerializeField] private float mainMenuDrop = 160f;

    [DisplayAs("How To Play Box Width", Min = 0f)]
    [SerializeField] private float tutorialWidth = 900f;

    [DisplayAs("Credits Box Width", Min = 0f)]
    [SerializeField] private float creditsWidth = 1100f;

    [DisplayAs("Settings Box Width", Min = 0f)]
    [SerializeField] private float playtestWidth = 960f;

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Player (optional)")]
    [SerializeField] private FirstPersonController player;

    [DisplayAs("Object Grabber (optional)")]
    [SerializeField] private ObjectGrabber grabber;

    [DisplayAs("Player Dialogue (optional)")]
    [SerializeField] private PlayerDialogue dialogue;

    [DisplayAs("Game Complete (optional)")]
    [SerializeField] private GameComplete gameComplete;

    [DisplayAs("Chapter Skip (optional)")]
    [SerializeField] private ChapterSkip chapterSkip;

    private readonly MenuStyle style = new MenuStyle();
    private readonly List<SettingsSection> sections = new List<SettingsSection>();
    private readonly List<Image> boxes = new List<Image>();
    private readonly List<Image> borders = new List<Image>();
    private readonly List<Shadow> textShadows = new List<Shadow>();
    private readonly HashSet<MenuSetting> notSaved = new HashSet<MenuSetting>();

    private bool settingsLoaded;
    private MenuList mainList;
    private MenuList tutorialList;
    private MenuList creditsList;
    private MenuList playtestList;

    private Canvas canvas;
    private GameObject mainPage;
    private GameObject tutorialPage;
    private GameObject creditsPage;
    private GameObject playtestPage;
    private Image background;
    private Image picture;
    private AspectRatioFitter pictureFit;
    private Image pictureDarken;
    private Text titleText;
    private Text tutorialTitleText;
    private Text tutorialBodyText;
    private Text creditsTitleText;
    private Text creditsBodyText;
    private Transform creditsBox;
    private RectTransform creditsView;
    private RectTransform creditsContent;
    private float creditsOffset;
    private Text playtestTitleText;

    private Page page;
    private SettingsSection currentSection;
    private int resolutionIndex;
    private bool openedInGame;
    private float gameSpeed = 1f;

    public bool IsOpen { get; private set; }

    // Raised when Start closes the menu over this scene, e.g. so the intro cutscene can begin
    public event Action GameStarted;

    private MenuList CurrentList
    {
        get
        {
            switch (page)
            {
                case Page.Tutorial: return tutorialList;
                case Page.Credits: return creditsList;
                case Page.Settings: return playtestList;
                case Page.Section: return currentSection.List;
                default: return mainList;
            }
        }
    }

    private void Awake()
    {
        if (player == null) player = FindAnyObjectByType<FirstPersonController>();
        if (grabber == null) grabber = FindAnyObjectByType<ObjectGrabber>();
        if (dialogue == null) dialogue = FindAnyObjectByType<PlayerDialogue>();
        if (gameComplete == null) gameComplete = FindAnyObjectByType<GameComplete>();
        if (chapterSkip == null) chapterSkip = FindAnyObjectByType<ChapterSkip>();
        RenameOldText();
    }

    private void OnValidate()
    {
        RenameOldText();
        if (canvas != null) ApplyLook();
    }

    // Built in Start rather than Awake so every NPC has registered and every value holds its starting setting.
    // Saved settings are loaded after, so Reset To Defaults still goes back to the scene's own values
    private void Start()
    {
        BuildSettings();
        LoadSettings();
        settingsLoaded = true;
        BuildUI();
        ShowMenu();
    }

    private void OnDestroy()
    {
        if (IsOpen) Time.timeScale = 1f;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void OnApplicationQuit()
    {
        SaveSettings();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null) return;

        if (!IsOpen)
        {
            bool pressed = settingsKey != Key.None && keyboard[settingsKey].wasPressedThisFrame;
            if (pressed && CanOpenSettingsInGame()) OpenSettingsInGame();
            return;
        }

        HoldGameplay();
        if (mouse == null || StartupNotice.IsShowing || ChapterSkip.IsAsking) return;

        if (openedInGame && settingsKey != Key.None && keyboard[settingsKey].wasPressedThisFrame)
        {
            Close();
            return;
        }

        // Esc steps back a page, and out of the menu when it was opened during play
        if (keyboard.escapeKey.wasPressedThisFrame && page != Page.Main)
        {
            GoBack();
            return;
        }

        if (page == Page.Credits) ScrollCredits(mouse);
        CurrentList.HandleInput(mouse);
        if (IsOpen) CurrentList.Refresh();
    }

    public void ShowMenu()
    {
        Open(false);
        ShowPage(Page.Main);
    }

    public void StartGame()
    {
        if (string.IsNullOrWhiteSpace(sceneToLoad))
        {
            Close();
            GameStarted?.Invoke();
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneToLoad.Trim());
    }

    public void ShowTutorial() => ShowPage(Page.Tutorial);

    // Opens at the top each time
    public void ShowCredits()
    {
        RefreshCredits();
        creditsOffset = -CreditsFadeEdge;
        ShowPage(Page.Credits);
        PlaceCredits();
    }

    public void ShowMainPage() => ShowPage(Page.Main);

    public void ShowSettings()
    {
        if (IsOpen) ShowPage(Page.Settings);
        else OpenSettingsInGame();
    }

    // The old name, kept so any button or event already pointing at it still works
    public void ShowPlaytest() => ShowSettings();

    // Puts every setting back to how the scene has it
    public void ResetSettings()
    {
        foreach (SettingsSection section in sections) ResetSection(section);
        SaveSettings();
    }

    private void ResetSection(SettingsSection section)
    {
        foreach (MenuSetting setting in section.Settings) setting.ResetToDefault();
        section.List.MarkDirty();
        SaveSettings();
    }

    // Saved under the section and row names, e.g. "Settings/Audio/Master Volume"
    // Turning it on in the menu asks first, with a warning. Loading a saved choice at start doesn't
    private void SetChapterSkip(ChapterSkip skip, SettingsSection section, bool on)
    {
        if (!on || skip.KeysOn || !settingsLoaded)
        {
            skip.KeysOn = on;
            return;
        }

        skip.AskToTurnOn(() =>
        {
            section.List?.MarkDirty();
            SaveSettings();
        });
    }

    private void LoadSettings()
    {
        if (!saveSettings) return;

        foreach (SettingsSection section in sections)
        {
            if (!section.Saved) continue;
            foreach (MenuSetting setting in section.Settings)
            {
                string key = SaveKey(section, setting);
                if (!notSaved.Contains(setting) && PlayerPrefs.HasKey(key)) setting.SetValue(PlayerPrefs.GetFloat(key));
            }
        }
    }

    private void SaveSettings()
    {
        if (!saveSettings) return;

        foreach (SettingsSection section in sections)
        {
            if (!section.Saved) continue;
            foreach (MenuSetting setting in section.Settings)
            {
                if (!notSaved.Contains(setting)) PlayerPrefs.SetFloat(SaveKey(section, setting), setting.Value);
            }
        }
        PlayerPrefs.Save();
    }

    private static string SaveKey(SettingsSection section, MenuSetting setting) => SaveKeyPrefix + section.Title + "/" + setting.Label;

    private void RenameOldText()
    {
        if (playtestButtonText == OldName) playtestButtonText = NewName;
        if (playtestTitle == OldName) playtestTitle = NewName;
        if (creditsTitle == OldCreditsTitle) creditsTitle = NewCreditsTitle;
        if (howToPlayVersion < HowToPlayVersion)
        {
            tutorialText = NewTutorialText;
            howToPlayVersion = HowToPlayVersion;
        }

        // The Settings line always shows the current key, and any other edits made to the text are kept
        if (tutorialText != null)
            tutorialText = Regex.Replace(tutorialText, @"^\[[^\]\n]*\]( or \[[^\]\n]*\])?  Settings$", "[" + KeyLabel(settingsKey) + "]  Settings", RegexOptions.Multiline);
    }

    // As it's printed on the key, for How To Play
    private static string KeyLabel(Key key)
    {
        switch (key)
        {
            case Key.Backquote: return "`";
            case Key.Quote: return "'";
            case Key.Semicolon: return ";";
            case Key.Comma: return ",";
            case Key.Period: return ".";
            case Key.Slash: return "/";
            case Key.Backslash: return "\\";
            case Key.Minus: return "-";
            case Key.Equals: return "=";
            case Key.LeftBracket: return "[";
            case Key.RightBracket: return "]";
            default: return key.ToString();
        }
    }

    private void Open(bool inGame)
    {
        IsOpen = true;
        openedInGame = inGame;
        canvas.gameObject.SetActive(true);
        UpdateBackground();

        if (pauseWhileOpen || inGame) Time.timeScale = 0f;
        HoldGameplay();
    }

    private void Close()
    {
        SaveSettings();
        IsOpen = false;
        openedInGame = false;
        canvas.gameObject.SetActive(false);
        Time.timeScale = gameSpeed;

        FirstPersonController.SetCursorLocked(true);
        StartCoroutine(ReleaseInputNextFrame());
    }

    private void OpenSettingsInGame()
    {
        Open(true);
        ShowPage(Page.Settings);
    }

    // Not over a conversation, the journal, the intro, the startup notice, the ending or the Chapter Skip question
    private bool CanOpenSettingsInGame()
    {
        if (!allowInGamePlaytest) return false;
        if (gameComplete != null && gameComplete.HasEnded) return false;
        if (IntroCutscene.IsPlaying || StartupNotice.IsShowing || ChapterSkip.IsSkipping || Time.timeScale == 0f) return false;
        if (Journal.Get().IsOpen) return false;
        return dialogue == null || !dialogue.IsBusy;
    }

    // Sections go back to the Settings page, saving on the way. From Settings opened during play, Back returns to the game
    private void GoBack()
    {
        if (page == Page.Section) SaveSettings();

        if (page == Page.Section) ShowPage(Page.Settings);
        else if (page == Page.Settings && openedInGame) Close();
        else ShowPage(Page.Main);
    }

    private void OpenSection(SettingsSection section)
    {
        currentSection = section;
        ShowPage(Page.Section);
    }

    private void ShowPage(Page newPage)
    {
        page = newPage;
        mainPage.SetActive(page == Page.Main);
        tutorialPage.SetActive(page == Page.Tutorial);
        creditsPage.SetActive(page == Page.Credits);
        playtestPage.SetActive(page == Page.Settings);
        foreach (SettingsSection section in sections) section.Root.SetActive(page == Page.Section && section == currentSection);

        Mouse mouse = Mouse.current;
        CurrentList.Reset(mouse != null ? mouse.position.ReadValue() : Vector2.zero);
        CurrentList.Refresh();
    }

    private void HoldGameplay()
    {
        if (player != null) player.InputLocked = true;
        FirstPersonController.SetCursorLocked(false);
    }

    // Waits a frame so the click that closed the menu isn't also read as a grab or a talk
    private IEnumerator ReleaseInputNextFrame()
    {
        yield return null;
        if (!IsOpen && player != null) player.InputLocked = false;
    }

    private void BuildSettings()
    {
        FirstPersonController p = player;
        ObjectGrabber g = grabber;
        PlayerDialogue d = dialogue;

        SettingsSection section = AddSection("Controls", true);
        if (p != null)
        {
            section.Settings.Add(MenuSetting.Slider("Mouse Sensitivity", 0.01f, 0.5f, 0.01f, "0.00", () => p.MouseSensitivity, v => p.MouseSensitivity = v));
            section.Settings.Add(MenuSetting.Toggle("Invert Mouse Up/Down", () => p.InvertY, v => p.InvertY = v));
        }
        if (g != null) section.Settings.Add(SpeedChoice("Object Turn Speed", TurnSpeedNames, TurnSpeeds, () => g.RotateSpeed, v => g.RotateSpeed = v));

        // Unity remembers the screen size itself, so only the rest is saved here. No fullscreen toggle: browsers only
        // allow it from their own fullscreen button
        section = AddSection("Display", true);
        AddResolution(section);
        if (QualitySettings.names.Length > 1)
            section.Settings.Add(MenuSetting.Choice("Graphics Quality", QualitySettings.names, QualitySettings.GetQualityLevel, i => QualitySettings.SetQualityLevel(i, true)));
        section.Settings.Add(MenuSetting.Toggle("VSync", () => QualitySettings.vSyncCount > 0, v => QualitySettings.vSyncCount = v ? 1 : 0));
        section.Settings.Add(MenuSetting.Choice("Frame Rate Limit (VSync off)", FrameRateNames, CurrentFrameRateIndex, i => UnityEngine.Application.targetFrameRate = FrameRates[i]));
        if (p != null) section.Settings.Add(MenuSetting.Slider("Field Of View", 50f, 110f, 1f, "0", () => p.FieldOfView, v => p.FieldOfView = v));

        section = AddSection("Audio", true);
        section.Settings.Add(MenuSetting.Slider("Master Volume", 0f, 1f, 0.05f, "0%", () => AudioListener.volume, v => AudioListener.volume = v));
        Audiomanager music = Audiomanager.Instance;
        if (music != null) section.Settings.Add(MenuSetting.Slider("Music Volume", 0f, 1f, 0.05f, "0%", () => music.Volume, music.SetVolume));
        CharacterVoices voices = CharacterVoices.Instance;
        if (voices != null) section.Settings.Add(MenuSetting.Slider("Voice Volume", 0f, 1f, 0.05f, "0%", () => voices.Volume, v => voices.Volume = v));

        section = AddSection("Gameplay", true);
        if (d != null)
        {
            section.Settings.Add(SpeedChoice("Text Speed", TextSpeedNames, TextSpeeds, () => d.LettersPerSecond, v => d.LettersPerSecond = v));
            section.Settings.Add(MenuSetting.Toggle("Show Talk Button Prompt", () => d.ShowTalkPrompt, v => d.ShowTalkPrompt = v));
        }
        if (g != null) section.Settings.Add(MenuSetting.Toggle("Glow On Grabbable Objects", () => g.ShowGlow, v => g.ShowGlow = v));

        // Features still being tried out, off unless turned on here
        ChapterSkip skip = chapterSkip;
        if (skip != null)
        {
            section = AddSection("Experimental", true);
            SettingsSection experimental = section;
            section.Settings.Add(MenuSetting.Toggle("Chapter Skip (keys " + skip.KeyHint + ")", () => skip.KeysOn, v => SetChapterSkip(skip, experimental, v)));
        }

        if (showTuning) BuildTuning(p, g, d);

        sections.RemoveAll(s => s.Settings.Count == 0);
    }

    // The old Playtest pages, for tuning while testing
    private void BuildTuning(FirstPersonController p, ObjectGrabber g, PlayerDialogue d)
    {
        SettingsSection section;
        if (p != null)
        {
            section = AddSection("Tuning: Player", false);
            section.Settings.Add(MenuSetting.Slider("Walk Speed", 0.5f, 15f, 0.5f, "0.0", () => p.WalkSpeed, v => p.WalkSpeed = v));
            section.Settings.Add(MenuSetting.Slider("Sprint Speed", 0.5f, 25f, 0.5f, "0.0", () => p.SprintSpeed, v => p.SprintSpeed = v));
            section.Settings.Add(MenuSetting.Slider("Gravity", -40f, -1f, 0.5f, "0.0", () => p.Gravity, v => p.Gravity = v));
            section.Settings.Add(MenuSetting.Slider("Look Up/Down Limit", 30f, 90f, 1f, "0", () => p.LookLimit, v => p.LookLimit = v));
        }

        if (g != null)
        {
            section = AddSection("Tuning: Grabbing", false);
            section.Settings.Add(MenuSetting.Slider("Grab Reach", 1f, 8f, 0.25f, "0.00", () => g.Reach, v => g.Reach = v));
            section.Settings.Add(MenuSetting.Slider("Grab Aim Forgiveness", 0f, 1f, 0.05f, "0.00", () => g.AimForgiveness, v => g.AimForgiveness = v));
            section.Settings.Add(MenuSetting.Slider("Heaviest Liftable Mass", 1f, 100f, 1f, "0", () => g.MaxMass, v => g.MaxMass = v));
            section.Settings.Add(MenuSetting.Slider("Closest Hold Distance", 0.25f, 5f, 0.25f, "0.00", () => g.ClosestHold, v => g.ClosestHold = v));
            section.Settings.Add(MenuSetting.Slider("Farthest Hold Distance", 0.5f, 8f, 0.25f, "0.00", () => g.FarthestHold, v => g.FarthestHold = v));
            section.Settings.Add(MenuSetting.Slider("Carry Strength", 1f, 40f, 1f, "0", () => g.FollowStrength, v => g.FollowStrength = v));
        }

        if (d != null)
        {
            section = AddSection("Tuning: Talking", false);
            section.Settings.Add(MenuSetting.Slider("Talk Distance", 1f, 10f, 0.25f, "0.00", () => d.TalkRange, v => d.TalkRange = v));
            section.Settings.Add(MenuSetting.Slider("Talk Aim Forgiveness", 0f, 1f, 0.05f, "0.00", () => d.TalkAimForgiveness, v => d.TalkAimForgiveness = v));
        }

        // NPC rows show the first NPC's value and change every NPC at once
        section = AddSection("Tuning: NPCs & World", false);
        if (NPCPatrol.Active.Count > 0)
        {
            section.Settings.Add(MenuSetting.Slider("NPC Walk Speed", 0.25f, 6f, 0.25f, "0.00", () => ReadNPC(n => n.WalkSpeed), v => ForEachNPC(n => n.WalkSpeed = v)));
            section.Settings.Add(MenuSetting.Toggle("NPC Random Wait", () => ReadNPC(n => n.UseRandomWait), v => ForEachNPC(n => n.UseRandomWait = v)));
            section.Settings.Add(MenuSetting.Slider("NPC Wait (not random)", 0f, 30f, 0.5f, "0.0", () => ReadNPC(n => n.WaitTime), v => ForEachNPC(n => n.WaitTime = v)));
            section.Settings.Add(MenuSetting.Slider("NPC Shortest Random Wait", 0f, 30f, 0.5f, "0.0", () => ReadNPC(n => n.ShortestWait), v => ForEachNPC(n => n.ShortestWait = v)));
            section.Settings.Add(MenuSetting.Slider("NPC Longest Random Wait", 0f, 30f, 0.5f, "0.0", () => ReadNPC(n => n.LongestWait), v => ForEachNPC(n => n.LongestWait = v)));
            section.Settings.Add(MenuSetting.Toggle("NPCs Stop For Player", () => ReadNPC(n => n.StopForPlayer), v => ForEachNPC(n => n.StopForPlayer = v)));
            section.Settings.Add(MenuSetting.Slider("NPC Stop Distance", 0f, 6f, 0.25f, "0.00", () => ReadNPC(n => n.StopRange), v => ForEachNPC(n => n.StopRange = v)));
        }

        NPCFacePlayer[] facers = FindObjectsByType<NPCFacePlayer>();
        if (facers.Length > 0)
        {
            section.Settings.Add(MenuSetting.Slider("NPC Notice Distance", 0f, 20f, 0.5f, "0.0", () => facers[0].NoticeRange, v => SetAll(facers, f => f.NoticeRange = v)));
            section.Settings.Add(MenuSetting.Slider("NPC Turn Speed", 0.5f, 15f, 0.5f, "0.0", () => facers[0].TurnSpeed, v => SetAll(facers, f => f.TurnSpeed = v)));
        }

        // The game is paused while the menu is up, so this takes effect when it closes
        section.Settings.Add(MenuSetting.Slider("Game Speed", 0.25f, 3f, 0.25f, "0.00x", () => gameSpeed, v => gameSpeed = v));
    }

    private SettingsSection AddSection(string title, bool saved)
    {
        var section = new SettingsSection { Title = title, Saved = saved };
        sections.Add(section);
        return section;
    }

    // A few named speeds instead of a number. The scene's value is Normal, and the others are multiples of it
    private static MenuSetting SpeedChoice(string label, string[] names, float[] multiples, Func<float> get, Action<float> set)
    {
        float normal = get();
        return MenuSetting.Choice(label, names, () => ClosestSpeed(get() / Mathf.Max(0.0001f, normal), multiples), i => set(normal * multiples[i]));
    }

    private static int ClosestSpeed(float multiple, float[] multiples)
    {
        int best = 0;
        for (int i = 1; i < multiples.Length; i++)
        {
            if (Mathf.Abs(multiples[i] - multiple) < Mathf.Abs(multiples[best] - multiple)) best = i;
        }
        return best;
    }

    private MenuSetting Unsaved(MenuSetting setting)
    {
        notSaved.Add(setting);
        return setting;
    }

    // Lists each screen size once (Unity reports every refresh rate separately). Skipped where only one size exists, e.g. in the editor
    private void AddResolution(SettingsSection section)
    {
        var sizes = new List<Vector2Int>();
        foreach (Resolution resolution in Screen.resolutions)
        {
            var size = new Vector2Int(resolution.width, resolution.height);
            if (!sizes.Contains(size)) sizes.Add(size);
        }

        var current = new Vector2Int(Screen.width, Screen.height);
        if (!sizes.Contains(current)) sizes.Add(current);
        if (sizes.Count < 2) return;

        var names = new string[sizes.Count];
        for (int i = 0; i < sizes.Count; i++) names[i] = sizes[i].x + " x " + sizes[i].y;

        // Screen.width only updates a frame after a change, so the chosen index is tracked here instead
        resolutionIndex = sizes.IndexOf(current);
        section.Settings.Add(Unsaved(MenuSetting.Choice("Resolution", names, () => resolutionIndex, i =>
        {
            resolutionIndex = i;
            Screen.SetResolution(sizes[i].x, sizes[i].y, Screen.fullScreenMode);
        })));
    }

    private static int CurrentFrameRateIndex()
    {
        int index = Array.IndexOf(FrameRates, UnityEngine.Application.targetFrameRate);
        return index >= 0 ? index : FrameRates.Length - 1;
    }

    // Falls back to the type's default if every NPC has been removed since the menu was built
    private static T ReadNPC<T>(Func<NPCPatrol, T> read)
    {
        IReadOnlyList<NPCPatrol> npcs = NPCPatrol.Active;
        return npcs.Count > 0 && npcs[0] != null ? read(npcs[0]) : default;
    }

    private static void ForEachNPC(Action<NPCPatrol> apply)
    {
        IReadOnlyList<NPCPatrol> npcs = NPCPatrol.Active;
        for (int i = 0; i < npcs.Count; i++)
        {
            if (npcs[i] != null) apply(npcs[i]);
        }
    }

    private static void SetAll<T>(T[] targets, Action<T> apply) where T : UnityEngine.Object
    {
        foreach (T target in targets)
        {
            if (target != null) apply(target);
        }
    }

    private void UpdateStyle()
    {
        style.Font = font;
        style.ButtonTextSize = buttonSize;
        style.SettingTextSize = settingTextSize;
        style.Text = buttonColor;
        style.SelectedText = selectedTextColor;
        style.SelectedBack = selectedBackColor;
        style.Track = trackColor;
        style.Fill = titleColor;
        style.Shadow = shadowColor;
    }

    private void BuildUI()
    {
        UpdateStyle();
        mainList = new MenuList(style);
        tutorialList = new MenuList(style);
        creditsList = new MenuList(style);
        playtestList = new MenuList(style);

        canvas = RuntimeUI.CreateCanvas("Main Menu UI", SortingOrder);
        background = RuntimeUI.CreateImage("Background", canvas.transform, backgroundColor);
        RuntimeUI.Stretch(background.rectTransform);

        // Fills the screen at the image's own shape, cropping the edges rather than stretching it
        picture = RuntimeUI.CreateImage("Background Image", canvas.transform, Color.white);
        RuntimeUI.Stretch(picture.rectTransform);
        pictureFit = picture.gameObject.AddComponent<AspectRatioFitter>();
        pictureFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

        pictureDarken = RuntimeUI.CreateImage("Darken", canvas.transform, Color.clear);
        RuntimeUI.Stretch(pictureDarken.rectTransform);

        BuildMainPage();
        BuildTutorialPage();
        BuildCreditsPage();
        BuildSettingsPage();
        foreach (SettingsSection section in sections) BuildSectionPage(section);

        ApplyLook();
        canvas.gameObject.SetActive(false);
    }

    private void BuildMainPage()
    {
        RectTransform pageRect = RuntimeUI.CreateCenteredColumn("Main Page", canvas.transform, 56f);
        mainPage = pageRect.gameObject;
        pageRect.offsetMin = new Vector2(0f, -mainMenuDrop);
        pageRect.offsetMax = new Vector2(0f, -mainMenuDrop);

        titleText = CreateText("Title", pageRect, titleSize, TextAnchor.MiddleCenter);
        titleText.rectTransform.sizeDelta = new Vector2(1600f, 0f);

        Transform box = CreateBox("Buttons", pageRect, buttonsWidth, ButtonsBoxPadding, 2f);
        mainList.AddButton(box, () => startText, StartGame);
        mainList.AddButton(box, () => tutorialButtonText, ShowTutorial);
        if (showPlaytestButton) mainList.AddButton(box, () => playtestButtonText, ShowSettings);
        if (showCreditsButton) mainList.AddButton(box, () => creditsButtonText, ShowCredits);
    }

    private void BuildTutorialPage()
    {
        RectTransform pageRect = RuntimeUI.CreateCenteredColumn("How To Play Page", canvas.transform, 0f);
        tutorialPage = pageRect.gameObject;

        Transform box = CreateBox("How To Play", pageRect, tutorialWidth, TutorialBoxPadding, 18f);
        tutorialTitleText = CreateText("Page Title", box, pageTitleSize, TextAnchor.UpperLeft);
        tutorialBodyText = CreateText("Page Text", box, pageTextSize, TextAnchor.UpperLeft);
        tutorialBodyText.lineSpacing = 1.1f;
        tutorialBodyText.supportRichText = true;

        tutorialList.AddButton(box, () => backText, ShowMainPage);
    }

    private void BuildCreditsPage()
    {
        RectTransform pageRect = RuntimeUI.CreateCenteredColumn("Credits Page", canvas.transform, 0f);
        creditsPage = pageRect.gameObject;

        creditsBox = CreateBox("Credits", pageRect, creditsWidth, TutorialBoxPadding, 18f);
        creditsTitleText = CreateText("Page Title", creditsBox, pageTitleSize + 8, TextAnchor.UpperCenter);

        // A window the credits scroll through, fading out at its top and bottom edges
        creditsView = RuntimeUI.CreateRect("Credits Window", creditsBox);
        creditsView.gameObject.AddComponent<LayoutElement>().preferredHeight = creditsViewHeight;
        var mask = creditsView.gameObject.AddComponent<RectMask2D>();
        mask.softness = new Vector2Int(0, CreditsFadeEdge);

        creditsBodyText = CreateText("Roll", creditsView, creditsTextSize, TextAnchor.UpperCenter);
        creditsBodyText.lineSpacing = 1.1f;
        creditsBodyText.supportRichText = true;
        creditsContent = creditsBodyText.rectTransform;
        creditsContent.anchorMin = new Vector2(0f, 1f);
        creditsContent.anchorMax = new Vector2(1f, 1f);
        creditsContent.pivot = new Vector2(0.5f, 1f);
        creditsContent.sizeDelta = Vector2.zero;

        creditsList.AddButton(creditsBox, () => backText, ShowMainPage);
    }

    private void RefreshCredits()
    {
        if (creditsTitleText == null) return;

        SetText(creditsTitleText, creditsTitle, titleColor);
        SetText(creditsBodyText, CreditsText() + AssetsText() + CreditsFooterText(), textColor);
        creditsList.MarkDirty();
    }

    // Mouse wheel down moves further through the credits
    private void ScrollCredits(Mouse mouse)
    {
        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f) creditsOffset -= Mathf.Sign(wheel) * CreditsWheelStep;
        PlaceCredits();
    }

    // Stops at the top, and at the bottom once the last line is in view
    private void PlaceCredits()
    {
        if (creditsContent == null) return;

        float rollHeight = creditsBodyText.preferredHeight;
        creditsContent.sizeDelta = new Vector2(0f, rollHeight);
        // Kept clear of the faded edges, so the first and last lines read fully
        float furthest = Mathf.Max(-CreditsFadeEdge, rollHeight - creditsViewHeight + CreditsFadeEdge);
        creditsOffset = Mathf.Clamp(creditsOffset, -CreditsFadeEdge, furthest);
        creditsContent.anchoredPosition = new Vector2(0f, creditsOffset);
    }

    // A section heading in the roll, bold and larger, with a gap above unless it's first
    private string CreditsHeader(string header, bool first)
    {
        if (string.IsNullOrWhiteSpace(header)) return first ? "" : "\n\n\n";

        var builder = new System.Text.StringBuilder();
        if (!first) builder.Append("\n\n\n");
        builder.Append("<size=").Append(creditsTextSize + 8).Append("><b>").Append(TypedLine.ColorTag(buttonColor))
               .Append(header.Trim().ToUpper()).Append("</color></b></size>\n\n");
        return builder.ToString();
    }

    // The models heading, then each asset in the title color with its maker, and the license and source smaller underneath
    private string AssetsText()
    {
        if (!assetCredits.Exists(asset => asset != null && !string.IsNullOrWhiteSpace(asset.title))) return "";

        var builder = new System.Text.StringBuilder(CreditsHeader(assetsTitle, false));
        int smallSize = Mathf.Max(1, creditsTextSize - 8);
        bool any = false;
        foreach (AssetCredit asset in assetCredits)
        {
            if (asset == null || string.IsNullOrWhiteSpace(asset.title)) continue;
            if (any) builder.Append("\n<size=").Append(smallSize / 2).Append(">\n</size>");

            any = true;
            builder.Append(TypedLine.ColorTag(titleColor)).Append(asset.title.Trim()).Append("</color>");
            if (!string.IsNullOrWhiteSpace(asset.author)) builder.Append("  by ").Append(asset.author.Trim());

            string details = string.Join("  -  ", new[] { asset.license, asset.source }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));
            if (details.Length > 0) builder.Append("\n<size=").Append(smallSize).Append('>').Append(details).Append("</size>");
        }
        return builder.ToString();
    }

    // The team heading, then each name in the title color with the roles a little smaller underneath
    private string CreditsText()
    {
        var builder = new System.Text.StringBuilder(CreditsHeader(teamHeader, true));
        int roleSize = Mathf.Max(1, creditsTextSize - 8);
        bool any = false;
        foreach (Credit credit in credits)
        {
            if (credit == null || string.IsNullOrWhiteSpace(credit.name)) continue;
            if (any) builder.Append("\n<size=").Append(roleSize / 2).Append(">\n</size>");
            any = true;

            builder.Append(TypedLine.ColorTag(titleColor)).Append(credit.name.Trim()).Append("</color>");
            if (!string.IsNullOrWhiteSpace(credit.roles)) builder.Append("\n<size=").Append(roleSize).Append('>').Append(credit.roles.Trim()).Append("</size>");
        }
        return builder.ToString();
    }

    // The last line of the roll, in the button color
    private string CreditsFooterText() =>
        string.IsNullOrWhiteSpace(creditsFooter) ? "" : "\n\n\n" + TypedLine.ColorTag(buttonColor) + creditsFooter.Trim() + "</color>";

    private void BuildSettingsPage()
    {
        RectTransform pageRect = RuntimeUI.CreateCenteredColumn("Settings Page", canvas.transform, 0f);
        playtestPage = pageRect.gameObject;

        Transform box = CreateBox("Settings", pageRect, playtestWidth, SettingsBoxPadding, 2f);
        playtestTitleText = CreateText("Page Title", box, pageTitleSize, TextAnchor.UpperLeft);

        foreach (SettingsSection section in sections) playtestList.AddButton(box, () => section.Title, () => OpenSection(section));

        playtestList.AddButton(box, () => resetAllText, ResetSettings);
        playtestList.AddButton(box, () => backText, GoBack);
    }

    private void BuildSectionPage(SettingsSection section)
    {
        RectTransform pageRect = RuntimeUI.CreateCenteredColumn(section.Title + " Page", canvas.transform, 0f);
        section.Root = pageRect.gameObject;
        section.List = new MenuList(style);

        Transform box = CreateBox(section.Title, pageRect, playtestWidth, SettingsBoxPadding, 2f);
        section.TitleText = CreateText("Page Title", box, pageTitleSize, TextAnchor.UpperLeft);

        foreach (MenuSetting setting in section.Settings) section.List.AddSetting(box, setting);

        section.List.AddButton(box, () => resetText, () => ResetSection(section));
        section.List.AddButton(box, () => backText, GoBack);
    }

    private Text CreateText(string name, Transform parent, int size, TextAnchor alignment)
    {
        Text text = RuntimeUI.CreateText(name, parent, font, size, textColor, alignment, shadowColor, out Shadow shadow);
        textShadows.Add(shadow);
        return text;
    }

    private Transform CreateBox(string name, Transform parent, float width, RectOffset padding, float spacing)
    {
        Image box = RuntimeUI.CreateBox(name, parent, width, boxColor, borderColor, padding, spacing, borders);
        boxes.Add(box);
        return box.transform;
    }

    // Pushes Inspector values onto the built UI. Runs once after building, then whenever a value is edited
    private void ApplyLook()
    {
        UpdateStyle();

        UpdateBackground();
        foreach (Image box in boxes) box.color = boxColor;
        foreach (Image border in borders) border.color = borderColor;
        foreach (Shadow shadow in textShadows) shadow.effectColor = shadowColor;

        SetText(titleText, gameTitle, titleColor);
        SetText(tutorialTitleText, tutorialTitle, titleColor);
        SetText(tutorialBodyText, ControlsText(), textColor);
        RefreshCredits();
        creditsBodyText.fontSize = creditsTextSize;
        creditsTitleText.fontSize = pageTitleSize + 8;
        SetText(playtestTitleText, playtestTitle, titleColor);
        foreach (SettingsSection section in sections) SetText(section.TitleText, section.Title, titleColor);

        mainList.MarkDirty();
        tutorialList.MarkDirty();
        creditsList.MarkDirty();
        playtestList.MarkDirty();
        foreach (SettingsSection section in sections) section.List.MarkDirty();
    }

    // The image is for the title screen. Settings opened during play keeps the tinted game view, so changes can be seen behind it
    private void UpdateBackground()
    {
        bool useImage = backgroundImage != null && !openedInGame;

        background.color = useImage ? Color.black : backgroundColor;
        picture.gameObject.SetActive(useImage);
        pictureDarken.gameObject.SetActive(useImage);
        if (!useImage) return;

        picture.sprite = backgroundImage;
        Rect size = backgroundImage.rect;
        pictureFit.aspectRatio = size.height > 0f ? size.width / size.height : 1f;
        pictureDarken.color = new Color(0f, 0f, 0f, imageDarken);
    }

    // Keys in [brackets] in the title color, and # lines as headings
    private string ControlsText()
    {
        var builder = new System.Text.StringBuilder();
        string keyTag = TypedLine.ColorTag(titleColor);
        string[] lines = (tutorialText ?? string.Empty).Replace("\r", string.Empty).Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0) builder.Append('\n');

            string line = lines[i];
            if (line.StartsWith("#"))
            {
                builder.Append(keyTag).Append("<b>").Append(line.TrimStart('#').Trim().ToUpper()).Append("</b></color>");
                continue;
            }
            builder.Append(System.Text.RegularExpressions.Regex.Replace(line, @"\[([^\]]+)\]", m => keyTag + "[" + m.Groups[1].Value + "]</color>"));
        }
        return builder.ToString();
    }

    private static void SetText(Text target, string value, Color color)
    {
        target.text = value;
        target.color = color;
    }
}