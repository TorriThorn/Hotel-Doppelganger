using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Random = UnityEngine.Random;
using Text = UnityEngine.UI.Text;

// The wrong-accusation death: the monster's picture rushes at the camera with its last line, the screen cuts to
// black and every sound stops, then a slice, blood across the screen and Game Over. Try Again restarts the level.
// Call Play from any UnityEvent, e.g. the last choice after accusing the wrong person
[AddComponentMenu("Game/UI/Game Over")]
public class GameOver : MonoBehaviour
{
    // Above everything but the startup notice
    private const int SortingOrder = 350;
    private const int SplatterSize = 512;
    private const float StartScale = 0.45f;
    private const float EndScale = 7f;

    private static RectOffset ButtonsBoxPadding => new RectOffset(16, 16, 14, 14);

    [Header("The Monster")]
    // e.g. Helena's Wendigo
    [DisplayAs("Monster Picture")]
    [SerializeField] private Sprite monsterPicture;

    [DisplayAs("Its Last Line", Lines = 2)]
    [SerializeField] private string monsterLine = "You accused the wrong monster!";

    // A different font from everyone else, so the monster's voice stands out
    [DisplayAs("Line Font (optional)")]
    [SerializeField] private Font monsterFont;

    [DisplayAs("Line Color")]
    [SerializeField] private Color monsterLineColor = new Color(0.85f, 0.12f, 0.1f);

    [DisplayAs("Line Size", Min = 1f)]
    [SerializeField] private int monsterLineSize = 56;

    [Header("Sound")]
    [DisplayAs("Rush Sound (optional)")]
    [SerializeField] private AudioClip rushSound;

    [DisplayAs("Slice Sound (optional)")]
    [SerializeField] private AudioClip sliceSound;

    [Header("Game Over Screen")]
    [DisplayAs("Title")]
    [SerializeField] private string title = "Game Over";

    [DisplayAs("Message (optional)", Lines = 2)]
    [SerializeField] private string message = "Accuse ONLY when you are certain.";

    [DisplayAs("Try Again Button Text")]
    [SerializeField] private string tryAgainText = "Try Again";

    // On, Try Again goes back to just before the fatal choice instead of restarting the whole level
    [DisplayAs("Try Again Goes Back A Step")]
    [SerializeField] private bool tryAgainGoesBack = true;

    // e.g. Helena, so the player is back in her conversation and can pick something else
    [DisplayAs("Then Talk To (optional)", ShowIf = nameof(tryAgainGoesBack))]
    [SerializeField] private NPCDialogue talkToAfter;

    [DisplayAs("Show Quit Button")]
    [SerializeField] private bool showQuitButton = true;

    [DisplayAs("Quit Button Text", ShowIf = nameof(showQuitButton))]
    [SerializeField] private string quitText = "Quit";

    [Foldout("Timing")]
    [DisplayAs("Line Shows For (seconds)", Min = 0f)]
    [SerializeField] private float lineTime = 1.6f;

    [DisplayAs("Rush Time (seconds)", Min = 0.05f)]
    [SerializeField] private float rushTime = 0.45f;

    [DisplayAs("Silence Before The Slice (seconds)", Min = 0f)]
    [SerializeField] private float silenceTime = 0.8f;

    [DisplayAs("Blood Before Game Over (seconds)", Min = 0f)]
    [SerializeField] private float bloodTime = 1.5f;

    [Foldout("Events")]
    public UnityEvent onGameOver;

    [Foldout("Look")]
    [DisplayAs("Font (optional)")]
    [SerializeField] private Font font;

    [DisplayAs("Blood Color")]
    [SerializeField] private Color bloodColor = new Color(0.45f, 0.02f, 0.02f);

    [DisplayAs("Title Color")]
    [SerializeField] private Color titleColor = new Color(0.85f, 0.83f, 0.78f);

    [DisplayAs("Message Color")]
    [SerializeField] private Color textColor = new Color(0.6f, 0.58f, 0.54f);

    [DisplayAs("Button Text Color")]
    [SerializeField] private Color buttonColor = new Color(0.6f, 0.58f, 0.54f);

    [DisplayAs("Highlighted Button Text")]
    [SerializeField] private Color selectedTextColor = Color.black;

    [DisplayAs("Highlighted Button Background")]
    [SerializeField] private Color selectedBackColor = new Color(0.85f, 0.83f, 0.78f);

