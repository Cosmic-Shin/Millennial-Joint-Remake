using TMPro;
using UnityEngine;

// Floating name tag over every station, so each one is easy to find at a glance.
public class StationLabels : MonoBehaviour
{
    public TMP_FontAsset font;
    [Tooltip("Optional outlined font material (e.g. the HUD Outline one)")]
    public Material fontMaterial;
    public float fontSize = 5.5f;
    [Tooltip("Tags shrink down to this to fit over narrow stations")]
    public float minFontSize = 3f;
    public float heightAboveStation = 0.45f;
    public Color color = new Color(1f, 0.92f, 0.6f);

    private void Start()
    {
        Add<IngredientBox>("Ingredients");
        Add<PlateCounter>("Plates");
        Add<CupTable>("Cups");
        Add<TrashBin>("Trash");
        Add<DonutGlazeStation>("Donut Glaze");
        Add<StoveCounter>("Grill");
        Add<FryerCounter>("Fryer");
        Add<ChiliPotCounter>("Chili");
        Add<CoffeeMachine>("Coffee");
        Add<DrinkMachine>("Soda");
        Add<IceCreamMachine>("Ice Cream");
        Add<ServingCounter>("Serving");

        ApplySetting();
        GameSettings.Changed += ApplySetting;
    }

    private void OnDestroy() => GameSettings.Changed -= ApplySetting;

    private readonly System.Collections.Generic.List<TextMeshPro> labels = new System.Collections.Generic.List<TextMeshPro>();

    // Settings > Station Labels. Toggles the text, not the object, so the cook ring's own hiding still works.
    private void ApplySetting()
    {
        bool on = GameSettings.StationLabels;
        foreach (TextMeshPro label in labels)
            if (label != null)
                label.enabled = on;
    }

    private void Add<T>(string text) where T : BaseStation
    {
        foreach (T station in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Bounds b = new Bounds(station.transform.position, Vector3.zero);
            foreach (Renderer r in station.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer))
                    b.Encapsulate(r.bounds);

            var go = new GameObject("Label");
            go.transform.SetParent(station.transform, true);
            go.transform.position = new Vector3(b.center.x, b.max.y + heightAboveStation, b.center.z);
            go.transform.localScale = Vector3.one; // stay readable under scaled stations
            Vector3 s = go.transform.lossyScale;
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

            var label = go.AddComponent<TextMeshPro>();
            label.text = text;
            label.font = font;
            if (fontMaterial != null)
                label.fontSharedMaterial = fontMaterial;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Bottom;
            label.rectTransform.pivot = new Vector2(0.5f, 0f); // two-line tags grow upward, not into the station
            // As wide as the station's long side, shrinking the text so neighbours never overlap.
            label.rectTransform.sizeDelta = new Vector2(Mathf.Max(b.size.x, b.size.z, 1.2f) * 0.9f, 1.5f);
            label.enableAutoSizing = true;
            label.fontSizeMax = fontSize;
            label.fontSizeMin = minFontSize;
            label.textWrappingMode = TextWrappingModes.Normal; // "Ice Cream" goes to two lines rather than tiny
            labels.Add(label);

            go.AddComponent<Billboard>();
            go.AddComponent<Bob>();
        }
    }

    // Gentle float so the tag reads as a sign, not part of the furniture.
    private class Bob : MonoBehaviour
    {
        private Vector3 home;
        private float phase;

        private void Start()
        {
            home = transform.localPosition;
            phase = Random.value * 6f;
        }

        private void Update() =>
            transform.localPosition = home + transform.parent.InverseTransformVector(Vector3.up) * Mathf.Sin(Time.time * 2f + phase) * 0.08f;
    }
}
