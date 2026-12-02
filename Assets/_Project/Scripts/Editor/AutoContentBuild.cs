using DefendOrAttack.Core;
using UnityEditor;

namespace DefendOrAttack.EditorTools
{
    /// <summary>Runs the content builder automatically the first time (when the Bootstrap scene does not exist yet).</summary>
    static class AutoContentBuild
    {
        [InitializeOnLoadMethod]
        static void Schedule()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () =>
            {
                string bootstrap = $"{ProjectSetup.Root}/Scenes/{SceneNames.Bootstrap}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(bootstrap) == null) ContentBuilder.BuildMissing();
            };
        }
    }
}
