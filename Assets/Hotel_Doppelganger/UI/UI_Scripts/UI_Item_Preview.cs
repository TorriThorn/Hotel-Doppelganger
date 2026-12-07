using UnityEngine;

// A small live view of an item's model, for when it has no picture: its meshes are copied to a spot far above
// the level, slowly turned, and filmed by their own camera into a texture. The real object is never touched
public sealed class ItemPreview
{
    private const int TextureSize = 256;
    private const float FieldOfView = 30f;
    private const float FitPadding = 1.1f;
    private const float FarClip = 100f;
    private const float LightStrength = 2f;
    private const float TurnSpeed = 25f;

    private static readonly Vector3 StagePosition = new Vector3(0f, 12000f, 0f);
    private static readonly Vector3 LightOffset = new Vector3(-0.6f, 0.8f, 0.2f);

    private GameObject stage;
    private Transform pivot;
    private Camera stageCamera;
    private RenderTexture texture;
    private Grabbable shown;

    public Texture Texture => texture;

    // Only items with something to draw
    public static bool HasModel(Grabbable item)
    {
        if (item == null) return false;

        foreach (MeshFilter part in item.GetComponentsInChildren<MeshFilter>(true))
        {
            if (part.sharedMesh != null && part.GetComponent<MeshRenderer>() != null) return true;
        }
        return false;
    }

    public void Show(Grabbable item, Color background)
    {
        if (item == shown && stage != null) return;

        Hide();
        if (!HasModel(item)) return;

        shown = item;
        Build(item, background);
    }

    public void Hide()
    {
        shown = null;
        if (stage != null) UnityEngine.Object.Destroy(stage);
        stage = null;
        pivot = null;
        stageCamera = null;
        if (texture == null) return;

        texture.Release();
        UnityEngine.Object.Destroy(texture);
        texture = null;
    }

    // A slow turn, so the shape reads at a glance
    public void Update(float deltaTime)
    {
        if (pivot != null) pivot.Rotate(Vector3.up, TurnSpeed * deltaTime, Space.World);
    }

    private void Build(Grabbable item, Color background)
    {
        stage = new GameObject("Item Preview Stage");
        stage.transform.position = StagePosition;

        pivot = new GameObject("Pivot").transform;
        pivot.SetParent(stage.transform, false);
        Transform model = new GameObject("Model").transform;
        model.SetParent(pivot, false);

        Transform source = item.transform;
        foreach (MeshFilter part in item.GetComponentsInChildren<MeshFilter>(true))
        {
            if (part.sharedMesh == null || !part.TryGetComponent(out MeshRenderer partRenderer)) continue;

            Transform copy = new GameObject(part.name).transform;
            copy.SetParent(model, false);
            copy.localPosition = source.InverseTransformPoint(part.transform.position);
            copy.localRotation = Quaternion.Inverse(source.rotation) * part.transform.rotation;
            copy.localScale = Divide(part.transform.lossyScale, source.lossyScale);
            copy.gameObject.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
            copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = partRenderer.sharedMaterials;
        }

        model.localScale = source.lossyScale;
        float fitDistance = Recenter(model);
        pivot.localRotation = Quaternion.Euler(15f, -30f, 0f);

        var cameraObject = new GameObject("Item Preview Camera");
        cameraObject.transform.SetParent(stage.transform, false);
        stageCamera = cameraObject.AddComponent<Camera>();
        stageCamera.clearFlags = CameraClearFlags.SolidColor;
        stageCamera.backgroundColor = background;
        stageCamera.fieldOfView = FieldOfView;
        stageCamera.nearClipPlane = 0.01f;
        stageCamera.farClipPlane = FarClip;
        stageCamera.transform.position = StagePosition + Vector3.back * fitDistance;
        stageCamera.transform.rotation = Quaternion.identity;

        texture = new RenderTexture(TextureSize, TextureSize, 24);
        stageCamera.targetTexture = texture;

        // Lit from up and to the left, travelling with the camera
        var lightObject = new GameObject("Item Preview Light");
        lightObject.transform.SetParent(cameraObject.transform, false);
        lightObject.transform.localPosition = LightOffset * fitDistance;
        Light keyLight = lightObject.AddComponent<Light>();
        keyLight.type = LightType.Point;
        keyLight.range = fitDistance * 6f;
        keyLight.intensity = Mathf.Max(1f, LightStrength * fitDistance * fitDistance);
    }

    // Centers the copied meshes on the pivot and returns how far back the camera needs to be to fit them
    private float Recenter(Transform model)
    {
        var bounds = new Bounds();
        bool first = true;
        foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
        {
            if (first) bounds = part.bounds;
            else bounds.Encapsulate(part.bounds);
            first = false;
        }

        model.position += pivot.position - bounds.center;
        float radius = Mathf.Max(0.01f, bounds.extents.magnitude);
        return radius / Mathf.Sin(FieldOfView * 0.5f * Mathf.Deg2Rad) * FitPadding;
    }

    private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(
        b.x != 0f ? a.x / b.x : a.x,
        b.y != 0f ? a.y / b.y : a.y,
        b.z != 0f ? a.z / b.z : a.z);
}
