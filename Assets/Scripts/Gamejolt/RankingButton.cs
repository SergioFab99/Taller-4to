using GameJolt.UI;
using UnityEngine;
using UnityEngine.UI;

public class RankingButton : MonoBehaviour
{
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            GameJoltUI.Instance.ShowLeaderboards();
        });
    }
}

