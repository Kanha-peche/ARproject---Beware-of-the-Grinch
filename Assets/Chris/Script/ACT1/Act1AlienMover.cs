using UnityEngine;

public class Act1AlienMover : MonoBehaviour
{
    private float speed;
    private Vector3 direction;
    private float destroyX;
    private bool isHit;

    [Header("Effects")]
    public ParticleSystem hitParticles;
    public GameObject giftModel;
    public GameObject alienModel;

    public void Setup(Vector3 startPos, float moveSpeed, Vector3 moveDir, float endX)
    {
        transform.localPosition = startPos;
        speed = moveSpeed;
        direction = moveDir.normalized;
        destroyX = endX;
        isHit = false;

        if (alienModel != null) alienModel.SetActive(true);
        if (giftModel != null) giftModel.SetActive(true);
    }

    void Update()
    {
        if (isHit) return;

        transform.Translate(direction * (speed * Time.deltaTime), Space.Self);

        // Check if alien reached the edge of the portal chamber
        bool pastBoundary = direction.x > 0 ? transform.localPosition.x >= destroyX : transform.localPosition.x <= destroyX;
        if (pastBoundary)
        {
            Destroy(gameObject);
        }
    }

    public void OnShot()
    {
        if (isHit) return;
        isHit = true;

        if (hitParticles != null)
        {
            hitParticles.transform.parent = null; // Don't destroy with alien
            hitParticles.Play();
            Destroy(hitParticles.gameObject, 2f);
        }

        // Drop visual elements and destroy
        if (alienModel != null) alienModel.SetActive(false);
        if (giftModel != null) giftModel.SetActive(false);

        Destroy(gameObject, 0.1f);
    }
}