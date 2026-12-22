using System;
using System.IO;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Silence.Meta
{
    /// <summary>
    /// The running session: the current run, its content, the save file and the moves between scenes.
    /// The run is saved as JSON after every step on the map (each node, reward, event answer and purchase)
    /// and loaded again from the main menu. A battle in progress is not saved: resuming puts the fleet back
    /// at the start of that node's fight, which is built from the same seed.
    /// </summary>
    public static class Game
    {
        public const string MenuScene = "Menu", MapScene = "Map", BattleScene = "Battle";

        public static RunState Run { get; private set; }
        /// <summary>The content of the faction being played (the Ascendancy when no run is loaded).</summary>
        public static RunContent Content => ContentLoader.Load(Run != null ? Run.Faction : ContentLoader.Ascendancy);

        /// <summary>The editor can enter Play Mode without reloading code, so statics are cleared by hand.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Run = null;
            MapInputAfter = 0;
            pendingReplay = null;
            CompactVictories = false;
            profile = null;
            SaveFile = "silence_run.json";
            BattleLauncher.Clear();
            ContentLoader.Invalidate();
        }

        /// <summary>File name of the save. Play-test scripts point this at a scratch file so they never touch a real run.</summary>
        public static string SaveFile = "silence_run.json";

        public static string SavePath => Path.Combine(Application.persistentDataPath, SaveFile);

        public static bool HasSave => File.Exists(SavePath);

        public static long RandomSeed() => Math.Abs(DateTime.UtcNow.Ticks % 1000000);

        /// <summary>The profile's file: beside the save, so a play-test's scratch save has a scratch profile too.</summary>
        public static string ProfilePath => Path.Combine(Application.persistentDataPath,
            SaveFile == "silence_run.json" ? "silence_profile.json" : Path.GetFileNameWithoutExtension(SaveFile) + "_profile.json");

        static Profile profile;
        static string profileFrom;

        /// <summary>Fleet history, unlocks and faction ranks. Loaded on first use.</summary>
        public static Profile Profile
        {
            get
            {
                if (profile != null && profileFrom == ProfilePath) return profile;
                profileFrom = ProfilePath;
                profile = new Profile();
                try
                {
                    if (File.Exists(profileFrom)) profile = JsonUtility.FromJson<Profile>(File.ReadAllText(profileFrom)) ?? new Profile();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Profile] could not load {profileFrom}: {e.Message}");
                }
                return profile;
            }
        }

        public static void SaveProfile() => File.WriteAllText(ProfilePath, JsonUtility.ToJson(Profile, true));

        /// <summary>Count the finished run on the profile (once) and save both. Returns the hulls it unlocked.</summary>
        public static System.Collections.Generic.List<HullDef> RecordRun()
        {
            if (Run == null) return new System.Collections.Generic.List<HullDef>();
            bool before = Run.Recorded;
            var opened = Unlocks.Record(Run, Content, Profile);
            if (!before && Run.Recorded)
            {
                SaveProfile();
                Save();
            }
            return opened;
        }

        /// <param name="starter">The starter capital (a hull id), or null for the faction's own flagship.</param>
        /// <param name="accolade">An earned starting relic for this fleet, or null to keep all supplies.</param>
        public static void NewRun(long seed, string faction = ContentLoader.Ascendancy, string starter = null, string accolade = null)
        {
            pendingReplay = null;
            Run = RunRules.NewRun(seed, ContentLoader.Load(faction), starter, accolade, Profile);
            Save();
            SceneManager.LoadScene(MapScene);
        }

        /// <summary>For opening the Map scene directly in the editor: use the save if there is one, else a fresh run.</summary>
        public static RunState EnsureRun()
        {
            if (Run != null) return Run;
            if (HasSave)
            {
                try
                {
                    Run = RunJson.FromJson(File.ReadAllText(SavePath));
                    // a save from before the hold: give its ships hulls and its weapons a place
                    Silence.Core.Run.Fleet.Ensure(Run, Content);
                    return Run;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Save] could not load {SavePath}: {e.Message}");
                }
            }
            Run = RunRules.NewRun(RandomSeed(), Content);
            Save();
            return Run;
        }

        /// <summary>Load the saved run. Returns why it could not be loaded, or null.</summary>
        public static string Continue()
        {
            try
            {
                Run = RunJson.FromJson(File.ReadAllText(SavePath));
                pendingReplay = null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] could not load {SavePath}: {e.Message}");
                return "The save could not be read.";
            }
            SceneManager.LoadScene(MapScene);
            return null;
        }

        public static void Save()
        {
            if (Run == null) return;
            try
            {
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, RunJson.ToJson(Run));
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] could not write {SavePath}: {e.Message}");
            }
        }

        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] could not delete {SavePath}: {e.Message}");
            }
        }

        public static void AbandonRun()
        {
            pendingReplay = null;
            Run = null;
            DeleteSave();
        }

        static (long fresh, long previous)? pendingReplay;

        static bool Finished(RunState r) => r != null && r.Phase == RunPhase.Over &&
            r.Recorded && r.Result != RunResult.Ongoing;

        // Check the actual save on menu entry. A stale session, unreadable file or
        // failed save must never waive the confirmation for an unfinished run.
        internal static long? CompletedSeed()
        {
            if (!HasSave) return null;
            try
            {
                var saved = RunJson.FromJson(File.ReadAllText(SavePath));
                if (Finished(saved)) return saved.Seed;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not check the ending at {SavePath}: {e.Message}");
            }
            return null;
        }

        internal static void Replay()
        {
            if (!Finished(Run) || pendingReplay.HasValue) return;
            long fresh = RandomSeed();
            if (fresh == Run.Seed) fresh = (fresh + 1) % 1000000;
            LoadMenu((fresh, Run.Seed));
        }

        internal static (long fresh, long previous)? TakeReplay(long? completedSeed)
        {
            var request = pendingReplay;
            pendingReplay = null;
            return request.HasValue && request.Value.previous == completedSeed ? request : null;
        }

        public static void ToMenu() => LoadMenu(null);

        static void LoadMenu((long fresh, long previous)? replay)
        {
            pendingReplay = replay;
            BattleLauncher.Clear();
            SceneManager.LoadScene(MenuScene);
        }

        // Development comparison only. Every campaign victory normally plays the damage recap.
        public static bool CompactVictories;
        internal static double MapInputAfter { get; private set; }

        /// <summary>Fight the run's pending battle in the Battle scene, then come back to the map with the result.</summary>
        public static void StartBattle()
        {
            var run = Run;
            var content = Content;
            var enc = RunRules.PendingEncounterDef(run, content);
            BattleLauncher.CreateField = () =>
            {
                var b = FieldBattle.Build(run, content);
                // the Fleet Log: every ship in this fight, yours and theirs
                var met = FleetLog.See(Profile, b);
                if (met.Count > 0) SaveProfile();
                // the battle announces the enemy's; your own ships are only new to the log
                BattleLauncher.NewContacts = met.FindAll(art => b.Ships.Exists(s => s.Side == Silence.Core.Open.OpenSide.Enemy && s.Art == art));
                return b;
            };
            // Capture text, never the live battle, for the new offer. A different reward cannot inherit it.
            (string highlight, string breakdown) recap = default;
            BattleLauncher.CondenseVictory = battle =>
            {
                if (!CompactVictories || !FieldBattle.RoutineVictory(run, enc, battle)) return false;
                var report = Silence.Core.Open.OpenFightReport.Of(battle);
                if (report.Lost != 0 || string.IsNullOrEmpty(report.Moment)) return false;
                string best = report.Best > 0 ? $"   /   {report.BestBy}" : "";
                recap = (report.Moment, string.Join("\n", new[]
                {
                    $"Enemies destroyed   {report.Kills} / {report.Enemies}", $"Hull damage   {report.Dealt}",
                    $"Shields stripped   {report.Stripped}", $"Critical hits   {report.Crits}",
                    $"Best hit   {report.Best}{best}", $"Enemy fire to hull   {report.Taken}",
                    $"Ships lost   {report.Lost} / {report.Fleet}", $"{battle.CrewName} spent   {report.Paid}"
                }));
                return true;
            };
            BattleLauncher.FinishedField = battle =>
            {
                if (FleetLog.Finish(Profile, battle)) SaveProfile();
                RunRules.FinishBattle(run, content, FieldBattle.Result(battle, run));
                if (recap.highlight != null && run.Phase == RunPhase.Reward)
                {
                    run.Reward.Highlight = recap.highlight;
                    run.Reward.Breakdown = recap.breakdown;
                }
                MapInputAfter = BattleLauncher.PointerBlockedUntil;
                Save();
                BattleLauncher.Clear();
                SceneManager.LoadScene(MapScene);
            };
            BattleLauncher.TopShipTitle = run.Faction switch
            {
                ContentLoader.Ascendancy => "CITED BY THE PRIME",
                ContentLoader.Concord => "CREW COMMENDATION",
                ContentLoader.Chorus => "STRONGEST VOICE",
                _ => "TOP GUN"
            };
            BattleLauncher.HailSpeaker = enc.Speaker;
            BattleLauncher.HailLine = enc.Taunt.Replace("{flagship}", run.Flagship.Name);
            BattleLauncher.Subtitle = enc.Tier == 3 ? "Sector boss" : enc.Tier == 5 ? "Nemesis" : enc.Tier == 2 ? "Elite" : "";
            BattleLauncher.Quit = () =>
            {
                Save();
                ToMenu();
            };
            SceneManager.LoadScene(BattleScene);
        }
    }

    /// <summary>Adds the right screen object when the Boot, Menu or Map scene loads; the scenes themselves stay empty.</summary>
    static class MetaSceneBootstrap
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
            switch (scene.name)
            {
                case "Boot":
                    if (UnityEngine.Object.FindAnyObjectByType<BootScreen>() == null) new GameObject("BootScreen").AddComponent<BootScreen>();
                    break;
                case "Menu":
                    if (UnityEngine.Object.FindAnyObjectByType<MenuScreen>() == null) new GameObject("MenuScreen").AddComponent<MenuScreen>();
                    break;
                case "Map":
                    if (UnityEngine.Object.FindAnyObjectByType<MapScreen>() == null) new GameObject("MapScreen").AddComponent<MapScreen>();
                    break;
            }
        }
    }
}
