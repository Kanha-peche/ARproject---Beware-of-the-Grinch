using UnityEngine;

public class BombTickingEffect : MonoBehaviour
{
    [Header("Ticking Rhythm")]
    public float startInterval = 1.0f;      // Seconds between ticks at the start
    public float minInterval = 0.35f;       // Fastest tick speed
    public float rampUpDuration = 60f;      // Seconds to reach fastest ticking

    [Header("Pulse & Shake Intensity")]
    public float scalePulseAmount = 0.06f;  // Subtle swell so hitboxes stay easy to tap
    public float pulseDuration = 0.18f;
    public float rattleAngle = 2.5f;        // Tiny tilt rattle during each tick

    private Vector3 baseLocalPos;
    private Quaternion baseLocalRot;
    private Vector3 baseLocalScale;

    private float elapsedTime = 0f;
    private float tickCooldown = 0f;
    private float pulseTimer = -1f;
    private bool isTicking = true;

    void Awake()
    {
        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localRotation;
        baseLocalScale = transform.localScale;
    }

    void Update()
    {
        if (!isTicking) return;

        elapsedTime += Time.deltaTime;
        tickCooldown -= Time.deltaTime;

        // Calculate current interval (slowly gets faster over time)
        float progress = Mathf.Clamp01(elapsedTime / rampUpDuration);
        float currentInterval = Mathf.Lerp(startInterval, minInterval, progress);

        if (tickCooldown <= 0f)
        {
            tickCooldown = currentInterval;
            pulseTimer = 0f;
        }

        if (pulseTimer >= 0f)
        {
            pulseTimer += Time.deltaTime;
            float t = pulseTimer / pulseDuration;

            if (t >= 1f)
            {
                pulseTimer = -1f;
                ResetTransform();
            }
            else
            {
                // Sharp swell up, smooth ease back down
                float wave = Mathf.Sin(t * Mathf.PI);
                float scaleFactor = 1f + wave * scalePulseAmount;
                transform.localScale = baseLocalScale * scaleFactor;

                // Brief nervous rattle on the beat
                float rattle = Mathf.Sin(t * Mathf.PI * 4f) * rattleAngle * (1f - t);
                transform.localRotation = baseLocalRot * Quaternion.Euler(0f, 0f, rattle);
            }
        }
    }

    // Hook this up to BombController -> OnBombDefused() in the Inspector
    public void StopTicking()
    {
        isTicking = false;
        pulseTimer = -1f;
        ResetTransform();
    }

    private void ResetTransform()
    {
        transform.localPosition = baseLocalPos;
        transform.localRotation = baseLocalRot;
        transform.localScale = baseLocalScale;
    }
}