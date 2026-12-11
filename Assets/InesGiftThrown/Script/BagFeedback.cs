using System.Collections;
using UnityEngine;

public class BagFeedback : MonoBehaviour // a mettre sur l'objet Bag
{
    public float duration = 0.5f;              // duree de l'animation
    public float bounce = 0.3f;                // grossissement (0.3 = +30 %)
    public Color successColor = Color.green;   // couleur du flash

    private Vector3 startScale;
    private Renderer bagRenderer;
    private Color startColor;

    void Awake()
    {
        startScale = transform.localScale;
        bagRenderer = GetComponent<Renderer>();
        if (bagRenderer != null) startColor = bagRenderer.material.color;
    }

    public void Play()
    {
        StopAllCoroutines(); // repart de zero si un autre cadeau arrive
        StartCoroutine(Animate());
    }

    private IEnumerator Animate()
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float wave = Mathf.Sin(t / duration * Mathf.PI); // 0 -> 1 -> 0
            transform.localScale = startScale * (1f + bounce * wave);
            if (bagRenderer != null)
                bagRenderer.material.color = Color.Lerp(startColor, successColor, wave);
            yield return null;
        }

        transform.localScale = startScale;
        if (bagRenderer != null) bagRenderer.material.color = startColor;
    }
}
