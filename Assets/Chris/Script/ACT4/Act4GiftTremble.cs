using UnityEngine;

public class Act4GiftTremble : MonoBehaviour
{
    [Header("Idle Motion (Before Scanning)")]
    public bool gentleIdleBob = true;
    public float idleBobHeight = 0.015f;
    public float idleBobSpeed = 2f;

    [Header("Tremble Escalation (0 to 1 Charge)")]
    [Tooltip("Maximum positional jitter in meters at 100% charge.")]
    public float maxPositionShake = 0.045f;
    [Tooltip("Maximum wobble angle in degrees at 100% charge.")]
    public float maxRotationShake = 18f;
    [Tooltip("How much the gift swells right before bursting (1.18 = +18% bigger).")]
    public float maxScaleMultiplier = 1.18f;
    [Tooltip("Higher values make the shake ramp up sharply near 100%.")]
    public float intensityCurve = 1.6f;

    [Header("Burst / Explosion Feedback (Optional)")]
    public GameObject giftVisuals;      // Leave empty to hide this GameObject's renderers
    public ParticleSystem burstParticles;
    public AudioSource burstAudio;

    private Vector3 baseLocalPos;
    private Quaternion baseLocalRot;
    private Vector3 baseLocalScale;
    private float currentCharge;
    private bool hasBurst;

    void Awake()
    {
        CacheBasePose();
    }

    public void CacheBasePose()
    {
        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localRotation;
        baseLocalScale = transform.localScale;
    }

    void Update()
    {
        if (hasBurst) return;

        if (currentCharge <= 0.001f)
        {
            // Smoothly settle back to rest (with optional gentle magical float)
            Vector3 targetPos = baseLocalPos;
            if (gentleIdleBob)
                targetPos.y += Mathf.Sin(Time.time * idleBobSpeed) * idleBobHeight;

            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * 10f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, baseLocalRot, Time.deltaTime * 10f);
            transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, Time.deltaTime * 10f);
            return;
        }

        // Exponential ramp so it starts as a light rattle and goes wild near 100%
        float intensity = Mathf.Pow(currentCharge, intensityCurve);

        Vector3 posOffset = Random.insideUnitSphere * (maxPositionShake * intensity);
        Vector3 rotOffset = new Vector3(
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f)
        ) * (maxRotationShake * intensity);

        float swell = Mathf.Lerp(1f, maxScaleMultiplier, intensity);
        float rapidPulse = 1f + Mathf.Sin(Time.time * Mathf.Lerp(18f, 55f, currentCharge)) * (0.04f * intensity);

        transform.localPosition = baseLocalPos + posOffset;
        transform.localRotation = baseLocalRot * Quaternion.Euler(rotOffset);
        transform.localScale = baseLocalScale * (swell * rapidPulse);
    }

    /// <summary>
    /// Wire to Act4EndUI -> On Charge Progress Changed (Dynamic float).
    /// </summary>
    public void SetChargeIntensity(float charge01)
    {
        currentCharge = Mathf.Clamp01(charge01);
    }

    /// <summary>
    /// Wire to Act4EndUI -> On Key Unlocked.
    /// </summary>
    public void TriggerBurst()
    {
        if (hasBurst) return;
        hasBurst = true;
        currentCharge = 0f;

        SetVisualsVisible(false);

        if (burstParticles != null)
        {
            burstParticles.gameObject.SetActive(true);
            burstParticles.Play(true);
        }

        if (burstAudio != null)
            burstAudio.Play();
    }

    public void ResetGift()
    {
        hasBurst = false;
        currentCharge = 0f;
        transform.localPosition = baseLocalPos;
        transform.localRotation = baseLocalRot;
        transform.localScale = baseLocalScale;
        SetVisualsVisible(true);
    }

    private void SetVisualsVisible(bool visible)
    {
        if (giftVisuals != null)
        {
            giftVisuals.SetActive(visible);
            return;
        }

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            r.enabled = visible;
        }
    }
}