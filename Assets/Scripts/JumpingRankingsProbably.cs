using GameJolt.API;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class JumpingRankingsProbably : MonoBehaviour
{
    private TextMeshProUGUI scoreText;
    private int score;
    private bool sending;

    void Start()
    {
        scoreText = GetComponent<TextMeshProUGUI>();
        scoreText.text = $"Score {score}";
    }

    void Update()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !sending)
        {
            score++;
            scoreText.text = $"Score {score}";
        }
    }

    public void SubmitScore()
    {
        if (sending)
            return;

        sending = true;

        Scores.Add(score, $"Puntaje {score}", 1142892, "", (success) =>
        {
            if (success)
            {
                Debug.Log("YEY");
            }
            else
            {
                Debug.Log("UNYEY");
                sending = false;
            }
        });
    }
}


