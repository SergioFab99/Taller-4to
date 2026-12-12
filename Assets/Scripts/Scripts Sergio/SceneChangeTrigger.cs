using UnityEngine;
using UnityEngine.SceneManagement;
using GameJolt.API;

public class SceneChangeTrigger : MonoBehaviour
{
    [SerializeField] private string sceneName;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private JumpingRankingsProbably rankings;

    public enum CompletionTrophy
    {
        None = 0,
        Tutorial = 319093,
        Level1 = 319094,
        Level2 = 319095,
        ThePeak = 319096
    }

    [Header("Game Jolt Trophy")]
    [SerializeField] private CompletionTrophy trophy;

    private bool triggered = false;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag) && !triggered)
        {
            triggered = true;

            if (GameJoltAPI.Instance != null &&
                GameJoltAPI.Instance.HasSignedInUser &&
                trophy != CompletionTrophy.None)
            {
                Trophies.Unlock((int)trophy);
            }

            rankings.SubmitScore();
            SceneManager.LoadScene(sceneName);
        }
    }
}