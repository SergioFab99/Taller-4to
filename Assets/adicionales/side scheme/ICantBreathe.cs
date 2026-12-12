using UnityEngine;
using GameJolt.API;

public class ICantBreathe : MonoBehaviour
{
    public float refillAmount = 100f;
    public AudioClip PopSound;
    private AudioSource audioSource;
    public float soundVolume = 0.5f;

    private bool collected = false;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || collected)
            return;

        bar bb = FindFirstObjectByType<bar>();

        if (bb != null)
        {
            collected = true;

            if (PopSound != null)
            {
                AudioSource.PlayClipAtPoint(
                    PopSound, transform.position, soundVolume);
            }

            bb.RefillOxygen(refillAmount);

            if (GameJoltAPI.Instance != null &&
                GameJoltAPI.Instance.HasSignedInUser)
            {
                Trophies.Unlock(319097);
            }

            Destroy(gameObject);
        }
    }
}