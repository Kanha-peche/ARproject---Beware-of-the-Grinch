using UnityEngine;

public class GiftCollision : MonoBehaviour // detecter  quand le cube tombe par terre ou quand il tombe dans le sac
{
    [HideInInspector] // permet de cacher dans l'interface
    public GiftThrower manager; // pour communiquer avec l'aautre script

    private bool hasLanded = false; // pour eviter quil ne declenche deux action en meme temps
 /*   private void OnTriggerEnter(Collider other) // a chaque fois que le cube entre dans une zone ( le cyclindre )
    {
        if (hasLanded) return; // si il touche une surface on retourne au debut du code pour faire reapparaitre le cube et ignorer la fin du code mais comme au debut du code il est en false il continue de le lire

        if (other.CompareTag("Target")) // on regarde si l'objet a le tag
        {
            hasLanded = true; // si l'object a le tag le cube passe en true pour permettre une action
            Debug.Log("[GiftCollision] SUCCESS: +1"); 

            if (manager != null)
            {
                manager.AddScore(1); // rajoute +1 au manager 
            }
            Destroy(gameObject); // detruit l'objet puisqu'il est rentrer dans le sac 
        }
    }*/

    private void OnTriggerEnter(Collider other)
    {
        if (hasLanded) return;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null && rb.isKinematic) return; // pas encore lancé

        if (other.CompareTag("Target"))
        {
            hasLanded = true;
            Debug.Log("[GiftCollision] SUCCESS: +1");
            if (manager != null) manager.AddScore(1);
            if (other.TryGetComponent(out BagFeedback feedback)) feedback.Play(); // animation du sac
            Destroy(gameObject);
        }
    }


    private void OnCollisionEnter(Collision collision) // Quand il rentre en collision avec le sol (pour qu'il rebondisse)
    {
        if (hasLanded) return; // si il touche une surface on retourne au debut du code pour faire reapparaitre le cube et ignorer la fin du code mais comme au debut du code il est en false il continue de le lire

        if (collision.gameObject.CompareTag("Ground")) // regarde si il a le tag 
        {
            hasLanded = true; // si l'object a le tag le cube passe en true pour permettre une action
            Debug.Log("[GiftCollision] MISSED");

            Destroy(gameObject, 0.3f);// detruit l'objet puisqu'il est pas rentrer dans le sac 
        }
    }
    }
//}