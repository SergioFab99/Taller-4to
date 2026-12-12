using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class OtherLoadScene : MonoBehaviour
{
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            SceneManager.LoadScene("LevelSelectorScene");
        });
    }
}
