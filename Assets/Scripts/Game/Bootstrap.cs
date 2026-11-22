using UnityEngine;

namespace Mahjong
{
    /// <summary>Creates the game automatically in any scene that doesn't already have one.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Object.FindAnyObjectByType<GameController>() != null) return;
            new GameObject("Game").AddComponent<GameController>();
        }
    }
}
