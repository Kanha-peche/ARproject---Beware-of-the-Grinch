using UnityEngine;
using UnityEngine.UI;

public class UISparklePulse : MonoBehaviour
{
    [Header("Scale Pulse")]
    public bool pulseScale = true;
    public float minScale = 0.85f;
    public float maxScale = 1.15f;
    public float pulseSpeed = 2.5f;

    [Header("Alpha Twinkle")]
    public bool pulseAlpha = true;
    [Range(0f, 1f)] public float minAlpha = 0.45f;
    [Range(0f, 1f)] public float maxAlpha = 1f;

    [Header("Optional Slow Spin")]
    [Tooltip("Set to 0 for static twinkle, or ~12 to 25 for rotating starbursts behind BRAVO or the coin.")]
    public float rotateSpeed = 0f;

    [Header("Variation")]
    public bool randomizePhase = true;

    private Graphic graphic;
    private Vector3 baseScale;
    private Color baseColor;
    private float phaseOffset;

    void Awake()
    {
        graphic = GetComponent<Graphic>();
        baseScale = transform.localScale;

        if (graphic != null)
            baseColor = graphic.color;

        phaseOffset = randomizePhase ? Random.Range(0f, Mathf.PI * 2f) : 0f;
    }

    void Update()
    {
        // Smooth 0..1 wave (uses unscaledTime so it keeps twinkling even if gameplay pauses)
        float wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed + phaseOffset) + 1f) * 0.5f;

        if (pulseScale)
        {
            float s = Mathf.Lerp(minScale, maxScale, wave);
            transform.localScale = baseScale * s;
        }

        if (pulseAlpha && graphic != null)
        {
            Color c = baseColor;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, wave);
            graphic.color = c;
        }

        if (!Mathf.Approximately(rotateSpeed, 0f))
        {
            transform.Rotate(0f, 0f, rotateSpeed * Time.unscaledDeltaTime);
        }
    }
}