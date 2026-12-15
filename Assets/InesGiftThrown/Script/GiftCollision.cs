using UnityEngine;

public class GiftCollision : MonoBehaviour // detecte si le cadeau tombe dans le sac ou par terre
{
    [HideInInspector]
    public GiftThrower manager; // pour communiquer avec l'autre script

    private bool hasLanded = false; // evite de declencher deux actions

    // le cadeau entre dans la zone du haut du sac (Box Collider "Is Trigger")
    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("[GiftCollision] Zone touchee : " + other.name + " tag=" + other.tag);

        if (hasLanded) return;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null && rb.isKinematic) return; // pas encore lance

        if (other.CompareTag("Target"))
        {
            hasLanded = true;
            Debug.Log("[GiftCollision] SUCCESS: +1");
            if (manager != null) manager.AddScore(1);

            BagFeedback feedback = other.transform.root.GetComponentInChildren<BagFeedback>();
            if (feedback != null) feedback.Play();

            Destroy(gameObject);
        }
    }

    // le cadeau touche le sol
    private void OnCollisionEnter(Collision collision)
    {
        if (hasLanded) return;

        if (collision.collider.CompareTag("Ground"))
        {
            hasLanded = true;
            Debug.Log("[GiftCollision] MISSED");
            Destroy(gameObject, 0.3f);
        }
    }
}