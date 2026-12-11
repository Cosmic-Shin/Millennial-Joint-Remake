using System.Collections;
using UnityEngine;

// Ring Station: the black hole in the middle swallows any food that gets too close.
public class ItemVacuum : MonoBehaviour
{
    [Tooltip("Food inside this radius gets pulled in")]
    public float radius = 5.5f;
    [Tooltip("Pull acceleration at the edge; grows towards the centre")]
    public float strength = 18f;
    [Tooltip("Sideways share of the pull, so food spirals in instead of sliding straight")]
    public float swirl = 0.45f;
    [Tooltip("Food this close is swallowed")]
    public float swallowRadius = 1.2f;
    public Color swirlColor = new Color(0.75f, 0.45f, 1f, 0.9f);
    [Tooltip("Ring colour while a player carrying food stands inside the pull zone")]
    public Color warningColor = new Color(1f, 0.3f, 0.55f, 1f);
    [Tooltip("Rings flowing inward from the zone's edge, so it reads as 'this pulls things in'")]
    public int ripples = 3;
    public float rippleTime = 1.8f;

    private ParticleSystem accretion;
    private LineRenderer dangerRing;
    private LineRenderer[] rippleRings;
    private PlayerControl[] players;
    private float pullHeat;     // 0..1, how much food is being pulled right now (brightens the ring)
    private float warn;         // 0..1, a player holding food is inside the zone
    private float gulp;         // 1 right after a swallow, fades to 0

    private void Awake()
    {
        dangerRing = Circle("Danger Ring", radius, 0.12f);
        rippleRings = new LineRenderer[ripples];
        for (int i = 0; i < ripples; i++)
            rippleRings[i] = Circle("Inflow Ripple", 1f, 0.08f);
        BuildAccretion();
        gameObject.AddComponent<ParticleQuality>(); // obey the Particles setting
    }

    private void FixedUpdate()
    {
        if (!PlayerControl.GameplayActive)
            return;

        Vector3 centre = transform.position;
        float heat = 0f;
        for (int i = DroppedItem.All.Count - 1; i >= 0; i--)
        {
            DroppedItem item = DroppedItem.All[i];
            Vector3 to = centre - item.transform.position;
            to.y *= 0.5f; // mostly a sideways pull, so food skims in over the rim
            float d = to.magnitude;
            if (d > radius)
                continue;

            if (d < swallowRadius)
            {
                StartCoroutine(Swallow(item));
                continue;
            }

            float k = 1f - d / radius;
            heat = Mathf.Max(heat, 0.4f + 0.6f * k);
            if (item.TryGetComponent(out Rigidbody body))
            {
                Vector3 inward = to / d;
                Vector3 around = Vector3.Cross(Vector3.up, inward);
                body.AddForce((inward + around * swirl) * strength * (0.4f + 2.6f * k * k), ForceMode.Acceleration);
            }

            // Food wobbles and spins harder the deeper it is.
            item.transform.Rotate(0f, 360f * k * Time.fixedDeltaTime * 2f, 0f, Space.World);
            if (Random.value < 0.15f * k)
                VisualFx.Puff(item.transform.position, swirlColor, 1, 0.12f, 0.2f);
        }
        pullHeat = Mathf.MoveTowards(pullHeat, heat, Time.fixedDeltaTime * 3f);
    }

    private void Update()
    {
        gulp = Mathf.MoveTowards(gulp, 0f, Time.deltaTime * 2.5f);
        warn = Mathf.MoveTowards(warn, CarrierInside() ? 1f : 0f, Time.deltaTime * 4f);

        // Danger ring: slow breathing; turns warning pink and flashes while someone carries food inside,
        // flares while food is caught and on each gulp.
        float breathe = 0.5f + 0.5f * GameSettings.Wave(Mathf.Lerp(2.2f, 9f, warn));
        Color tint = Color.Lerp(swirlColor, warningColor, warn);
        Color c = tint;
        c.a = Mathf.Clamp01(0.3f + 0.15f * breathe + 0.4f * warn * breathe + 0.5f * pullHeat + 0.4f * gulp);
        dangerRing.startColor = dangerRing.endColor = c;
        dangerRing.widthMultiplier = 0.12f + 0.06f * warn + 0.08f * pullHeat + 0.15f * gulp;

        // Ripples shrink from the edge into the hole, faster while warning.
        float speed = 1f + warn + pullHeat;
        for (int i = 0; i < rippleRings.Length; i++)
        {
            float phase = Mathf.Repeat(Time.time * speed / rippleTime + (float)i / rippleRings.Length, 1f);
            rippleRings[i].transform.localScale = Vector3.one * Mathf.Lerp(radius, swallowRadius, phase * phase);
            Color rc = tint;
            rc.a = Mathf.Sin(phase * Mathf.PI) * (0.35f + 0.4f * warn);
            rippleRings[i].startColor = rippleRings[i].endColor = rc;
        }

        var main = accretion.main;
        main.simulationSpeed = 1f + 1.5f * pullHeat + 2f * gulp;
    }

