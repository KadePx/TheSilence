using UnityEditor;
using UnityEditor.SceneManagement;

namespace Silence.Editor
{
    /// <summary>
    /// Play always starts from the Boot scene, whatever scene is open in the editor. Screens are added by scene name
    /// when Play starts, so pressing Play on an empty scene shows a blank camera, and on the Battle scene with no
    /// fight handed over it falls back to the old hex battle. Silence > Play From Boot turns this off.
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromBoot
    {
        const string Key = "Silence.PlayFromBoot", MenuPath = "Silence/Play From Boot", BootPath = "Assets/_Project/Scenes/Boot.unity";

        static bool On => EditorPrefs.GetBool(Key, true);

        static PlayFromBoot() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            EditorSceneManager.playModeStartScene = On ? AssetDatabase.LoadAssetAtPath<SceneAsset>(BootPath) : null;
            Menu_Validate();
        }

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            EditorPrefs.SetBool(Key, !On);
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool Menu_Validate()
        {
            Menu.SetChecked(MenuPath, On);
            return true;
        }
    }
}
