using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneChangeTrigger : MonoBehaviour
{
    [SerializeField] private string sceneName;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private JumpingRankingsProbably rankings;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            rankings.SubmitScore();
            SceneManager.LoadScene(sceneName);
        }
    }
}
