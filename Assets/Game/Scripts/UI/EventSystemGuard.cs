using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Guarantees there is always exactly ONE active EventSystem across every scene:
/// - Destroys duplicates if a scene contains its own EventSystem while UIManager's persists.
/// - Spawns a fallback EventSystem when testing a scene standalone without UIManager.
/// </summary>
public static class EventSystemGuard
{
    private static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (initialized) return;
        initialized = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnforceSingleEventSystem();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnforceSingleEventSystem();
    }

    public static void EnforceSingleEventSystem()
    {
        EventSystem[] systems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude);

        if (systems.Length == 0)
        {
            GameObject go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
            return;
        }

        if (systems.Length == 1) return;

        // Prefer keeping the EventSystem inside DontDestroyOnLoad (UIManager)
        EventSystem keeper = systems[0];
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i].gameObject.scene.name == "DontDestroyOnLoad")
            {
                keeper = systems[i];
                break;
            }
        }

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != keeper)
            {
                systems[i].gameObject.SetActive(false);
                Object.Destroy(systems[i].gameObject);
            }
        }
    }
}
