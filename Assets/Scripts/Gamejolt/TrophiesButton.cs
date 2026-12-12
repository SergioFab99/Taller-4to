using UnityEngine;
using GameJolt.UI;
using UnityEngine.UI;

public class TrophiesButton : MonoBehaviour
{
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            GameJoltUI.Instance.ShowTrophies();
        });
    }
}
