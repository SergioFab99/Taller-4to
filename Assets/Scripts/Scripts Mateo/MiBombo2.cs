using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using GameJolt.API;

public class MiBombo2 : MonoBehaviour
{
    public GameObject deathScreen;
    public PlayerInputHandler theMove;

    public Transform startPos;
    public Transform idk;

    [Header("Game Jolt")]
    [SerializeField] private bool isTutorial = false;

    void Start()
    {
        deathScreen.SetActive(false);
        theMove.isFuckingDead = false;
        deathScreen.transform.position = startPos.position;
    }

    public void FuckingDie()
    {
        if (!theMove.isFuckingDead)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log("plop");

            deathScreen.SetActive(true);

            Debug.Log("dead screen true");

            theMove.isFuckingDead = true;

            Debug.Log("no longer move");

            if (GameJoltAPI.Instance != null && GameJoltAPI.Instance.HasSignedInUser)
            {
                Trophies.Unlock(319092);

                // Just Awful
                if (isTutorial)
                {
                    Trophies.Unlock(319098);
                }
            }

            RectTransform deathScreenRect =
                deathScreen.GetComponent<RectTransform>();

            StartCoroutine(MoveDeathScreen(deathScreenRect, idk.GetComponent<RectTransform>().anchoredPosition));
        }
    }

    private IEnumerator MoveDeathScreen(RectTransform deathScreenRect, Vector2 targetPosition)
    {
        float duration = 1f;
        Vector2 startPosition = deathScreenRect.anchoredPosition;
        float elapsedTime = 0;

        while (elapsedTime < duration)
        {
            deathScreenRect.anchoredPosition = Vector2.Lerp(startPosition, targetPosition, elapsedTime / duration);

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        deathScreenRect.anchoredPosition = targetPosition;
    }

    public void Restart()
    {
        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex);
    }

    public void Coward()
    {
        SceneManager.LoadScene("Menú");
    }
}