using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Studio splash on game launch: the CosmicShin moon swings in on an orbit through a starfield,
// lands with a squash and a shockwave, then the name pops in letter by letter. Any key skips.
// Plays once per launch (the scene reloads when you return to the menu).
public class SplashScreen : MonoBehaviour
{
    public Sprite logo;
    public TMP_FontAsset font;
    public Material fontMaterial;
    public Color background = new Color(0.05f, 0.04f, 0.09f);
    public Color red = new Color(0.86f, 0.13f, 0.15f);
    public float holdTime = 1.2f;

    private static bool shown;

    private RectTransform root;
    private CanvasGroup group;
    private Sprite dot, ring;
    private readonly List<(Image img, float phase, float speed)> stars = new List<(Image, float, float)>();
    private bool skip;

    private void Start()
    {
        if (shown || logo == null)
        {
            Destroy(gameObject);
            return;
        }
        shown = true;
        StartCoroutine(Play());
    }

    private void Update()
    {
        if (Input.anyKeyDown)
            skip = true;

        foreach (var s in stars)
            s.img.color = new Color(1f, 1f, 1f, 0.25f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * s.speed + s.phase)));
    }

    private IEnumerator Play()
    {
        EventSystem events = EventSystem.current;
        if (events != null)
            events.enabled = false; // keep menu buttons from reacting underneath

        Build();
        RectTransform moon = MakeImage("Logo", logo, new Vector2(440f, 440f), Color.white);
        moon.anchoredPosition = new Vector2(-420f, 0f);
        RectTransform word = BuildWord(new Vector2(-170f, -10f), out List<RectTransform> letters);
        word.gameObject.SetActive(false);

        yield return Wait(0.35f);

        // Swing in along an arc from the top right, spinning and growing.
        AudioManager.Instance?.PlayPadSFX();
        Vector2 home = moon.anchoredPosition, center = new Vector2(0f, -120f);
        Vector2 toHome = home - center;
        float endAngle = Mathf.Atan2(toHome.y, toHome.x) * Mathf.Rad2Deg, startAngle = endAngle - 110f, radius = toHome.magnitude;
        for (float t = 0f; t < 1f && !skip; t += Time.unscaledDeltaTime / 0.85f)
        {
            float e = EaseOutBack(t);
            float a = Mathf.LerpUnclamped(startAngle, endAngle, e) * Mathf.Deg2Rad;
            float r = Mathf.Lerp(radius * 2.2f, radius, e);
            moon.anchoredPosition = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            moon.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(-260f, 0f, e));
            moon.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(t * 1.4f));
            yield return null;
        }
        moon.anchoredPosition = home;
        moon.localRotation = Quaternion.identity;

        // Landing: squash, shockwave ring, sparkle burst.
        AudioManager.Instance?.PlayPowerUpSFX();
        StartCoroutine(Squash(moon));
        StartCoroutine(Shockwave(home));
        StartCoroutine(Sparkles(home, 18));

        yield return Wait(0.25f);

        // Name pops in letter by letter.
        word.gameObject.SetActive(true);
        foreach (RectTransform l in letters)
            l.localScale = Vector3.zero;
        for (int i = 0; i < letters.Count; i++)
        {
            StartCoroutine(PopLetter(letters[i]));
            if (!skip)
            {
                AudioManager.Instance?.PlayCoinTick();
                yield return Wait(0.07f);
            }
        }

        StartCoroutine(ShootingStar());
        StartCoroutine(Bob(moon, home));
        yield return Wait(holdTime);

        // Fade out to the title screen.
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
        {
            group.alpha = 1f - t;
            root.localScale = Vector3.one * (1f + 0.04f * t);
            yield return null;
        }

        if (events != null)
            events.enabled = true;
        Destroy(gameObject);
    }

    // Waits unscaled time, cut short by a skip.
    private IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds && !skip; t += Time.unscaledDeltaTime)
            yield return null;
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        dot = MakeCircleSprite(false);
        ring = MakeCircleSprite(true);

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        bg.transform.SetParent(transform, false);
        bg.color = background;
        Stretch(bg.rectTransform);

        root = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        Stretch(root);

        for (int i = 0; i < 90; i++)
        {
            RectTransform s = MakeImage("Star", dot, Vector2.one * Random.Range(3f, 8f), Color.white);
            s.anchoredPosition = new Vector2(Random.Range(-960f, 960f), Random.Range(-540f, 540f));
            stars.Add((s.GetComponent<Image>(), Random.value * 6f, Random.Range(0.8f, 2.5f)));
        }
    }

    private RectTransform BuildWord(Vector2 leftCenter, out List<RectTransform> letters)
    {
        var word = new GameObject("Word", typeof(RectTransform)).GetComponent<RectTransform>();
        word.SetParent(root, false);
        word.anchoredPosition = leftCenter;
        letters = new List<RectTransform>();

        const string text = "CosmicShin";
        float x = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            var tmp = new GameObject(text[i].ToString(), typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            tmp.rectTransform.SetParent(word, false);
            tmp.font = font;
            if (fontMaterial != null)
                tmp.fontSharedMaterial = fontMaterial;
            tmp.fontSize = 150f;
            tmp.text = text[i].ToString();
            tmp.color = i < 6 ? Color.white : red;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            float w = tmp.GetPreferredValues().x;
            tmp.rectTransform.sizeDelta = new Vector2(w, 200f);
            tmp.rectTransform.anchoredPosition = new Vector2(x + w * 0.5f, 0f);
            x += w;
            letters.Add(tmp.rectTransform);
        }
        return word;
    }

    private IEnumerator PopLetter(RectTransform l)
    {
        float tilt = Random.Range(-14f, 14f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
        {
            l.localScale = Vector3.one * EaseOutBack(t);
            l.localRotation = Quaternion.Euler(0f, 0f, tilt * (1f - t));
            yield return null;
        }
        l.localScale = Vector3.one;
        l.localRotation = Quaternion.identity;
    }

    private IEnumerator Squash(RectTransform t)
    {
        for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 0.35f)
        {
            float s = Mathf.Sin(k * Mathf.PI * 2f) * (1f - k) * 0.18f;
            t.localScale = new Vector3(1f + s, 1f - s, 1f);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    private IEnumerator Shockwave(Vector2 at)
    {
        RectTransform w = MakeImage("Shockwave", ring, Vector2.one * 300f, red);
        w.anchoredPosition = at;
        Image img = w.GetComponent<Image>();
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f)
        {
            w.localScale = Vector3.one * Mathf.Lerp(0.8f, 2.6f, 1f - (1f - t) * (1f - t));
            img.color = new Color(red.r, red.g, red.b, 0.8f * (1f - t));
            yield return null;
        }
        Destroy(w.gameObject);
    }

    private IEnumerator Sparkles(Vector2 at, int count)
    {
        var bits = new List<(RectTransform rt, Vector2 vel)>();
        for (int i = 0; i < count; i++)
        {
            RectTransform b = MakeImage("Sparkle", dot, Vector2.one * Random.Range(8f, 16f), i % 3 == 0 ? red : Color.white);
            b.anchoredPosition = at;
            bits.Add((b, Random.insideUnitCircle.normalized * Random.Range(350f, 750f)));
        }
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.7f)
        {
            foreach (var b in bits)
            {
                b.rt.anchoredPosition += b.vel * (1f - t) * Time.unscaledDeltaTime;
                b.rt.localScale = Vector3.one * (1f - t);
            }
            yield return null;
        }
        foreach (var b in bits)
            Destroy(b.rt.gameObject);
    }

    private IEnumerator ShootingStar()
    {
        RectTransform s = MakeImage("Shooting Star", dot, new Vector2(220f, 5f), new Color(1f, 1f, 1f, 0.85f));
        s.SetAsFirstSibling();
        s.GetComponent<Image>().preserveAspect = false; // a streak, not a dot
        s.localRotation = Quaternion.Euler(0f, 0f, -18f);
        Vector2 from = new Vector2(-1100f, 420f), to = new Vector2(1100f, -300f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.7f)
        {
            s.anchoredPosition = Vector2.Lerp(from, to, t);
            yield return null;
        }
        Destroy(s.gameObject);
    }

    private IEnumerator Bob(RectTransform t, Vector2 home)
    {
        for (float k = 0f; t != null; k += Time.unscaledDeltaTime)
        {
            t.anchoredPosition = home + Vector2.up * Mathf.Sin(k * 2.2f) * 8f;
            t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * 1.6f) * 3f);
            yield return null;
        }
    }

    private RectTransform MakeImage(string name, Sprite sprite, Vector2 size, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(root, false);
        img.rectTransform.sizeDelta = size;
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img.rectTransform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        const float c = 1.7f;
        return 1f + (c + 1f) * t * t * t + c * t * t;
    }

    // Soft dot, or a thin ring for the shockwave.
    private static Sprite MakeCircleSprite(bool hollow)
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                float a = hollow
                    ? Mathf.Clamp01(1f - Mathf.Abs(r - 0.9f) * 12f)
                    : Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r) * 1.6f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
