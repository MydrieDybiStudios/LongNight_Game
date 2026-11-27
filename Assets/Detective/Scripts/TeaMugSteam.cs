using UnityEngine;

/// <summary>
/// Заглушка для безопасной очистки устаревшего объекта кружки со сцены.
/// </summary>
public class TeaMugSteam : MonoBehaviour
{
    void Awake()
    {
        if (Application.isPlaying)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    public static TeaMugSteam EnsureOnDesk() { return null; }
    public static void JoltAll(float strength = 1f) { }
    public void EnsureBuilt() { }
}
