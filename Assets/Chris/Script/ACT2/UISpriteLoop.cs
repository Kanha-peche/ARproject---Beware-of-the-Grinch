using UnityEngine;
using UnityEngine.UI;

public class UISpriteLoop : MonoBehaviour
{
    public Image targetImage;
    public Sprite[] frames;       // Drag Tutorial_1, Tutorial_2, Tutorial_3 here
    public float frameDuration = 0.85f;

    private int currentIndex;
    private float timer;

    void OnEnable()
    {
        currentIndex = 0;
        timer = 0f;
        if (targetImage != null && frames.Length > 0)
            targetImage.sprite = frames[0];
    }

    void Update()
    {
        if (targetImage == null || frames == null || frames.Length == 0) return;

        timer += Time.deltaTime;
        if (timer >= frameDuration)
        {
            timer = 0f;
            currentIndex = (currentIndex + 1) % frames.Length;
            targetImage.sprite = frames[currentIndex];
        }
    }
}