    [DisplayAs("Box Color")]
    [SerializeField] private Color boxColor = new Color(0f, 0f, 0f, 0.92f);

    [DisplayAs("Box Border")]
    [SerializeField] private Color borderColor = new Color(0.85f, 0.83f, 0.78f, 0.5f);

    [DisplayAs("Text Shadow Color")]
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.9f);

    [Foldout("References (filled in automatically)")]
    [DisplayAs("Player (optional)")]
    [SerializeField] private FirstPersonController player;

    [DisplayAs("Player Dialogue (optional)")]
    [SerializeField] private PlayerDialogue dialogue;

    private readonly MenuStyle style = new MenuStyle();
    private readonly List<Image> borders = new List<Image>();

    private MenuList buttons;
    private Canvas canvas;
    private Image black;
    private Image monster;
    private Text lineText;
    private Image splatter;
    private Image drips;
    private CanvasGroup ending;
    private AudioSource voice;
    private bool buttonsReady;
    private MonoBehaviour runner;
    private Coroutine routine;

    public bool HasEnded { get; private set; }

    private void Awake() => Prepare();

    private void OnDestroy()
    {
        if (HasEnded)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Update()
    {
        if (HasEnded && !buttonsReady) HoldGameplay();
    }

    public void Play()
    {
        if (HasEnded) return;

        HasEnded = true;
        Prepare();

        // Runs from the player's dialogue if this object is switched off, so it still plays
        runner = isActiveAndEnabled ? this : (MonoBehaviour)dialogue;
        if (runner == null) runner = this;
        routine = runner.StartCoroutine(PlayRoutine());
    }

    // Builds everything the first time it's needed, whether that's Awake or the first Play
    private void Prepare()
    {
        if (canvas != null) return;

        if (player == null) player = FindAnyObjectByType<FirstPersonController>();
        if (dialogue == null) dialogue = FindAnyObjectByType<PlayerDialogue>();

        // Still heard once every other sound has been cut
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.ignoreListenerPause = true;
        voice.spatialBlend = 0f;

        BuildUI();
    }

    // In Play mode, ⋮ > Test Game Over plays it straight away, to check it apart from the dialogue
    [ContextMenu("Test Game Over")]
    private void TestPlay()
    {
        if (UnityEngine.Application.isPlaying) Play();
    }

    public void TryAgain()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (tryAgainGoesBack) GoBack();
        else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Clears the screen and hands the game back as it was just before the fatal choice
    private void GoBack()
    {
        if (routine != null && runner != null) runner.StopCoroutine(routine);
        routine = null;
        HasEnded = false;
        buttonsReady = false;

        voice.Stop();
        ending.alpha = 0f;
        black.color = Color.clear;
        monster.gameObject.SetActive(false);
        lineText.gameObject.SetActive(false);
        splatter.gameObject.SetActive(false);
        drips.gameObject.SetActive(false);
        canvas.gameObject.SetActive(false);

        if (player != null) player.InputLocked = false;
        FirstPersonController.SetCursorLocked(true);

        if (talkToAfter == null || dialogue == null) return;
        MonoBehaviour opener = isActiveAndEnabled ? this : (MonoBehaviour)dialogue;
        opener.StartCoroutine(TalkWhenReady());
    }

    // The camera may still be easing back from the last conversation, so this waits until a new one can start
    private IEnumerator TalkWhenReady()
    {
        for (float waited = 0f; waited < 2f; waited += Time.unscaledDeltaTime)
        {
            if (!dialogue.IsBusy && dialogue.StartConversation(talkToAfter)) yield break;
            yield return null;
        }
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        UnityEngine.Application.Quit();
#endif
    }

    private IEnumerator PlayRoutine()
    {
        // Let the choice that started this finish its own frame first
        yield return null;
        if (dialogue != null) dialogue.EndConversation();
        HoldGameplay();

        canvas.gameObject.SetActive(true);
        Time.timeScale = 0f;

        // The monster and its line, small in the middle of a black screen
        black.color = new Color(0f, 0f, 0f, 0f);
        monster.gameObject.SetActive(monsterPicture != null);
        monster.rectTransform.localScale = Vector3.one * StartScale;
        lineText.gameObject.SetActive(true);
        yield return Animate(0.3f, t =>
        {
            black.color = new Color(0f, 0f, 0f, t);
            monster.color = new Color(1f, 1f, 1f, t);
            lineText.color = WithAlpha(monsterLineColor, t);
        });
        yield return new WaitForSecondsRealtime(lineTime);

        // Then it rushes the camera
        lineText.gameObject.SetActive(false);
        if (rushSound != null) voice.PlayOneShot(rushSound);
        for (float time = 0f; time < rushTime; time += Time.unscaledDeltaTime)
        {
            float t = time / rushTime;
            monster.rectTransform.localScale = Vector3.one * Mathf.Lerp(StartScale, EndScale, t * t * t);
            yield return null;
        }

        // Cut to black, and everything goes quiet
        monster.gameObject.SetActive(false);
        black.color = Color.black;
        voice.Stop();
        AudioListener.pause = true;
        yield return new WaitForSecondsRealtime(silenceTime);

        if (sliceSound != null) voice.PlayOneShot(sliceSound);
        yield return Splatter();
        yield return new WaitForSecondsRealtime(bloodTime);

        onGameOver?.Invoke();
        Mouse mouse = Mouse.current;
        buttons.Reset(mouse != null ? mouse.position.ReadValue() : Vector2.zero);
        buttons.Refresh();
        yield return Animate(1f, t => ending.alpha = t);
        buttonsReady = true;

        // Kept here rather than in Update, so the buttons work even if this object is switched off
        while (true)
        {
            HoldGameplay();
            Mouse buttonsMouse = Mouse.current;
            if (buttonsMouse != null)
            {
                buttons.HandleInput(buttonsMouse);
                buttons.Refresh();
            }
            yield return null;
        }
    }

    // Hits all at once, then runs down the screen
    private IEnumerator Splatter()
    {
        splatter.gameObject.SetActive(true);
        drips.gameObject.SetActive(true);
        drips.fillAmount = 0f;

        yield return Animate(0.12f, t => splatter.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, t));
        yield return Animate(2.5f, t => drips.fillAmount = t);
    }

    private void HoldGameplay()
    {
        if (player != null) player.InputLocked = true;
        FirstPersonController.SetCursorLocked(false);
    }

    private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);

    private static IEnumerator Animate(float duration, Action<float> apply)
    {
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            apply(Mathf.SmoothStep(0f, 1f, time / duration));
            yield return null;
        }
        apply(1f);
    }

    private void BuildUI()
    {
        style.Font = font;
        style.ButtonTextSize = 32;
        style.Text = buttonColor;
        style.SelectedText = selectedTextColor;
        style.SelectedBack = selectedBackColor;
        style.Shadow = shadowColor;
        buttons = new MenuList(style);

        canvas = RuntimeUI.CreateCanvas("Game Over UI", SortingOrder);

        black = RuntimeUI.CreateImage("Black", canvas.transform, Color.clear);
        RuntimeUI.Stretch(black.rectTransform);

        monster = RuntimeUI.CreateImage("Monster", canvas.transform, Color.white);
        monster.sprite = monsterPicture;
        monster.preserveAspect = true;
        RectTransform monsterRect = monster.rectTransform;
        monsterRect.sizeDelta = new Vector2(900f, 900f);
        monsterRect.anchoredPosition = new Vector2(0f, 40f);

        lineText = RuntimeUI.CreateText("Monster Line", canvas.transform, monsterFont != null ? monsterFont : font,
            monsterLineSize, monsterLineColor, TextAnchor.MiddleCenter, shadowColor, out _);
        lineText.text = monsterLine;
        RectTransform lineRect = lineText.rectTransform;
        lineRect.anchorMin = lineRect.anchorMax = lineRect.pivot = new Vector2(0.5f, 0f);
        lineRect.sizeDelta = new Vector2(1600f, 120f);
        lineRect.anchoredPosition = new Vector2(0f, 120f);

        splatter = CreateBlood("Blood", false);
        drips = CreateBlood("Drips", true);
        drips.type = Image.Type.Filled;
        drips.fillMethod = Image.FillMethod.Vertical;
        drips.fillOrigin = (int)Image.OriginVertical.Top;

        RectTransform page = RuntimeUI.CreateCenteredColumn("Game Over", canvas.transform, 28f);
        ending = page.gameObject.AddComponent<CanvasGroup>();
        ending.alpha = 0f;

        Text titleText = RuntimeUI.CreateText("Title", page, font, 96, titleColor, TextAnchor.MiddleCenter, shadowColor, out _);
        titleText.text = title;
        titleText.rectTransform.sizeDelta = new Vector2(1600f, 0f);

        if (!string.IsNullOrWhiteSpace(message))
        {
            Text messageText = RuntimeUI.CreateText("Message", page, font, 30, textColor, TextAnchor.MiddleCenter, shadowColor, out _);
            messageText.text = message;
            messageText.rectTransform.sizeDelta = new Vector2(1200f, 0f);
        }

        Image box = RuntimeUI.CreateBox("Buttons", page, 420f, boxColor, borderColor, ButtonsBoxPadding, 2f, borders);
        buttons.AddButton(box.transform, () => tryAgainText, TryAgain);
        if (showQuitButton) buttons.AddButton(box.transform, () => quitText, QuitGame);
        buttons.MarkDirty();

        monster.gameObject.SetActive(false);
        splatter.gameObject.SetActive(false);
        drips.gameObject.SetActive(false);
        canvas.gameObject.SetActive(false);
    }

    private Image CreateBlood(string name, bool dripping)
    {
        Image image = RuntimeUI.CreateImage(name, canvas.transform, Color.white);
        Texture2D texture = PaintBlood(dripping);
        image.sprite = Sprite.Create(texture, new Rect(0f, 0f, SplatterSize, SplatterSize), new Vector2(0.5f, 0.5f));
        image.rectTransform.sizeDelta = new Vector2(1500f, 1500f);
        image.rectTransform.anchoredPosition = new Vector2(-80f, 60f);
        image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);
        return image;
    }

    // A splatter painted from circles: one big burst, a ring of droplets, and streaks or drips running down from it
    private Texture2D PaintBlood(bool dripping)
    {
        var texture = new Texture2D(SplatterSize, SplatterSize, TextureFormat.RGBA32, false);
        var pixels = new Color32[SplatterSize * SplatterSize];
        var shapes = new List<Vector4>();
        var state = Random.state;
        Random.InitState(dripping ? 7 : 3);

        Vector2 center = new Vector2(SplatterSize * 0.5f, SplatterSize * 0.55f);
        if (!dripping)
        {
            shapes.Add(new Vector4(center.x, center.y, 70f, 0f));
            for (int i = 0; i < 14; i++)
            {
                Vector2 lump = center + Random.insideUnitCircle * 60f;
                shapes.Add(new Vector4(lump.x, lump.y, Random.Range(25f, 45f), 0f));
            }
            for (int i = 0; i < 60; i++)
            {
                Vector2 drop = center + Random.insideUnitCircle.normalized * Random.Range(90f, 230f);
                shapes.Add(new Vector4(drop.x, drop.y, Random.Range(2f, 10f), 0f));
            }
        }
        else
        {
            for (int i = 0; i < 9; i++)
            {
                float x = center.x + Random.Range(-90f, 90f);
                float length = Random.Range(60f, 230f);
                shapes.Add(new Vector4(x, center.y - 30f, Random.Range(5f, 10f), length));
            }
        }
        Random.state = state;

        Color32 clear = new Color32(0, 0, 0, 0);
        for (int y = 0; y < SplatterSize; y++)
        {
            for (int x = 0; x < SplatterSize; x++)
            {
                float coverage = 0f;
                foreach (Vector4 shape in shapes)
                {
                    float dx = x - shape.x;
                    float dy = shape.w > 0f ? Mathf.Max(0f, Mathf.Max(y - shape.y, shape.y - shape.w - y)) : y - shape.y;

                    // Drips swell into a bead at the bottom
                    float radius = shape.z;
                    if (shape.w > 0f && y < shape.y - shape.w + shape.z * 2f) radius *= 1.4f;

                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    coverage = Mathf.Max(coverage, Mathf.Clamp01(radius - distance + 0.5f));
                    if (coverage >= 1f) break;
                }

                if (coverage <= 0f)
                {
                    pixels[y * SplatterSize + x] = clear;
                    continue;
                }

                float shade = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                Color color = new Color(bloodColor.r * shade, bloodColor.g * shade, bloodColor.b * shade, bloodColor.a * coverage);
                pixels[y * SplatterSize + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}