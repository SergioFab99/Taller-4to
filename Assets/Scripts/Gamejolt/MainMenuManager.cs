using UnityEngine;
using GameJolt.UI;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    void Start()
    {
        GameJoltUI.Instance.ShowSignIn((success) =>
        {
            if (success)
            {
                SceneManager.LoadScene("LevelSelectorScene");
            }
            else
            {
                Debug.Log("Unyipee");
            }
        });
    }
}

