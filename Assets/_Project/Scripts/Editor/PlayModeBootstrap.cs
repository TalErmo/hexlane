using DefendOrAttack.Core;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace DefendOrAttack.EditorTools
{
    /// <summary>
    /// Pressing Play from any scene starts from the Bootstrap scene (NetworkManager + flow live there).
    /// Toggle via "Defend or Attack > Play From Bootstrap".
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeBootstrap
    {
        const string MenuPath = "Defend or Attack/Play From Bootstrap";
        const string PrefKey = "DoA.PlayFromBootstrap";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static PlayModeBootstrap() => EditorApplication.delayCall += Apply;

        [MenuItem(MenuPath, priority = 100)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        public static void Apply()
        {
            string path = $"{ProjectSetup.Root}/Scenes/{SceneNames.Bootstrap}.unity";
            EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(path) : null;
        }
    }
}
