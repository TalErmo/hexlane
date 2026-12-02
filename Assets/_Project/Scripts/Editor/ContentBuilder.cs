using System.Collections.Generic;
using System.Reflection;
using DefendOrAttack.Core;
using DefendOrAttack.Data;
using DefendOrAttack.Gameplay;
using DefendOrAttack.Networking;
using DefendOrAttack.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DefendOrAttack.EditorTools
{
    /// <summary>
    /// Generates every asset the vertical slice needs from code: placeholder materials, data assets,
    /// network prefabs (+ prefab list), the four scenes with UI, and Build Settings.
    /// "Create missing" never touches assets you have edited; "Rebuild" regenerates prefabs and scenes
    /// (data assets such as character stats are never overwritten).
    /// </summary>
    public static class ContentBuilder
    {
        const string Root = ProjectSetup.Root;
        const string MaterialsDir = Root + "/Art/Materials";
        const string CharactersDir = Root + "/Data/Characters";
        const string ResourcesDir = Root + "/Resources";
        const string NetworkPrefabsDir = Root + "/Prefabs/Network";
        const string CharacterPrefabsDir = Root + "/Prefabs/Characters";
        const string BuildingPrefabsDir = Root + "/Prefabs/Buildings";
        const string ScenesDir = Root + "/Scenes";

        static string ScenePath(string sceneName) => $"{ScenesDir}/{sceneName}.unity";

        struct Materials
        {
            public Material Lit;
            public Material Emissive;
        }

        [MenuItem("Defend or Attack/Setup/2. Build Content (create missing)", priority = 1)]
        public static void BuildMissing() => Build(overwrite: false);

        [MenuItem("Defend or Attack/Setup/Rebuild Scenes and Prefabs (overwrite)", priority = 20)]
        public static void Rebuild()
        {
            if (EditorUtility.DisplayDialog("Rebuild content",
                    "Regenerate all generated scenes and prefabs? Manual edits to them will be lost.\n(Data assets are kept.)",
                    "Rebuild", "Cancel"))
                Build(overwrite: true);
        }

        static void Build(bool overwrite)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                ProjectSetup.ConfigureProject();
                EnsureFolder(ResourcesDir);

                Materials materials = BuildMaterials();
                GameDatabase database = BuildData();
                BuildPrefabs(database, materials, overwrite);
                NetworkPrefabsList prefabList = BuildNetworkPrefabList(database);

                // Creating scenes in Single mode unloads in-memory assets, so persist everything first.
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssets();

                BuildScenes(prefabList, materials, overwrite);
                ConfigureBuildSettings();
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(ScenePath(SceneNames.Bootstrap));
                PlayModeBootstrap.Apply();
                Debug.Log("[Defend or Attack] Content build complete. Press Play (starts from the Bootstrap scene).");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ================================================================== Materials

        static Materials BuildMaterials()
        {
            return new Materials
            {
                Lit = EnsureMaterial($"{MaterialsDir}/M_Placeholder.mat", emissive: false),
                Emissive = EnsureMaterial($"{MaterialsDir}/M_PlaceholderEmissive.mat", emissive: true),
            };
        }

        static Material EnsureMaterial(string path, bool emissive)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader);
            material.SetFloat("_Smoothness", 0.1f);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.white);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ================================================================== Data

        static GameDatabase BuildData()
        {
            string databasePath = $"{ResourcesDir}/GameDatabase.asset";
            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>(databasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<GameDatabase>();
                AssetDatabase.CreateAsset(database, databasePath);
            }

            var characters = new List<CharacterDefinition>
            {
                EnsureCharacter(CharacterRole.Sniper, "Sniper",
                    "Long-range marksman. Root Trap, Piercing Bolt, Artillery Strike.",
                    1000f, 4.5f, new Color(0.13f, 0.45f, 0.20f), new Vector3(0.8f, 1.05f, 0.8f)),
                EnsureCharacter(CharacterRole.Mage, "Mage",
                    "Mid-range controller. Summon Imps, Arcane Shield, Black Hole.",
                    1200f, 5f, new Color(0.12f, 0.20f, 0.55f), new Vector3(1.15f, 1.1f, 1.15f)),
                EnsureCharacter(CharacterRole.Assassin, "Assassin",
                    "Mobile glass cannon. Shadow Dash, Smoke Bomb, Execute.",
                    850f, 6f, new Color(0.15f, 0.13f, 0.14f), new Vector3(0.9f, 0.92f, 0.9f)),
            };

            foreach (CharacterDefinition character in characters)
                if (!database.characters.Contains(character)) database.characters.Add(character);

            EditorUtility.SetDirty(database);
            return database;
        }

        static CharacterDefinition EnsureCharacter(CharacterRole role, string displayName, string description,
            float maxHealth, float moveSpeed, Color bodyColor, Vector3 bodyScale)
        {
            string path = $"{CharactersDir}/Character_{role}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(path);
            if (definition != null) return definition;

            definition = ScriptableObject.CreateInstance<CharacterDefinition>();
            definition.role = role;
            definition.displayName = displayName;
            definition.description = description;
            definition.maxHealth = maxHealth;
            definition.moveSpeed = moveSpeed;
            definition.bodyColor = bodyColor;
            definition.bodyScale = bodyScale;
            AssetDatabase.CreateAsset(definition, path);
            return definition;
        }

        // ================================================================== Prefabs

        static void BuildPrefabs(GameDatabase database, Materials materials, bool overwrite)
        {
            database.matchSessionPrefab = EnsurePrefab($"{NetworkPrefabsDir}/MatchSession.prefab", overwrite, CreateMatchSession);
            database.playerCharacterPrefab = EnsurePrefab($"{CharacterPrefabsDir}/PlayerCharacter.prefab", overwrite,
                () => CreatePlayerCharacter(materials));
            database.mainBasePrefab = EnsurePrefab($"{BuildingPrefabsDir}/MainBase.prefab", overwrite, () => CreateMainBase(materials));
        }

        static GameObject EnsurePrefab(string path, bool overwrite, System.Func<GameObject> factory)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !overwrite) return existing;

            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            GameObject instance = factory();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            EnsureNetworkObjectHash(prefab);
            return prefab;
        }

        /// <summary>Prefabs saved from script do not always get a GlobalObjectIdHash; force NGO to generate it.</summary>
        static void EnsureNetworkObjectHash(GameObject prefab)
        {
            var networkObject = prefab.GetComponent<NetworkObject>();
            if (networkObject == null) return;
            MethodInfo onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            onValidate?.Invoke(networkObject, null);
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }

        static GameObject CreateMatchSession()
        {
            var root = new GameObject("MatchSession");
            root.AddComponent<NetworkObject>();
            root.AddComponent<MatchSession>();
            return root;
        }

        static GameObject CreateMainBase(Materials materials)
        {
            var root = new GameObject("MainBase");
            root.AddComponent<NetworkObject>();
            var health = root.AddComponent<Health>();
            UiBuilder.SetFloat(health, "defaultMaxHealth", 5000f);
            var mainBase = root.AddComponent<MainBase>();

            Primitive(PrimitiveType.Cube, "Foundation", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(12f, 1f, 12f),
                new Color(0.20f, 0.20f, 0.23f), materials.Lit, keepCollider: true);
            PrimitiveTint keep = Primitive(PrimitiveType.Cube, "Keep", root.transform, new Vector3(0f, 4f, 0f), new Vector3(7f, 6f, 7f),
                Color.white, materials.Lit, keepCollider: true);
            Primitive(PrimitiveType.Cube, "Battlement", root.transform, new Vector3(0f, 7.4f, 0f), new Vector3(8f, 0.8f, 8f),
                new Color(0.25f, 0.24f, 0.27f), materials.Lit, keepCollider: false);
            PrimitiveTint core = Primitive(PrimitiveType.Sphere, "MagicCore", root.transform, new Vector3(0f, 9.5f, 0f), Vector3.one * 2.4f,
                Color.white, materials.Emissive, keepCollider: false, emission: 2f);

            UiBuilder.Wire(mainBase, "health", health);
            UiBuilder.WireArray(mainBase, "teamColoredParts", keep, core);
            return root;
        }

        static GameObject CreatePlayerCharacter(Materials materials)
        {
            var root = new GameObject("PlayerCharacter");
            root.AddComponent<NetworkObject>();
            var health = root.AddComponent<Health>();
            var character = root.AddComponent<PlayerCharacter>();
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = 2f;
            capsule.radius = 0.5f;
            capsule.center = new Vector3(0f, 1f, 0f);

            // Body (scaled per role by CharacterDefinition.bodyScale).
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            PrimitiveTint body = Primitive(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 1f, 0f), Vector3.one, Color.gray, materials.Lit);
            Primitive(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.78f, 0f), Vector3.one * 0.55f, new Color(0.72f, 0.55f, 0.45f), materials.Lit);
            Primitive(PrimitiveType.Cube, "Visor", visual, new Vector3(0f, 1.8f, 0.24f), new Vector3(0.38f, 0.1f, 0.12f), new Color(0.05f, 0.05f, 0.06f), materials.Lit);

            // Sniper: forest-green hood, long dark-wood rifle, old-gold buckle.
            Transform sniper = Group("Accent_Sniper", visual);
            Primitive(PrimitiveType.Sphere, "Hood", sniper, new Vector3(0f, 1.9f, -0.06f), new Vector3(0.66f, 0.5f, 0.66f), new Color(0.07f, 0.28f, 0.12f), materials.Lit);
            Primitive(PrimitiveType.Cube, "Rifle", sniper, new Vector3(0.38f, 1.15f, 0.3f), new Vector3(0.08f, 0.1f, 1.5f), new Color(0.30f, 0.19f, 0.10f), materials.Lit);
            Primitive(PrimitiveType.Cube, "Buckle", sniper, new Vector3(0f, 1.25f, 0.5f), new Vector3(0.22f, 0.14f, 0.06f), new Color(0.75f, 0.60f, 0.25f), materials.Lit);

            // Mage: purple mantle, twisted staff with glowing blue crystal.
            Transform mage = Group("Accent_Mage", visual);
            Primitive(PrimitiveType.Cube, "Mantle", mage, new Vector3(0f, 1.55f, 0f), new Vector3(1.25f, 0.28f, 0.75f), new Color(0.34f, 0.14f, 0.50f), materials.Lit);
            Primitive(PrimitiveType.Cylinder, "Staff", mage, new Vector3(0.55f, 1.1f, 0.2f), new Vector3(0.07f, 1.1f, 0.07f), new Color(0.32f, 0.22f, 0.12f), materials.Lit);
            Primitive(PrimitiveType.Sphere, "StaffCrystal", mage, new Vector3(0.55f, 2.3f, 0.2f), Vector3.one * 0.3f, new Color(0.3f, 0.8f, 1f), materials.Emissive, emission: 2.5f);

            // Assassin: deep-red scarf, twin short daggers.
            Transform assassin = Group("Accent_Assassin", visual);
            Primitive(PrimitiveType.Cylinder, "Scarf", assassin, new Vector3(0f, 1.52f, 0f), new Vector3(0.78f, 0.09f, 0.78f), new Color(0.60f, 0.07f, 0.10f), materials.Lit);
            Primitive(PrimitiveType.Cube, "DaggerLeft", assassin, new Vector3(-0.48f, 0.95f, 0.25f), new Vector3(0.06f, 0.06f, 0.55f), new Color(0.70f, 0.72f, 0.76f), materials.Lit);
            Primitive(PrimitiveType.Cube, "DaggerRight", assassin, new Vector3(0.48f, 0.95f, 0.25f), new Vector3(0.06f, 0.06f, 0.55f), new Color(0.70f, 0.72f, 0.76f), materials.Lit);

            // Team ring on the ground (not scaled with the body).
            PrimitiveTint ring = Primitive(PrimitiveType.Cylinder, "TeamRing", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(1.4f, 0.015f, 1.4f),
                Color.white, materials.Emissive, emission: 1f);

            WorldNameplate nameplate = CreateNameplate(root.transform, 2.75f);

            UiBuilder.Wire(character, "health", health);
            UiBuilder.Wire(character, "bodyVisual", visual);
            UiBuilder.Wire(character, "bodyTint", body);
            UiBuilder.Wire(character, "teamRing", ring);
            UiBuilder.Wire(character, "sniperAccent", sniper.gameObject);
            UiBuilder.Wire(character, "mageAccent", mage.gameObject);
            UiBuilder.Wire(character, "assassinAccent", assassin.gameObject);
            UiBuilder.Wire(character, "nameplate", nameplate);
            return root;
        }

        static WorldNameplate CreateNameplate(Transform parent, float height)
        {
            GameObject go = UiBuilder.UiObject("Nameplate", parent);
            var rect = (RectTransform)go.transform;
            rect.localPosition = new Vector3(0f, height, 0f);
            rect.sizeDelta = new Vector2(320f, 100f);
            rect.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            Text label = UiBuilder.Label(go.transform, "Label", "Player", 34, 0f, TextAnchor.LowerCenter, FontStyle.Bold);
            UiBuilder.Stretch((RectTransform)label.transform);
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            var nameplate = go.AddComponent<WorldNameplate>();
            UiBuilder.Wire(nameplate, "label", label);
            return nameplate;
        }

        static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        static PrimitiveTint Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale,
            Color color, Material material, bool keepCollider = false, float emission = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());

            var meshRenderer = go.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = emission > 0f ? ShadowCastingMode.Off : ShadowCastingMode.On;

            var tint = go.AddComponent<PrimitiveTint>();
            var serialized = new SerializedObject(tint);
            serialized.FindProperty("color").colorValue = color;
            serialized.FindProperty("emission").floatValue = emission;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return tint;
        }

        // ================================================================== Network prefab list

        static NetworkPrefabsList BuildNetworkPrefabList(GameDatabase database)
        {
            string path = $"{NetworkPrefabsDir}/NetworkPrefabs.asset";
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(path);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, path);
            }

            foreach (GameObject prefab in new[] { database.matchSessionPrefab, database.playerCharacterPrefab, database.mainBasePrefab })
                if (prefab != null && !list.Contains(prefab)) list.Add(new NetworkPrefab { Prefab = prefab });

            EditorUtility.SetDirty(list);
            return list;
        }

        // ================================================================== Scenes

        static void BuildScenes(NetworkPrefabsList prefabList, Materials materials, bool overwrite)
        {
            BuildScene(SceneNames.Bootstrap, overwrite, () => PopulateBootstrap(prefabList));
            BuildScene(SceneNames.MainMenu, overwrite, PopulateMainMenu);
            BuildScene(SceneNames.Lobby, overwrite, PopulateLobby);
            BuildScene(SceneNames.Game, overwrite, () => PopulateGame(materials));
        }

        static void BuildScene(string sceneName, bool overwrite, System.Action populate)
        {
            string path = ScenePath(sceneName);
            if (!overwrite && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return;

            EditorUtility.DisplayProgressBar("Defend or Attack", $"Building scene {sceneName}...", 0.5f);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            populate();
            EditorSceneManager.SaveScene(scene, path);
        }

        static Camera CreateCamera(string name, Vector3 position, Quaternion rotation, bool solidBackground)
        {
            var go = new GameObject(name) { tag = "MainCamera" };
            go.transform.SetPositionAndRotation(position, rotation);
            var cam = go.AddComponent<Camera>();
            if (solidBackground)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            }
            go.AddComponent<AudioListener>();
            return cam;
        }

        // ------------------------------------------------------------------ Bootstrap

        static void PopulateBootstrap(NetworkPrefabsList prefabList)
        {
            var root = new GameObject("GameFlow");
            var networkManager = root.AddComponent<NetworkManager>();
            var relayTransport = root.AddComponent<UnityTransport>();
            var offlineTransport = root.AddComponent<SinglePlayerTransport>();

            networkManager.NetworkConfig ??= new NetworkConfig();
            NetworkConfig config = networkManager.NetworkConfig;
            config.NetworkTransport = relayTransport;
            config.PlayerPrefab = null;
            config.ConnectionApproval = true;
            config.EnableSceneManagement = true;
            config.TickRate = 60;
            config.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { prefabList };

            var flow = root.AddComponent<GameFlowManager>();
            UiBuilder.Wire(flow, "networkManager", networkManager);
            UiBuilder.Wire(flow, "relayTransport", relayTransport);
            UiBuilder.Wire(flow, "offlineTransport", offlineTransport);

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(root.transform, false);

            BuildSystemOverlay(root.transform);
        }

        static void BuildSystemOverlay(Transform parent)
        {
            Canvas canvas = UiBuilder.Canvas("SystemOverlay", 1000, parent);
            var view = canvas.gameObject.AddComponent<SystemOverlayView>();

            Image busy = UiBuilder.FullscreenPanel(canvas.transform, "BusyPanel", UiBuilder.DimColor);
            Text busyText = UiBuilder.FloatingLabel(busy.transform, "BusyText", "Working...", 40, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1200f, 120f), TextAnchor.MiddleCenter, FontStyle.Bold);

            Image message = UiBuilder.FullscreenPanel(canvas.transform, "MessagePanel", UiBuilder.DimColor);
            RectTransform box = UiBuilder.Column(message.transform, "Box", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 380f),
                18f, UiBuilder.PanelColor, 32);
            Text title = UiBuilder.Label(box, "Title", "Title", 40, 60f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Text body = UiBuilder.Label(box, "Body", "Body", 28, 150f);
            Button ok = UiBuilder.Button(box, "OkButton", "OK", 70f);

            UiBuilder.Wire(view, "busyPanel", busy.gameObject);
            UiBuilder.Wire(view, "busyText", busyText);
            UiBuilder.Wire(view, "messagePanel", message.gameObject);
            UiBuilder.Wire(view, "messageTitle", title);
            UiBuilder.Wire(view, "messageBody", body);
            UiBuilder.Wire(view, "messageOkButton", ok);
        }

        // ------------------------------------------------------------------ Main menu

        static void PopulateMainMenu()
        {
            CreateCamera("MenuCamera", new Vector3(0f, 1f, -10f), Quaternion.identity, solidBackground: true);
            Canvas canvas = UiBuilder.Canvas("MainMenuCanvas", 0);
            var view = canvas.gameObject.AddComponent<MainMenuView>();

            UiBuilder.FloatingLabel(canvas.transform, "Title", "DEFEND OR ATTACK", 96, new Vector2(0.5f, 1f), new Vector2(0f, -90f),
                new Vector2(1600f, 140f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiBuilder.FloatingLabel(canvas.transform, "Subtitle", "1v1  ·  Third-Person Action  ·  Tower Defense", 30,
                new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(1600f, 50f), TextAnchor.MiddleCenter);

            RectTransform home = UiBuilder.Column(canvas.transform, "HomePanel", new Vector2(0.5f, 0.5f), new Vector2(0f, -80f),
                new Vector2(640f, 520f), 18f, UiBuilder.PanelColor, 32);
            UiBuilder.Label(home, "NicknameLabel", "Enter Nickname", 28, 40f, TextAnchor.MiddleLeft, FontStyle.Bold);
            InputField nickname = UiBuilder.Input(home, "NicknameInput", "Nickname...", 70f);
            Button versusAi = UiBuilder.Button(home, "PlayVsAiButton", "PLAY VS AI", 100f, 36);
            Button multiplayer = UiBuilder.Button(home, "PlayMultiplayerButton", "PLAY MULTIPLAYER", 100f, 36);
            Button quit = UiBuilder.Button(home, "QuitButton", "Quit", 60f, 26);

            RectTransform online = UiBuilder.Column(canvas.transform, "MultiplayerPanel", new Vector2(0.5f, 0.5f), new Vector2(0f, -80f),
                new Vector2(640f, 520f), 18f, UiBuilder.PanelColor, 32);
            Button host = UiBuilder.Button(online, "HostButton", "HOST GAME", 100f, 36);
            UiBuilder.Label(online, "OrLabel", "— or join with a code —", 26, 40f, TextAnchor.MiddleCenter, FontStyle.Normal, UiBuilder.MutedTextColor);
            InputField joinCode = UiBuilder.Input(online, "JoinCodeInput", "Join code...", 70f);
            Button join = UiBuilder.Button(online, "JoinButton", "JOIN GAME", 90f, 34);
            Button back = UiBuilder.Button(online, "BackButton", "Back", 60f, 26);

            UiBuilder.Wire(view, "homePanel", home.gameObject);
            UiBuilder.Wire(view, "nicknameInput", nickname);
            UiBuilder.Wire(view, "playVersusAiButton", versusAi);
            UiBuilder.Wire(view, "playMultiplayerButton", multiplayer);
            UiBuilder.Wire(view, "quitButton", quit);
            UiBuilder.Wire(view, "multiplayerPanel", online.gameObject);
            UiBuilder.Wire(view, "hostButton", host);
            UiBuilder.Wire(view, "joinCodeInput", joinCode);
            UiBuilder.Wire(view, "joinButton", join);
            UiBuilder.Wire(view, "backButton", back);
        }

        // ------------------------------------------------------------------ Lobby

        static void PopulateLobby()
        {
            CreateCamera("LobbyCamera", new Vector3(0f, 1f, -10f), Quaternion.identity, solidBackground: true);
            Canvas canvas = UiBuilder.Canvas("LobbyCanvas", 0);
            var view = canvas.gameObject.AddComponent<LobbyView>();

            RectTransform column = UiBuilder.Column(canvas.transform, "LobbyPanel", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(1400f, 900f), 20f, UiBuilder.PanelColor, 40);
            UiBuilder.Label(column, "Title", "CHOOSE YOUR ROLE", 64, 90f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Text code = UiBuilder.Label(column, "JoinCode", "Join code: ...", 34, 50f);
            Text roster = UiBuilder.Label(column, "Roster", "", 28, 110f, TextAnchor.MiddleCenter);

            RectTransform roles = UiBuilder.Row(column, "RoleButtons", 300f, 24f);
            Button sniper = UiBuilder.Button(roles, "SniperButton", "SNIPER", 0f, 30);
            Button mage = UiBuilder.Button(roles, "MageButton", "MAGE", 0f, 30);
            Button assassin = UiBuilder.Button(roles, "AssassinButton", "ASSASSIN", 0f, 30);
            TintButton(sniper, new Color(0.13f, 0.40f, 0.20f));
            TintButton(mage, new Color(0.16f, 0.22f, 0.55f));
            TintButton(assassin, new Color(0.45f, 0.10f, 0.12f));

            Text status = UiBuilder.Label(column, "Status", "Choose your role.", 30, 60f, TextAnchor.MiddleCenter, FontStyle.Italic);
            Button leave = UiBuilder.Button(column, "LeaveButton", "Leave", 60f, 26);

            UiBuilder.Wire(view, "joinCodeText", code);
            UiBuilder.Wire(view, "rosterText", roster);
            UiBuilder.Wire(view, "statusText", status);
            UiBuilder.Wire(view, "sniperButton", sniper);
            UiBuilder.Wire(view, "mageButton", mage);
            UiBuilder.Wire(view, "assassinButton", assassin);
            UiBuilder.Wire(view, "leaveButton", leave);
        }

        static void TintButton(Button button, Color color)
        {
            button.GetComponent<Image>().color = color;
            button.GetComponentInChildren<Text>().fontStyle = FontStyle.Normal;
        }

        // ------------------------------------------------------------------ Game

        static void PopulateGame(Materials materials)
        {
            var lightObject = new GameObject("Directional Light");
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(0.85f, 0.88f, 1f);
            sun.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.36f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.22f, 0.26f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.08f, 0.09f);

            // Placeholder arena (80 x 160 m). The real map with lanes, jungle and sockets comes in the map step.
            Transform arena = new GameObject("Arena").transform;
            PrimitiveTint ground = Primitive(PrimitiveType.Cube, "Ground", arena, new Vector3(0f, -0.5f, 0f), new Vector3(80f, 1f, 160f),
                new Color(0.15f, 0.19f, 0.15f), materials.Lit, keepCollider: true);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (float x in new[] { -22f, 22f })
                Primitive(PrimitiveType.Cube, x < 0 ? "LaneLeft" : "LaneRight", arena, new Vector3(x, 0.01f, 0f), new Vector3(8f, 0.02f, 136f),
                    new Color(0.33f, 0.27f, 0.20f), materials.Lit);
            Primitive(PrimitiveType.Cube, "MidLine", arena, new Vector3(0f, 0.01f, 0f), new Vector3(80f, 0.02f, 0.4f),
                new Color(0.4f, 0.4f, 0.45f), materials.Lit);
            LayerUtility.SetLayerRecursively(arena.gameObject, GameLayers.Environment);
            arena.gameObject.isStatic = true;

            Anchor("Anchor_BaseA", Team.TeamA, AnchorKind.MainBase, new Vector3(0f, 0f, -68f), 0f);
            Anchor("Anchor_BaseB", Team.TeamB, AnchorKind.MainBase, new Vector3(0f, 0f, 68f), 180f);
            Anchor("Anchor_SpawnA", Team.TeamA, AnchorKind.PlayerSpawn, new Vector3(0f, 0f, -56f), 0f);
            Anchor("Anchor_SpawnB", Team.TeamB, AnchorKind.PlayerSpawn, new Vector3(0f, 0f, 56f), 180f);

            Camera cam = CreateCamera("MainCamera", new Vector3(0f, 45f, -95f), Quaternion.Euler(30f, 0f, 0f), solidBackground: false);
            cam.farClipPlane = 400f;
            cam.gameObject.AddComponent<MatchCameraRig>();

            BuildMatchHud();
        }

        static void Anchor(string name, Team team, AnchorKind kind, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var anchor = go.AddComponent<TeamAnchor>();
            anchor.team = team;
            anchor.kind = kind;
        }

        static void BuildMatchHud()
        {
            Canvas canvas = UiBuilder.Canvas("HudCanvas", 10);
            var hud = canvas.gameObject.AddComponent<MatchHudView>();

            Text identity = UiBuilder.FloatingLabel(canvas.transform, "Identity", "", 28, new Vector2(0f, 1f), new Vector2(30f, -20f),
                new Vector2(900f, 50f), TextAnchor.UpperLeft, FontStyle.Bold);
            Text friendlyBase = UiBuilder.FloatingLabel(canvas.transform, "FriendlyBase", "Your Base: -", 30, new Vector2(0.5f, 1f),
                new Vector2(-330f, -20f), new Vector2(600f, 50f), TextAnchor.UpperCenter, FontStyle.Bold);
            Text enemyBase = UiBuilder.FloatingLabel(canvas.transform, "EnemyBase", "Enemy Base: -", 30, new Vector2(0.5f, 1f),
                new Vector2(330f, -20f), new Vector2(600f, 50f), TextAnchor.UpperCenter, FontStyle.Bold);
            friendlyBase.color = new Color(0.55f, 0.9f, 1f);
            enemyBase.color = new Color(1f, 0.6f, 0.45f);
            Text center = UiBuilder.FloatingLabel(canvas.transform, "CenterText", "", 160, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f),
                new Vector2(1200f, 260f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiBuilder.FloatingLabel(canvas.transform, "Hint", "Esc: Menu    F10: Dev Panel", 22, new Vector2(1f, 0f), new Vector2(-24f, 16f),
                new Vector2(600f, 40f), TextAnchor.LowerRight).color = UiBuilder.MutedTextColor;

            Image endPanel = UiBuilder.FullscreenPanel(canvas.transform, "MatchEndPanel", new Color(0f, 0f, 0f, 0.55f));
            RectTransform endColumn = UiBuilder.Column(endPanel.transform, "Content", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(1200f, 340f), 10f);
            Text endTitle = UiBuilder.Label(endColumn, "Title", "VICTORY", 120, 170f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Text endDetail = UiBuilder.Label(endColumn, "Detail", "Returning to main menu...", 34, 60f);

            UiBuilder.Wire(hud, "identityText", identity);
            UiBuilder.Wire(hud, "friendlyBaseText", friendlyBase);
            UiBuilder.Wire(hud, "enemyBaseText", enemyBase);
            UiBuilder.Wire(hud, "centerText", center);
            UiBuilder.Wire(hud, "matchEndPanel", endPanel.gameObject);
            UiBuilder.Wire(hud, "matchEndTitle", endTitle);
            UiBuilder.Wire(hud, "matchEndDetail", endDetail);

            // Pause menu.
            var pause = canvas.gameObject.AddComponent<PauseMenuView>();
            Image pausePanel = UiBuilder.FullscreenPanel(canvas.transform, "PausePanel", UiBuilder.DimColor);
            RectTransform pauseColumn = UiBuilder.Column(pausePanel.transform, "Box", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(560f, 340f), 18f, UiBuilder.PanelColor, 32);
            UiBuilder.Label(pauseColumn, "Title", "MENU", 44, 60f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Button resume = UiBuilder.Button(pauseColumn, "ResumeButton", "Resume", 80f);
            Button leave = UiBuilder.Button(pauseColumn, "LeaveButton", "Leave Match", 80f);
            UiBuilder.Wire(pause, "panel", pausePanel.gameObject);
            UiBuilder.Wire(pause, "resumeButton", resume);
            UiBuilder.Wire(pause, "leaveButton", leave);

            // Developer panel.
            var dev = canvas.gameObject.AddComponent<DevPanelView>();
            RectTransform devColumn = UiBuilder.Column(canvas.transform, "DevPanel", new Vector2(1f, 0.5f), new Vector2(-20f, 0f),
                new Vector2(420f, 300f), 12f, UiBuilder.PanelColor, 20);
            UiBuilder.Label(devColumn, "Title", "DEV PANEL (F10)", 26, 40f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Button damageEnemy = UiBuilder.Button(devColumn, "DamageEnemyBase", "Enemy Base -1000", 70f, 24);
            Button damageOwn = UiBuilder.Button(devColumn, "DamageOwnBase", "Own Base -1000", 70f, 24);
            UiBuilder.Wire(dev, "panel", devColumn.gameObject);
            UiBuilder.Wire(dev, "damageEnemyBaseButton", damageEnemy);
            UiBuilder.Wire(dev, "damageOwnBaseButton", damageOwn);
        }

        // ================================================================== Build settings / utilities

        static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath(SceneNames.Bootstrap), true),
                new EditorBuildSettingsScene(ScenePath(SceneNames.MainMenu), true),
                new EditorBuildSettingsScene(ScenePath(SceneNames.Lobby), true),
                new EditorBuildSettingsScene(ScenePath(SceneNames.Game), true),
            };
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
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
}
