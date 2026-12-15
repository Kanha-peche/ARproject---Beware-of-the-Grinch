using System.Collections.Generic;
using UnityEngine;

public class SackGoalTrigger : MonoBehaviour
{
    [Header("References")]
    public GiftTossManager manager;

    [Tooltip("Leave empty to accept any thrown Rigidbody, or set to 'Gift' if your prefab uses a Gift tag.")]
    public string requiredGiftTag = "";

    [Header("Feedback (Optional)")]
    public ParticleSystem scoreSparkles;
    public AudioSource scoreAudio;
    public float destroyGiftDelay = 0.3f;

    private readonly HashSet<Rigidbody> scoredGifts = new HashSet<Rigidbody>();

    void OnTriggerEnter(Collider other)
    {
        if (manager == null || !manager.IsPlaying) return;

        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;

        if (!string.IsNullOrEmpty(requiredGiftTag) && !rb.CompareTag(requiredGiftTag))
            return;

        // Prevent double-scoring if the gift bounces inside the trigger
        if (!scoredGifts.Add(rb))
            return;

        if (scoreSparkles != null) scoreSparkles.Play();
        if (scoreAudio != null) scoreAudio.Play();

        manager.RegisterGiftSaved();
        Destroy(rb.gameObject, destroyGiftDelay);
    }

    public void ResetScoredList()
    {
        scoredGifts.Clear();
    }
}