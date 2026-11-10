using System.IO;
using DefendOrAttack.Core;
using UnityEditor;
using UnityEngine;

namespace DefendOrAttack.EditorTools
{
    /// <summary>
    /// One-click project configuration: physics layers, collision matrix, physics query defaults,
    /// player settings needed for multiplayer testing, and the project folder layout.
    /// Runs automatically once after import (and whenever the layers are missing); can be re-run from the menu.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string Root = "Assets/_Project";

        static readonly string[] Folders =
        {
            "Art/Materials",
            "Data/Characters",
            "Data/Buildings",
            "Data/Items",
            "Data/AI",
            "Input",
            "Prefabs/Characters",
            "Prefabs/Units",
            "Prefabs/Buildings",
            "Prefabs/Projectiles",
            "Prefabs/UI",
            "Prefabs/Network",
            "Scenes",
            "Scripts/Runtime/Core",
            "Scripts/Runtime/Controls",
            "Scripts/Runtime/Networking",
            "Scripts/Runtime/Data",
            "Scripts/Runtime/Gameplay",
            "Scripts/Runtime/UI",
            "Scripts/Runtime/AI",
            "Scripts/Editor",
        };

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!IsConfigured())
                {
                    ConfigureProject();
                    Debug.Log("[Defend or Attack] Project auto-configured (layers, collision matrix, player settings).");
                }
            };
        }

        static bool IsConfigured()
        {
            foreach (var (index, name) in GameLayers.Definitions)
                if (LayerMask.LayerToName(index) != name) return false;
            return PlayerSettings.runInBackground;
        }

        [MenuItem("Defend or Attack/Setup/1. Configure Project", priority = 0)]
        public static void ConfigureProject()
        {
            CreateFolders();
            ConfigureLayers();
            GameLayers.ApplyCollisionMatrix();
            ConfigurePhysics();
            ConfigurePlayerSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void CreateFolders()
        {
            foreach (string folder in Folders)
            {
                string path = Path.Combine(Root, folder).Replace('\\', '/');
                if (AssetDatabase.IsValidFolder(path)) continue;

                string[] parts = path.Split('/');
                string current = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = current + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                    current = next;
                }
            }
        }

        static void ConfigureLayers()
        {
            Object tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            var tagManager = new SerializedObject(tagManagerAsset);
            SerializedProperty layers = tagManager.FindProperty("layers");

            foreach (var (index, name) in GameLayers.Definitions)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(index);
                string existing = layer.stringValue;
                if (!string.IsNullOrEmpty(existing) && existing != name)
                    Debug.LogWarning($"[Defend or Attack] Layer {index} '{existing}' is being replaced by '{name}'.");
                layer.stringValue = name;
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigurePhysics()
        {
            // Hit detection uses explicit casts; trigger volumes (bushes, smoke) must not swallow raycasts.
            Physics.queriesHitTriggers = false;
            Physics.queriesHitBackfaces = false;
        }

        static void ConfigurePlayerSettings()
        {
            // Required so a host keeps simulating while the other (virtual) player window has focus.
            PlayerSettings.runInBackground = true;
            PlayerSettings.productName = "Defend or Attack";
            PlayerSettings.visibleInBackground = true;
        }
    }
}
