using UnityEngine;

public class GiftCollision1 : MonoBehaviour // detecte si le cadeau tombe sur le sac ou par terre
{
    [HideInInspector]
    public GiftThrower manager; // pour communiquer avec l'autre script

    private bool hasLanded = false; // evite de declencher deux actions

    private void OnCollisionEnter(Collision collision)
    {
        if (hasLanded) return;

        if (collision.collider.CompareTag("Target"))
        {
            Vector3 gift = GetComponent<Collider>().bounds.center; // centre du cadeau
            Bounds bag = collision.collider.bounds;                // volume du sac

            bool above = gift.y > bag.max.y; // plus haut que le dessus du sac
            float offset = Vector2.Distance(new Vector2(gift.x, gift.z), new Vector2(bag.center.x, bag.center.z));
            bool insideDisk = offset < bag.extents.x; // au-dessus du disque

            Debug.Log("[GiftCollision] V2 above=" + above + " insideDisk=" + insideDisk);

            if (above && insideDisk)
            {
                hasLanded = true;
                Debug.Log("[GiftCollision] SUCCESS: +1");
                if (manager != null) manager.AddScore(1);
                if (collision.collider.TryGetComponent(out BagFeedback feedback)) feedback.Play();
                Destroy(gameObject);
            }
            else
            {
                Debug.Log("[GiftCollision] Cote du sac : rebond");
            }
        }
        else if (collision.collider.CompareTag("Ground"))
        {
            hasLanded = true;
            Debug.Log("[GiftCollision] MISSED");
            Destroy(gameObject, 0.3f);
        }
    }
}