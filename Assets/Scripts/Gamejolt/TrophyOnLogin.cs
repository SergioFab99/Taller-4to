using GameJolt.API;
using UnityEngine;

public class TrophyOnLogin : MonoBehaviour
{
    void Start()
    {
        Trophies.Unlock(319089);
    }
}

