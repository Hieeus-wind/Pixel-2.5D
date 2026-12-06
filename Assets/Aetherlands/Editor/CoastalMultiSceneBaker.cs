using System;
using System.Collections.Generic;
using System.IO;
using Aetherlands.AppFlow;
using Aetherlands.Audio;
using Aetherlands.Combat;
using Aetherlands.Combat.Editor;
using Aetherlands.Economy;
using Aetherlands.Economy.Editor;
using Aetherlands.Fishing;
using Aetherlands.Fishing.Editor;
using Aetherlands.Integration;
using Aetherlands.Networking;
using Aetherlands.Networking.Editor;
using Aetherlands.UI;
using Aetherlands.Vitals;
using Aetherlands.Vitals.Editor;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Aetherlands.Coast.Editor
{
    /// <summary>
    /// Deterministic Editor Baker that generates the full Multi-Scene App Flow:
    /// 00_Bootstrap, 01_Auth, 02_Character, 03_ServerLobby, 10_CoastalCrossing, 11_CoastalVillage
    /// plus ZoneRegistry.asset and updates EditorBuildSettings in exact scene order.
    /// </summary>
    public static class CoastalMultiSceneBaker
    {
        public const string ScenesDir = CoastalBenchmarkBaker.Root + "/Scenes";
        public const string VillageMeshesDir = CoastalBenchmarkBaker.Root + "/Village";
        public const string ForestMeshesDir = CoastalBenchmarkBaker.Root + "/Forest";
        public const string SunkenReefMeshesDir = CoastalBenchmarkBaker.Root + "/SunkenReef";
        public const string AppFlowDir = CoastalBenchmarkBaker.Root + "/AppFlow";
        public const string ZoneRegistryPath = AppFlowDir + "/ZoneRegistry.asset";

        public static readonly string BootstrapScenePath = ScenesDir + "/" + AppSceneNames.Bootstrap + ".unity";
        public static readonly string AuthScenePath = ScenesDir + "/" + AppSceneNames.Auth + ".unity";
        public static readonly string CharacterScenePath = ScenesDir + "/" + AppSceneNames.Character + ".unity";
        public static readonly string ServerLobbyScenePath = ScenesDir + "/" + AppSceneNames.ServerLobby + ".unity";
        public static readonly string CrossingScenePath = ScenesDir + "/" + AppSceneNames.CoastalCrossing + ".unity";
        public static readonly string VillageScenePath = ScenesDir + "/" + AppSceneNames.CoastalVillage + ".unity";
        public static readonly string ForestScenePath = ScenesDir + "/" + AppSceneNames.WhisperingForest + ".unity";
        public static readonly string SunkenReefScenePath = ScenesDir + "/" + AppSceneNames.SunkenReefArena + ".unity";

        static readonly string[] SurfaceKinds = { "Wood", "Stone", "Grass", "Roof", "Sand", "Plaster", "Plain" };

        [MenuItem("Tools/Aetherlands/Bake App Flow & Gameplay Scenes")]
        public static void BakeAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Exit Play Mode before baking scenes.");
            }

            EnsureFolder(ScenesDir);
            EnsureFolder(VillageMeshesDir);
            EnsureFolder(ForestMeshesDir);
            EnsureFolder(SunkenReefMeshesDir);
            EnsureFolder(AppFlowDir);

            // Ensure base benchmark assets & combat catalog exist first (shared materials, water, traveler sprites)
            CoastalBenchmarkBaker.Bake();
            CombatCatalogBaker.Bake();

            BakeZoneRegistry();
            BakeBootstrapScene();
            BakeBackdropUiScene(AuthScenePath, "AuthController", typeof(AuthSceneController));
            BakeBackdropUiScene(CharacterScenePath, "CharacterController", typeof(CharacterSceneController));
            BakeBackdropUiScene(ServerLobbyScenePath, "ServerLobbyController", typeof(ServerLobbySceneController));
            BakeCoastalCrossingZoneScene();
            BakeCoastalVillageZoneScene();
            BakeWhisperingForestZoneScene();
            BakeSunkenReefArenaScene();
            UpdateEditorBuildSettings();

            AssetDatabase.SaveAssets();
            Debug.Log("[Aetherlands] Baked all 8 Multi-Scene App Flow & Gameplay scenes (including 13_SunkenReefArena) and updated EditorBuildSettings.");
        }

        static void BakeZoneRegistry()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ZoneRegistry>(ZoneRegistryPath);
            if (!registry)
            {
                registry = ScriptableObject.CreateInstance<ZoneRegistry>();
                AssetDatabase.CreateAsset(registry, ZoneRegistryPath);
            }
            registry.EnsureDefaultZonesPresent();
            EditorUtility.SetDirty(registry);
        }

        static void BakeBootstrapScene()
        {
            RunInTempScene(BootstrapScenePath, () =>
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                var cam = camObj.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.07f, 0.10f, 0.15f, 1f);
                if (camObj.GetComponent<AudioListener>() == null) camObj.AddComponent<AudioListener>();

                var boot = new GameObject("Bootstrap");
                boot.AddComponent<AppSessionRoot>();
                boot.AddComponent<BootstrapSceneController>();
            });
        }

        static void BakeBackdropUiScene(string scenePath, string controllerName, Type controllerType)
        {
            RunInTempScene(scenePath, () =>
            {
                // Live 2.5D coastal crossing geometry backdrop behind the UI
                InstallBackdropGeometry();

                var lightObj = new GameObject("SunLight");
                var sun = lightObj.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1f, 0.96f, 0.88f);
                sun.intensity = 1.15f;
                lightObj.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                var cam = camObj.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.42f, 0.48f, 1f);
                cam.transform.position = new Vector3(1.8f, 11.5f, -15.5f);
                cam.transform.rotation = Quaternion.Euler(37f, -9f, 0f);
                if (camObj.GetComponent<AudioListener>() == null) camObj.AddComponent<AudioListener>();

                var ctrl = new GameObject(controllerName);
                ctrl.AddComponent(controllerType);
            });
        }

        static void BakeCoastalCrossingZoneScene()
        {
            // Build deterministic procedural North Portal Archway meshes (Wood + Plain)
            var archWoodMesh = BuildCrossingNorthArchWoodMesh();
            var archPlainMesh = BuildCrossingNorthArchPlainMesh();
            var woodMat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/Wood.mat");
            var plainMat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/Plain.mat");

            // Clone the baked CoastalBenchmark scene and upgrade it with North Portal + SpawnPoints + ZoneSceneBootstrapper
            if (!AssetDatabase.CopyAsset(CoastalBenchmarkBaker.ScenePath, CrossingScenePath))
            {
                if (File.Exists(CrossingScenePath))
                {
                    AssetDatabase.DeleteAsset(CrossingScenePath);
                    AssetDatabase.CopyAsset(CoastalBenchmarkBaker.ScenePath, CrossingScenePath);
                }
            }

            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(CrossingScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var boot = new GameObject("ZoneBootstrapper");
                var zb = boot.AddComponent<ZoneSceneBootstrapper>();
                zb.zoneId = "coastal_crossing";

                CreateSpawnPoint("Spawn_Default", new Vector3(0f, 0f, -7.2f), "default", 1);
                CreateSpawnPoint("Spawn_FromVillage", new Vector3(0f, 0f, 11.2f), "from_village", 0);

                var portalObj = new GameObject("Portal_ToVillage");
                portalObj.transform.position = new Vector3(0f, 0f, 12.6f);
                var portal = portalObj.AddComponent<ZonePortalTrigger>();
                portal.targetZoneId = "coastal_village";
                portal.targetPortalId = "from_crossing";
                portal.promptText = "[E] Go to Coastal Village";
                portal.interactionRadius = 2.6f;

                // Procedural wooden North Portal Archway visuals (2 posts + top beam + 2 glowing lanterns)
                var archWoodObj = new GameObject("NorthPortalArch_Wood");
                archWoodObj.transform.SetParent(portalObj.transform, false);
                archWoodObj.AddComponent<MeshFilter>().sharedMesh = archWoodMesh;
                archWoodObj.AddComponent<MeshRenderer>().sharedMaterial = woodMat;

                var archPlainObj = new GameObject("NorthPortalArch_Lanterns");
                archPlainObj.transform.SetParent(portalObj.transform, false);
                archPlainObj.AddComponent<MeshFilter>().sharedMesh = archPlainMesh;
                archPlainObj.AddComponent<MeshRenderer>().sharedMaterial = plainMat;

                // Configure camera bounds for 10_CoastalCrossing
                var cam = FindComponentInScene<CoastalCamera>(scene);
                if (cam != null)
                {
                    cam.useBounds = true;
                    cam.boundsX = new Vector2(-6f, 6f);
                    cam.boundsZ = new Vector2(-14f, 14f);
                    EditorUtility.SetDirty(cam);
                }

                var combatCatalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CombatCatalogBaker.CatalogAssetPath) ?? CombatCatalogBaker.Bake();
                InstallCombatRig(scene, combatCatalog);
                InstallAudioAndEightPeerRig(scene);

                // HD-2D Atmosphere, Directional Light, Pixel Foliage & Warm Lantern Point Lights
                InstallZoneAtmosphere(scene, ZoneAtmospherePreset.CoastalCrossing);
                TuneSceneDirectionalLight(scene, "#FFF0D4", 1.22f, Quaternion.Euler(46f, -32f, 0f));

                var crossingFoliage = CreateOrResetRoot(scene, "PixelFoliage").transform;
                Vector3[] crossingFlowers =
                {
                    new Vector3(-4.4f, 0f, -10.8f), new Vector3(4.2f, 0f, -10.5f),
                    new Vector3(-4.6f, 0f, 5.2f), new Vector3(4.5f, 0f, 6.4f),
                    new Vector3(-3.8f, 0f, 11.4f), new Vector3(3.8f, 0f, 11.4f)
                };
                SpawnPixelFoliageBatch(crossingFoliage, "CrossingFlower", PixelFoliageKind.WildflowerCluster, crossingFlowers, 10, 0.90f, 1.12f);
                SpawnPixelFoliageProp(crossingFoliage, "CrossingCoral_SW", PixelFoliageKind.ReefCoralPink, new Vector3(-4.8f, 0f, -13.6f), 21, 0.95f);
                SpawnPixelFoliageProp(crossingFoliage, "CrossingCoral_SE", PixelFoliageKind.ReefCoralCyan, new Vector3(4.8f, 0f, -13.4f), 22, 0.95f);
                SpawnPixelFoliageProp(crossingFoliage, "CrossingCoral_NW", PixelFoliageKind.ReefCoralCyan, new Vector3(-4.9f, 0f, 9.8f), 23, 1.00f);
                SpawnPixelFoliageProp(crossingFoliage, "CrossingCoral_NE", PixelFoliageKind.ReefCoralPink, new Vector3(4.6f, 0f, 10.6f), 24, 1.00f);

                var crossingLights = CreateOrResetRoot(scene, "ZoneLights").transform;
                SpawnPointLight(crossingLights, "Lantern_NorthArch_L", new Vector3(-1.25f, 2.28f, 12.6f), "#FFBE66", 7.0f, 2.15f);
                SpawnPointLight(crossingLights, "Lantern_NorthArch_R", new Vector3(1.25f, 2.28f, 12.6f), "#FFBE66", 7.0f, 2.15f);
                SpawnPointLight(crossingLights, "Lantern_StationPorch", new Vector3(-0.65f, 2.35f, 7.2f), "#FFBE66", 6.8f, 1.95f);

                EditorSceneManager.SaveScene(scene, CrossingScenePath);
            }
            finally
            {
                if (active.IsValid() && active.isLoaded)
                {
                    SceneManager.SetActiveScene(active);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static Mesh BuildCrossingNorthArchWoodMesh()
        {
            var wood = new CoastalMesh();
            // 2 wooden posts + top beam + subtle diagonal braces
            wood.Box(new Vector3(-1.75f, 1.45f, 0f), new Vector3(0.28f, 2.9f, 0.28f), Color.white);
            wood.Box(new Vector3(1.75f, 1.45f, 0f), new Vector3(0.28f, 2.9f, 0.28f), Color.white);
            wood.Box(new Vector3(0f, 2.75f, 0f), new Vector3(4.1f, 0.28f, 0.34f), Color.white);
            wood.Beam(new Vector3(-1.62f, 2.15f, 0f), new Vector3(-1.15f, 2.65f, 0f), 0.12f, 0.12f, Color.white);
            wood.Beam(new Vector3(1.62f, 2.15f, 0f), new Vector3(1.15f, 2.65f, 0f), 0.12f, 0.12f, Color.white);
            return SaveVillageMesh("CrossingNorthArch_Wood", wood);
        }

        static Mesh BuildCrossingNorthArchPlainMesh()
        {
            var detail = new CoastalMesh();
            ColorUtility.TryParseHtmlString("#ffe885", out var lanternGlow);
            ColorUtility.TryParseHtmlString("#5b463d", out var lanternCap);
            // 2 glowing lanterns hanging from the top beam
            foreach (float side in new[] { -1.25f, 1.25f })
            {
                detail.Tube(new Vector3(side, 2.47f, 0f), new Vector3(side, 2.62f, 0f), 0.025f, 0.025f, 5, lanternCap);
                detail.Box(new Vector3(side, 2.49f, 0f), new Vector3(0.32f, 0.07f, 0.32f), lanternCap);
                detail.Box(new Vector3(side, 2.28f, 0f), new Vector3(0.28f, 0.36f, 0.28f), lanternGlow);
                detail.Box(new Vector3(side, 2.08f, 0f), new Vector3(0.30f, 0.06f, 0.30f), lanternCap);
            }
            return SaveVillageMesh("CrossingNorthArch_Plain", detail);
        }

        static void BakeCoastalVillageZoneScene()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<CoastalRecipe>("Assets/Aetherlands/Recipes/CoastalCrossing.asset");
            var fishingConfig = AssetDatabase.LoadAssetAtPath<FishingConfig>(FishingCatalogBaker.ConfigAssetPath) ?? FishingCatalogBaker.Bake();
            var sessionConfig = AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(NetworkPrefabBaker.SessionConfigPath);
            var travelerNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.TravelerPrefabPath);
            var worldRecordNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.WorldRecordPrefabPath);
            if (!sessionConfig || !travelerNetPrefab || !worldRecordNetPrefab)
            {
                NetworkPrefabBaker.BakeAll();
                sessionConfig = AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(NetworkPrefabBaker.SessionConfigPath);
                travelerNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.TravelerPrefabPath);
                worldRecordNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.WorldRecordPrefabPath);
            }
            var itemCatalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(EconomyCatalogBaker.CatalogAssetPath) ?? EconomyCatalogBaker.Bake();
            var vitalsConfig = AssetDatabase.LoadAssetAtPath<VitalsConfig>(VitalsConfigBaker.ConfigAssetPath) ?? VitalsConfigBaker.Bake();

            var sprites = new Sprite[12];
            for (int i = 0; i < 12; i++)
            {
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(CoastalBenchmarkBaker.Root + "/Traveler" + i + ".png");
            }
            var shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CoastalBenchmarkBaker.Root + "/FootShadow.png");

            var landscape = new CoastalVillageLandscape(8421);
            var meshes = new Dictionary<string, Mesh>();
            var materials = new Dictionary<string, Material>();
            foreach (string kind in SurfaceKinds)
            {
                materials[kind] = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/" + kind + ".mat");
                meshes[kind] = SaveVillageMesh(kind, landscape.surfaces[kind]);
            }

            var waterMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CoastalBenchmarkBaker.Root + "/Water.asset");
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/Water.mat");

            RunInTempScene(VillageScenePath, () =>
            {
                // Static village surfaces (<= 7 draw calls) + water
                foreach (string kind in SurfaceKinds)
                {
                    var obj = new GameObject("Village_" + kind);
                    obj.AddComponent<MeshFilter>().sharedMesh = meshes[kind];
                    obj.AddComponent<MeshRenderer>().sharedMaterial = materials[kind];
                }

                var waterObj = new GameObject("Water");
                waterObj.AddComponent<MeshFilter>().sharedMesh = waterMesh;
                var wRend = waterObj.AddComponent<MeshRenderer>();
                wRend.sharedMaterial = waterMat;
                wRend.shadowCastingMode = ShadowCastingMode.Off;

                // Install standard Coastal gameplay rig (Camera, Light, Solo Traveler, Fishing, Multiplayer, HUD)
                CoastalSceneRig.Install(recipe, sprites, shadowSprite, fishingConfig, sessionConfig, travelerNetPrefab, worldRecordNetPrefab, itemCatalog, vitalsConfig);

                // Replace CoastalCrossing colliders with CoastalVillage colliders
                var villageScene = SceneManager.GetActiveScene();
                var oldWalkable = FindRootInScene(villageScene, "Walkable coast");
                if (oldWalkable != null) UnityEngine.Object.DestroyImmediate(oldWalkable);
                var oldBounds = FindRootInScene(villageScene, "Collision");
                if (oldBounds != null) UnityEngine.Object.DestroyImmediate(oldBounds);
                BuildVillageColliders();

                // Position solo traveler at South arrival spawn
                var solo = FindRootInScene(villageScene, "Coastal traveler") ?? FindRootInScene(villageScene, "Traveler");
                if (solo != null) solo.transform.position = new Vector3(0f, 0f, -11.2f);

                // Configure camera bounds for 11_CoastalVillage
                var cam = FindComponentInScene<CoastalCamera>(villageScene);
                if (cam != null)
                {
                    cam.useBounds = true;
                    cam.boundsX = new Vector2(-12.5f, 14.5f);
                    cam.boundsZ = new Vector2(-11f, 11f);
                    if (cam.target != null)
                    {
                        Vector3 p = cam.target.position;
                        p.x = Mathf.Clamp(p.x, cam.boundsX.x, cam.boundsX.y);
                        p.z = Mathf.Clamp(p.z, cam.boundsZ.x, cam.boundsZ.y);
                        cam.transform.position = p + cam.offset;
                    }
                    EditorUtility.SetDirty(cam);
                }

                // Zone Bootstrapper, Spawn Points, Portals & Landmarks
                var boot = new GameObject("ZoneBootstrapper");
                boot.AddComponent<ZoneSceneBootstrapper>().zoneId = "coastal_village";

                CreateSpawnPoint("Spawn_FromCrossing", new Vector3(0f, 0f, -11.2f), "from_crossing", 1);
                CreateSpawnPoint("Spawn_Default", new Vector3(0f, 0f, -11.2f), "default", 1);
                CreateSpawnPoint("Spawn_FromForest", new Vector3(0f, 0f, 11.2f), "from_forest", 0);

                // South Portal back to 10_CoastalCrossing
                var southPortalObj = new GameObject("Portal_ToCrossing");
                southPortalObj.transform.position = new Vector3(0f, 0f, -13.1f);
                var sp = southPortalObj.AddComponent<ZonePortalTrigger>();
                sp.targetZoneId = "coastal_crossing";
                sp.targetPortalId = "from_village";
                sp.promptText = "[E] Go to Coastal Crossing";
                sp.interactionRadius = 2.6f;

                // North Forest Gate (Unlocked in M3 -> 12_WhisperingForest)
                var northGateObj = new GameObject("Portal_ForestGateM3");
                northGateObj.transform.position = new Vector3(0f, 0f, 12.6f);
                var np = northGateObj.AddComponent<ZonePortalTrigger>();
                np.targetZoneId = "whispering_forest";
                np.targetPortalId = "from_village";
                np.isLocked = false;
                np.promptText = "[E] Enter Whispering Forest";
                np.interactionRadius = 2.4f;

                // West Market Stall Shop Trigger
                var shopTrigObj = new GameObject("Interact_MarketShop");
                shopTrigObj.transform.position = new Vector3(-9.2f, 0f, 0.2f);
                var st = shopTrigObj.AddComponent<WorldInteractableTrigger>();
                st.kind = WorldInteractableKind.OpenShop;
                st.promptText = "[E] Open Market Shop";
                st.interactionRadius = 2.6f;

                // Noticeboard Trigger
                var boardTrigObj = new GameObject("Interact_Noticeboard");
                boardTrigObj.transform.position = new Vector3(3.8f, 0f, 3.0f);
                var bt = boardTrigObj.AddComponent<WorldInteractableTrigger>();
                bt.kind = WorldInteractableKind.Noticeboard;
                bt.promptText = "[E] Read Village Noticeboard";
                bt.interactionRadius = 2.2f;

                var combatCatalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CombatCatalogBaker.CatalogAssetPath) ?? CombatCatalogBaker.Bake();
                InstallCombatRig(villageScene, combatCatalog);
                InstallAudioAndEightPeerRig(villageScene);

                // HD-2D Atmosphere, Directional Light, Pixel Foliage & Warm Lantern Point Lights
                InstallZoneAtmosphere(villageScene, ZoneAtmospherePreset.CoastalVillage);
                TuneSceneDirectionalLight(villageScene, "#FFF0D4", 1.25f, Quaternion.Euler(46f, -32f, 0f));

                var villageFoliage = CreateOrResetRoot(villageScene, "PixelFoliage").transform;
                SpawnPixelFoliageBatch(villageFoliage, "VillageTree", PixelFoliageKind.VillageBroadleafTree, landscape.TreeAnchors, 100, 1.05f, 1.26f);
                SpawnPixelFoliageBatch(villageFoliage, "VillageFlower", PixelFoliageKind.WildflowerCluster, landscape.FlowerAnchors, 200, 0.86f, 1.14f);
                SpawnPixelFoliageBatch(villageFoliage, "VillageMushroom", PixelFoliageKind.ToadstoolCluster, landscape.MushroomAnchors, 300, 0.85f, 1.12f);
                SpawnPixelFoliageAnchors(villageFoliage, "VillageProp", landscape.PropAnchors);

                var villageLights = CreateOrResetRoot(villageScene, "ZoneLights").transform;
                for (int i = 0; i < landscape.LanternLightPositions.Count; i++)
                {
                    SpawnPointLight(villageLights, $"VillageLantern_{i}", landscape.LanternLightPositions[i], "#FFBE66", 7.2f, 2.1f);
                }
            });
        }

        static void BakeWhisperingForestZoneScene()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<CoastalRecipe>("Assets/Aetherlands/Recipes/CoastalCrossing.asset");
            var fishingConfig = AssetDatabase.LoadAssetAtPath<FishingConfig>(FishingCatalogBaker.ConfigAssetPath) ?? FishingCatalogBaker.Bake();
            var sessionConfig = AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(NetworkPrefabBaker.SessionConfigPath);
            var travelerNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.TravelerPrefabPath);
            var worldRecordNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.WorldRecordPrefabPath);
            if (!sessionConfig || !travelerNetPrefab || !worldRecordNetPrefab)
            {
                NetworkPrefabBaker.BakeAll();
                sessionConfig = AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(NetworkPrefabBaker.SessionConfigPath);
                travelerNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.TravelerPrefabPath);
                worldRecordNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.WorldRecordPrefabPath);
            }
            var itemCatalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(EconomyCatalogBaker.CatalogAssetPath) ?? EconomyCatalogBaker.Bake();
            var vitalsConfig = AssetDatabase.LoadAssetAtPath<VitalsConfig>(VitalsConfigBaker.ConfigAssetPath) ?? VitalsConfigBaker.Bake();

            var sprites = new Sprite[12];
            for (int i = 0; i < 12; i++)
            {
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(CoastalBenchmarkBaker.Root + "/Traveler" + i + ".png");
            }
            var shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CoastalBenchmarkBaker.Root + "/FootShadow.png");

            var landscape = new WhisperingForestLandscape(9531);
            var meshes = new Dictionary<string, Mesh>();
            var materials = new Dictionary<string, Material>();
            foreach (string kind in SurfaceKinds)
            {
                materials[kind] = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/" + kind + ".mat");
                meshes[kind] = SaveForestMesh(kind, landscape.surfaces[kind]);
            }

            var waterMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CoastalBenchmarkBaker.Root + "/Water.asset");
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/Water.mat");
            var plainMat = materials["Plain"];

            // Shared deterministic procedural meshes for resource node depleted states
            // (intact states render as crisp 2.5D HD-2D PixelFoliageProp sprites instead of blocky polyhedrons)
            Mesh oakDepletedMesh = BuildOakNodeDepletedMesh();
            Mesh herbDepletedMesh = BuildHerbNodeDepletedMesh();
            Mesh crystalDepletedMesh = BuildCrystalNodeDepletedMesh();

            RunInTempScene(ForestScenePath, () =>
            {
                // Static forest surfaces (<= 7 draw calls) + water
                foreach (string kind in SurfaceKinds)
                {
                    var obj = new GameObject("Forest_" + kind);
                    obj.AddComponent<MeshFilter>().sharedMesh = meshes[kind];
                    obj.AddComponent<MeshRenderer>().sharedMaterial = materials[kind];
                }

                var waterObj = new GameObject("Water");
                waterObj.AddComponent<MeshFilter>().sharedMesh = waterMesh;
                var wRend = waterObj.AddComponent<MeshRenderer>();
                wRend.sharedMaterial = waterMat;
                wRend.shadowCastingMode = ShadowCastingMode.Off;

                // Install standard Coastal gameplay rig (Camera, Light, Solo Traveler, Fishing, Multiplayer, HUD)
                CoastalSceneRig.Install(recipe, sprites, shadowSprite, fishingConfig, sessionConfig, travelerNetPrefab, worldRecordNetPrefab, itemCatalog, vitalsConfig);

                // Replace CoastalCrossing colliders with WhisperingForest colliders
                var forestScene = SceneManager.GetActiveScene();
                var oldWalkable = FindRootInScene(forestScene, "Walkable coast");
                if (oldWalkable != null) UnityEngine.Object.DestroyImmediate(oldWalkable);
                var oldBounds = FindRootInScene(forestScene, "Collision");
                if (oldBounds != null) UnityEngine.Object.DestroyImmediate(oldBounds);
                BuildForestColliders();

                // Position solo traveler at South arrival spawn
                var solo = FindRootInScene(forestScene, "Coastal traveler") ?? FindRootInScene(forestScene, "Traveler");
                if (solo != null) solo.transform.position = new Vector3(0f, 0f, -12.6f);

                // Configure camera bounds for 12_WhisperingForest
                var cam = FindComponentInScene<CoastalCamera>(forestScene);
                if (cam != null)
                {
                    cam.useBounds = true;
                    cam.boundsX = new Vector2(-15f, 15f);
                    cam.boundsZ = new Vector2(-13f, 13f);
                    if (cam.target != null)
                    {
                        Vector3 p = cam.target.position;
                        p.x = Mathf.Clamp(p.x, cam.boundsX.x, cam.boundsX.y);
                        p.z = Mathf.Clamp(p.z, cam.boundsZ.x, cam.boundsZ.y);
                        cam.transform.position = p + cam.offset;
                    }
                    EditorUtility.SetDirty(cam);
                }

                // Zone Bootstrapper & Spawn Points
                var boot = new GameObject("ZoneBootstrapper");
                boot.AddComponent<ZoneSceneBootstrapper>().zoneId = "whispering_forest";

                CreateSpawnPoint("Spawn_FromVillage", new Vector3(0f, 0f, -12.6f), "from_village", 1);
                CreateSpawnPoint("Spawn_Default", new Vector3(0f, 0f, -12.6f), "default", 1);
                CreateSpawnPoint("Spawn_FromBossArena", new Vector3(0f, 0f, 12.6f), ZoneRegistry.SunkenReefReturnPortalId, 0);
                CreateSpawnPoint("Spawn_FromBoss", new Vector3(0f, 0f, 12.6f), "from_boss", 0);

                // South Portal back to 11_CoastalVillage
                var southPortalObj = new GameObject("portal_to_village");
                southPortalObj.transform.position = new Vector3(0f, 0f, -14.5f);
                var sp = southPortalObj.AddComponent<ZonePortalTrigger>();
                sp.targetZoneId = "coastal_village";
                sp.targetPortalId = "from_forest";
                sp.promptText = "[E] Return to Coastal Village";
                sp.interactionRadius = 2.6f;

                // North Boss Gate (Unlocked for M6 Sunken Reef Boss Arena)
                var bossGateObj = new GameObject("Portal_BossGateM6");
                bossGateObj.transform.position = new Vector3(0f, 0f, 14.4f);
                var bg = bossGateObj.AddComponent<ZonePortalTrigger>();
                bg.targetZoneId = AppSceneNames.SunkenReefArenaId;
                bg.targetPortalId = ZoneRegistry.SunkenReefArrivalPortalId;
                bg.isLocked = false;
                bg.promptText = "[E] Enter Sunken Reef Boss Arena";
                bg.lockedToastMessage = string.Empty;
                bg.interactionRadius = 2.6f;

                // 9 deterministic ForestResourceNode GameObjects (slotIndex 0..8: 3 Oak, 3 Herb, 3 Crystal)
                var nodesRoot = new GameObject("ForestResourceNodes").transform;
                CreateForestResourceNode(nodesRoot, "Node_Oak_0", "whispering_forest:oak_0", 0, "Ancient Oak", new Vector3(-5.6f, 0f, -8.2f), PixelFoliageKind.ForestAncientTree, 0, 0.94f, oakDepletedMesh, plainMat);
                CreateForestResourceNode(nodesRoot, "Node_Oak_1", "whispering_forest:oak_1", 1, "Ancient Oak", new Vector3(-12.6f, 0f, -2.4f), PixelFoliageKind.ForestAncientTree, 1, 0.96f, oakDepletedMesh, plainMat);
                CreateForestResourceNode(nodesRoot, "Node_Oak_2", "whispering_forest:oak_2", 2, "Ancient Oak", new Vector3(-5.2f, 0f, 11.4f), PixelFoliageKind.ForestAncientTree, 2, 0.92f, oakDepletedMesh, plainMat);

                CreateForestResourceNode(nodesRoot, "Node_Herb_0", "whispering_forest:herb_0", 3, "Forest Herb", new Vector3(-3.6f, 0f, -4.4f), PixelFoliageKind.GardenBush, 0, 0.86f, herbDepletedMesh, plainMat);
                CreateForestResourceNode(nodesRoot, "Node_Herb_1", "whispering_forest:herb_1", 4, "Forest Herb", new Vector3(4.2f, 0f, 6.8f), PixelFoliageKind.GardenBush, 1, 0.88f, herbDepletedMesh, plainMat);
                CreateForestResourceNode(nodesRoot, "Node_Herb_2", "whispering_forest:herb_2", 5, "Forest Herb", new Vector3(-6.8f, 0f, 7.6f), PixelFoliageKind.GardenBush, 2, 0.84f, herbDepletedMesh, plainMat);

                CreateForestResourceNode(nodesRoot, "Node_Crystal_0", "whispering_forest:crystal_0", 6, "Blue Crystal", new Vector3(6.2f, 0f, -7.8f), PixelFoliageKind.GlowingCrystalSpire, 0, 0.94f, crystalDepletedMesh, plainMat);
                CreateForestResourceNode(nodesRoot, "Node_Crystal_1", "whispering_forest:crystal_1", 7, "Blue Crystal", new Vector3(12.2f, 0f, -4.6f), PixelFoliageKind.GlowingCrystalSpire, 1, 0.98f, crystalDepletedMesh, plainMat);
                CreateForestResourceNode(nodesRoot, "Node_Crystal_2", "whispering_forest:crystal_2", 8, "Blue Crystal", new Vector3(11.8f, 0f, 5.4f), PixelFoliageKind.GlowingCrystalSpire, 2, 0.95f, crystalDepletedMesh, plainMat);

                var combatCatalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CombatCatalogBaker.CatalogAssetPath) ?? CombatCatalogBaker.Bake();
                InstallCombatRig(forestScene, combatCatalog);
                InstallAudioAndEightPeerRig(forestScene);

                // Forest monsters & North Clearing Co-op Boss (2 ShoreCrab, 2 SporeCreature, 1 ArmoredGuardian, 1 ReefWardenBoss)
                var enemiesRoot = new GameObject("ForestEnemies").transform;
                CreateCombatEnemy(enemiesRoot, "Enemy_ShoreCrab_West", EnemyArchetype.ShoreCrab, new Vector3(-3.5f, 0f, -4.5f), combatCatalog, 0);
                CreateCombatEnemy(enemiesRoot, "Enemy_ShoreCrab_East", EnemyArchetype.ShoreCrab, new Vector3(4.2f, 0f, -5.0f), combatCatalog, 1);
                CreateCombatEnemy(enemiesRoot, "Enemy_SporeCreature_WestGrove", EnemyArchetype.SporeCreature, new Vector3(-9.5f, 0f, 0.6f), combatCatalog, 2);
                CreateCombatEnemy(enemiesRoot, "Enemy_SporeCreature_NorthWest", EnemyArchetype.SporeCreature, new Vector3(-7.0f, 0f, 8.5f), combatCatalog, 3);
                CreateCombatEnemy(enemiesRoot, "Enemy_ArmoredGuardian_Ruins", EnemyArchetype.ArmoredGuardian, new Vector3(7.5f, 0f, 2.0f), combatCatalog, 4);
                CreateCombatEnemy(enemiesRoot, "Boss_ReefWarden", EnemyArchetype.ReefWardenBoss, new Vector3(0.0f, 0f, 10.8f), combatCatalog, 5);

                // HD-2D Atmosphere, Directional Light, Pixel Foliage & Warm/Cyan Point Lights
                InstallZoneAtmosphere(forestScene, ZoneAtmospherePreset.WhisperingForest);
                TuneSceneDirectionalLight(forestScene, "#E4F5D8", 1.12f, Quaternion.Euler(44f, -28f, 0f));

                var forestFoliage = CreateOrResetRoot(forestScene, "PixelFoliage").transform;
                SpawnPixelFoliageBatch(forestFoliage, "ForestTree", PixelFoliageKind.ForestAncientTree, landscape.ForestTreeAnchors, 400, 1.04f, 1.28f);
                SpawnPixelFoliageBatch(forestFoliage, "ForestFern", PixelFoliageKind.ForestFern, landscape.FernAnchors, 500, 0.90f, 1.18f);
                SpawnPixelFoliageBatch(forestFoliage, "ForestMushroom", PixelFoliageKind.ToadstoolCluster, landscape.MushroomAnchors, 600, 0.85f, 1.14f);
                SpawnPixelFoliageBatch(forestFoliage, "ForestCrystal", PixelFoliageKind.GlowingCrystalSpire, landscape.CrystalAnchors, 700, 0.95f, 1.16f);
                SpawnPixelFoliageAnchors(forestFoliage, "ForestProp", landscape.PropAnchors);

                var forestLights = CreateOrResetRoot(forestScene, "ZoneLights").transform;
                for (int i = 0; i < landscape.LanternLightPositions.Count; i++)
                {
                    SpawnPointLight(forestLights, $"ForestLantern_{i}", landscape.LanternLightPositions[i], "#FFBE66", 7.2f, 2.15f);
                }
                SpawnPointLight(forestLights, "CrystalLight_RuinsMonument", new Vector3(9.2f, 1.95f, 2.2f), "#45F0FF", 7.8f, 2.25f);
                SpawnPointLight(forestLights, "CrystalLight_NorthBossGate", new Vector3(0f, 4.15f, 14.8f), "#45F0FF", 7.5f, 2.2f);
                SpawnPointLight(forestLights, "CrystalLight_MineWest", new Vector3(7.75f, 1.15f, -7.10f), "#45F0FF", 6.8f, 2.0f);
                SpawnPointLight(forestLights, "CrystalLight_MineEast", new Vector3(11.35f, 1.15f, -7.05f), "#45F0FF", 6.8f, 2.0f);
            });
        }

        static void BakeSunkenReefArenaScene()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<CoastalRecipe>("Assets/Aetherlands/Recipes/CoastalCrossing.asset");
            var fishingConfig = AssetDatabase.LoadAssetAtPath<FishingConfig>(FishingCatalogBaker.ConfigAssetPath) ?? FishingCatalogBaker.Bake();
            var sessionConfig = AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(NetworkPrefabBaker.SessionConfigPath);
            var travelerNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.TravelerPrefabPath);
            var worldRecordNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.WorldRecordPrefabPath);
            if (!sessionConfig || !travelerNetPrefab || !worldRecordNetPrefab)
            {
                NetworkPrefabBaker.BakeAll();
                sessionConfig = AssetDatabase.LoadAssetAtPath<CoastalSessionConfig>(NetworkPrefabBaker.SessionConfigPath);
                travelerNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.TravelerPrefabPath);
                worldRecordNetPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(NetworkPrefabBaker.WorldRecordPrefabPath);
            }
            var itemCatalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(EconomyCatalogBaker.CatalogAssetPath) ?? EconomyCatalogBaker.Bake();
            var vitalsConfig = AssetDatabase.LoadAssetAtPath<VitalsConfig>(VitalsConfigBaker.ConfigAssetPath) ?? VitalsConfigBaker.Bake();

            var sprites = new Sprite[12];
            for (int i = 0; i < 12; i++)
            {
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(CoastalBenchmarkBaker.Root + "/Traveler" + i + ".png");
            }
            var shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CoastalBenchmarkBaker.Root + "/FootShadow.png");

            var landscape = new SunkenReefArenaLandscape(SunkenReefArenaLandscape.DefaultSeed);
            var meshes = new Dictionary<string, Mesh>();
            var materials = new Dictionary<string, Material>();
            foreach (string kind in SurfaceKinds)
            {
                materials[kind] = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/" + kind + ".mat");
                meshes[kind] = SaveSunkenReefMesh(kind, landscape.surfaces[kind]);
            }

            var waterMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CoastalBenchmarkBaker.Root + "/Water.asset");
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/Water.mat");

            RunInTempScene(SunkenReefScenePath, () =>
            {
                // Static arena surfaces (<= 7 draw calls) + water
                foreach (string kind in SurfaceKinds)
                {
                    var obj = new GameObject("SunkenReef_" + kind);
                    obj.AddComponent<MeshFilter>().sharedMesh = meshes[kind];
                    obj.AddComponent<MeshRenderer>().sharedMaterial = materials[kind];
                }

                var waterObj = new GameObject("Water");
                waterObj.AddComponent<MeshFilter>().sharedMesh = waterMesh;
                var wRend = waterObj.AddComponent<MeshRenderer>();
                wRend.sharedMaterial = waterMat;
                wRend.shadowCastingMode = ShadowCastingMode.Off;

                // Install standard Coastal gameplay rig (Camera, Light, Solo Traveler, Fishing, Multiplayer, HUD)
                CoastalSceneRig.Install(recipe, sprites, shadowSprite, fishingConfig, sessionConfig, travelerNetPrefab, worldRecordNetPrefab, itemCatalog, vitalsConfig);

                // Replace CoastalCrossing colliders with SunkenReefArena colliders
                var arenaScene = SceneManager.GetActiveScene();
                var oldWalkable = FindRootInScene(arenaScene, "Walkable coast");
                if (oldWalkable != null) UnityEngine.Object.DestroyImmediate(oldWalkable);
                var oldBounds = FindRootInScene(arenaScene, "Collision");
                if (oldBounds != null) UnityEngine.Object.DestroyImmediate(oldBounds);
                SunkenReefArenaLandscape.BuildCollidersInActiveScene(landscape);

                // Position solo traveler at South entrance arrival spawn
                var solo = FindRootInScene(arenaScene, "Coastal traveler") ?? FindRootInScene(arenaScene, "Traveler");
                if (solo != null) solo.transform.position = SunkenReefArenaLandscape.ArrivalSpawnPosition;

                // Configure camera bounds for 13_SunkenReefArena
                var cam = FindComponentInScene<CoastalCamera>(arenaScene);
                if (cam != null)
                {
                    cam.useBounds = true;
                    cam.boundsX = SunkenReefArenaLandscape.CameraBoundsX;
                    cam.boundsZ = SunkenReefArenaLandscape.CameraBoundsZ;
                    if (cam.target != null)
                    {
                        Vector3 p = cam.target.position;
                        p.x = Mathf.Clamp(p.x, cam.boundsX.x, cam.boundsX.y);
                        p.z = Mathf.Clamp(p.z, cam.boundsZ.x, cam.boundsZ.y);
                        cam.transform.position = p + cam.offset;
                    }
                    EditorUtility.SetDirty(cam);
                }

                // Zone Bootstrapper & Spawn Points
                var boot = new GameObject("ZoneBootstrapper");
                boot.AddComponent<ZoneSceneBootstrapper>().zoneId = AppSceneNames.SunkenReefArenaId;

                CreateSpawnPoint("Spawn_FromForest", SunkenReefArenaLandscape.ArrivalSpawnPosition, ZoneRegistry.SunkenReefArrivalPortalId, 1);
                CreateSpawnPoint("Spawn_Default", SunkenReefArenaLandscape.ArrivalSpawnPosition, "default", 1);

                // South Portal back to 12_WhisperingForest
                var backPortalObj = new GameObject("Portal_BackToForest");
                backPortalObj.transform.position = SunkenReefArenaLandscape.ReturnPortalPosition;
                var bp = backPortalObj.AddComponent<ZonePortalTrigger>();
                bp.targetZoneId = ZoneRegistry.SunkenReefReturnZoneId;
                bp.targetPortalId = ZoneRegistry.SunkenReefReturnPortalId;
                bp.isLocked = false;
                bp.promptText = "[E] Return to Whispering Forest";
                bp.interactionRadius = 2.6f;

                var combatCatalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CombatCatalogBaker.CatalogAssetPath) ?? CombatCatalogBaker.Bake();
                InstallCombatRig(arenaScene, combatCatalog);
                InstallAudioAndEightPeerRig(arenaScene);

                // Boss Encounter: ReefWardenBoss (slot 0) + 2 adds (slots 1..2)
                var enemiesRoot = new GameObject("BossArenaEnemies").transform;
                CreateCombatEnemy(enemiesRoot, "Boss_ReefWarden", EnemyArchetype.ReefWardenBoss, SunkenReefArenaLandscape.BossSpawnPosition, combatCatalog, 0);
                CreateCombatEnemy(enemiesRoot, "Add_ShoreCrab_West", EnemyArchetype.ShoreCrab, SunkenReefArenaLandscape.AddSpawnPositions[0], combatCatalog, 1);
                CreateCombatEnemy(enemiesRoot, "Add_ArmoredGuardian_East", EnemyArchetype.ArmoredGuardian, SunkenReefArenaLandscape.AddSpawnPositions[1], combatCatalog, 2);

                // HD-2D Atmosphere, Coastal Twilight Light, Corals/Crystals & Warm/Cyan Point Lights
                InstallZoneAtmosphere(arenaScene, ZoneAtmospherePreset.SunkenReefArena);
                TuneSceneDirectionalLight(arenaScene, "#B8D8F0", 0.95f, Quaternion.Euler(42f, -24f, 0f));

                var arenaFoliage = CreateOrResetRoot(arenaScene, "PixelFoliage").transform;
                for (int i = 0; i < landscape.CoralAnchors.Count; i++)
                {
                    PixelFoliageKind coralKind = i % 2 == 0 ? PixelFoliageKind.ReefCoralPink : PixelFoliageKind.ReefCoralCyan;
                    float scale = DeterministicScale(800 + i, 0.95f, 1.24f);
                    SpawnPixelFoliageProp(arenaFoliage, $"ReefCoral_{i}", coralKind, landscape.CoralAnchors[i], 800 + i, scale);
                }
                SpawnPixelFoliageBatch(arenaFoliage, "ReefCrystal", PixelFoliageKind.GlowingCrystalSpire, landscape.CrystalAnchors, 900, 0.96f, 1.20f);

                var arenaLights = CreateOrResetRoot(arenaScene, "ZoneLights").transform;
                for (int i = 0; i < landscape.LanternLightPositions.Count; i++)
                {
                    SpawnPointLight(arenaLights, $"ArenaLantern_{i}", landscape.LanternLightPositions[i], "#FFBE66", 7.0f, 2.05f);
                }
                SpawnPointLight(arenaLights, "AetherLight_NorthMonolith", new Vector3(0f, 2.55f, 11.45f), "#45F0FF", 8.0f, 2.4f);
                SpawnPointLight(arenaLights, "AetherLight_SouthArch", new Vector3(0f, 4.15f, -11.5f), "#45F0FF", 7.5f, 2.2f);
                for (int i = 1; i < landscape.CrystalAnchors.Count && i < 8; i += 2)
                {
                    Vector3 pos = landscape.CrystalAnchors[i] + Vector3.up * 1.45f;
                    SpawnPointLight(arenaLights, $"AetherLight_Pillar_{i}", pos, "#45F0FF", 7.2f, 2.15f);
                }
            });
        }

        static void InstallZoneAtmosphere(Scene scene, ZoneAtmospherePreset preset)
        {
            var existing = FindComponentInScene<ZoneAtmosphereRig>(scene);
            if (existing != null)
            {
                existing.preset = preset;
                existing.enablePostProcessing = true;
                existing.enableAmbientParticles = true;
                existing.enableSunbeams = true;
                EditorUtility.SetDirty(existing);
                return;
            }

            var obj = new GameObject("ZoneAtmosphere");
            obj.SetActive(false);
            var rig = obj.AddComponent<ZoneAtmosphereRig>();
            rig.preset = preset;
            rig.enablePostProcessing = true;
            rig.enableAmbientParticles = true;
            rig.enableSunbeams = true;
            obj.SetActive(true);
            EditorUtility.SetDirty(rig);
        }

        static void TuneSceneDirectionalLight(Scene scene, string hexColor, float intensity, Quaternion rotation)
        {
            ColorUtility.TryParseHtmlString(hexColor, out var color);
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var lights = roots[i].GetComponentsInChildren<Light>(true);
                for (int j = 0; j < lights.Length; j++)
                {
                    if (lights[j].type == LightType.Directional)
                    {
                        lights[j].color = color;
                        lights[j].intensity = intensity;
                        lights[j].transform.rotation = rotation;
                        EditorUtility.SetDirty(lights[j]);
                        return;
                    }
                }
            }
        }

        static GameObject CreateOrResetRoot(Scene scene, string name)
        {
            var existing = FindRootInScene(scene, name);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }
            return new GameObject(name);
        }

        static void SpawnPixelFoliageBatch(
            Transform parent,
            string prefix,
            PixelFoliageKind kind,
            IReadOnlyList<Vector3> positions,
            int seedBase,
            float minScale,
            float maxScale)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                int seed = seedBase + i;
                float scale = DeterministicScale(seed, minScale, maxScale);
                SpawnPixelFoliageProp(parent, $"{prefix}_{i}", kind, positions[i], seed, scale);
            }
        }

        static void SpawnPixelFoliageAnchors(
            Transform parent,
            string prefix,
            IReadOnlyList<PixelFoliageAnchor> anchors)
        {
            if (anchors == null)
            {
                return;
            }

            for (int i = 0; i < anchors.Count; i++)
            {
                PixelFoliageAnchor anchor = anchors[i];
                SpawnPixelFoliageProp(
                    parent,
                    $"{prefix}_{anchor.Kind}_{i}",
                    anchor.Kind,
                    anchor.Position,
                    anchor.Variant,
                    anchor.Scale);
            }
        }

        static void SpawnPixelFoliageProp(
            Transform parent,
            string name,
            PixelFoliageKind kind,
            Vector3 position,
            int variantSeed,
            float worldScale)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var prop = go.AddComponent<PixelFoliageProp>();
            prop.kind = kind;
            prop.variantSeed = variantSeed;
            prop.worldScale = worldScale;
            prop.enableWindSway = true;
            go.SetActive(true);
            EditorUtility.SetDirty(prop);
        }

        static void SpawnPointLight(Transform parent, string name, Vector3 position, string hexColor, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            ColorUtility.TryParseHtmlString(hexColor, out var color);
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            EditorUtility.SetDirty(light);
        }

        static float DeterministicScale(int seed, float minScale, float maxScale)
        {
            unchecked
            {
                uint h = (uint)(seed * 747796405 + 2891336453);
                h = ((h >> ((int)((h >> 28) + 4))) ^ h) * 277803737u;
                h = (h >> 22) ^ h;
                float t = (h & 0xFFFFu) / 65535f;
                return Mathf.Lerp(minScale, maxScale, t);
            }
        }

        static void InstallAudioAndEightPeerRig(Scene scene)
        {
            if (FindComponentInScene<CoastalAudioManager>(scene) == null)
            {
                var audioObj = new GameObject("CoastalAudioManager");
                audioObj.AddComponent<CoastalAudioManager>();
            }
        }

        static void InstallCombatRig(Scene scene, CombatCatalog combatCatalog)
        {
            var solo = FindRootInScene(scene, "Coastal traveler") ?? FindRootInScene(scene, "Traveler");
            if (solo != null)
            {
                var combat = solo.GetComponent<PlayerCombatController>();
                if (combat == null)
                {
                    combat = solo.AddComponent<PlayerCombatController>();
                }

                var so = new SerializedObject(combat);
                var catalogProp = so.FindProperty("catalog");
                if (catalogProp != null)
                {
                    catalogProp.objectReferenceValue = combatCatalog;
                }
                var viewProp = so.FindProperty("travelerView");
                if (viewProp != null)
                {
                    viewProp.objectReferenceValue = solo.GetComponent<TravelerView>();
                }
                var motorProp = so.FindProperty("travelerMotor");
                if (motorProp != null)
                {
                    motorProp.objectReferenceValue = solo.GetComponent<TravelerMotor>();
                }
                var ccProp = so.FindProperty("characterController");
                if (ccProp != null)
                {
                    ccProp.objectReferenceValue = solo.GetComponent<CharacterController>();
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(combat);
            }

            var vfxRoot = FindRootInScene(scene, "CombatVfxRoot");
            if (vfxRoot == null)
            {
                vfxRoot = new GameObject("CombatVfxRoot");
            }
            if (vfxRoot.GetComponent<CombatVfxPool>() == null)
            {
                vfxRoot.AddComponent<CombatVfxPool>();
            }
            if (vfxRoot.GetComponent<FloatingTextPool>() == null)
            {
                vfxRoot.AddComponent<FloatingTextPool>();
            }
        }

        static void CreateCombatEnemy(
            Transform parent,
            string goName,
            EnemyArchetype archetype,
            Vector3 position,
            CombatCatalog combatCatalog,
            int networkSlotIndex = -1)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var enemy = go.AddComponent<CombatEnemyController>();
            enemy.Configure(archetype, combatCatalog);
            if (networkSlotIndex >= 0)
            {
                enemy.NetworkSlotIndex = networkSlotIndex;
            }
            EditorUtility.SetDirty(enemy);
        }

        static void CreateForestResourceNode(
            Transform parent,
            string goName,
            string worldKey,
            int slotIndex,
            string label,
            Vector3 position,
            PixelFoliageKind intactFoliageKind,
            int intactVariantSeed,
            float intactScale,
            Mesh depletedMesh,
            Material depletedMaterial)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var intact = new GameObject("IntactVisual");
            intact.SetActive(false);
            intact.transform.SetParent(go.transform, false);
            var foliageProp = intact.AddComponent<PixelFoliageProp>();
            foliageProp.kind = intactFoliageKind;
            foliageProp.variantSeed = intactVariantSeed;
            foliageProp.worldScale = intactScale;
            foliageProp.enableWindSway = true;
            intact.SetActive(true);
            EditorUtility.SetDirty(foliageProp);

            var depleted = new GameObject("DepletedVisual");
            depleted.transform.SetParent(go.transform, false);
            depleted.AddComponent<MeshFilter>().sharedMesh = depletedMesh;
            depleted.AddComponent<MeshRenderer>().sharedMaterial = depletedMaterial;
            depleted.SetActive(false);

            var node = go.AddComponent<ForestResourceNode>();
            node.worldKey = worldKey;
            node.slotIndex = slotIndex;
            node.nodeLabel = label;
            node.maxCharges = 2;
            node.interactionRadius = 2.2f;
            node.intactVisual = intact;
            node.depletedVisual = depleted;
            EditorUtility.SetDirty(node);
        }

        static Mesh BuildOakNodeDepletedMesh()
        {
            var mesh = new CoastalMesh();
            ColorUtility.TryParseHtmlString("#784d33", out var bark);
            ColorUtility.TryParseHtmlString("#d9b98b", out var cutTop);
            mesh.Tube(Vector3.zero, new Vector3(0f, 0.34f, 0f), 0.30f, 0.26f, 7, bark);
            mesh.Tube(new Vector3(0f, 0.34f, 0f), new Vector3(0f, 0.37f, 0f), 0.23f, 0.23f, 7, cutTop);
            return SaveForestMesh("Node_Oak_Depleted", mesh);
        }

        static Mesh BuildHerbNodeDepletedMesh()
        {
            var mesh = new CoastalMesh();
            ColorUtility.TryParseHtmlString("#557848", out var stem);
            mesh.Tube(Vector3.zero, new Vector3(0f, 0.08f, 0f), 0.22f, 0.16f, 6, stem);
            return SaveForestMesh("Node_Herb_Depleted", mesh);
        }

        static Mesh BuildCrystalNodeDepletedMesh()
        {
            var mesh = new CoastalMesh();
            ColorUtility.TryParseHtmlString("#5e6b78", out var rockBase);
            ColorUtility.TryParseHtmlString("#3b6d8c", out var shard);
            mesh.Tube(Vector3.zero, new Vector3(0f, 0.18f, 0f), 0.28f, 0.20f, 6, rockBase);
            mesh.Tube(new Vector3(-0.10f, 0.12f, 0.05f), new Vector3(-0.16f, 0.28f, 0.08f), 0.08f, 0.02f, 5, shard);
            return SaveForestMesh("Node_Crystal_Depleted", mesh);
        }

        static void BuildForestColliders()
        {
            var root = new GameObject("Collision");

            // Stepped elliptical highland floor colliders (rx=17.5, rz=16.0)
            const float floorRx = 17.5f;
            const float floorRz = 16.0f;
            for (int iz = -5; iz <= 5; iz++)
            {
                float zCenter = iz * 3.0f;
                float zInner = iz == 0 ? 0f : (Mathf.Abs(zCenter) - 1.5f);
                float t = Mathf.Clamp01(zInner / floorRz);
                float halfX = floorRx * Mathf.Sqrt(Mathf.Max(0.06f, 1f - t * t));
                AddBox(root.transform, $"Ground_Forest_{iz + 5}", new Vector3(0f, -0.5f, zCenter), new Vector3(halfX * 2f, 1f, 3.05f));
            }

            // Island rim perimeter wall segments
            int segs = 32;
            float rx = 17.2f, rz = 15.7f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * 2f * Mathf.PI / segs;
                float a1 = (i + 1) * 2f * Mathf.PI / segs;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * rx, 0f, Mathf.Sin(a0) * rz);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * rx, 0f, Mathf.Sin(a1) * rz);
                Vector3 center = (p0 + p1) * 0.5f;

                var seg = new GameObject($"ForestRim_{i}");
                seg.transform.SetParent(root.transform, false);
                seg.transform.position = center + Vector3.up * 1f;
                seg.transform.rotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                var bc = seg.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.7f, 2f, Vector3.Distance(p0, p1) + 0.4f);
            }

            // Landmark solid colliders (leaving Footbridge x=-1.45..+1.45 and all trails/nodes unobstructed)
            AddBox(root.transform, "WaterfallRidge", new Vector3(-2.2f, 1.3f, 9.2f), new Vector3(5.4f, 2.6f, 2.6f));
            AddBox(root.transform, "PondWestBank", new Vector3(-3.2f, 0.9f, 5.0f), new Vector3(2.9f, 1.8f, 5.4f));
            AddBox(root.transform, "PondEastBank", new Vector3(2.0f, 0.9f, 5.0f), new Vector3(1.0f, 1.8f, 5.2f));
            AddBox(root.transform, "WaterwheelMill", new Vector3(-9.8f, 1.2f, 3.6f), new Vector3(5.6f, 2.4f, 4.0f));
            AddBox(root.transform, "RuinsMonument", new Vector3(9.2f, 1.0f, 2.2f), new Vector3(1.6f, 2.0f, 1.6f));
            AddBox(root.transform, "CrystalMineCliff", new Vector3(10.0f, 1.5f, -9.0f), new Vector3(5.0f, 3.0f, 3.4f));
            AddBox(root.transform, "CampTent", new Vector3(-10.8f, 0.9f, 10.8f), new Vector3(2.6f, 1.8f, 2.2f));
            AddBox(root.transform, "Campfire", new Vector3(-8.4f, 0.4f, 9.6f), new Vector3(1.1f, 0.8f, 1.1f));
        }

        static void BuildVillageColliders()
        {
            var root = new GameObject("Collision");

            // Stepped elliptical island floor colliders (rx=14.5, rz=13.6) + exact East Fishing Pier floor
            // so CharacterController walks seamlessly everywhere on land/pier while surrounding water
            // around the East Pier (x=13.6..20.4, z=-1.5..+1.5) stays collider-free for CoastalWaterSpotDetector.
            const float floorRx = 14.5f;
            const float floorRz = 13.6f;
            for (int iz = -4; iz <= 4; iz++)
            {
                float zCenter = iz * 3.0f;
                float zInner = iz == 0 ? 0f : (Mathf.Abs(zCenter) - 1.5f);
                float t = Mathf.Clamp01(zInner / floorRz);
                float halfX = floorRx * Mathf.Sqrt(Mathf.Max(0.05f, 1f - t * t));
                AddBox(root.transform, $"Ground_Island_{iz + 4}", new Vector3(0f, -0.5f, zCenter), new Vector3(halfX * 2f, 1f, 3.05f));
            }
            AddBox(root.transform, "Ground_EastPier", new Vector3(16.95f, -0.5f, 0f), new Vector3(7.1f, 1f, 3.1f));

            // Island rim perimeter wall segments (with openings at South Portal and East Pier)
            int segs = 28;
            float rx = 14.4f, rz = 13.4f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * 2f * Mathf.PI / segs;
                float a1 = (i + 1) * 2f * Mathf.PI / segs;
                float mid = (a0 + a1) * 0.5f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * rx, 0f, Mathf.Sin(a0) * rz);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * rx, 0f, Mathf.Sin(a1) * rz);
                Vector3 center = (p0 + p1) * 0.5f;

                // Leave opening for East Fishing Pier (x > 12, |z| < 1.8)
                if (center.x > 12f && Mathf.Abs(center.z) < 2.2f) continue;

                var seg = new GameObject($"Rim_{i}");
                seg.transform.SetParent(root.transform, false);
                seg.transform.position = center + Vector3.up * 1f;
                seg.transform.rotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                var bc = seg.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.7f, 2f, Vector3.Distance(p0, p1) + 0.4f);
            }

            // East Pier railings & tip stopper
            AddBox(root.transform, "PierRailNorth", new Vector3(17.2f, 1f, 1.7f), new Vector3(7.0f, 2f, 0.5f));
            AddBox(root.transform, "PierRailSouth", new Vector3(17.2f, 1f, -1.7f), new Vector3(7.0f, 2f, 0.5f));
            AddBox(root.transform, "PierEnd", new Vector3(20.6f, 1f, 0f), new Vector3(0.5f, 2f, 3.6f));

            // Landmark solid colliders
            AddBox(root.transform, "StoneWell", new Vector3(0f, 1f, 0f), new Vector3(2.2f, 2f, 2.2f));
            AddBox(root.transform, "MarketStall", new Vector3(-9.2f, 1f, 1.8f), new Vector3(4.2f, 2f, 2.2f));
            AddBox(root.transform, "HarborInn", new Vector3(-7.2f, 1.2f, 8.2f), new Vector3(5.4f, 2.4f, 4.0f));
            AddBox(root.transform, "FishermanHouse", new Vector3(7.4f, 1.2f, 7.6f), new Vector3(5.0f, 2.4f, 3.8f));
            AddBox(root.transform, "Noticeboard", new Vector3(3.8f, 1f, 3.6f), new Vector3(1.5f, 2f, 0.5f));
        }

        static void AddBox(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        static void CreateSpawnPoint(string name, Vector3 pos, string portalId, int facing)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var sp = go.AddComponent<ZoneSpawnPoint>();
            sp.portalId = portalId;
            sp.facingDirection = facing;
        }

        static void InstallBackdropGeometry()
        {
            foreach (string kind in SurfaceKinds)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(CoastalBenchmarkBaker.Root + "/" + kind + ".asset");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/" + kind + ".mat");
                if (mesh != null && mat != null)
                {
                    var obj = new GameObject("Bg_" + kind);
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
            }

            var waterMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CoastalBenchmarkBaker.Root + "/Water.asset");
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>(CoastalBenchmarkBaker.Root + "/Water.mat");
            if (waterMesh != null && waterMat != null)
            {
                var wObj = new GameObject("Bg_Water");
                wObj.AddComponent<MeshFilter>().sharedMesh = waterMesh;
                var mr = wObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = waterMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Mesh SaveVillageMesh(string name, CoastalMesh source)
        {
            return SaveMeshAtPath(VillageMeshesDir + "/" + name + ".asset", name, source);
        }

        static Mesh SaveForestMesh(string name, CoastalMesh source)
        {
            return SaveMeshAtPath(ForestMeshesDir + "/" + name + ".asset", name, source);
        }

        static Mesh SaveSunkenReefMesh(string name, CoastalMesh source)
        {
            return SaveMeshAtPath(SunkenReefMeshesDir + "/" + name + ".asset", name, source);
        }

        static Mesh SaveMeshAtPath(string path, string name, CoastalMesh source)
        {
            var mesh = source.Build(name);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.UploadMeshData(false);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static void RunInTempScene(string scenePath, Action populate)
        {
            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                populate?.Invoke();
                if (active.path == scenePath) EditorSceneManager.CloseScene(active, true);
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                {
                    throw new IOException("Could not save scene: " + scenePath);
                }
            }
            finally
            {
                if (active.IsValid() && active.isLoaded)
                {
                    SceneManager.SetActiveScene(active);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static void UpdateEditorBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(BootstrapScenePath, true),
                new EditorBuildSettingsScene(AuthScenePath, true),
                new EditorBuildSettingsScene(CharacterScenePath, true),
                new EditorBuildSettingsScene(ServerLobbyScenePath, true),
                new EditorBuildSettingsScene(CrossingScenePath, true),
                new EditorBuildSettingsScene(VillageScenePath, true),
                new EditorBuildSettingsScene(ForestScenePath, true),
                new EditorBuildSettingsScene(SunkenReefScenePath, true),
                new EditorBuildSettingsScene(CoastalBenchmarkBaker.ScenePath, true)
            };
            EditorBuildSettings.scenes = list.ToArray();
        }

        static GameObject FindRootInScene(Scene scene, string name)
        {
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name) return roots[i];
            }
            return null;
        }

        static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var comp = roots[i].GetComponentInChildren<T>(true);
                if (comp != null) return comp;
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
