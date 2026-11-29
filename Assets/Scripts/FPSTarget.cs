using UnityEngine;

public class FPSTarget : MonoBehaviour
{
    [SerializeField] private int targetFPS = 60;

    private void Awake()
    {
        Application.targetFrameRate = targetFPS;
        QualitySettings.vSyncCount = 0; // désactive vsync pour pas être limité
    }
}
