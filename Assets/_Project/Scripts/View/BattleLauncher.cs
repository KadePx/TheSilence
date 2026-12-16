using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Silence.Core.Open;

namespace Silence.View
{
    /// <summary>
    /// How another screen hands a battle to the Battle scene. With nothing pending, the scene shows a practice fight.
    /// </summary>
    public static class BattleLauncher
    {
        /// <summary>Called when the player quits mid-battle. Null: back to the menu.</summary>
        public static Action Quit;
        public static string Subtitle = "";
        /// <summary>The enemy's opening hail on the field: who speaks and what they say. Empty: none.</summary>
        public static string HailSpeaker = "", HailLine = "";
        /// <summary>A run's battle: builds it (shown by <see cref="OpenScreen"/>). Null: the practice fight.</summary>
        public static Func<OpenBattle> CreateField;
        /// <summary>Called when the player leaves the end of a run's battle.</summary>
        public static Action<OpenBattle> FinishedField;

        public static void Clear()
        {
            CreateField = null;
            FinishedField = null;
            Quit = null;
            Subtitle = "";
            HailSpeaker = "";
            HailLine = "";
        }
    }

    /// <summary>Puts an <see cref="OpenScreen"/> into the Battle scene when it loads, so the scene itself stays empty.</summary>
    static class BattleSceneBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

        static void Ensure(Scene scene)
        {
            if (scene.name != "Battle") return;
            if (UnityEngine.Object.FindAnyObjectByType<OpenScreen>() == null) new GameObject("OpenScreen").AddComponent<OpenScreen>();
        }
    }
}
