using UnityEngine;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

// Makes something easy to spot when it matters, e.g. the breaker while the lights are out or a bottle while it
// floats: the same soft glow as unfound items, plus a pulsing marker over it that shows even in the dark
[AddComponentMenu("Game/Interaction/Object Highlight")]
[DisallowMultipleComponent]
public class ObjectHighlight : MonoBehaviour
{
    public enum GlowWhen
    {
        Always,
        WhileLightsAreOut,
        WhileFloating,
        OnlyWhenTurnedOn
    }

    // Above the dark overlay of a Light Flicker, below Salem's thoughts and the dialogue
    private const int SortingOrder = 88;
    private const float MarkerSize = 26f;
    private const float EdgeMargin = 60f;
    private const float PulseSpeed = 6f;

    [Header("When")]
    [DisplayAs("Highlight")]
    [SerializeField] private GlowWhen glowWhen = GlowWhen.Always;

    // Needs a Usable on this object, e.g. the breaker stops once it's been flipped
    [DisplayAs("Stop Once Used")]
    [SerializeField] private bool stopOnceUsed;

    [Header("Look")]
    [DisplayAs("Glow")]
    [SerializeField] private bool glow = true;

    [DisplayAs("Show Marker")]
    [SerializeField] private bool showMarker = true;

    [DisplayAs("Marker Label (optional)", ShowIf = nameof(showMarker))]
    [SerializeField] private string label = "";

    [DisplayAs("Marker Color", ShowIf = nameof(showMarker))]
    [SerializeField] private Color markerColor = new Color(1f, 0.8f, 0.35f, 1f);

    [DisplayAs("Marker Shows Within (meters, 0 = anywhere)", ShowIf = nameof(showMarker), Min = 0f)]
    [SerializeField] private float markerRange = 12f;

    // Off screen, the marker sits on the edge of the screen on its side, pointing the way
    [DisplayAs("Keep Marker On Screen Edge", ShowIf = nameof(showMarker))]
    [SerializeField] private bool pinToEdge;

    private MeshFilter[] meshes;
    private Renderer[] parts;
    private Usable usable;
    private FloatingBottle bottle;
    private PlayerDialogue dialogue;
    private bool turnedOn;

    private Canvas canvas;
    private RectTransform marker;
    private Image markerIcon;
    private Text markerLabel;

    public bool IsOn => Wanted();

    private void Awake()
    {
        meshes = GetComponentsInChildren<MeshFilter>(true);
        parts = GetComponentsInChildren<Renderer>(true);
        TryGetComponent(out usable);
        TryGetComponent(out bottle);
    }

    private void OnDisable()
    {
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void Start()
    {
        dialogue = FindAnyObjectByType<PlayerDialogue>();
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void LateUpdate()
    {
        bool on = Wanted();
        if (on && glow) ItemGlow.Get().DrawGlowFor(meshes);

        bool busy = IntroCutscene.IsPlaying || (dialogue != null && dialogue.IsTalking) || Journal.Get().IsOpen;
        UpdateMarker(on && showMarker && !busy);
    }

    // For UnityEvents, with Highlight set to Only When Turned On
    public void TurnOn() => turnedOn = true;

    public void TurnOff() => turnedOn = false;

    private bool Wanted()
    {
        if (stopOnceUsed && usable != null && usable.WasUsed) return false;

        switch (glowWhen)
        {
            case GlowWhen.WhileLightsAreOut: return LightFlicker.AnyDim;
            case GlowWhen.WhileFloating: return bottle != null && bottle.IsFloating;
            case GlowWhen.OnlyWhenTurnedOn: return turnedOn;
            default: return true;
        }
    }

    private void UpdateMarker(bool wanted)
    {
        Camera view = Camera.main;
        Vector3 center = Center();
        bool show = wanted && view != null
                    && (markerRange <= 0f || (center - view.transform.position).sqrMagnitude <= markerRange * markerRange);

        if (!show)
        {
            if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
            return;
        }

        if (canvas == null) BuildMarker();

        Vector3 point = view.WorldToScreenPoint(center);
        Vector2 screen = new Vector2(Screen.width, Screen.height);
        Vector2 middle = screen * 0.5f;
        Vector2 offset = (Vector2)point - middle;
        if (point.z < 0f) offset = -offset;

        float margin = EdgeMargin * canvas.scaleFactor;
        Vector2 half = middle - Vector2.one * margin;
        bool offScreen = point.z < 0f || Mathf.Abs(offset.x) > half.x || Mathf.Abs(offset.y) > half.y;

        if (offScreen && !pinToEdge)
        {
            if (canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
            return;
        }
        if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);

        if (offScreen && offset.sqrMagnitude > 0.01f)
        {
            float scale = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(offset.x), 0.01f), half.y / Mathf.Max(Mathf.Abs(offset.y), 0.01f));
            offset *= scale;
        }

        marker.anchoredPosition = (middle + offset) / canvas.scaleFactor;
        markerIcon.color = markerColor;
        markerLabel.color = markerColor;
        markerLabel.text = label;

        float pulse = 1f + 0.2f * Mathf.Sin(Time.unscaledTime * PulseSpeed);
        markerIcon.rectTransform.localScale = Vector3.one * pulse;
    }

    private Vector3 Center()
    {
        bool found = false;
        var bounds = new Bounds(transform.position, Vector3.zero);
        foreach (Renderer part in parts)
        {
            if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }
        return bounds.center;
    }

    private void BuildMarker()
    {
        canvas = RuntimeUI.CreateCanvas(name + " Highlight", SortingOrder);
        Color shadow = new Color(0f, 0f, 0f, 0.8f);
        Font font = dialogue != null ? dialogue.BoxFont : null;

        marker = RuntimeUI.CreateRect("Marker", canvas.transform);
        marker.anchorMin = marker.anchorMax = Vector2.zero;
        marker.sizeDelta = new Vector2(MarkerSize, MarkerSize);

        // A square turned on its corner, like the drag target's
        markerIcon = RuntimeUI.CreateImage("Icon", marker, markerColor);
        markerIcon.rectTransform.sizeDelta = new Vector2(MarkerSize, MarkerSize);
        markerIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        markerIcon.gameObject.AddComponent<Outline>().effectColor = shadow;

        markerLabel = RuntimeUI.CreateText("Label", marker, font, 24, markerColor, TextAnchor.UpperCenter, shadow, out _);
        RectTransform labelRect = markerLabel.rectTransform;
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.sizeDelta = new Vector2(300f, 30f);
        labelRect.anchoredPosition = new Vector2(0f, -12f);

        canvas.gameObject.SetActive(false);
    }
}
