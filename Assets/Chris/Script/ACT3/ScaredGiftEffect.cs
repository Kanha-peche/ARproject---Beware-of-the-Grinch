using UnityEngine;

public class ScaredGiftEffect : MonoBehaviour
{
    [Header("Nervous Tremble")]
    public float trembleSpeed = 35f;
    public float trembleAngle = 3.5f;       // Side-to-side shiver in degrees
    public float tremblePosAmount = 0.004f; // Tiny jitter in meters (4mm)

    [Header("Random Startled Hops")]
    public bool enableRandomHops = true;
    public float minHopDelay = 1.5f;
    public float maxHopDelay = 4.0f;
    public float hopHeight = 0.06f;         // Jump height in meters (6cm)
    public float hopDuration = 0.28f;

    [Header("Victory Celebration")]
    public float victoryHopHeight = 0.10f;

    private Vector3 baseLocalPos;
    private Quaternion baseLocalRot;
    private Vector3 baseLocalScale;

    private float noiseSeed;
    private float nextHopTimer;
    private float hopTimer = -1f;

    private bool isScared = true;
    private bool isCelebrating = false;
    private float celebrateTimer = 0f;

    void Awake()
    {
        baseLocalPos = transform.localPosition;
        baseLocalRot = transform.localRotation;
        baseLocalScale = transform.localScale;

        // Randomize timing so gifts don't move like robots in unison
        noiseSeed = Random.Range(0f, 100f);
        nextHopTimer = Random.Range(0.4f, maxHopDelay);
    }

    void Update()
    {
        if (isScared)
        {
            UpdateScaredState();
        }
        else if (isCelebrating)
        {
            UpdateVictoryBounce();
        }
    }

    private void UpdateScaredState()
    {
        float time = Time.time * trembleSpeed + noiseSeed;

        // Continuous subtle shiver
        float tiltZ = Mathf.Sin(time) * trembleAngle;
        float tiltX = Mathf.Cos(time * 0.85f) * (trembleAngle * 0.6f);
        transform.localRotation = baseLocalRot * Quaternion.Euler(tiltX, 0f, tiltZ);

        float jitterX = Mathf.Sin(time * 1.3f) * tremblePosAmount;
        float jitterZ = Mathf.Cos(time * 1.1f) * tremblePosAmount;

        // Occasional startled hop
        float hopOffsetY = 0f;
        Vector3 hopScale = baseLocalScale;

        if (enableRandomHops)
        {
            nextHopTimer -= Time.deltaTime;
            if (nextHopTimer <= 0f && hopTimer < 0f)
            {
                hopTimer = 0f;
                nextHopTimer = Random.Range(minHopDelay, maxHopDelay);
            }

            if (hopTimer >= 0f)
            {
                hopTimer += Time.deltaTime;
                float t = hopTimer / hopDuration;

                if (t >= 1f)
                {
                    hopTimer = -1f;
                }
                else
                {
                    // Smooth arc up and down
                    float arc = 4f * t * (1f - t);
                    hopOffsetY = arc * hopHeight;

                    // Subtle cartoon stretch while mid-air
                    hopScale = new Vector3(
                        baseLocalScale.x * (1f - arc * 0.08f),
                        baseLocalScale.y * (1f + arc * 0.12f),
                        baseLocalScale.z * (1f - arc * 0.08f)
                    );
                }
            }
        }

        transform.localPosition = baseLocalPos + new Vector3(jitterX, hopOffsetY, jitterZ);
        transform.localScale = hopScale;
    }

    private void UpdateVictoryBounce()
    {
        celebrateTimer += Time.deltaTime;
        float totalDuration = 0.7f; // Two quick happy hops

        if (celebrateTimer >= totalDuration)
        {
            isCelebrating = false;
            ResetTransform();
            return;
        }

        float t = celebrateTimer / totalDuration;
        float bounce = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * (1f - t * 0.35f);

        transform.localPosition = baseLocalPos + Vector3.up * (bounce * victoryHopHeight);
        transform.localRotation = baseLocalRot;
        transform.localScale = new Vector3(
            baseLocalScale.x * (1f - bounce * 0.08f),
            baseLocalScale.y * (1f + bounce * 0.12f),
            baseLocalScale.z * (1f - bounce * 0.08f)
        );
    }

    // Hook this up to BombController -> OnBombDefused() in the Inspector
    public void CelebrateAndCalmDown()
    {
        isScared = false;
        hopTimer = -1f;
        isCelebrating = true;
        celebrateTimer = 0f;
    }

    private void ResetTransform()
    {
        transform.localPosition = baseLocalPos;
        transform.localRotation = baseLocalRot;
        transform.localScale = baseLocalScale;
    }
}