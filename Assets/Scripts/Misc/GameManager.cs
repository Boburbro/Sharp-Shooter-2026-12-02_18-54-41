using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [SerializeField] Text enemiesLeftText;
    [SerializeField] GameObject youWinText;

    int enemiesLeft = 0;

    const string ENEMIES_LEFT_STRING = "Enemies Left: ";

    public int EnemiesLeft => enemiesLeft;

    public void AdjustEnemiesLeft(int amount)
    {
        SetEnemiesLeft(enemiesLeft + amount);
        if (NetGame.Instance != null) NetGame.Instance.BroadcastEnemiesLeft(enemiesLeft);
    }

    // Also used by clients: the host sends the number.
    public void SetEnemiesLeft(int amount)
    {
        enemiesLeft = amount;
        enemiesLeftText.text = ENEMIES_LEFT_STRING + enemiesLeft.ToString();

        // A WaveManager decides itself when the match is won.
        if (enemiesLeft <= 0 && !FindAnyObjectByType<WaveManager>())
        {
            Win();
        }
    }

    public void Win()
    {
        youWinText.SetActive(true);
        Sfx.Play("win", 0.9f, 0f);
        StarterAssetsInputs inputs = FindFirstObjectByType<StarterAssetsInputs>();
        if (inputs) inputs.SetCursorState(false);
    }

    public void RestartLevelButton()
    {
        // Multiplayer: go back to the menu (leaves the game).
        if (NetSession.IsOnline)
        {
            NetSession.I.Leave();
            SceneManager.LoadScene(NetSession.MenuScene);
            return;
        }

        int currentScene = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(currentScene);
    }

    // The end-of-match button goes back to the main menu (quit from there).
    public void QuitButton()
    {
        if (NetSession.IsOnline) NetSession.I.Leave();
        Time.timeScale = 1f;
        MainMenu.SkipAutoPlay = true;
        SceneManager.LoadScene(NetSession.MenuScene);
    }
}