    private bool CarrierInside()
    {
        if (!PlayerControl.GameplayActive)
            return false;
        players ??= FindObjectsByType<PlayerControl>(FindObjectsSortMode.None);
        foreach (PlayerControl p in players)
        {
            if (p == null || p.heldItem.IsEmpty)
                continue;
            Vector3 d = p.transform.position - transform.position;
            if (d.x * d.x + d.z * d.z < radius * radius)
                return true;
        }
        return false;
    }

    private IEnumerator Swallow(DroppedItem item)
    {
        DroppedItem.All.Remove(item); // stop pulling it while it spirals in
        Transform t = item.transform;
        if (item.TryGetComponent(out Rigidbody body))
            body.isKinematic = true;
        foreach (Collider col in item.GetComponentsInChildren<Collider>())
            col.enabled = false;

        // Spiral the last stretch: orbit faster and tighter while stretching thin, then vanish.
        Vector3 centre = transform.position, scale = t.localScale;
        Vector3 offset = t.position - centre;
        float startAngle = Mathf.Atan2(offset.z, offset.x), startRadius = new Vector2(offset.x, offset.z).magnitude;
        const float time = 0.5f;
        for (float e = 0f; e < time && t != null; e += Time.deltaTime)
        {
            float k = e / time;
            float angle = startAngle + k * k * 9f;
            float r = startRadius * (1f - k);
            t.position = centre + new Vector3(Mathf.Cos(angle) * r, Mathf.Lerp(offset.y, -0.6f, k * k), Mathf.Sin(angle) * r);
            t.localScale = Vector3.Scale(scale, new Vector3(1f - k, 1f + k, 1f - k) * (1f - k * 0.5f));
            t.Rotate(0f, 1200f * Time.deltaTime, 0f);
            if (Random.value < 0.5f)
                VisualFx.Puff(t.position, swirlColor, 1, 0.15f, 0.1f);
            yield return null;
        }

        if (t == null)
            yield break;

        Destroy(item.gameObject);
        gulp = 1f;
        VisualFx.Puff(centre, swirlColor, 18, 0.35f, 3f);
        VisualFx.Puff(centre, Color.white, 6, 0.25f, 1.5f);
        AudioManager.Instance?.PlayNopeSFX();
        StartCoroutine(Shockwave());
    }

    // A thin ring bursts out from the hole and fades.
    private IEnumerator Shockwave()
    {
        LineRenderer wave = Circle("Gulp Wave", 1f, 0.25f);
        for (float e = 0f; e < 0.45f; e += Time.deltaTime)
        {
            float k = e / 0.45f;
            wave.transform.localScale = Vector3.one * Mathf.Lerp(swallowRadius, radius * 1.1f, 1f - (1f - k) * (1f - k));
            Color c = Color.Lerp(Color.white, swirlColor, k);
            c.a = 1f - k;
            wave.startColor = wave.endColor = c;
            wave.widthMultiplier = 0.25f * (1f - k) + 0.03f;
            yield return null;
        }
        Destroy(wave.gameObject);
    }

    private LineRenderer Circle(string name, float r, float width)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, -0.45f, 0f); // just over the deck
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 64;
        for (int i = 0; i < 64; i++)
        {
            float a = i / 64f * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        line.widthMultiplier = width;
        line.sharedMaterial = RingMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private static Material ringMaterial;
    private static Material RingMaterial => ringMaterial != null ? ringMaterial
        : ringMaterial = new Material(Shader.Find("Sprites/Default"));

    // Motes spawn on the rim and orbit inwards, so the pull is visible even with no food around.
    private void BuildAccretion()
    {
        var go = new GameObject("Accretion Swirl");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // circle shape lies flat

        accretion = go.AddComponent<ParticleSystem>();
        accretion.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = accretion.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(swirlColor, Color.white, 0.3f), Color.white);
        main.maxParticles = 250;

        var emission = accretion.emission;
        emission.rateOverTime = 60f;

        var shape = accretion.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.15f; // only from the outer band

        var velocity = accretion.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        // Orbital axes must share one curve mode, so X/Y are "two constants" too.
        velocity.orbitalX = velocity.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.orbitalZ = new ParticleSystem.MinMaxCurve(1.2f, 1.8f); // Z is up once the system is tipped flat
        velocity.radial = new ParticleSystem.MinMaxCurve(-2.2f, -2.8f);
        velocity.x = velocity.y = velocity.z = new ParticleSystem.MinMaxCurve(0f);

        var size = accretion.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        var color = accretion.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = VisualFx.FxMaterial != null ? VisualFx.FxMaterial : RingMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        accretion.Play();
    }
}
