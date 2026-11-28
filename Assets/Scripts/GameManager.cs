using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MosslightFrontier
{
    public sealed class GameManager : MonoBehaviour
    {
        private static readonly Dictionary<int, Material> MaterialCache = new Dictionary<int, Material>();
        private static Mesh sharedConeMesh;
        private static Mesh[] sharedRockMeshes;
        private static Mesh sharedLeafMesh;
        private static Material sharedSpellTrailMaterial;
        private const int StreamedChunkRadius = 2;
        public bool IsPlaying { get; private set; }
        public CharacterData Character { get; private set; }
        public WorldData World { get; private set; }
        public PlayerAvatar Player { get; private set; }
        public BossActor CurrentBoss { get; private set; }
        public GameUI UI { get; private set; }
        public Camera MainCamera { get; private set; }
        public float PlayerHealth { get; private set; }
        public bool BuildMode { get; private set; }
        public bool DeveloperFlightActive => Player != null && Player.DeveloperFlight;
        public BuildKind BuildModeKind { get; private set; }
        public StationKind BuildStationKind { get; private set; }
        public bool BuildPreviewValid { get; private set; }
        public string BuildPreviewReason { get; private set; } = "Aim at open ground";
        public bool BuildSnapEnabled { get; private set; } = true;
        public float BuildRotation { get; private set; }
        public string Notice { get; private set; }
        public string CurrentSpell { get; private set; }
        public NpcActor CurrentVendor { get; private set; }
        public float MovementSpeed => 6.3f + (Character != null && Character.learnedSpells.Contains("Froststep") && FroststepActive ? 2.0f : 0f);
        private bool FroststepActive;
        private float froststepTimer;
        private float fireTimer;
        private float spellTimer;
        private float saveTimer;
        private float noticeTimer;
        private int noticeResourceIconA = -1;
        private int noticeResourceIconB = -1;
        private float hurtFlash;
        private float damageDirectionTimer;
        private float damageDirectionAngle;
        private float combatHitTimer;
        private float combatKillTimer;
        private int huntStreak;
        private float huntStreakTimer;
        private float combatTargetScanTimer;
        private EnemyActor combatTargetEnemy;
        private BossActor combatTargetBoss;
        private float interactionPromptTimer;
        private string interactionPrompt;
        private Transform worldRoot;
        private Transform projectileRoot;
        private Transform structureRoot;
        private Transform resourceRoot;
        private readonly Dictionary<Vector2Int, Transform> streamingChunks = new Dictionary<Vector2Int, Transform>();
        private Vector2Int streamedChunkCenter;
        private bool hasStreamedChunkCenter;
        private Vector3 altarRespawnPoint;
        private StationKind currentCraftingStation;
        private bool craftingAtStation;
        private GameObject buildGhost;
        private Renderer buildGhostRenderer;
        private GameObject portal;
        private Vector3 portalPosition = new Vector3(0, 0, 25f);
        private readonly List<NpcActor> villageResidents = new List<NpcActor>();
        private float residentCheckTimer;
        private readonly Dictionary<string, MapMarker> discoveredMarkers = new Dictionary<string, MapMarker>();
        private readonly HashSet<string> visitedLandmarkIds = new HashSet<string>();
        private readonly List<MapMarker> mapMarkerCache = new List<MapMarker>();
        private float mapMarkerCacheTime = -10f;
        private static Material skyMaterial;
        private static Texture2D groundTexture;
        private static readonly Dictionary<int, Material> GroundMaterialCache = new Dictionary<int, Material>();
        public string TrackedMarkerId { get; private set; } = "village";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<GameManager>() != null) return;
            GameObject manager = new GameObject("Mosslight Frontier Runtime");
            manager.AddComponent<GameManager>();
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            SaveData.LoadOrCreate();
            SetupLighting();
            MainCamera = Camera.main;
            if (MainCamera == null)
            {
                GameObject cam = new GameObject("Main Camera");
                cam.tag = "MainCamera";
                MainCamera = cam.AddComponent<Camera>();
                cam.AddComponent<AudioListener>();
            }
            MainCamera.clearFlags = CameraClearFlags.SolidColor;
            MainCamera.backgroundColor = new Color(0.19f, 0.28f, 0.26f);
            MainCamera.fieldOfView = 72;
            MainCamera.nearClipPlane = 0.1f;
            MainCamera.farClipPlane = 250;
            GameObject uiObject = new GameObject("Mosslight Interface");
            UI = uiObject.AddComponent<GameUI>();
            UI.Initialize(this);
            ShowMenu();
        }

        private void SetupLighting()
        {
            // Tri-light ambient gives shaded sides a cool sky tint and a warm bounce from the ground,
            // which reads far better than one flat colour.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.66f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.47f, 0.54f, 0.43f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.25f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.62f, 0.72f, 0.74f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0042f;
            Light light = FindAnyObjectByType<Light>();
            if (light == null)
            {
                GameObject sun = new GameObject("Mosslight Sun");
                light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
            }
            light.color = new Color(1f, 0.9f, 0.72f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            light.transform.rotation = Quaternion.Euler(48, -28, 0);
            RenderSettings.sun = light;
        }

        private void UpdateCombatTarget()
        {
            combatTargetEnemy = null;
            combatTargetBoss = null;
            if (MainCamera == null || Player == null) return;
            Ray ray = MainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, 56f, ~0, QueryTriggerInteraction.Ignore)) return;
            combatTargetBoss = hit.collider.GetComponentInParent<BossActor>();
            if (combatTargetBoss != null && combatTargetBoss.health > 0) return;
            combatTargetBoss = null;
            combatTargetEnemy = hit.collider.GetComponentInParent<EnemyActor>();
            if (combatTargetEnemy != null && combatTargetEnemy.health <= 0) combatTargetEnemy = null;
        }
        private void Update()
        {
            if (!IsPlaying) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UI.TogglePause();
                return;
            }
            if (Character == null || World == null || Player == null) return;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Vector2 move = Vector2.zero;
            bool gameplayInput = UI.GameplayInputAllowed;
            if (kb != null && gameplayInput)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;
                if (kb.fKey.wasPressedThisFrame) MineNearestNode();
                if (kb.eKey.wasPressedThisFrame) InteractNearest();
                if (kb.hKey.wasPressedThisFrame) UseTonic();
                if (kb.leftAltKey.wasPressedThisFrame && !BuildMode && Player.TryDodge(move)) ShowNotice("Quickstep · brief damage immunity");
                else if (kb.leftAltKey.wasPressedThisFrame && !BuildMode && !DeveloperFlightActive) ShowNotice("Quickstep recharging · keep moving");
                if (kb.digit1Key.wasPressedThisFrame) SelectSpell(0);
                if (kb.digit2Key.wasPressedThisFrame) SelectSpell(1);
                if (kb.digit3Key.wasPressedThisFrame) SelectSpell(2);
                if (kb.digit4Key.wasPressedThisFrame) SelectSpell(3);
                if (kb.digit5Key.wasPressedThisFrame) SelectSpell(4);
                if (kb.digit6Key.wasPressedThisFrame) SelectSpell(5);
                if (kb.digit7Key.wasPressedThisFrame) SelectSpell(6);
                if (kb.qKey.wasPressedThisFrame) CastSpell();
                if (kb.bKey.wasPressedThisFrame) ToggleBuildMode();
                if (BuildMode && kb.rKey.wasPressedThisFrame) BuildRotation = (BuildRotation + 90f) % 360f;
                if (BuildMode && kb.tKey.wasPressedThisFrame)
                {
                    BuildSnapEnabled = !BuildSnapEnabled;
                    ShowNotice(BuildSnapEnabled ? "Grid snap on · 1 metre" : "Grid snap off");
                }
            }
            if (gameplayInput && mouse != null) Player.Look(mouse.delta.ReadValue());
            bool sprinting = kb != null && gameplayInput && !BuildMode && !DeveloperFlightActive && move.sqrMagnitude > 0.01f && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            float moveSpeed = MovementSpeed * (sprinting ? 1.42f : 1f);
            Player.Move(move, moveSpeed, kb != null && gameplayInput && kb.spaceKey.wasPressedThisFrame,
                kb != null && gameplayInput && kb.spaceKey.isPressed, kb != null && gameplayInput && kb.leftCtrlKey.isPressed);
            UpdateWorldStreaming(Player.transform.position);
            UpdateVillageResidents();
            combatTargetScanTimer -= Time.deltaTime;
            if (combatTargetScanTimer <= 0f) { combatTargetScanTimer = 0.08f; UpdateCombatTarget(); }

            Vector3 cursorWorld = BuildMode ? GetBuildGroundPoint() : GetCursorWorldPoint();
            if (BuildMode) UpdateBuildPreview(cursorWorld);
            if (mouse != null && gameplayInput && mouse.leftButton.wasPressedThisFrame)
            {
                if (BuildMode) PlaceBuilding(cursorWorld);
                else FireCurrentWeapon();
            }
            if (!BuildMode && mouse != null && gameplayInput && mouse.rightButton.wasPressedThisFrame) CastSpell(cursorWorld);

            if (portal != null) portal.transform.Rotate(0, 18f * Time.deltaTime, 0, Space.World);
            if (CurrentBoss != null && CurrentBoss.health > 0)
            {
                if (!UI.BossShown) UI.SetBoss(CurrentBoss);
            }
            else if (UI.BossShown) UI.SetBoss(null);

            if (froststepTimer > 0) { froststepTimer -= Time.deltaTime; if (froststepTimer <= 0) FroststepActive = false; }
            if (noticeTimer > 0) noticeTimer -= Time.deltaTime;
            if (combatHitTimer > 0) combatHitTimer -= Time.deltaTime;
            if (combatKillTimer > 0) combatKillTimer -= Time.deltaTime;
            if (huntStreakTimer > 0f)
            {
                huntStreakTimer -= Time.deltaTime;
                if (huntStreakTimer <= 0f) huntStreak = 0;
            }
            if (hurtFlash > 0) hurtFlash -= Time.deltaTime;
            if (damageDirectionTimer > 0) damageDirectionTimer -= Time.deltaTime;
            interactionPromptTimer -= Time.deltaTime;
            if (interactionPromptTimer <= 0)
            {
                interactionPromptTimer = 0.2f;
                interactionPrompt = FindInteractionPrompt();
                DiscoverNearbyLandmarks();
            }
            fireTimer = Mathf.Max(0, fireTimer - Time.deltaTime);
            spellTimer = Mathf.Max(0, spellTimer - Time.deltaTime);
            saveTimer += Time.deltaTime;
            if (saveTimer >= 20f) { SaveCurrentState(); saveTimer = 0; }

        }

        public void ShowMenu()
        {
            SaveCurrentState();
            IsPlaying = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (MainCamera != null)
            {
                MainCamera.transform.SetParent(null, true);
                MainCamera.transform.position = new Vector3(0, 32, -39);
                MainCamera.transform.rotation = Quaternion.Euler(37, 0, 0);
                MainCamera.backgroundColor = new Color(0.09f, 0.14f, 0.15f);
                ApplyWorldSky(false);
            }
            interactionPrompt = string.Empty;
            interactionPromptTimer = 0;
            CleanupWorld();
            UI.ShowLibrary();
        }

        public void CreateCharacter(string name)
        {
            Character = SaveData.CreateCharacter(name);
            UI.RefreshLibrary();
        }

        public void CreateWorld(string name)
        {
            SaveData.CreateWorld(name);
            UI.RefreshLibrary();
        }

        public void EnterWorld(string characterId, string worldId)
        {
            huntStreak = 0;
            huntStreakTimer = 0f;
            Character = SaveData.FindCharacter(characterId);
            World = SaveData.FindWorld(worldId);
            if (Character == null || World == null) return;
            if (Character.inventory == null) Character.inventory = new ResourceInventory();
            if (Character.ownedWeapons == null) Character.ownedWeapons = new List<string> { "pistol" };
            if (!Character.ownedWeapons.Contains("pistol")) Character.ownedWeapons.Add("pistol");
            if (Character.ownedArmors == null) Character.ownedArmors = new List<string>();
            if (Character.equippedWeapon == null) Character.equippedWeapon = "pistol";
            if (Character.equippedArmor == null) Character.equippedArmor = string.Empty;
            Character.gunTier = Mathf.Clamp(Character.gunTier, 0, 2);
            WorldGenerator.FillResources(World);
            if (WorldGenerator.ReserveLandmarks(World)) SaveData.Save();
            BuildMode = false;
            CurrentSpell = Character.learnedSpells.Count > 0 ? Character.learnedSpells[0] : string.Empty;
            PlayerHealth = Mathf.Clamp(Character.health <= 0 ? 100 : Character.health, 1, MaxHealth);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            MainCamera.backgroundColor = new Color(0.31f, 0.42f, 0.35f);
            ApplyWorldSky(true);
            WorldVisitData visit = GetOrCreateVisit(Character, World);
            Vector3 playerPosition = Mathf.Abs(visit.x) < 0.01f && Mathf.Abs(visit.z) < 0.01f
                ? WorldGenerator.VillageSpawnPoint
                : new Vector3(visit.x, 0, visit.z);
            try
            {
                BuildWorld(playerPosition);
                GameObject playerObject = new GameObject("Player");
                playerObject.transform.SetParent(worldRoot, false);
                playerObject.transform.position = playerPosition;
                Player = playerObject.AddComponent<PlayerAvatar>();
                Player.Initialize(this);
                IsPlaying = true;
                UI.ShowGame();
                SaveCurrentState();
            }
            catch (System.Exception exception)
            {
                Debug.LogError("Could not load world '" + World.name + "'. Returning to the world library. " + exception);
                IsPlaying = false;
                CleanupWorld();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (UI != null) UI.ShowLibrary();
            }
        }

        private WorldVisitData GetOrCreateVisit(CharacterData character, WorldData world) => character.Visit(world.id);

        private void BuildWorld(Vector3 startingPosition)
        {
            CleanupWorld();
            worldRoot = new GameObject("World - " + World.name).transform;
            worldRoot.position = Vector3.zero;
            LoadSavedMapMarkers();
            resourceRoot = new GameObject("Streamed wilderness chunks").transform;
            resourceRoot.SetParent(worldRoot, false);
            structureRoot = new GameObject("Player structures").transform;
            structureRoot.SetParent(worldRoot, false);
            projectileRoot = new GameObject("Projectiles").transform;
            projectileRoot.SetParent(worldRoot, false);
            foreach (BuildRecord building in World.buildings)
                if (building != null) CreateBuilding(building, false);
            CreatePortal();
            CreateVillage();
            UpdateWorldStreaming(startingPosition, true);
        }

        private void UpdateWorldStreaming(Vector3 around, bool force = false)
        {
            if (World == null || resourceRoot == null) return;
            Vector2Int center = WorldGenerator.ChunkOf(around.x, around.z);
            if (!force && hasStreamedChunkCenter && center == streamedChunkCenter) return;
            streamedChunkCenter = center;
            hasStreamedChunkCenter = true;

            for (int x = center.x - StreamedChunkRadius; x <= center.x + StreamedChunkRadius; x++)
                for (int z = center.y - StreamedChunkRadius; z <= center.y + StreamedChunkRadius; z++)
                    LoadChunk(x, z);

            List<Vector2Int> unload = new List<Vector2Int>();
            foreach (KeyValuePair<Vector2Int, Transform> pair in streamingChunks)
                if (Mathf.Abs(pair.Key.x - center.x) > StreamedChunkRadius || Mathf.Abs(pair.Key.y - center.y) > StreamedChunkRadius)
                    unload.Add(pair.Key);
            for (int i = 0; i < unload.Count; i++)
            {
                Transform chunk;
                if (streamingChunks.TryGetValue(unload[i], out chunk) && chunk != null) Destroy(chunk.gameObject);
                streamingChunks.Remove(unload[i]);
            }
        }

        private void LoadChunk(int chunkX, int chunkZ)
        {
            Vector2Int key = new Vector2Int(chunkX, chunkZ);
            if (streamingChunks.ContainsKey(key)) return;
            Transform chunk = new GameObject("Wild chunk " + chunkX + ", " + chunkZ).transform;
            chunk.SetParent(resourceRoot, false);
            chunk.localPosition = new Vector3(chunkX * WorldGenerator.ChunkSize, 0, chunkZ * WorldGenerator.ChunkSize);
            streamingChunks.Add(key, chunk);

            float size = WorldGenerator.ChunkSize;
            float variation = Mathf.PerlinNoise((chunkX + World.seed * 0.001f) * 0.16f, (chunkZ - World.seed * 0.001f) * 0.16f);
            Color groundColor = Color.Lerp(new Color(0.31f, 0.4f, 0.29f), new Color(0.36f, 0.44f, 0.32f), variation * 0.38f);
            GameObject ground = MakePrimitive(PrimitiveType.Plane, "Mosslight ground", chunk, new Vector3(size * 0.5f, 0, size * 0.5f), new Vector3(size / 10f, 1, size / 10f), GroundMat(groundColor));
            ground.isStatic = true;

            List<ResourceRecord> records = WorldGenerator.EnsureChunkResources(World, chunkX, chunkZ);
            for (int i = 0; i < records.Count; i++)
                if (records[i] != null && records[i].hitsLeft > 0) CreateResource(records[i], chunk);

            System.Random random = new System.Random(WorldGenerator.ChunkSeed(World.seed, chunkX, chunkZ) ^ 0xF011A);
            Material bark = ColorMat(new Color(0.29f, 0.2f, 0.13f));
            Material[] leaves = { ColorMat(new Color(0.16f, 0.3f, 0.22f)), ColorMat(new Color(0.2f, 0.36f, 0.25f)), ColorMat(new Color(0.28f, 0.41f, 0.27f)),
                ColorMat(new Color(0.13f, 0.27f, 0.2f)), ColorMat(new Color(0.24f, 0.4f, 0.21f)), ColorMat(new Color(0.33f, 0.46f, 0.26f)) };
            int treeCount = random.Next(1, 4);
            for (int i = 0; i < treeCount; i++)
            {
                float localX = 2f + (float)random.NextDouble() * (size - 4f);
                float localZ = 2f + (float)random.NextDouble() * (size - 4f);
                float worldX = chunkX * size + localX;
                float worldZ = chunkZ * size + localZ;
                if (WorldGenerator.IsReserved(worldX, worldZ) || TooCloseToResource(worldX, worldZ, records, 4.4f)) continue;
                Vector3 localPosition = new Vector3(localX, 0, localZ);
                float height = 5f + (float)random.NextDouble() * 2.4f;
                if (random.Next(5) == 0) CreateDeciduousVisual(chunk, localPosition, height, random, bark, leaves);
                else CreatePineVisual(chunk, localPosition, height, random, bark, leaves);
            }

            int detailCount = random.Next(1, 3);
            for (int i = 0; i < detailCount; i++)
            {
                float localX = 1.5f + (float)random.NextDouble() * (size - 3f);
                float localZ = 1.5f + (float)random.NextDouble() * (size - 3f);
                float worldX = chunkX * size + localX;
                float worldZ = chunkZ * size + localZ;
                if (WorldGenerator.IsReserved(worldX, worldZ) || TooCloseToResource(worldX, worldZ, records, 3.4f)) continue;
                Vector3 local = new Vector3(localX, 0, localZ);
                if (random.Next(3) == 0)
                {
                    GameObject rock = SpawnPackedModel("rock_small", chunk, local + Vector3.up * 0.04f, Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0), Vector3.one * 0.9f);
                    if (rock == null)
                    {
                        rock = MakePrimitive(PrimitiveType.Sphere, "Weathered fieldstone", chunk, local + Vector3.up * 0.32f, new Vector3(0.9f, 0.62f, 0.8f), ColorMat(new Color(0.42f, 0.46f, 0.4f)));
                        ApplyRockSilhouette(rock, random.Next());
                        rock.GetComponent<Collider>().enabled = false;
                    }
                }
                else if (random.Next(2) == 0)
                {
                    GameObject log = SpawnPackedModel("wooden_log", chunk, local + new Vector3(0, 0.16f, 0), Quaternion.Euler(0, (float)random.NextDouble() * 360f, 84f), Vector3.one * 0.82f);
                    if (log == null)
                    {
                        log = MakePrimitive(PrimitiveType.Cylinder, "Fallen branch", chunk, local + new Vector3(0, 0.16f, 0), new Vector3(0.16f, 0.82f, 0.16f), bark);
                        log.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 84f);
                        log.GetComponent<Collider>().enabled = false;
                    }
                }
                else
                {
                    for (int leaf = 0; leaf < 4; leaf++)
                    {
                        float angle = leaf * 90f;
                        GameObject fern = MakePrimitive(PrimitiveType.Capsule, "Wild fern frond", chunk, local + Vector3.up * 0.27f, new Vector3(0.12f, 0.48f, 0.12f), leaves[(leaf + i) % leaves.Length]);
                        fern.transform.localRotation = Quaternion.Euler(-18, angle, 52 + leaf * 3f);
                        fern.GetComponent<Collider>().enabled = false;
                    }
                }
            }

            Vector3 chunkCenter = new Vector3((chunkX + 0.5f) * size, 0, (chunkZ + 0.5f) * size);
            System.Random encounterRandom = new System.Random(WorldGenerator.ChunkSeed(World.seed, chunkX, chunkZ) ^ 0xE11E);
            bool eligibleForEncounters = !WorldGenerator.IsSafeArea(chunkCenter) && !WorldGenerator.IsReserved(chunkCenter.x, chunkCenter.z);
            if (eligibleForEncounters && encounterRandom.NextDouble() < 0.82)
            {
                int habitatCount = encounterRandom.NextDouble() < 0.24 ? 2 : 1;
                EnemyKind[] kinds = { EnemyKind.Bogling, EnemyKind.AshHound, EnemyKind.HollowWisp };
                for (int habitatIndex = 0; habitatIndex < habitatCount; habitatIndex++)
                {
                    Vector3 spawn = Vector3.zero;
                    bool foundSpawn = false;
                    for (int attempt = 0; attempt < 10 && !foundSpawn; attempt++)
                    {
                        float localX = 4f + (float)encounterRandom.NextDouble() * (size - 8f);
                        float localZ = 4f + (float)encounterRandom.NextDouble() * (size - 8f);
                        spawn = new Vector3(chunkX * size + localX, 0, chunkZ * size + localZ);
                        foundSpawn = !WorldGenerator.IsSafeArea(spawn) && !WorldGenerator.IsReserved(spawn.x, spawn.z);
                    }
                    if (!foundSpawn) continue;
                    GameObject habitat = new GameObject("Wild encounter habitat");
                    habitat.transform.SetParent(chunk, false);
                    habitat.transform.position = spawn;
                    int maxAlive = encounterRandom.NextDouble() < 0.28 ? 2 : 1;
                    habitat.AddComponent<EnemySpawnPoint>().Initialize(this, kinds[encounterRandom.Next(kinds.Length)], maxAlive);
                }
            }

            // Settlements and camps are seeded independently from foliage and resources so
            // every visit to a world recreates the same locations without saving props.
            System.Random landmarkRandom = new System.Random(WorldGenerator.ChunkSeed(World.seed, chunkX, chunkZ) ^ 0x51A7);
            if (Vector2.Distance(new Vector2(chunkCenter.x, chunkCenter.z), WorldGenerator.VillageCenter) > 48f && landmarkRandom.NextDouble() < 0.075)
                CreateRoadsideHamlet(chunk, chunkX, chunkZ, records, landmarkRandom);
            if (Vector2.Distance(new Vector2(chunkCenter.x, chunkCenter.z), WorldGenerator.VillageCenter) > 34f && landmarkRandom.NextDouble() < 0.17)
                CreateWildernessCampsite(chunk, chunkX, chunkZ, records, landmarkRandom);
        }

        private void CreateRoadsideHamlet(Transform chunk, int chunkX, int chunkZ, List<ResourceRecord> records, System.Random random)
        {
            Vector3 site = Vector3.zero;
            bool found = false;
            for (int attempt = 0; attempt < 16 && !found; attempt++)
            {
                float x = chunkX * WorldGenerator.ChunkSize + 8f + (float)random.NextDouble() * 16f;
                float z = chunkZ * WorldGenerator.ChunkSize + 8f + (float)random.NextDouble() * 16f;
                site = new Vector3(x, 0, z);
                found = !WorldGenerator.IsReserved(x, z) && !TooCloseToResource(x, z, records, 9f);
            }
            if (!found) return;

            RegisterMapMarker("hamlet_" + chunkX + "_" + chunkZ, MapMarkerKind.Hamlet, "Wayfarer hamlet", site.x, site.z);
            string name = "Wayfarer hamlet " + chunkX + "_" + chunkZ;
            Material plaster = ColorMat(new Color(0.57f, 0.53f, 0.42f));
            Material timber = ColorMat(new Color(0.29f, 0.2f, 0.14f));
            Material roof = ColorMat(random.Next(2) == 0 ? new Color(0.31f, 0.33f, 0.28f) : new Color(0.43f, 0.28f, 0.2f));
            for (int house = 0; house < 2; house++)
            {
                Vector3 offset = house == 0 ? new Vector3(-3.4f, 0, 0) : new Vector3(3.4f, 0, 1.1f);
                Transform hut = new GameObject("Hamlet cottage").transform;
                hut.SetParent(chunk, false);
                hut.position = site + offset;
                hut.rotation = Quaternion.Euler(0, house == 0 ? -8f : 13f, 0);
                GameObject packedHut = SpawnPackedModel(house == 0 ? "house_timber_cottage" : "house_stone_cottage", hut, Vector3.zero, Quaternion.identity, Vector3.one);
                if (packedHut != null)
                {
                    if (house == 0) AddHousePerimeterColliders(hut, 4.4f, 3.52f, 3f, 1.3f, 2.2f, -1f);
                    else AddHousePerimeterColliders(hut, 4.8f, 3.84f, 3.2f, 1.3f, 2.2f, -1f);
                    string packedChestId = name + " cottage " + house;
                    CreateChunkCache(hut, new Vector3(1.42f, 0, -0.8f), packedChestId);
                    continue;
                }
                MakePrimitive(PrimitiveType.Cube, "Stone cottage footing", hut, new Vector3(0, 0.12f, 0), new Vector3(5.4f, 0.24f, 4.2f), timber);
                MakePrimitive(PrimitiveType.Cube, "Cottage back wall", hut, new Vector3(0, 1.35f, -1.9f), new Vector3(5f, 2.5f, 0.24f), plaster);
                MakePrimitive(PrimitiveType.Cube, "Cottage west wall", hut, new Vector3(-2.4f, 1.35f, 0), new Vector3(0.24f, 2.5f, 4f), plaster);
                MakePrimitive(PrimitiveType.Cube, "Cottage east wall", hut, new Vector3(2.4f, 1.35f, 0), new Vector3(0.24f, 2.5f, 4f), plaster);
                MakePrimitive(PrimitiveType.Cube, "Cottage front wall left", hut, new Vector3(-1.75f, 1.35f, 1.9f), new Vector3(1.3f, 2.5f, 0.24f), plaster);
                MakePrimitive(PrimitiveType.Cube, "Cottage front wall right", hut, new Vector3(1.75f, 1.35f, 1.9f), new Vector3(1.3f, 2.5f, 0.24f), plaster);
                MakePrimitive(PrimitiveType.Cube, "Cottage over-door beam", hut, new Vector3(0, 2.3f, 1.9f), new Vector3(2.2f, 0.6f, 0.24f), timber);
                GameObject nearRoof = MakePrimitive(PrimitiveType.Cube, "Slate gable roof", hut, new Vector3(0, 2.75f, 0.9f), new Vector3(5.7f, 0.2f, 2.55f), roof);
                nearRoof.transform.localRotation = Quaternion.Euler(36f, 0, 0);
                GameObject farRoof = MakePrimitive(PrimitiveType.Cube, "Slate gable roof", hut, new Vector3(0, 2.75f, -0.9f), new Vector3(5.7f, 0.2f, 2.55f), roof);
                farRoof.transform.localRotation = Quaternion.Euler(-36f, 0, 0);
                MakePrimitive(PrimitiveType.Cube, "Cottage door", hut, new Vector3(0, 1.02f, 1.99f), new Vector3(1.08f, 2.02f, 0.08f), timber).GetComponent<Collider>().enabled = false;
                GameObject window = MakePrimitive(PrimitiveType.Cube, "Amber cottage window", hut, new Vector3(-1.2f, 1.7f, 2.04f), new Vector3(0.48f, 0.62f, 0.08f), ColorMat(new Color(1f, 0.62f, 0.31f), true));
                window.GetComponent<Collider>().enabled = false;
                string chestId = name + " cottage " + house;
                CreateChunkCache(hut, new Vector3(1.42f, 0, -0.8f), chestId);
            }
            GameObject well = MakePrimitive(PrimitiveType.Cylinder, "Hamlet well", chunk, site + Vector3.up * 0.25f, new Vector3(1.7f, 0.25f, 1.7f), ColorMat(new Color(0.39f, 0.43f, 0.39f)));
            well.GetComponent<Collider>().enabled = false;

            NpcActor first = CreateNpc("Mara · Wayfarer", NpcKind.Villager, site + new Vector3(-0.5f, 0, 4.8f), new Color(0.39f, 0.47f, 0.42f), new Color(0.69f, 0.55f, 0.33f));
            NpcActor second = CreateNpc("Toren · Wayfarer", NpcKind.Villager, site + new Vector3(0.7f, 0, -4.6f), new Color(0.45f, 0.36f, 0.31f), new Color(0.55f, 0.63f, 0.49f));
            first.transform.SetParent(chunk, true);
            second.transform.SetParent(chunk, true);
            NpcActor[] residents = { first, second };
            first.SetVillageRoutine(residents, VillagePatrol(site + new Vector3(-0.5f, 0, 4.8f), 2.7f, 0.4f, 4));
            second.SetVillageRoutine(residents, VillagePatrol(site + new Vector3(0.7f, 0, -4.6f), 2.7f, 1.2f, 4));
        }

        private void CreateWildernessCampsite(Transform chunk, int chunkX, int chunkZ, List<ResourceRecord> records, System.Random random)
        {
            Vector3 site = Vector3.zero;
            bool found = false;
            for (int attempt = 0; attempt < 12 && !found; attempt++)
            {
                float x = chunkX * WorldGenerator.ChunkSize + 7f + (float)random.NextDouble() * 18f;
                float z = chunkZ * WorldGenerator.ChunkSize + 7f + (float)random.NextDouble() * 18f;
                site = new Vector3(x, 0, z);
                found = !WorldGenerator.IsReserved(x, z) && !TooCloseToResource(x, z, records, 7f);
            }
            if (!found) return;

            Transform camp = new GameObject("Roadside camp").transform;
            camp.SetParent(chunk, false);
            camp.position = site;
            RegisterMapMarker("camp_" + chunkX + "_" + chunkZ, MapMarkerKind.Camp, "Roadside camp", site.x, site.z);
            camp.rotation = Quaternion.Euler(0, random.Next(0, 360), 0);
            Material canvas = ColorMat(random.Next(2) == 0 ? new Color(0.53f, 0.35f, 0.22f) : new Color(0.48f, 0.49f, 0.34f));
            Material seam = ColorMat(new Color(0.28f, 0.24f, 0.18f));
            GameObject front = MakePrimitive(PrimitiveType.Cube, "Canvas tent front", camp, new Vector3(0, 1.05f, 0.55f), new Vector3(2.7f, 0.16f, 1.75f), canvas);
            GameObject rear = MakePrimitive(PrimitiveType.Cube, "Canvas tent rear", camp, new Vector3(0, 1.05f, -0.55f), new Vector3(2.7f, 0.16f, 1.75f), canvas);
            front.transform.localRotation = Quaternion.Euler(40f, 0, 0);
            rear.transform.localRotation = Quaternion.Euler(-40f, 0, 0);
            GameObject ridge = MakePrimitive(PrimitiveType.Cylinder, "Tent ridge pole", camp, new Vector3(0, 1.62f, 0), new Vector3(0.07f, 1.55f, 0.07f), seam);
            ridge.transform.localRotation = Quaternion.Euler(90, 0, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject pole = MakePrimitive(PrimitiveType.Cylinder, "Tent support", camp, new Vector3(side * 1.1f, 0.72f, 0), new Vector3(0.055f, 0.82f, 0.055f), seam);
                pole.transform.localRotation = Quaternion.Euler(0, 0, side * 55f);
                GameObject peg = MakePrimitive(PrimitiveType.Cylinder, "Canvas guyline peg", camp, new Vector3(side * 1.85f, 0.11f, 0.8f), new Vector3(0.06f, 0.16f, 0.06f), seam);
                peg.GetComponent<Collider>().enabled = false;
            }
            front.GetComponent<Collider>().enabled = false;
            rear.GetComponent<Collider>().enabled = false;
            ridge.GetComponent<Collider>().enabled = false;
            GameObject bedroll = MakePrimitive(PrimitiveType.Cube, "Canvas bedroll", camp, new Vector3(0, 0.13f, -0.45f), new Vector3(1.05f, 0.19f, 1.45f), ColorMat(new Color(0.28f, 0.43f, 0.42f)));
            bedroll.GetComponent<Collider>().enabled = false;
            GameObject pack = MakePrimitive(PrimitiveType.Cube, "Travel pack", camp, new Vector3(0.78f, 0.38f, -0.65f), new Vector3(0.5f, 0.66f, 0.37f), seam);
            pack.GetComponent<Collider>().enabled = false;
            CreateChunkCache(camp, new Vector3(-1.25f, 0, -0.75f), "Camp cache " + chunkX + "_" + chunkZ);

            Transform fire = new GameObject("Stone-ring campfire").transform;
            fire.SetParent(camp, false);
            fire.localPosition = new Vector3(0, 0, 3.35f);
            GameObject packedCampfire = SpawnPackedModel("campfire", fire, Vector3.zero, Quaternion.identity, Vector3.one);
            if (packedCampfire == null)
            {
                Material stones = ColorMat(new Color(0.38f, 0.4f, 0.36f));
                for (int i = 0; i < 9; i++)
                {
                    float angle = i * Mathf.PI * 2f / 9f;
                    GameObject stone = MakePrimitive(PrimitiveType.Sphere, "Campfire river stone", fire,
                        new Vector3(Mathf.Cos(angle) * 0.8f, 0.15f, Mathf.Sin(angle) * 0.8f), new Vector3(0.32f, 0.24f, 0.31f), stones);
                    stone.GetComponent<Collider>().enabled = false;
                }
                GameObject logA = MakePrimitive(PrimitiveType.Cylinder, "Charred firewood", fire, new Vector3(0, 0.21f, 0), new Vector3(0.16f, 0.73f, 0.16f), seam);
                GameObject logB = MakePrimitive(PrimitiveType.Cylinder, "Charred firewood", fire, new Vector3(0, 0.24f, 0), new Vector3(0.16f, 0.73f, 0.16f), seam);
                logA.transform.localRotation = Quaternion.Euler(0, 0, 81f);
                logB.transform.localRotation = Quaternion.Euler(0, 0, -79f);
                logA.GetComponent<Collider>().enabled = false;
                logB.GetComponent<Collider>().enabled = false;
            }
            Material flameMat = ColorMat(new Color(1f, 0.38f, 0.08f), true);
            Transform flame = MakePrimitive(PrimitiveType.Sphere, "Campfire flame", fire, new Vector3(0, 0.7f, 0), new Vector3(0.42f, 0.92f, 0.42f), flameMat).transform;
            flame.GetComponent<Collider>().enabled = false;
            Transform innerFlame = MakeCone("Golden flame core", fire, new Vector3(0, 0.59f, 0), new Vector3(0.22f, 0.9f, 0.22f), ColorMat(new Color(1f, 0.78f, 0.22f), true)).transform;
            Light glow = fire.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.48f, 0.18f);
            glow.range = 8f;
            glow.intensity = 1.7f;
            CampfireActor animation = fire.gameObject.AddComponent<CampfireActor>();
            animation.Initialize(flame, innerFlame, glow);
        }

        private void CreateChunkCache(Transform parent, Vector3 position, string chestId)
        {
            Transform chest = new GameObject("Trail supplies").transform;
            chest.SetParent(parent, false);
            chest.localPosition = position + new Vector3(0, 0.12f, 0);
            Material wood = ColorMat(new Color(0.34f, 0.21f, 0.12f));
            Material band = ColorMat(new Color(0.73f, 0.52f, 0.24f), true);
            GameObject body = MakePrimitive(PrimitiveType.Cube, "Cache body", chest, new Vector3(0, 0.22f, 0), new Vector3(0.74f, 0.42f, 0.5f), wood);
            GameObject strap = MakePrimitive(PrimitiveType.Cube, "Cache brass band", chest, new Vector3(0, 0.24f, 0.255f), new Vector3(0.12f, 0.42f, 0.025f), band);
            Transform lid = MakePrimitive(PrimitiveType.Cube, "Cache lid", chest, new Vector3(0, 0.47f, -0.02f), new Vector3(0.78f, 0.14f, 0.56f), wood).transform;
            body.GetComponent<Collider>().enabled = false;
            strap.GetComponent<Collider>().enabled = false;
            lid.GetComponent<Collider>().enabled = false;
            LootChestActor actor = chest.gameObject.AddComponent<LootChestActor>();
            bool opened = World.openedChests != null && World.openedChests.Contains(chestId);
            actor.Initialize(chestId, opened, lid);
        }

        private bool TooCloseToResource(float x, float z, List<ResourceRecord> records, float radius)
        {
            float radiusSquared = radius * radius;
            for (int i = 0; i < records.Count; i++)
            {
                ResourceRecord record = records[i];
                if (record == null || record.hitsLeft <= 0) continue;
                float dx = record.x - x;
                float dz = record.z - z;
                if (dx * dx + dz * dz < radiusSquared) return true;
            }
            return false;
        }

        private void CreateAmbientTrees()
        {
            System.Random random = new System.Random(World.seed ^ 0x51A7);
            Material bark = ColorMat(new Color(0.29f, 0.2f, 0.13f));
            Material[] leaves = { ColorMat(new Color(0.17f, 0.32f, 0.24f)), ColorMat(new Color(0.22f, 0.38f, 0.27f)), ColorMat(new Color(0.31f, 0.43f, 0.27f)) };
            for (int i = 0; i < 48; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 32f + (float)random.NextDouble() * 7f;
                Vector3 at = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                if (Vector2.Distance(new Vector2(at.x, at.z), WorldGenerator.VillageCenter) < 14f) continue;
                float height = 5.2f + (float)random.NextDouble() * 2.8f;
                if (i % 4 == 0) CreateDeciduousVisual(worldRoot, at, height, random, bark, leaves);
                else CreatePineVisual(worldRoot, at, height, random, bark, leaves);
            }
        }

        private void CreatePineVisual(Transform parent, Vector3 position, float height, System.Random random, Material bark, Material[] foliage)
        {
            GameObject tree = new GameObject("Layered evergreen");
            tree.transform.SetParent(parent, false);
            tree.transform.localPosition = position;
            tree.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
            GameObject packedPine = SpawnPackedModel("tree_pine", parent, position, tree.transform.localRotation, Vector3.one * (height / 5.15f));
            if (packedPine != null) { Destroy(tree); return; }
            float trunkHeight = height * 0.72f;
            GameObject trunk = MakePrimitive(PrimitiveType.Cylinder, "Rough pine trunk", tree.transform, new Vector3(0, trunkHeight * 0.5f, 0), new Vector3(0.24f, trunkHeight * 0.5f, 0.24f), bark);
            trunk.GetComponent<Collider>().enabled = false;
            for (int root = 0; root < 3; root++)
            {
                float angle = root * 120f;
                Vector3 outward = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0, Mathf.Sin(angle * Mathf.Deg2Rad));
                GameObject buttress = MakePrimitive(PrimitiveType.Cylinder, "Pine root flare", tree.transform, outward * 0.23f + Vector3.up * 0.32f, new Vector3(0.095f, 0.52f, 0.095f), bark);
                buttress.transform.localRotation = Quaternion.Euler(0, angle, 53f);
                buttress.GetComponent<Collider>().enabled = false;
            }

            for (int tier = 0; tier < 4; tier++)
            {
                float tierT = tier / 3f;
                float radius = Mathf.Lerp(1.55f, 0.55f, tierT) * (height / 6.5f);
                float tierHeight = height * (tier == 0 ? 0.39f : 0.35f);
                float y = trunkHeight * (0.3f + tier * 0.205f);
                MakeCone("Layered pine boughs", tree.transform, new Vector3(0, y, 0), new Vector3(radius * 2f, tierHeight, radius * 2f), foliage[random.Next(foliage.Length)]);
            }
        }

        private void CreateDeciduousVisual(Transform parent, Vector3 position, float height, System.Random random, Material bark, Material[] foliage)
        {
            GameObject tree = new GameObject("Broadleaf woodland tree");
            tree.transform.SetParent(parent, false);
            tree.transform.localPosition = position;
            tree.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
            GameObject packedOak = SpawnPackedModel("tree_oak", parent, position, tree.transform.localRotation, Vector3.one * (height / 4.32f));
            if (packedOak != null) { Destroy(tree); return; }
            float trunkHeight = height * 0.67f;
            GameObject trunk = MakePrimitive(PrimitiveType.Cylinder, "Woodland trunk", tree.transform, new Vector3(0, trunkHeight * 0.5f, 0), new Vector3(0.34f, trunkHeight * 0.5f, 0.34f), bark);
            trunk.GetComponent<Collider>().enabled = false;
            for (int branch = 0; branch < 4; branch++)
            {
                float angle = branch * 90f + (float)random.NextDouble() * 22f;
                Vector3 outward = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                Vector3 start = new Vector3(outward.x * 0.08f, trunkHeight * (0.53f + (branch % 2) * 0.08f), outward.z * 0.08f);
                Vector3 end = new Vector3(outward.x * 1.32f, trunkHeight + 0.4f, outward.z * 1.32f);
                Vector3 segment = end - start;
                GameObject limb = MakePrimitive(PrimitiveType.Cylinder, "Forked tree limb", tree.transform,
                    (start + end) * 0.5f, new Vector3(0.105f, segment.magnitude * 0.5f, 0.105f), bark);
                limb.transform.localRotation = Quaternion.FromToRotation(Vector3.up, segment.normalized);
                limb.GetComponent<Collider>().enabled = false;
            }
            for (int crown = 0; crown < 10; crown++)
            {
                float angle = crown * 2.399f;
                float spread = crown == 0 ? 0 : 0.9f + (float)random.NextDouble() * 0.5f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * spread, trunkHeight + 0.25f + (crown % 3) * 0.45f + (float)random.NextDouble() * 0.2f, Mathf.Sin(angle) * spread);
                float width = 0.9f + (float)random.NextDouble() * 0.42f;
                GameObject crownMass = MakePrimitive(PrimitiveType.Sphere, "Leaf canopy cluster", tree.transform, offset,
                    new Vector3(width, width * 0.7f, width * 0.9f), foliage[random.Next(foliage.Length)]);
                crownMass.transform.localRotation = Quaternion.Euler((float)random.NextDouble() * 18f, angle * Mathf.Rad2Deg, (float)random.NextDouble() * 16f - 8f);
                ApplyLeafSilhouette(crownMass);
                crownMass.GetComponent<Collider>().enabled = false;
            }
        }

        // ---- Village residents ----------------------------------------------------------------

        // Village residents live outside the streamed chunks. If one ever ends up below the world
        // (for example after loading a save far from the village) it is put back at its post.
        private void UpdateVillageResidents()
        {
            residentCheckTimer -= Time.unscaledDeltaTime;
            if (residentCheckTimer > 0f) return;
            residentCheckTimer = 1f;
            for (int i = villageResidents.Count - 1; i >= 0; i--)
            {
                NpcActor resident = villageResidents[i];
                if (resident == null) { villageResidents.RemoveAt(i); continue; }
                if (resident.HasFallen) resident.ReturnHome();
            }
        }

        // ---- Map -------------------------------------------------------------------------------

        public Vector2 PlayerMapPosition => Player != null ? new Vector2(Player.transform.position.x, Player.transform.position.z) : Vector2.zero;
        public float PlayerYaw => Player != null ? Player.transform.eulerAngles.y : 0f;

        /// <summary>Every place currently shown on the map (village, gate, discovered places, your stations).</summary>
        public IReadOnlyList<MapMarker> MapMarkers
        {
            get
            {
                if (Time.unscaledTime - mapMarkerCacheTime > 0.4f) RebuildMapMarkerCache();
                return mapMarkerCache;
            }
        }

        public MapMarker TrackedMarker
        {
            get
            {
                if (string.IsNullOrEmpty(TrackedMarkerId)) return null;
                IReadOnlyList<MapMarker> markers = MapMarkers;
                for (int i = 0; i < markers.Count; i++)
                    if (markers[i].id == TrackedMarkerId) return markers[i];
                return null;
            }
        }

        public void ToggleTrackedMarker(MapMarker marker)
        {
            if (marker == null) return;
            if (TrackedMarkerId == marker.id)
            {
                TrackedMarkerId = string.Empty;
                ShowNotice("Stopped tracking " + marker.label);
            }
            else
            {
                TrackedMarkerId = marker.id;
                ShowNotice("Tracking " + marker.label);
            }
        }

        private void RebuildMapMarkerCache()
        {
            mapMarkerCacheTime = Time.unscaledTime;
            mapMarkerCache.Clear();
            mapMarkerCache.Add(new MapMarker { id = "village", kind = MapMarkerKind.Village, label = "Hollowglen village", position = WorldGenerator.VillageCenter });
            mapMarkerCache.Add(new MapMarker { id = "gate", kind = MapMarkerKind.Gate, label = "The Rift Gate", position = new Vector2(portalPosition.x, portalPosition.z) });
            foreach (KeyValuePair<string, MapMarker> pair in discoveredMarkers) mapMarkerCache.Add(pair.Value);
            if (World == null || World.buildings == null) return;
            for (int i = 0; i < World.buildings.Count; i++)
            {
                BuildRecord record = World.buildings[i];
                if (record == null || record.kind != BuildKind.Station) continue;
                mapMarkerCache.Add(new MapMarker
                {
                    id = "station_" + record.id,
                    kind = MapMarkerKind.Station,
                    label = "Your " + StationLabel(record.stationKind),
                    position = new Vector2(record.x, record.z)
                });
            }
        }

       private void LoadSavedMapMarkers()
        {
            discoveredMarkers.Clear();
            visitedLandmarkIds.Clear();
            mapMarkerCacheTime = -10f;
            if (Character == null || World == null) return;
            WorldVisitData visit = Character.Visit(World.id);
            if (visit.visitedLandmarks == null) visit.visitedLandmarks = new List<string>();
            for (int i = 0; i < visit.visitedLandmarks.Count; i++)
                if (!string.IsNullOrEmpty(visit.visitedLandmarks[i])) visitedLandmarkIds.Add(visit.visitedLandmarks[i]);
            if (visit.mapMarkers == null) { visit.mapMarkers = new List<string>(); return; }
            for (int i = 0; i < visit.mapMarkers.Count; i++)
            {
                MapMarker marker = MapMarker.Parse(visit.mapMarkers[i]);
                if (marker != null && !discoveredMarkers.ContainsKey(marker.id)) discoveredMarkers.Add(marker.id, marker);
            }
        }

        private void DiscoverNearbyLandmarks()
        {
            if (!IsPlaying || Player == null || Character == null || World == null || discoveredMarkers.Count == 0) return;
            Vector2 playerPosition = new Vector2(Player.transform.position.x, Player.transform.position.z);
            const float discoveryRadius = 16f;
            int totalExperience = 0;
            int totalCoins = 0;
            int totalLevels = 0;
            List<string> found = new List<string>();
            WorldVisitData visit = Character.Visit(World.id);
            if (visit.visitedLandmarks == null) visit.visitedLandmarks = new List<string>();
            foreach (KeyValuePair<string, MapMarker> pair in discoveredMarkers)
            {
                MapMarker marker = pair.Value;
                if (marker == null || (marker.kind != MapMarkerKind.Hamlet && marker.kind != MapMarkerKind.Camp) || visitedLandmarkIds.Contains(marker.id)) continue;
                if ((marker.position - playerPosition).sqrMagnitude > discoveryRadius * discoveryRadius) continue;
                visitedLandmarkIds.Add(marker.id);
                visit.visitedLandmarks.Add(marker.id);
                bool hamlet = marker.kind == MapMarkerKind.Hamlet;
                totalExperience += hamlet ? 28 : 16;
                totalCoins += hamlet ? 4 : 2;
                found.Add(marker.label);
            }
            if (found.Count == 0) return;
            totalLevels = AwardExperience(totalExperience);
            Character.coins += totalCoins;
            string reward = "Discovered · " + string.Join(" · ", found.ToArray()) + " · +" + totalExperience + " XP · +" + totalCoins + " coins";
            if (totalLevels > 0) reward = "LEVEL UP · " + Character.level + " · +" + totalLevels + " skill point(s) · " + reward;
            ShowNotice(reward);
            SaveData.Save();
        }
        private void RegisterMapMarker(string id, MapMarkerKind kind, string label, float x, float z)
        {
            if (discoveredMarkers.ContainsKey(id)) return;
            MapMarker marker = new MapMarker { id = id, kind = kind, label = label, position = new Vector2(x, z) };
            discoveredMarkers.Add(id, marker);
            mapMarkerCacheTime = -10f;
            if (Character != null && World != null)
            {
                WorldVisitData visit = Character.Visit(World.id);
                if (visit.mapMarkers == null) visit.mapMarkers = new List<string>();
                visit.mapMarkers.Add(marker.Serialize());
            }
        }

        // ---- Look: sky and ground ---------------------------------------------------------------

        private void ApplyWorldSky(bool inWorld)
        {
            if (MainCamera == null) return;
            if (!inWorld) { MainCamera.clearFlags = CameraClearFlags.SolidColor; return; }
            if (skyMaterial == null)
            {
                Shader shader = Shader.Find("Skybox/Procedural");
                if (shader != null)
                {
                    skyMaterial = new Material(shader);
                    skyMaterial.SetColor("_SkyTint", new Color(0.46f, 0.62f, 0.8f));
                    skyMaterial.SetColor("_GroundColor", new Color(0.55f, 0.62f, 0.55f));
                    skyMaterial.SetFloat("_AtmosphereThickness", 0.95f);
                    skyMaterial.SetFloat("_Exposure", 1.2f);
                    skyMaterial.SetFloat("_SunSize", 0.045f);
                }
            }
            if (skyMaterial != null)
            {
                RenderSettings.skybox = skyMaterial;
                MainCamera.clearFlags = CameraClearFlags.Skybox;
            }
            else MainCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        private static float HashNoise(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        // Value noise that repeats seamlessly every `cells` lattice cells (u and v are in 0..1).
        private static float TilingNoise(float u, float v, int cells, int seed)
        {
            float x = u * cells;
            float y = v * cells;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x1 = (x0 + 1) % cells;
            int y1 = (y0 + 1) % cells;
            x0 %= cells;
            y0 %= cells;
            float a = HashNoise(x0, y0, seed);
            float b = HashNoise(x1, y0, seed);
            float c = HashNoise(x0, y1, seed);
            float d = HashNoise(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        // One shared, seamlessly tiling grass texture: broad mossy patches, fine grain and darker tufts.
        private static Texture2D GroundTexture()
        {
            if (groundTexture != null) return groundTexture;
            const int size = 256;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float broad = TilingNoise(u, v, 4, 11) * 0.5f + TilingNoise(u, v, 8, 23) * 0.3f + TilingNoise(u, v, 16, 37) * 0.2f;
                    float fine = TilingNoise(u, v, 64, 53);
                    float tuft = TilingNoise(u, v, 128, 71);
                    float brightness = 0.8f + broad * 0.3f + (fine - 0.5f) * 0.1f;
                    if (tuft > 0.82f) brightness *= 0.86f;
                    float r = brightness * (0.96f + (TilingNoise(u, v, 6, 83) - 0.5f) * 0.1f);
                    float b = brightness * (0.94f + (TilingNoise(u, v, 6, 97) - 0.5f) * 0.1f);
                    pixels[y * size + x] = new Color32(ToByte(r), ToByte(brightness), ToByte(b), 255);
                }
            }
            groundTexture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            groundTexture.name = "Mosslight grass";
            groundTexture.wrapMode = TextureWrapMode.Repeat;
            groundTexture.filterMode = FilterMode.Bilinear;
            groundTexture.anisoLevel = 4;
            groundTexture.SetPixels32(pixels);
            groundTexture.Apply(true, true);
            return groundTexture;
        }

        private static Material GroundMat(Color tint)
        {
            Color adjusted = new Color(tint.r * 1.07f, tint.g * 1.07f, tint.b * 1.07f, 1f);
            int key = adjusted.GetHashCode();
            Material cached;
            if (GroundMaterialCache.TryGetValue(key, out cached) && cached != null) return cached;
            Material material = new Material(ColorMat(adjusted));
            Texture2D texture = GroundTexture();
            string property = material.HasProperty("_BaseMap") ? "_BaseMap" : material.HasProperty("_MainTex") ? "_MainTex" : null;
            if (property != null)
            {
                material.SetTexture(property, texture);
                material.SetTextureScale(property, new Vector2(2f, 2f));
            }
            GroundMaterialCache[key] = material;
            return material;
        }

        private void CreateVillage()
        {
            Vector3 center = new Vector3(WorldGenerator.VillageCenter.x, 0, WorldGenerator.VillageCenter.y);
            // The village lives outside the streamed chunks, but its only floor used to be the chunk ground,
            // which is destroyed when the player walks away. Residents then fell through the world and were
            // gone for good. This invisible slab (just below the chunk ground) keeps them standing.
            GameObject villageBedrock = MakePrimitive(PrimitiveType.Cube, "Hollowglen bedrock", worldRoot, center + new Vector3(0, -0.58f, 0), new Vector3(96f, 1f, 96f), ColorMat(new Color(0.3f, 0.36f, 0.27f)));
            Renderer bedrockRenderer = villageBedrock.GetComponent<Renderer>();
            if (bedrockRenderer != null) bedrockRenderer.enabled = false;
            Material path = ColorMat(new Color(0.53f, 0.47f, 0.34f));
            Material lantern = ColorMat(new Color(1f, 0.68f, 0.34f), true);
            GameObject plaza = MakePrimitive(PrimitiveType.Cylinder, "Hollowglen plaza", worldRoot, center + Vector3.up * 0.025f, new Vector3(15f, 0.035f, 15f), ColorMat(new Color(0.58f, 0.56f, 0.42f)));
            plaza.GetComponent<Collider>().enabled = false;
            CreateVillageAltar(center);
            for (int i = -4; i <= 4; i++)
            {
                GameObject tile = MakePrimitive(PrimitiveType.Cube, "Plaza stone", worldRoot, center + new Vector3(i * 1.35f, 0.065f, 0), new Vector3(1.2f, 0.05f, 1.2f), path);
                tile.transform.rotation = Quaternion.Euler(0, (i % 2) * 10f, 0);
                tile.GetComponent<Collider>().enabled = false;
            }
            for (int i = 1; i <= 9; i++)
            {
                GameObject road = MakePrimitive(PrimitiveType.Cube, "Hollowglen road", worldRoot, center + new Vector3(i * 2.25f, 0.065f, 0), new Vector3(2.05f, 0.06f, 2.05f), path);
                road.GetComponent<Collider>().enabled = false;
            }
            for (int i = 1; i <= 19; i++)
            {
                GameObject road = MakePrimitive(PrimitiveType.Cube, "Gate road", worldRoot, new Vector3(0, 0.065f, center.z + i * 2.2f), new Vector3(2.05f, 0.06f, 2.05f), path);
                road.GetComponent<Collider>().enabled = false;
            }
            BuildVillageHouse("Hearth house", center + new Vector3(-7f, 0, -3f), new Color(0.62f, 0.54f, 0.39f), new Color(0.28f, 0.32f, 0.27f), 12f);
            BuildVillageHouse("Apothecary cottage", center + new Vector3(7f, 0, -3f), new Color(0.6f, 0.64f, 0.5f), new Color(0.4f, 0.3f, 0.24f), -10f);
            BuildVillageHouse("Smithy", center + new Vector3(-5f, 0, 8f), new Color(0.55f, 0.57f, 0.49f), new Color(0.25f, 0.29f, 0.29f), 24f);
            BuildVillageHouse("Wayfarer lodge", center + new Vector3(6f, 0, 8f), new Color(0.68f, 0.59f, 0.43f), new Color(0.33f, 0.34f, 0.24f), -20f);
            BuildVillageHouse("Eastwatch cottage", center + new Vector3(15f, 0, -8f), new Color(0.6f, 0.58f, 0.46f), new Color(0.34f, 0.29f, 0.24f), 16f);
            BuildVillageHouse("Westwatch cottage", center + new Vector3(-15f, 0, -8f), new Color(0.58f, 0.62f, 0.51f), new Color(0.29f, 0.34f, 0.29f), -15f);
            BuildVillageHouse("North farmstead", center + new Vector3(14f, 0, 10f), new Color(0.66f, 0.59f, 0.43f), new Color(0.4f, 0.31f, 0.23f), 8f);
            BuildVillageHouse("South farmstead", center + new Vector3(-14f, 0, 10f), new Color(0.59f, 0.61f, 0.5f), new Color(0.29f, 0.33f, 0.3f), -18f);
            NpcActor eloen = CreateNpc("Eloen · Spellkeeper", NpcKind.Spellkeeper, center + new Vector3(-8.4f, 0, -5.4f), new Color(0.34f, 0.37f, 0.62f), new Color(0.71f, 0.78f, 0.94f));
            NpcActor nera = CreateNpc("Nera · Apothecary", NpcKind.Apothecary, center + new Vector3(8.4f, 0, -5.4f), new Color(0.42f, 0.56f, 0.39f), new Color(0.83f, 0.7f, 0.53f));
            NpcActor bram = CreateNpc("Bram · Smith", NpcKind.Smith, center + new Vector3(-8.4f, 0, 10.7f), new Color(0.3f, 0.34f, 0.32f), new Color(0.77f, 0.47f, 0.28f));
            NpcActor tavi = CreateNpc("Tavi · Trader", NpcKind.Trader, center + new Vector3(8.4f, 0, 10.7f), new Color(0.56f, 0.38f, 0.26f), new Color(0.86f, 0.74f, 0.48f));
            List<NpcActor> townfolk = new List<NpcActor> { eloen, nera, bram, tavi };
            string[] residentNames = { "Sera · Weaver", "Orin · Gardener", "Pella · Cook", "Dain · Mason" };
            Vector3[] residentHomes = { center + new Vector3(18f, 0, -8f), center + new Vector3(-18f, 0, -8f), center + new Vector3(18f, 0, 14f), center + new Vector3(-18f, 0, 14f) };
            Color[] residentClothes = { new Color(0.49f, 0.33f, 0.5f), new Color(0.31f, 0.47f, 0.31f), new Color(0.62f, 0.4f, 0.27f), new Color(0.4f, 0.44f, 0.48f) };
            for (int i = 0; i < residentNames.Length; i++)
            {
                Vector3[] route = VillagePatrol(residentHomes[i], 2.7f + (i % 2) * 0.45f, i * 1.15f, 5);
                NpcActor resident = CreateNpc(residentNames[i], NpcKind.Villager, route[0], residentClothes[i], Color.Lerp(residentClothes[i], Color.white, 0.24f));
                townfolk.Add(resident);
                resident.SetVillageRoutine(new NpcActor[0], route);
            }
            NpcActor[] guards = new NpcActor[4];
            string[] guardNames = { "Alden · Gatewatch", "Mave · Rampart Guard", "Rook · Castle Guard", "Tessa · Gatewatch", "Fen · Rampart Guard", "Hollis · Castle Guard", "Bera · Gatewatch", "Corin · Rampart Guard" };
            for (int i = 0; i < guards.Length; i++)
            {
                Vector3[] route = VillageArcPatrol(center, 21.2f, i, guards.Length, 5);
                guards[i] = CreateNpc(guardNames[i], NpcKind.Guard, route[0], new Color(0.26f, 0.34f, 0.38f), new Color(0.69f, 0.59f, 0.34f));
                townfolk.Add(guards[i]);
            }
            NpcActor[] villagers = townfolk.ToArray();
            eloen.SetVillageRoutine(villagers, VillagePatrol(center + new Vector3(-8.4f, 0, -5.4f), 2.6f, 0.15f, 5));
            nera.SetVillageRoutine(villagers, VillagePatrol(center + new Vector3(8.4f, 0, -5.4f), 2.6f, 1.05f, 5));
            bram.SetVillageRoutine(villagers, VillagePatrol(center + new Vector3(-8.4f, 0, 10.7f), 2.6f, 2.1f, 5));
            tavi.SetVillageRoutine(villagers, VillagePatrol(center + new Vector3(8.4f, 0, 10.7f), 2.6f, 2.85f, 5));
            for (int i = 0; i < residentNames.Length; i++)
                townfolk[4 + i].SetVillageRoutine(villagers, VillagePatrol(residentHomes[i], 2.7f + (i % 2) * 0.45f, i * 1.15f, 5));
            for (int i = 0; i < guards.Length; i++)
                guards[i].SetVillageRoutine(villagers, VillageArcPatrol(center, 21.2f, i, guards.Length, 5));
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                Vector3 position = center + new Vector3(Mathf.Cos(angle) * 8.7f, 0, Mathf.Sin(angle) * 8.7f);
                GameObject post = MakePrimitive(PrimitiveType.Cylinder, "Village lantern post", worldRoot, position + Vector3.up * 1.05f, new Vector3(0.13f, 1.05f, 0.13f), ColorMat(new Color(0.29f, 0.22f, 0.15f)));
                GameObject flame = MakePrimitive(PrimitiveType.Sphere, "Warm lantern", worldRoot, position + Vector3.up * 2.1f, new Vector3(0.29f, 0.42f, 0.29f), lantern);
                post.GetComponent<Collider>().enabled = false;
                flame.GetComponent<Collider>().enabled = false;
            }
            CreateCastleAndRamparts(center);
            villageResidents.Clear();
            villageResidents.AddRange(worldRoot.GetComponentsInChildren<NpcActor>());
        }

        private Vector3[] VillagePatrol(Vector3 center, float radius, float startAngle, int count)
        {
            Vector3[] route = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = startAngle + i * Mathf.PI * 2f / count;
                route[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
            }
            return route;
        }

        private Vector3[] VillageArcPatrol(Vector3 center, float radius, int sector, int sectors, int count)
        {
            Vector3[] route = new Vector3[count];
            float middle = sector * Mathf.PI * 2f / sectors;
            float halfArc = Mathf.PI / sectors * 0.78f;
            for (int i = 0; i < count; i++)
            {
                float angle = middle - halfArc + (2f * halfArc * i / Mathf.Max(1, count - 1));
                route[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
            }
            return route;
        }

        private void CreateCastleAndRamparts(Vector3 center)
        {
            Material rampart = ColorMat(new Color(0.39f, 0.45f, 0.44f));
            Material trim = ColorMat(new Color(0.68f, 0.62f, 0.43f));
            GameObject packedWallCheck = Resources.Load<GameObject>("MedievalVillagePack/OBJ/rampart_straight");
            if (packedWallCheck != null)
            {
                const int segments = 20;
                const float radius = 23f;
                for (int i = 0; i < segments; i++)
                {
                    // Keep the north and east road entrances open.
                    if (i == 0 || i == 5) continue;
                    float angle = i * 360f / segments * Mathf.Deg2Rad;
                    Vector3 radial = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    GameObject section = SpawnPackedModel("rampart_straight", worldRoot,
                        center + radial * radius, Quaternion.LookRotation(radial, Vector3.up), new Vector3(0.9f, 1.1f, 1f));
                    AddPackedMeshColliders(section);
                }
                CreateRampartGate(center + new Vector3(0, 0, radius), Vector3.forward, rampart, trim);
                CreateRampartGate(center + new Vector3(radius, 0, 0), Vector3.right, rampart, trim);
            }
            else
            {
                const int segments = 64;
                const float radius = 23f;
                float segmentLength = 2f * Mathf.PI * radius / segments + 0.18f;
                for (int i = 0; i < segments; i++)
                {
                    if (i == 0 || i == 16) continue;
                    float angle = i * 360f / segments * Mathf.Deg2Rad;
                    Vector3 radial = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    Vector3 tangent = new Vector3(Mathf.Cos(angle), 0, -Mathf.Sin(angle));
                    GameObject section = MakePrimitive(PrimitiveType.Cube, "Hollowglen rampart", worldRoot,
                        center + radial * radius + Vector3.up * 2.25f, new Vector3(0.82f, 4.5f, segmentLength), rampart);
                    section.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
                    section.GetComponent<Collider>().enabled = true;
                }
                CreateRampartGate(center + new Vector3(0, 0, radius), Vector3.forward, rampart, trim);
                CreateRampartGate(center + new Vector3(radius, 0, 0), Vector3.right, rampart, trim);
            }

            Vector3 keep = center + new Vector3(0, 0, -13f);
            Transform castleCollisionRoot = new GameObject("Castle keep collision root").transform;
            castleCollisionRoot.SetParent(worldRoot, false);
            castleCollisionRoot.position = keep;
            GameObject packedCastle = SpawnPackedModel("castle_keep", castleCollisionRoot, Vector3.zero, Quaternion.Euler(0, 180f, 0), Vector3.one * 1.18f);
            if (packedCastle != null)
            {
                AddHousePerimeterColliders(castleCollisionRoot, 12.8f, 10.45f, 7.7f, 3.6f, 3.25f);
                GameObject entry = MakePrimitive(PrimitiveType.Cube, "Castle entry path", worldRoot,
                    keep + new Vector3(0, 0.08f, 8f), new Vector3(3.2f, 0.12f, 7f), ColorMat(new Color(0.53f, 0.47f, 0.34f)));
                entry.GetComponent<Collider>().enabled = false;
            }
            else
            {
                Material stone = ColorMat(new Color(0.48f, 0.52f, 0.49f));
                Material roof = ColorMat(new Color(0.23f, 0.31f, 0.34f));
                GameObject plinth = MakePrimitive(PrimitiveType.Cube, "Castle plinth", worldRoot, keep + new Vector3(0, 0.42f, 0), new Vector3(15f, 0.84f, 12f), rampart);
                plinth.GetComponent<Collider>().enabled = false;
                MakePrimitive(PrimitiveType.Cube, "Castle west wall", worldRoot, keep + new Vector3(-6.7f, 4f, 0), new Vector3(1.2f, 7.2f, 10.6f), stone);
                MakePrimitive(PrimitiveType.Cube, "Castle east wall", worldRoot, keep + new Vector3(6.7f, 4f, 0), new Vector3(1.2f, 7.2f, 10.6f), stone);
                MakePrimitive(PrimitiveType.Cube, "Castle rear wall", worldRoot, keep + new Vector3(0, 4f, -4.7f), new Vector3(14f, 7.2f, 1.2f), stone);
                MakePrimitive(PrimitiveType.Cube, "Castle gatehouse left", worldRoot, keep + new Vector3(-4.25f, 4f, 4.7f), new Vector3(5.5f, 7.2f, 1.2f), stone);
                MakePrimitive(PrimitiveType.Cube, "Castle gatehouse right", worldRoot, keep + new Vector3(4.25f, 4f, 4.7f), new Vector3(5.5f, 7.2f, 1.2f), stone);
                MakePrimitive(PrimitiveType.Cube, "Castle gate arch", worldRoot, keep + new Vector3(0, 7.1f, 4.7f), new Vector3(3.1f, 1f, 1.2f), trim);
                MakePrimitive(PrimitiveType.Cube, "Castle roof", worldRoot, keep + new Vector3(0, 8f, 0), new Vector3(14f, 0.8f, 10.5f), roof);
                MakePrimitive(PrimitiveType.Cube, "Castle banner", worldRoot, keep + new Vector3(0, 6.3f, 5.35f), new Vector3(1.15f, 2.1f, 0.12f), ColorMat(new Color(0.53f, 0.25f, 0.2f)));
                for (int side = -1; side <= 1; side += 2)
                    for (int front = -1; front <= 1; front += 2)
                    {
                        Vector3 towerAt = keep + new Vector3(side * 6.8f, 0, front * 4.8f);
                        GameObject tower = MakePrimitive(PrimitiveType.Cylinder, "Castle corner turret", worldRoot, towerAt + Vector3.up * 5f, new Vector3(2.25f, 5f, 2.25f), stone);
                        GameObject cap = MakeCone("Turret roof", worldRoot, towerAt + Vector3.up * 8.3f, new Vector3(2.3f, 2.3f, 2.3f), roof);
                        GameObject lantern = MakePrimitive(PrimitiveType.Sphere, "Turret lantern", worldRoot, towerAt + Vector3.up * 9.2f, Vector3.one * 0.25f, ColorMat(new Color(0.96f, 0.68f, 0.32f), true));
                        tower.GetComponent<Collider>().enabled = false;
                        Collider capCollider = cap.GetComponent<Collider>();
                        if (capCollider != null) capCollider.enabled = false;
                        lantern.GetComponent<Collider>().enabled = false;
                    }
                MakePrimitive(PrimitiveType.Cube, "Castle entry path", worldRoot, keep + new Vector3(0, 0.08f, 8f), new Vector3(3.2f, 0.12f, 7f), ColorMat(new Color(0.53f, 0.47f, 0.34f))).GetComponent<Collider>().enabled = false;
            }
        }
        private void CreateRampartGate(Vector3 at, Vector3 outward, Material stone, Material trim)
        {
            Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 postAt = at + right * (side * 1.8f);
                MakePrimitive(PrimitiveType.Cube, "Rampart gatehouse", worldRoot, postAt + Vector3.up * 2.6f, new Vector3(1.1f, 5.2f, 2.2f), stone);
                MakePrimitive(PrimitiveType.Cube, "Gatehouse cap", worldRoot, postAt + Vector3.up * 5.4f, new Vector3(1.65f, 0.35f, 2.65f), trim);
                GameObject lamp = MakePrimitive(PrimitiveType.Sphere, "Gatehouse lantern", worldRoot, postAt + Vector3.up * 4.8f, Vector3.one * 0.26f, ColorMat(new Color(1f, 0.7f, 0.32f), true));
                lamp.GetComponent<Collider>().enabled = false;
            }
            MakePrimitive(PrimitiveType.Cube, "Open rampart gate lintel", worldRoot, at + Vector3.up * 5.2f, new Vector3(5.2f, 0.45f, 1.3f), trim);
        }

        private void CreateVillageAltar(Vector3 center)
        {
            altarRespawnPoint = center + new Vector3(0, 0, 3.25f);
            Material stone = ColorMat(new Color(0.44f, 0.5f, 0.47f));
            Material rune = ColorMat(new Color(0.35f, 0.82f, 0.9f), true);
            GameObject baseRing = MakePrimitive(PrimitiveType.Cylinder, "Hearthward altar base", worldRoot, center + Vector3.up * 0.12f, new Vector3(3.4f, 0.12f, 3.4f), stone);
            GameObject upperRing = MakePrimitive(PrimitiveType.Cylinder, "Hearthward altar crown", worldRoot, center + Vector3.up * 0.28f, new Vector3(2.35f, 0.1f, 2.35f), ColorMat(new Color(0.58f, 0.6f, 0.51f)));
            GameObject heart = MakePrimitive(PrimitiveType.Capsule, "Village waystone", worldRoot, center + Vector3.up * 0.92f, new Vector3(0.34f, 0.72f, 0.34f), rune);
            heart.transform.rotation = Quaternion.Euler(0, 0, 11f);
            MakeCone("Waystone crown", worldRoot, center + Vector3.up * 1.85f, new Vector3(0.74f, 1.15f, 0.74f), rune);
            GameObject glyph = MakePrimitive(PrimitiveType.Cube, "Waystone sigil", worldRoot, center + new Vector3(0, 0.83f, 0.34f), new Vector3(0.11f, 0.53f, 0.035f), ColorMat(new Color(0.87f, 0.93f, 0.71f), true));
            glyph.transform.rotation = Quaternion.Euler(0, 28f, 18f);
            baseRing.GetComponent<Collider>().enabled = false;
            upperRing.GetComponent<Collider>().enabled = false;
            heart.GetComponent<Collider>().enabled = false;
            glyph.GetComponent<Collider>().enabled = false;
            Light glow = new GameObject("Hearthward glow").AddComponent<Light>();
            glow.transform.SetParent(worldRoot, false);
            glow.transform.position = center + Vector3.up * 1.25f;
            glow.type = LightType.Point;
            glow.color = new Color(0.42f, 0.81f, 0.94f);
            glow.intensity = 1.8f;
            glow.range = 8f;
        }

        private void BuildVillageHouse(string label, Vector3 at, Color wall, Color roof, float yaw)
        {
            Transform house = new GameObject(label).transform;
            house.SetParent(worldRoot, false);
            house.position = at;
            house.rotation = Quaternion.Euler(0, yaw, 0);

            string assetName = label == "Hearth house" || label == "Wayfarer lodge"
                ? "house_large_tavern"
                : label == "Smithy" || label.Contains("watch")
                    ? "house_stone_cottage"
                    : "house_timber_cottage";
            float modelScale = assetName == "house_large_tavern" ? 0.72f : 1f;
            GameObject packedHouse = SpawnPackedModel(assetName, house, Vector3.zero, Quaternion.identity, Vector3.one * modelScale);
            if (packedHouse != null)
            {
                float width = assetName == "house_large_tavern" ? 4.464f : assetName == "house_stone_cottage" ? 4.8f : 4.4f;
                float depth = assetName == "house_large_tavern" ? 3.571f : assetName == "house_stone_cottage" ? 3.84f : 3.52f;
                float wallHeight = assetName == "house_large_tavern" ? 2.592f : assetName == "house_stone_cottage" ? 3.2f : 3f;
                AddHousePerimeterColliders(house, width, depth, wallHeight, 1.3f, 2.2f, -1f);
                CreateHouseLootChest(house, label);
                return;
            }

            Material walls = ColorMat(wall);
            Material roofMat = ColorMat(roof);
            DecorPart(PrimitiveType.Cube, "Stone foundation", house, new Vector3(0, 0.18f, 0), new Vector3(5.3f, 0.35f, 4.4f), ColorMat(new Color(0.4f, 0.43f, 0.38f)));
            HouseWall("Left wall", house, new Vector3(-2.37f, 1.38f, 0), new Vector3(0.18f, 2.2f, 3.9f), walls);
            HouseWall("Right wall", house, new Vector3(2.37f, 1.38f, 0), new Vector3(0.18f, 2.2f, 3.9f), walls);
            HouseWall("Back wall", house, new Vector3(0, 1.38f, -1.95f), new Vector3(4.8f, 2.2f, 0.18f), walls);
            HouseWall("Front wall left", house, new Vector3(-1.58f, 1.38f, 1.95f), new Vector3(1.64f, 2.2f, 0.18f), walls);
            HouseWall("Front wall right", house, new Vector3(1.58f, 1.38f, 1.95f), new Vector3(1.64f, 2.2f, 0.18f), walls);
            HouseWall("Door lintel", house, new Vector3(0, 2.35f, 1.95f), new Vector3(1.52f, 0.26f, 0.18f), walls);
            DecorPart(PrimitiveType.Cube, "Door frame", house, new Vector3(-0.58f, 1.04f, 2.07f), new Vector3(0.12f, 1.95f, 0.14f), ColorMat(new Color(0.32f, 0.21f, 0.13f)));
            DecorPart(PrimitiveType.Cube, "Door frame", house, new Vector3(0.58f, 1.04f, 2.07f), new Vector3(0.12f, 1.95f, 0.14f), ColorMat(new Color(0.32f, 0.21f, 0.13f)));
            DecorPart(PrimitiveType.Cube, "Open walnut door", house, new Vector3(0.67f, 1.02f, 2.03f), new Vector3(0.68f, 1.78f, 0.11f), ColorMat(new Color(0.28f, 0.18f, 0.11f)));
            DecorPart(PrimitiveType.Sphere, "Door handle", house, new Vector3(0.4f, 1.06f, 2.11f), new Vector3(0.07f, 0.07f, 0.07f), ColorMat(new Color(0.9f, 0.65f, 0.25f), true));
            DecorPart(PrimitiveType.Cube, "Amber window", house, new Vector3(-1.4f, 1.55f, 2.01f), new Vector3(0.8f, 0.68f, 0.08f), ColorMat(new Color(0.95f, 0.66f, 0.35f), true));
            DecorPart(PrimitiveType.Cube, "Amber window", house, new Vector3(1.4f, 1.55f, 2.01f), new Vector3(0.8f, 0.68f, 0.08f), ColorMat(new Color(0.95f, 0.66f, 0.35f), true));
            GameObject roofLeft = DecorPart(PrimitiveType.Cube, "Gabled roof", house, new Vector3(-1.15f, 3.09f, 0), new Vector3(2.8f, 0.22f, 4.6f), roofMat);
            GameObject roofRight = DecorPart(PrimitiveType.Cube, "Gabled roof", house, new Vector3(1.15f, 3.09f, 0), new Vector3(2.8f, 0.22f, 4.6f), roofMat);
            roofLeft.transform.localRotation = Quaternion.Euler(0, 0, 26f);
            roofRight.transform.localRotation = Quaternion.Euler(0, 0, -26f);
            DecorPart(PrimitiveType.Cube, "Chimney", house, new Vector3(-1.5f, 3.12f, -0.9f), new Vector3(0.55f, 1.2f, 0.55f), ColorMat(new Color(0.45f, 0.32f, 0.25f)));
            DecorPart(PrimitiveType.Cube, "Hearth rug", house, new Vector3(-0.45f, 0.39f, -0.15f), new Vector3(1.9f, 0.035f, 1.55f), ColorMat(new Color(0.48f, 0.25f, 0.2f)));
            DecorPart(PrimitiveType.Cube, "Oak table", house, new Vector3(-1.25f, 0.76f, -0.75f), new Vector3(1.1f, 0.12f, 0.72f), ColorMat(new Color(0.37f, 0.23f, 0.13f)));
            for (int leg = 0; leg < 4; leg++)
            {
                Vector3 offset = new Vector3((leg % 2 == 0 ? -0.43f : 0.43f), 0.55f, (leg < 2 ? -0.26f : 0.26f));
                DecorPart(PrimitiveType.Cube, "Table leg", house, new Vector3(-1.25f, 0, -0.75f) + offset, new Vector3(0.1f, 0.5f, 0.1f), ColorMat(new Color(0.29f, 0.18f, 0.11f)));
            }
            CreateHouseLootChest(house, label);
        }
        private void HouseWall(string label, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            MakePrimitive(PrimitiveType.Cube, label, parent, position, size, material);
        }

        private void CreateHouseLootChest(Transform house, string houseName)
        {
            Transform chest = new GameObject("Supplies · " + houseName).transform;
            chest.SetParent(house, false);
            chest.localPosition = new Vector3(1.42f, 0.12f, -0.8f);
            Material wood = ColorMat(new Color(0.34f, 0.21f, 0.12f));
            Material band = ColorMat(new Color(0.73f, 0.52f, 0.24f), true);
            GameObject body = MakePrimitive(PrimitiveType.Cube, "Chest body", chest, new Vector3(0, 0.22f, 0), new Vector3(0.74f, 0.42f, 0.5f), wood);
            GameObject strap = MakePrimitive(PrimitiveType.Cube, "Chest brass band", chest, new Vector3(0, 0.24f, 0.255f), new Vector3(0.12f, 0.42f, 0.025f), band);
            Transform lid = MakePrimitive(PrimitiveType.Cube, "Chest lid", chest, new Vector3(0, 0.47f, -0.02f), new Vector3(0.78f, 0.14f, 0.56f), wood).transform;
            body.GetComponent<Collider>().enabled = false;
            strap.GetComponent<Collider>().enabled = false;
            lid.GetComponent<Collider>().enabled = false;
            LootChestActor actor = chest.gameObject.AddComponent<LootChestActor>();
            bool opened = World.openedChests != null && World.openedChests.Contains(houseName);
            actor.Initialize(houseName, opened, lid);
        }

        private GameObject DecorPart(PrimitiveType type, string label, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = MakePrimitive(type, label, parent, position, scale, material);
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            return part;
        }

        private NpcActor CreateNpc(string displayName, NpcKind kind, Vector3 at, Color clothing, Color accent)
        {
            GameObject npc = new GameObject(displayName);
            npc.transform.SetParent(worldRoot, false);
            npc.transform.position = at;
            int palette = Mathf.Abs(Mathf.RoundToInt(at.x * 31f + at.z * 17f)) % 2;
            string packedNpcName = palette == 0 ? "villager_blue_tunic" : "villager_red_tunic";
            GameObject packedNpc = SpawnPackedModel(packedNpcName, npc.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.72f);
            if (packedNpc != null)
            {
                NpcActor packedActor = npc.AddComponent<NpcActor>();
                packedActor.Initialize(this, displayName, kind);
                packedActor.SetPackedVisual(packedNpc.transform);
                return packedActor;
            }
            DecorPart(PrimitiveType.Capsule, "Travel coat", npc.transform, new Vector3(0, 0.85f, 0), new Vector3(0.72f, 0.72f, 0.62f), ColorMat(clothing));
            DecorPart(PrimitiveType.Sphere, "Head", npc.transform, new Vector3(0, 1.83f, 0), new Vector3(0.58f, 0.64f, 0.58f), ColorMat(new Color(0.74f, 0.57f, 0.42f)));
            DecorPart(PrimitiveType.Sphere, "Hood", npc.transform, new Vector3(0, 2.15f, -0.18f), new Vector3(0.68f, 0.4f, 0.58f), ColorMat(accent));
            Material skin = ColorMat(new Color(0.74f, 0.57f, 0.42f));
            Material dark = ColorMat(new Color(0.12f, 0.15f, 0.14f));
            Transform leftLeg = null, rightLeg = null, leftArm = null, rightArm = null;
            for (int side = -1; side <= 1; side += 2)
            {
                DecorPart(PrimitiveType.Sphere, "Eye", npc.transform, new Vector3(side * 0.12f, 1.87f, 0.27f), new Vector3(0.07f, 0.07f, 0.05f), dark);
                Transform arm = DecorPart(PrimitiveType.Capsule, "Sleeve", npc.transform, new Vector3(side * 0.49f, 1.03f, 0.02f), new Vector3(0.18f, 0.35f, 0.18f), ColorMat(clothing * 0.88f)).transform;
                Transform leg = DecorPart(PrimitiveType.Capsule, "Trouser leg", npc.transform, new Vector3(side * 0.2f, 0.3f, 0), new Vector3(0.24f, 0.32f, 0.24f), ColorMat(new Color(0.27f, 0.29f, 0.25f))).transform;
                DecorPart(PrimitiveType.Cube, "Leather boot", npc.transform, new Vector3(side * 0.2f, 0.08f, 0.08f), new Vector3(0.3f, 0.16f, 0.42f), ColorMat(new Color(0.28f, 0.18f, 0.12f)));
                if (side < 0) { leftLeg = leg; leftArm = arm; }
                else { rightLeg = leg; rightArm = arm; }
            }
            DecorPart(PrimitiveType.Sphere, "Nose", npc.transform, new Vector3(0, 1.78f, 0.3f), new Vector3(0.11f, 0.12f, 0.13f), skin);
            DecorPart(PrimitiveType.Cube, "Satchel", npc.transform, new Vector3(0.45f, 0.72f, -0.12f), new Vector3(0.27f, 0.4f, 0.32f), ColorMat(new Color(0.34f, 0.22f, 0.13f)));
            if (kind == NpcKind.Spellkeeper)
            {
                DecorPart(PrimitiveType.Cylinder, "Runed staff", npc.transform, new Vector3(-0.7f, 0.94f, 0.02f), new Vector3(0.055f, 0.82f, 0.055f), ColorMat(new Color(0.3f, 0.2f, 0.13f)));
                DecorPart(PrimitiveType.Sphere, "Staff gem", npc.transform, new Vector3(-0.7f, 1.84f, 0.02f), new Vector3(0.22f, 0.25f, 0.22f), ColorMat(new Color(0.55f, 0.77f, 0.95f), true));
            }
            else if (kind == NpcKind.Apothecary)
            {
                DecorPart(PrimitiveType.Capsule, "Potion vial", npc.transform, new Vector3(0.48f, 0.83f, 0.26f), new Vector3(0.14f, 0.24f, 0.14f), ColorMat(new Color(0.74f, 0.35f, 0.5f), true));
            }
            else if (kind == NpcKind.Smith)
            {
                DecorPart(PrimitiveType.Cube, "Forging hammer handle", npc.transform, new Vector3(-0.62f, 0.83f, 0.12f), new Vector3(0.1f, 0.63f, 0.12f), ColorMat(new Color(0.32f, 0.2f, 0.12f)));
                DecorPart(PrimitiveType.Cube, "Forging hammer head", npc.transform, new Vector3(-0.62f, 1.22f, 0.12f), new Vector3(0.38f, 0.2f, 0.26f), ColorMat(new Color(0.43f, 0.49f, 0.48f)));
            }
            else if (kind == NpcKind.Guard)
            {
                Material armor = ColorMat(new Color(0.38f, 0.46f, 0.48f));
                Material wood = ColorMat(new Color(0.32f, 0.2f, 0.12f));
                Material brass = ColorMat(new Color(0.81f, 0.66f, 0.36f));
                DecorPart(PrimitiveType.Cube, "Rampart cuirass", npc.transform, new Vector3(0, 1.14f, 0.24f), new Vector3(0.54f, 0.58f, 0.2f), armor);
                DecorPart(PrimitiveType.Capsule, "Guard helm", npc.transform, new Vector3(0, 2.08f, 0), new Vector3(0.36f, 0.31f, 0.36f), armor);
                DecorPart(PrimitiveType.Cube, "Helm brow", npc.transform, new Vector3(0, 1.98f, 0.27f), new Vector3(0.41f, 0.07f, 0.1f), ColorMat(new Color(0.77f, 0.62f, 0.31f), true));
                DecorPart(PrimitiveType.Cylinder, "Guard spear haft", npc.transform, new Vector3(-0.68f, 1.33f, 0.18f), new Vector3(0.045f, 0.9f, 0.045f), wood).transform.localRotation = Quaternion.Euler(0, 0, -8f);
                DecorPart(PrimitiveType.Capsule, "Guard spear point", npc.transform, new Vector3(-0.8f, 2.24f, 0.18f), new Vector3(0.09f, 0.22f, 0.09f), brass);
                DecorPart(PrimitiveType.Cube, "Rampart shield", npc.transform, new Vector3(0.58f, 1.02f, 0.28f), new Vector3(0.35f, 0.62f, 0.12f), ColorMat(new Color(0.23f, 0.35f, 0.35f)));
                DecorPart(PrimitiveType.Sphere, "Shield crest", npc.transform, new Vector3(0.58f, 1.04f, 0.35f), new Vector3(0.16f, 0.2f, 0.06f), ColorMat(new Color(0.91f, 0.7f, 0.39f), true));
            }
            else
            {
                DecorPart(PrimitiveType.Cube, "Pack roll", npc.transform, new Vector3(0, 1.16f, -0.39f), new Vector3(0.66f, 0.28f, 0.25f), ColorMat(new Color(0.56f, 0.38f, 0.22f)));
            }
            NpcActor actor = npc.AddComponent<NpcActor>();
            actor.Initialize(this, displayName, kind);
            actor.SetLimbRig(leftLeg, rightLeg, leftArm, rightArm);
            return actor;
        }

        private void CreateEnemyCamps()
        {
            EnemyKind[] kinds = { EnemyKind.Bogling, EnemyKind.AshHound, EnemyKind.HollowWisp };
            System.Random random = new System.Random(World.seed ^ 0xE11E);
            List<Vector2> habitats = new List<Vector2>();
            for (int attempt = 0; attempt < 240 && habitats.Count < 12; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 13f + (float)random.NextDouble() * 27f;
                Vector2 point = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                if (Mathf.Abs(point.x) > 38f || Mathf.Abs(point.y) > 38f) continue;
                if (Vector2.Distance(point, WorldGenerator.VillageCenter) < 14f || Vector2.Distance(point, new Vector2(0, 25f)) < 10f) continue;
                bool crowded = false;
                for (int i = 0; i < habitats.Count; i++)
                    if (Vector2.Distance(point, habitats[i]) < 10f) { crowded = true; break; }
                if (crowded) continue;
                habitats.Add(point);
                GameObject zone = new GameObject("Wild encounter habitat");
                zone.transform.SetParent(worldRoot, false);
                zone.transform.position = new Vector3(point.x, 0, point.y);
                EnemyKind kind = kinds[random.Next(kinds.Length)];
                zone.AddComponent<EnemySpawnPoint>().Initialize(this, kind, random.Next(100) < 24 ? 2 : 1);
            }
        }

        private void CreateWorldDetails()
        {
            System.Random random = new System.Random(World.seed ^ 0xA11CE);
            for (int i = 0; i < 32; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 10f + (float)random.NextDouble() * 23f;
                Vector3 at = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                if (WorldGenerator.IsReserved(at.x, at.z)) continue;
                if (i % 7 == 0)
                {
                    GameObject log = MakePrimitive(PrimitiveType.Cylinder, "Fallen woodland log", worldRoot, at + new Vector3(0, 0.27f, 0), new Vector3(0.27f, 1.25f, 0.27f), ColorMat(new Color(0.34f, 0.24f, 0.16f)));
                    log.transform.rotation = Quaternion.Euler(0, (float)random.NextDouble() * 360f, 82f + (float)random.NextDouble() * 10f);
                    log.GetComponent<Collider>().enabled = false;
                    GameObject brokenEnd = MakePrimitive(PrimitiveType.Cylinder, "Fresh broken wood", worldRoot, log.transform.position + log.transform.up * 1.22f, new Vector3(0.19f, 0.08f, 0.19f), ColorMat(new Color(0.62f, 0.46f, 0.29f)));
                    brokenEnd.transform.rotation = log.transform.rotation;
                    brokenEnd.GetComponent<Collider>().enabled = false;
                }
                else if (i % 3 == 0)
                {
                    Material stone = ColorMat(new Color(0.43f, 0.46f, 0.41f));
                    GameObject rock = MakePrimitive(PrimitiveType.Sphere, "Mossy boulder", worldRoot, at + Vector3.up * 0.38f, new Vector3(1.1f, 0.75f, 0.9f), stone);
                    ApplyRockSilhouette(rock, i);
                    rock.transform.rotation = Quaternion.Euler((float)random.NextDouble() * 9f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 8f - 4f);
                    rock.GetComponent<Collider>().enabled = false;
                    for (int fragment = 0; fragment < 3; fragment++)
                    {
                        float fragmentAngle = fragment * 2.1f;
                        Vector3 fragmentPos = at + new Vector3(Mathf.Cos(fragmentAngle) * 0.82f, 0.2f + fragment * 0.04f, Mathf.Sin(fragmentAngle) * 0.72f);
                        GameObject chip = MakePrimitive(PrimitiveType.Sphere, "Loose stone fragment", worldRoot, fragmentPos,
                            new Vector3(0.48f, 0.35f, 0.42f), fragment == 1 ? ColorMat(new Color(0.52f, 0.53f, 0.46f)) : stone);
                        ApplyRockSilhouette(chip, fragment + i);
                        chip.GetComponent<Collider>().enabled = false;
                    }
                    GameObject moss = MakePrimitive(PrimitiveType.Sphere, "Boulder moss patch", worldRoot, at + new Vector3(0.08f, 0.84f, -0.16f), new Vector3(0.58f, 0.13f, 0.45f), ColorMat(new Color(0.27f, 0.4f, 0.26f)));
                    moss.GetComponent<Collider>().enabled = false;
                }
                else
                {
                    Material[] fernMats = { ColorMat(new Color(0.24f, 0.38f, 0.24f)), ColorMat(new Color(0.34f, 0.48f, 0.29f)), ColorMat(new Color(0.27f, 0.43f, 0.3f)) };
                    for (int leaf = 0; leaf < 6; leaf++)
                    {
                        float leafAngle = leaf * 60f;
                        Vector3 offset = at + new Vector3(Mathf.Cos(leafAngle * Mathf.Deg2Rad) * 0.15f, 0.34f, Mathf.Sin(leafAngle * Mathf.Deg2Rad) * 0.15f);
                        GameObject frond = MakePrimitive(PrimitiveType.Capsule, "Fern frond", worldRoot, offset,
                            new Vector3(0.13f, 0.56f + (leaf % 3) * 0.12f, 0.13f), fernMats[leaf % fernMats.Length]);
                        frond.transform.rotation = Quaternion.Euler(-20f, leafAngle, 53f + (leaf % 2) * 7f);
                        frond.GetComponent<Collider>().enabled = false;
                    }
                }
            }
        }

        private void CreatePortal()
        {
            portal = new GameObject("The Rift Gate");
            portal.transform.SetParent(worldRoot, false);
            portal.transform.position = portalPosition;
            GameObject left = MakePrimitive(PrimitiveType.Cylinder, "Gate pillar", portal.transform, new Vector3(-1.25f, 1.25f, 0), new Vector3(0.32f, 1.35f, 0.32f), ColorMat(new Color(0.36f, 0.39f, 0.34f)));
            GameObject right = MakePrimitive(PrimitiveType.Cylinder, "Gate pillar", portal.transform, new Vector3(1.25f, 1.25f, 0), new Vector3(0.32f, 1.35f, 0.32f), ColorMat(new Color(0.36f, 0.39f, 0.34f)));
            GameObject arch = MakePrimitive(PrimitiveType.Cube, "Gate lintel", portal.transform, new Vector3(0, 2.65f, 0), new Vector3(2.9f, 0.32f, 0.4f), ColorMat(new Color(0.44f, 0.4f, 0.3f)));
            GameObject rune = MakePrimitive(PrimitiveType.Sphere, "Gate rune", portal.transform, new Vector3(0, 1.3f, 0), new Vector3(1.35f, 1.65f, 0.25f), ColorMat(new Color(0.25f, 0.86f, 0.77f), true));
            left.GetComponent<Collider>().enabled = false; right.GetComponent<Collider>().enabled = false;
            arch.GetComponent<Collider>().enabled = false; rune.GetComponent<Collider>().enabled = false;
        }

        private void CreateResource(ResourceRecord record, Transform chunkParent = null)
        {
            Vector3 pos = new Vector3(record.x, 0, record.z);
            Transform parent = chunkParent != null ? chunkParent : resourceRoot;
            Color green = new Color(0.19f, 0.35f, 0.25f);
            GameObject root = new GameObject(NodeLabel(record.kind));
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            GameObject visual;
            switch (record.kind)
            {
                case NodeKind.Tree:
                    Material treeBark = ColorMat(new Color(0.36f, 0.24f, 0.15f));
                    Material[] treeLeaves = { ColorMat(green), ColorMat(green + new Color(0.04f, 0.03f, 0)), ColorMat(green + new Color(0.09f, 0.05f, 0)) };
                    int treeSeed = Mathf.RoundToInt(record.x * 673f + record.z * 991f);
                    CreatePineVisual(root.transform, Vector3.zero, 4.9f, new System.Random(treeSeed), treeBark, treeLeaves);
                    visual = new GameObject("Tree gathering target");
                    visual.transform.SetParent(root.transform, false);
                    visual.transform.localPosition = new Vector3(0, 1.2f, 0);
                    break;
                case NodeKind.Boulder:
                    Material stone = ColorMat(new Color(0.49f, 0.51f, 0.45f));
                    visual = SpawnPackedModel("rock_boulder", root.transform, new Vector3(0, 0.03f, 0), Quaternion.Euler(4f, 29f, -3f), Vector3.one * 0.85f);
                    if (visual == null)
                    {
                        visual = MakePrimitive(PrimitiveType.Sphere, "Boulder", root.transform, new Vector3(0, 0.53f, 0), new Vector3(1.55f, 0.95f, 1.38f), stone);
                        ApplyRockSilhouette(visual, Mathf.RoundToInt(record.x * 17f + record.z * 11f));
                        visual.transform.rotation = Quaternion.Euler(4f, 29f, -3f);
                        visual.GetComponent<Collider>().enabled = false;
                        GameObject shoulder = MakePrimitive(PrimitiveType.Sphere, "Boulder shoulder", root.transform, new Vector3(-0.62f, 0.62f, 0.24f), new Vector3(0.84f, 0.76f, 0.78f), ColorMat(new Color(0.44f, 0.47f, 0.42f)));
                        ApplyRockSilhouette(shoulder, 2);
                        shoulder.transform.rotation = Quaternion.Euler(-5f, 21f, 8f);
                        shoulder.GetComponent<Collider>().enabled = false;
                        GameObject pebble = MakePrimitive(PrimitiveType.Sphere, "Stone fragment", root.transform, new Vector3(-0.86f, 0.31f, 0.56f), new Vector3(0.5f, 0.35f, 0.48f), ColorMat(new Color(0.56f, 0.56f, 0.49f)));
                        ApplyRockSilhouette(pebble, 3);
                        pebble.GetComponent<Collider>().enabled = false;
                        GameObject moss = MakePrimitive(PrimitiveType.Sphere, "Boulder moss", root.transform, new Vector3(0.15f, 1.06f, -0.1f), new Vector3(0.66f, 0.16f, 0.5f), ColorMat(new Color(0.26f, 0.4f, 0.25f)));
                        moss.GetComponent<Collider>().enabled = false;
                    }
                    break;
                case NodeKind.IronVein:
                    visual = SpawnPackedModel("rock_boulder", root.transform, new Vector3(0, 0.03f, 0), Quaternion.identity, Vector3.one * 0.78f);
                    if (visual == null)
                    {
                        visual = MakePrimitive(PrimitiveType.Sphere, "Iron seam", root.transform, new Vector3(0, 0.55f, 0), new Vector3(1.35f, 1.0f, 1.4f), ColorMat(new Color(0.41f, 0.42f, 0.43f)));
                        ApplyRockSilhouette(visual, 1);
                    }
                    GameObject glint = MakePrimitive(PrimitiveType.Cube, "Iron seam glint", root.transform, new Vector3(0.16f, 0.62f, -0.42f), new Vector3(0.5f, 0.16f, 0.18f), ColorMat(new Color(0.82f, 0.72f, 0.47f), true));
                    glint.GetComponent<Collider>().enabled = false;
                    break;
                case NodeKind.CrystalCluster:
                    visual = MakePrimitive(PrimitiveType.Capsule, "Crystal", root.transform, new Vector3(-0.27f, 0.85f, 0), new Vector3(0.35f, 1.05f, 0.35f), ColorMat(new Color(0.39f, 0.71f, 0.79f), true));
                    visual.GetComponent<Collider>().enabled = false;
                    GameObject tall = MakePrimitive(PrimitiveType.Capsule, "Tall crystal", root.transform, new Vector3(0.38f, 0.62f, 0.05f), new Vector3(0.28f, 0.86f, 0.28f), ColorMat(new Color(0.5f, 0.79f, 0.81f), true));
                    tall.transform.rotation = Quaternion.Euler(0, 18, 14);
                    tall.GetComponent<Collider>().enabled = false;
                    GameObject small = MakePrimitive(PrimitiveType.Capsule, "Crystal shard", root.transform, new Vector3(0.42f, 0.4f, -0.35f), new Vector3(0.26f, 0.56f, 0.26f), ColorMat(new Color(0.33f, 0.61f, 0.77f), true));
                    small.transform.rotation = Quaternion.Euler(0, 0, -22);
                    small.GetComponent<Collider>().enabled = false;
                    visual = MakePrimitive(PrimitiveType.Sphere, "Crystal base", root.transform, new Vector3(0, 0.22f, 0), new Vector3(1.05f, 0.34f, 0.85f), ColorMat(new Color(0.24f, 0.48f, 0.59f)));
                    break;
                case NodeKind.CopperVein:
                    visual = SpawnPackedModel("rock_boulder", root.transform, new Vector3(0, 0.03f, 0), Quaternion.identity, Vector3.one * 0.78f);
                    if (visual == null)
                    {
                        visual = MakePrimitive(PrimitiveType.Sphere, "Copper-bearing stone", root.transform, new Vector3(0, 0.48f, 0), new Vector3(1.5f, 0.9f, 1.35f), ColorMat(new Color(0.35f, 0.39f, 0.37f)));
                        ApplyRockSilhouette(visual, 2);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 91f * Mathf.Deg2Rad;
                        GameObject ore = MakePrimitive(PrimitiveType.Cube, "Copper seam", root.transform, new Vector3(Mathf.Cos(a) * 0.4f, 0.56f + (i % 2) * 0.18f, Mathf.Sin(a) * 0.43f), new Vector3(0.36f, 0.18f, 0.14f), ColorMat(new Color(0.82f, 0.39f, 0.2f), true));
                        ore.transform.localRotation = Quaternion.Euler(0, i * 37f, i % 2 == 0 ? 18f : -14f);
                        ore.GetComponent<Collider>().enabled = false;
                    }
                    break;
                case NodeKind.CoalSeam:
                    visual = SpawnPackedModel("rock_boulder", root.transform, new Vector3(0, 0.03f, 0), Quaternion.identity, Vector3.one * 0.78f);
                    if (visual == null)
                    {
                        visual = MakePrimitive(PrimitiveType.Sphere, "Coal seam rock", root.transform, new Vector3(0, 0.46f, 0), new Vector3(1.48f, 0.86f, 1.34f), ColorMat(new Color(0.27f, 0.3f, 0.29f)));
                        ApplyRockSilhouette(visual, 3);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        GameObject coal = MakePrimitive(PrimitiveType.Sphere, "Coal shard", root.transform, new Vector3(Mathf.Sin(i * 2.1f) * 0.48f, 0.46f + (i % 3) * 0.14f, Mathf.Cos(i * 2.1f) * 0.42f), new Vector3(0.3f, 0.23f, 0.34f), ColorMat(new Color(0.09f, 0.12f, 0.12f)));
                        ApplyRockSilhouette(coal, i);
                        coal.GetComponent<Collider>().enabled = false;
                    }
                    break;
                case NodeKind.AmberCluster:
                    visual = MakePrimitive(PrimitiveType.Sphere, "Amber bed", root.transform, new Vector3(0, 0.25f, 0), new Vector3(1.15f, 0.35f, 0.98f), ColorMat(new Color(0.4f, 0.3f, 0.2f)));
                    for (int i = 0; i < 4; i++)
                    {
                        GameObject shard = MakePrimitive(PrimitiveType.Capsule, "Amber shard", root.transform, new Vector3(Mathf.Cos(i * 1.57f) * 0.36f, 0.55f + (i % 2) * 0.13f, Mathf.Sin(i * 1.57f) * 0.32f), new Vector3(0.28f, 0.62f + (i % 2) * 0.18f, 0.28f), ColorMat(new Color(0.98f, 0.61f, 0.2f), true));
                        shard.transform.localRotation = Quaternion.Euler(0, i * 47f, i % 2 == 0 ? 12f : -18f);
                        shard.GetComponent<Collider>().enabled = false;
                    }
                    break;
                case NodeKind.MooncapPatch:
                    visual = MakePrimitive(PrimitiveType.Sphere, "Mooncap moss", root.transform, new Vector3(0, 0.22f, 0), new Vector3(1.2f, 0.3f, 1.1f), ColorMat(new Color(0.26f, 0.4f, 0.3f)));
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.256f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * (0.18f + (i % 2) * 0.23f), 0, Mathf.Sin(a) * (0.18f + (i % 2) * 0.23f));
                        GameObject stem = MakePrimitive(PrimitiveType.Capsule, "Mooncap stem", root.transform, p + Vector3.up * 0.36f, new Vector3(0.13f, 0.42f + (i % 2) * 0.12f, 0.13f), ColorMat(new Color(0.78f, 0.77f, 0.57f)));
                        stem.GetComponent<Collider>().enabled = false;
                        GameObject cap = MakePrimitive(PrimitiveType.Sphere, "Mooncap", root.transform, p + Vector3.up * (0.67f + (i % 2) * 0.12f), new Vector3(0.42f, 0.2f, 0.42f), ColorMat(new Color(0.69f, 0.43f, 0.65f), true));
                        cap.GetComponent<Collider>().enabled = false;
                    }
                    break;
                default:
                    visual = MakePrimitive(PrimitiveType.Sphere, "Brush", root.transform, new Vector3(0, 0.43f, 0), new Vector3(1.2f, 0.72f, 1.05f), ColorMat(new Color(0.47f, 0.53f, 0.34f)));
                    break;
            }
            SphereCollider collider = visual.AddComponent<SphereCollider>();
            collider.radius = record.kind == NodeKind.Boulder || record.kind == NodeKind.IronVein || record.kind == NodeKind.CopperVein || record.kind == NodeKind.CoalSeam ? 0.82f : 0.7f;
            collider.center = record.kind == NodeKind.Boulder || record.kind == NodeKind.IronVein || record.kind == NodeKind.CopperVein || record.kind == NodeKind.CoalSeam
                ? new Vector3(0, 0.65f, 0)
                : Vector3.zero;
            ResourceNode node = root.AddComponent<ResourceNode>();
            node.Initialize(this, record);
        }

        private string NodeLabel(NodeKind kind) => ResourceNode.KindName(kind);

        private GameObject SpawnPackedModel(string assetName, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            GameObject prefab = Resources.Load<GameObject>("MedievalVillagePack/OBJ/" + assetName);
            if (prefab == null) return null;
            GameObject model = Instantiate(prefab, parent, false);
            model.name = assetName;
            model.transform.localPosition = localPosition;
            model.transform.localRotation = localRotation;
            model.transform.localScale = localScale;
            return model;
        }

        private void AddPackedMeshColliders(GameObject root)
        {
            if (root == null) return;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
                MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
            }
        }

        private void AddHousePerimeterColliders(Transform house, float width, float depth, float wallHeight, float doorwayWidth, float doorwayHeight, float frontZSign = 1f)
        {
            float thickness = 0.2f;
            float halfWidth = width * 0.5f;
            float halfDepth = depth * 0.5f;
            float wallCenter = wallHeight * 0.5f;
            float frontZ = frontZSign * (halfDepth - thickness * 0.5f);
            float backZ = -frontZ;
            AddHouseWallCollider(house, "House west wall collision", new Vector3(-halfWidth + thickness * 0.5f, wallCenter, 0), new Vector3(thickness, wallHeight, depth));
            AddHouseWallCollider(house, "House east wall collision", new Vector3(halfWidth - thickness * 0.5f, wallCenter, 0), new Vector3(thickness, wallHeight, depth));
            AddHouseWallCollider(house, "House rear wall collision", new Vector3(0, wallCenter, backZ), new Vector3(width, wallHeight, thickness));
            float sideWidth = Mathf.Max(0.1f, (width - doorwayWidth) * 0.5f);
            AddHouseWallCollider(house, "House front left collision", new Vector3(-(doorwayWidth + sideWidth) * 0.5f, wallCenter, frontZ), new Vector3(sideWidth, wallHeight, thickness));
            AddHouseWallCollider(house, "House front right collision", new Vector3((doorwayWidth + sideWidth) * 0.5f, wallCenter, frontZ), new Vector3(sideWidth, wallHeight, thickness));
            if (wallHeight > doorwayHeight)
                AddHouseWallCollider(house, "House doorway lintel collision", new Vector3(0, doorwayHeight + (wallHeight - doorwayHeight) * 0.5f, frontZ), new Vector3(doorwayWidth, wallHeight - doorwayHeight, thickness));
        }

        private void AddHouseWallCollider(Transform parent, string label, Vector3 center, Vector3 size)
        {
            BoxCollider collider = new GameObject(label).AddComponent<BoxCollider>();
            collider.transform.SetParent(parent, false);
            collider.center = center;
            collider.size = size;
        }

        public static GameObject MakePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go;
            if (type.ToString() == "Cone" || type.ToString() == "Crystal")
                go = CreateCustomPrimitive(type.ToString(), name);
            else go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            return go;
        }

        public static GameObject MakeCone(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            if (sharedConeMesh == null)
            {
                const int sides = 16;
                Vector3[] vertices = new Vector3[sides + 2];
                int[] triangles = new int[sides * 6];
                vertices[0] = new Vector3(0, 0.5f, 0);
                vertices[sides + 1] = new Vector3(0, -0.5f, 0);
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    vertices[i + 1] = new Vector3(Mathf.Cos(angle) * 0.5f, -0.5f, Mathf.Sin(angle) * 0.5f);
                    int side = i * 3;
                        triangles[side] = 0;
                    triangles[side + 1] = (i + 1) % sides + 1;
                    triangles[side + 2] = i + 1;
                    int baseIndex = sides * 3 + i * 3;
                    triangles[baseIndex] = sides + 1;
                    triangles[baseIndex + 1] = i + 1;
                    triangles[baseIndex + 2] = (i + 1) % sides + 1;
                }
                sharedConeMesh = new Mesh { name = "Stylized cone" };
                sharedConeMesh.vertices = vertices;
                sharedConeMesh.triangles = triangles;
                sharedConeMesh.RecalculateNormals();
                sharedConeMesh.RecalculateBounds();
            }
            GameObject cone = new GameObject(name);
            if (parent != null) cone.transform.SetParent(parent, false);
            cone.transform.localPosition = localPosition;
            cone.transform.localScale = localScale;
            cone.AddComponent<MeshFilter>().sharedMesh = sharedConeMesh;
            cone.AddComponent<MeshRenderer>().sharedMaterial = material;
            return cone;
        }

        private static void ApplyRockSilhouette(GameObject rock, int variation)
        {
            if (rock == null) return;
            if (sharedRockMeshes == null)
            {
                sharedRockMeshes = new Mesh[4];
                for (int i = 0; i < sharedRockMeshes.Length; i++)
                    sharedRockMeshes[i] = BuildFacetedOrganicMesh(418 + i * 71, 0.72f, 0.23f);
            }
            MeshFilter filter = rock.GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = sharedRockMeshes[Mathf.Abs(variation % sharedRockMeshes.Length)];
        }

        private static void ApplyLeafSilhouette(GameObject canopy)
        {
            if (canopy == null) return;
            if (sharedLeafMesh == null) sharedLeafMesh = BuildFacetedOrganicMesh(923, 0.84f, 0.14f);
            MeshFilter filter = canopy.GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = sharedLeafMesh;
        }

        private static Mesh BuildFacetedOrganicMesh(int seed, float heightScale, float irregularity)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> vertices = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            List<int> faces = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            Dictionary<long, int> midpointCache = new Dictionary<long, int>();
            List<int> subdivided = new List<int>(faces.Count * 4);
            for (int face = 0; face < faces.Count; face += 3)
            {
                int a = faces[face];
                int b = faces[face + 1];
                int c = faces[face + 2];
                int ab = MidpointVertex(a, b, vertices, midpointCache);
                int bc = MidpointVertex(b, c, vertices, midpointCache);
                int ca = MidpointVertex(c, a, vertices, midpointCache);
                subdivided.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            faces = subdivided;

            System.Random random = new System.Random(seed);
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 direction = vertices[i].normalized;
                float radius = 1f + ((float)random.NextDouble() - 0.5f) * irregularity;
                vertices[i] = new Vector3(direction.x * radius, direction.y * radius * heightScale, direction.z * radius);
            }

            // Duplicate triangle vertices to keep the low-poly facets crisp under light.
            List<Vector3> flatVertices = new List<Vector3>(faces.Count);
            List<int> flatFaces = new List<int>(faces.Count);
            for (int i = 0; i < faces.Count; i++)
            {
                flatVertices.Add(vertices[faces[i]]);
                flatFaces.Add(i);
            }
            Mesh mesh = new Mesh { name = "Faceted organic silhouette" };
            mesh.SetVertices(flatVertices);
            mesh.SetTriangles(flatFaces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int MidpointVertex(int a, int b, List<Vector3> vertices, Dictionary<long, int> cache)
        {
            int low = Mathf.Min(a, b);
            int high = Mathf.Max(a, b);
            long key = ((long)low << 32) | (uint)high;
            if (cache.TryGetValue(key, out int found)) return found;
            int index = vertices.Count;
            vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
            cache[key] = index;
            return index;
        }

        private static GameObject CreateCustomPrimitive(string type, string name)
        {
            // Cone and crystal silhouettes are assembled from scaled spheres and cylinders.
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            if (type == "Cone") go.transform.localScale = new Vector3(0.8f, 1.45f, 0.8f);
            else go.transform.localScale = new Vector3(0.4f, 1.3f, 0.4f);
            return go;
        }

        public static Material ColorMat(Color color, bool emissive = false)
        {
            int key = color.GetHashCode() * 31 + (emissive ? 1 : 0);
            if (MaterialCache.TryGetValue(key, out Material cached)) return cached;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", emissive ? 0.4f : 0.16f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            material.enableInstancing = true;
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 0.75f);
            }
            MaterialCache[key] = material;
            return material;
        }

        public static Material SpellTrailMaterial()
        {
            if (sharedSpellTrailMaterial != null) return sharedSpellTrailMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return ColorMat(Color.white, true);
            sharedSpellTrailMaterial = new Material(shader);
            if (sharedSpellTrailMaterial.HasProperty("_BaseColor")) sharedSpellTrailMaterial.SetColor("_BaseColor", Color.white);
            if (sharedSpellTrailMaterial.HasProperty("_Color")) sharedSpellTrailMaterial.SetColor("_Color", Color.white);
            return sharedSpellTrailMaterial;
        }

        public void MineNearestNode()
        {
            if (Player == null) return;
            ResourceNode[] nodes = resourceRoot.GetComponentsInChildren<ResourceNode>();
            ResourceNode nearest = null;
            float best = 3.2f;
            foreach (ResourceNode node in nodes)
            {
                float distance = Vector3.Distance(Player.transform.position, node.transform.position);
                if (distance < best) { nearest = node; best = distance; }
            }
            if (nearest != null) nearest.Mine();
            else ShowNotice("Move closer to a gathering site");
        }

        public string CurrentInteractionPrompt => interactionPrompt ?? string.Empty;

        private string FindInteractionPrompt()
        {
            if (Player == null || worldRoot == null || World == null) return string.Empty;
            LootChestActor chest = FindNearestChest(2.8f);
            if (chest != null) return "E   SEARCH " + chest.chestId.ToUpperInvariant() + " CACHE";
            StationActor station = FindNearestStation(3.2f);
            if (station != null) return "E   USE " + StationLabel(station.kind).ToUpperInvariant();
            NpcActor[] npcs = worldRoot.GetComponentsInChildren<NpcActor>();
            NpcActor nearestNpc = null;
            float closest = 3.5f;
            for (int i = 0; i < npcs.Length; i++)
            {
                float distance = Vector3.Distance(Player.transform.position, npcs[i].transform.position);
                if (distance < closest) { closest = distance; nearestNpc = npcs[i]; }
            }
            if (nearestNpc != null) return "E   SPEAK WITH " + nearestNpc.displayName.ToUpperInvariant();
            if (Vector3.Distance(Player.transform.position, portalPosition) <= 5.5f)
                return CurrentBoss != null ? "A BOSS ALREADY GUARDS THE GATE" : "E   AWAKEN " + BossActor.BossNameForTier(World.bossesDefeated + 1).ToUpperInvariant();
            ResourceNode[] nodes = resourceRoot != null ? resourceRoot.GetComponentsInChildren<ResourceNode>() : new ResourceNode[0];
            ResourceNode nearestNode = null;
            float nearestNodeDistance = 3.2f;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] == null || nodes[i].record == null) continue;
                float distance = Vector3.Distance(Player.transform.position, nodes[i].transform.position);
                if (distance < nearestNodeDistance) { nearestNodeDistance = distance; nearestNode = nodes[i]; }
            }
           if (nearestNode != null)
            {
                string materialName = NodeLabel(nearestNode.record.kind).ToUpperInvariant();
                int hitsLeft = Mathf.Max(1, nearestNode.record.hitsLeft);
                return "F   MINE " + materialName + " · " + hitsLeft + (hitsLeft == 1 ? " STRIKE LEFT" : " STRIKES LEFT");
            }
            return string.Empty;
        }

        private void InteractNearest()
        {
            if (Player == null || worldRoot == null) return;
            LootChestActor chest = FindNearestChest(2.8f);
            if (chest != null)
            {
                OpenHouseChest(chest);
                return;
            }
            StationActor station = FindNearestStation(3.2f);
            if (station != null)
            {
                UI.OpenCraftingStation(station.kind);
                ShowNotice(StationLabel(station.kind) + " · choose a recipe");
                return;
            }
            NpcActor[] npcs = worldRoot.GetComponentsInChildren<NpcActor>();
            NpcActor nearestNpc = null;
            float closest = 3.5f;
            for (int i = 0; i < npcs.Length; i++)
            {
                float distance = Vector3.Distance(Player.transform.position, npcs[i].transform.position);
                if (distance < closest) { closest = distance; nearestNpc = npcs[i]; }
            }
            if (nearestNpc != null)
            {
                if (nearestNpc.kind == NpcKind.Guard) { ShowNotice(nearestNpc.displayName + " · the ramparts are clear"); return; }
                if (nearestNpc.kind == NpcKind.Villager) { ShowNotice(nearestNpc.displayName + " · welcome to Hollowglen"); return; }
                CurrentVendor = nearestNpc;
                UI.OpenVendor(nearestNpc);
                return;
            }
            if (Vector3.Distance(Player.transform.position, portalPosition) <= 5.5f) UsePortal();
            else ShowNotice("Nothing nearby to talk to");
        }

        private LootChestActor FindNearestChest(float maxDistance)
        {
            if (worldRoot == null || Player == null) return null;
            LootChestActor[] chests = worldRoot.GetComponentsInChildren<LootChestActor>();
            LootChestActor nearest = null;
            float best = maxDistance;
            for (int i = 0; i < chests.Length; i++)
            {
                if (chests[i].IsOpened) continue;
                float distance = Vector3.Distance(Player.transform.position, chests[i].transform.position);
                if (distance < best) { best = distance; nearest = chests[i]; }
            }
            return nearest;
        }

        private StationActor FindNearestStation(float maxDistance)
        {
            if (worldRoot == null || Player == null) return null;
            StationActor[] stations = worldRoot.GetComponentsInChildren<StationActor>();
            StationActor nearest = null;
            float best = maxDistance;
            for (int i = 0; i < stations.Length; i++)
            {
                float distance = Vector3.Distance(Player.transform.position, stations[i].transform.position);
                if (distance < best) { best = distance; nearest = stations[i]; }
            }
            return nearest;
        }

        private void OpenHouseChest(LootChestActor chest)
        {
            if (chest == null || chest.IsOpened || Character == null || World == null) return;
            chest.Open();
            if (World.openedChests == null) World.openedChests = new List<string>();
            if (!World.openedChests.Contains(chest.chestId)) World.openedChests.Add(chest.chestId);
            ResourceInventory inv = Character.inventory;
            string reward;
            switch (chest.chestId)
            {
                case "Hearth house":
                    inv.Add(ResourceKind.Timber, 4); inv.Add(ResourceKind.Fiber, 3); inv.Add(ResourceKind.Mooncap, 2); Character.coins += 5;
                    reward = "4 timber · 3 fiber · 2 mooncaps · 5 coins";
                    break;
                case "Apothecary cottage":
                    inv.Add(ResourceKind.Amber, 2); inv.Add(ResourceKind.Crystal, 2); inv.Add(ResourceKind.Mooncap, 3); inv.tonics++;
                    reward = "2 amber · 2 crystal · 3 mooncaps · 1 tonic";
                    break;
                case "Smithy":
                    inv.Add(ResourceKind.Iron, 3); inv.Add(ResourceKind.Copper, 4); inv.Add(ResourceKind.Coal, 3);
                    reward = "3 iron · 4 copper · 3 coal";
                    break;
                default:
                    inv.Add(ResourceKind.Stone, 4); inv.Add(ResourceKind.Amber, 1); inv.Add(ResourceKind.Fiber, 2); Character.coins += 4;
                    reward = "4 stone · 1 amber · 2 fiber · 4 coins";
                    break;
            }
            SaveData.Save();
            ShowNotice("Found " + reward);
        }

        private void UsePortal()
        {
            if (Vector3.Distance(Player.transform.position, portalPosition) > 5.5f)
            {
                ShowNotice("The Rift Gate is farther into the wilds");
                return;
            }
            if (CurrentBoss != null) { ShowNotice("A boss is already guarding the gate"); return; }
            int tier = World.bossesDefeated + 1;
            string bossName = BossActor.BossNameForTier(tier);
            GameObject boss = new GameObject(bossName + " · Tier " + tier);
            boss.transform.SetParent(worldRoot, false);
            Vector3 direction = (Player.transform.position - portal.transform.position).normalized;
            boss.transform.position = portal.transform.position + direction * 8f;
            CurrentBoss = boss.AddComponent<BossActor>();
            CurrentBoss.Initialize(this, tier);
            UI.SetBoss(CurrentBoss);
            ShowNotice(bossName + " has awakened · Tier " + tier);
        }

        private void FireCurrentWeapon()
        {
            if (fireTimer > 0 || Character == null) return;
            string weapon = Character.equippedWeapon ?? string.Empty;
            if (string.IsNullOrEmpty(weapon)) { ShowNotice("Your hands are free · equip a weapon in the field pack"); return; }
            if (Player != null) Player.AnimateWeaponSwing();
            Vector3 direction = MainCamera.transform.forward;
            Vector3 origin = MainCamera.transform.position + direction * 0.62f;
            if (weapon == "pistol")
            {
                fireTimer = Mathf.Max(0.15f, 0.62f - Character.gunSpeed * 0.065f - Character.gunTier * 0.06f);
                float speed = Character.gunTier == 0 ? 36f : Character.gunTier == 1 ? 40f : 44f;
                Color shotColor = Character.gunTier == 0 ? new Color(1f, 0.79f, 0.41f) : Character.gunTier == 1 ? new Color(0.48f, 0.82f, 0.9f) : new Color(0.97f, 0.53f, 0.23f);
                CreateBolt(origin, direction.normalized, speed, DamagePerShot, false, shotColor, Character.gunTier == 2 ? 0.23f : 0.17f);
                return;
            }
            if (weapon == "hunter_bow")
            {
                fireTimer = Mathf.Max(0.3f, 0.82f - Character.gunSpeed * 0.045f);
                int damage = 18 + Character.gunPower * 4;
                CreateBolt(origin, direction.normalized, 32f, damage, false, new Color(0.83f, 0.65f, 0.35f), 0.13f, true);
                return;
            }

            fireTimer = weapon == "war_axe" ? 0.78f : 0.56f;
            float reach = weapon == "war_axe" || weapon == "starblade" ? 3.25f : 2.75f;
            int meleeDamage = weapon == "wood_sword" ? 18 + Character.gunPower * 2 :
                weapon == "iron_sword" ? 29 + Character.gunPower * 3 :
                weapon == "war_axe" ? 39 + Character.gunPower * 4 : 48 + Character.gunPower * 4;
            RaycastHit[] hits = Physics.SphereCastAll(MainCamera.transform.position, 0.42f, direction, reach, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            bool landed = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || hits[i].collider.GetComponentInParent<PlayerAvatar>() != null) continue;
                BossActor boss = hits[i].collider.GetComponentInParent<BossActor>();
                EnemyActor enemy = hits[i].collider.GetComponentInParent<EnemyActor>();
                if (boss != null) { boss.TakeDamage(meleeDamage); landed = true; }
                else if (enemy != null) { enemy.TakeDamage(meleeDamage); landed = true; }
                break;
            }
            ShowNotice(WeaponLabel(weapon, Character.gunTier) + (landed ? " · " + meleeDamage + " damage" : " · swing"));
        }

        public void CreateBolt(Vector3 origin, Vector3 direction, float speed, int damage, bool hostile, Color color, float size = 0.24f, bool arrow = false)
        {
            GameObject shot = new GameObject(hostile ? "Enemy spell" : "Revolver round");
            if (projectileRoot != null) shot.transform.SetParent(projectileRoot, false);
            shot.transform.position = origin;
            CombatBolt bolt = shot.AddComponent<CombatBolt>();
            bolt.Initialize(this, direction, speed, damage, hostile, color, size, arrow);
            if (!hostile && Character != null) bolt.remaining = 1f + (32f + Character.gunRange * 12f) / Mathf.Max(speed, 1f);
        }

        private Vector3 GetCursorWorldPoint()
        {
            if (MainCamera == null) return Player.transform.position + Player.transform.forward * 12f;
            Ray ray = MainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            if (Physics.Raycast(ray, out RaycastHit hit, 90f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out float enter)) return ray.GetPoint(enter);
            return Player.transform.position + Player.transform.forward * 12f;
        }

        public void SelectSpell(int index)
        {
            if (Character == null || Character.learnedSpells == null || index < 0 || index >= Character.learnedSpells.Count) return;
            CurrentSpell = Character.learnedSpells[index];
            ShowNotice("Grimoire · " + SpellLabel(CurrentSpell) + " selected");
        }

        public void CastSpell() => CastSpell(GetCursorWorldPoint());

        private void CastSpell(Vector3 target)
        {
            if (string.IsNullOrEmpty(CurrentSpell) || !Character.learnedSpells.Contains(CurrentSpell))
            {
                ShowNotice("Your bound grimoire is waiting for its first spell");
                return;
            }
            if (spellTimer > 0) return;
            spellTimer = CurrentSpell == "Aegis" ? 8f : CurrentSpell == "Froststep" ? 7f : CurrentSpell == "VerdantSnare" ? 6f : CurrentSpell == "Cometfall" ? 8f : CurrentSpell == "EchoingArcs" ? 4.2f : 3.3f;
            switch (CurrentSpell)
            {
                case "Emberbolt":
                    Vector3 origin = MainCamera.transform.position + MainCamera.transform.forward * 0.48f;
                    Vector3 aim = target - origin;
                    if (aim.sqrMagnitude < 2.25f) aim = MainCamera.transform.forward * 12f;
                    aim.Normalize();
                    CreateBolt(origin, aim, 23f, 34 + Character.gunPower * 3, false, new Color(1f, 0.39f, 0.2f), 0.42f);
                    ShowNotice("Emberbolt cast");
                    break;
                case "Aegis":
                    PlayerHealth = Mathf.Min(MaxHealth, PlayerHealth + 42f);
                    ShowNotice("Aegis restores 42 health");
                    break;
                case "Stormcall":
                    CreateStormMarker(target);
                    break;
                case "Froststep":
                    FroststepActive = true;
                    froststepTimer = 5f;
                    ShowNotice("Froststep · swift for five seconds");
                    break;
                case "VerdantSnare":
                    CreateVerdantSnare(target);
                    break;
                case "EchoingArcs":
                    StartCoroutine(EchoingArcsSequence(target));
                    ShowNotice("Echoing Arcs · runes gather around you");
                    break;
                case "Cometfall":
                    CreateCometfall(target);
                    break;
            }
            SaveData.Save();
        }

        private LineRenderer CreateSpellRing(Transform parent, string label, float radius, float y, int segments, float width, Color color)
        {
            GameObject ringObject = new GameObject(label);
            if (parent != null) ringObject.transform.SetParent(parent, false);
            LineRenderer line = ringObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = segments + 1;
            line.widthMultiplier = width;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = SpellTrailMaterial();
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, color.a * 0.58f);
            SetSpellRingRadius(line, radius, y);
            return line;
        }

        private void SetSpellRingRadius(LineRenderer ring, float radius, float y)
        {
            if (ring == null) return;
            int count = ring.positionCount;
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)(count - 1) * Mathf.PI * 2f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
            }
        }

        private LineRenderer CreateSpellLine(Transform parent, string label, Vector3[] points, float width, Color color, bool worldSpace)
        {
            GameObject lineObject = new GameObject(label);
            if (parent != null) lineObject.transform.SetParent(parent, false);
            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = worldSpace;
            line.positionCount = points.Length;
            line.widthMultiplier = width;
            line.widthCurve = AnimationCurve.EaseInOut(0f, 0.2f, 1f, 0.02f);
            line.numCapVertices = 4;
            line.numCornerVertices = 3;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = SpellTrailMaterial();
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, 0.18f);
            for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i]);
            return line;
        }

        private IEnumerator FadeSpellLine(LineRenderer line, float duration)
        {
            float elapsed = 0f;
            float originalWidth = line != null ? line.widthMultiplier : 0f;
            Color start = line != null ? line.startColor : Color.white;
            Color end = line != null ? line.endColor : Color.white;
            while (elapsed < duration && line != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                line.widthMultiplier = originalWidth * (1f - t);
                start.a = 1f - t;
                end.a = 0.18f * (1f - t);
                line.startColor = start;
                line.endColor = end;
                yield return null;
            }
            if (line != null) Destroy(line.gameObject);
        }

        private void CreateEchoingArc(Vector3 origin, Vector3 target, int branch)
        {
            Vector3 direction = target - origin;
            if (direction.sqrMagnitude < 0.01f) return;
            direction.Normalize();
            Vector3 side = Vector3.Cross(direction, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            else side.Normalize();
            Vector3 up = Vector3.Cross(side, direction).normalized;
            Vector3[] points = new Vector3[13];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (float)(points.Length - 1);
                Vector3 bend = Vector3.zero;
                if (i > 0 && i < points.Length - 1)
                {
                    float envelope = Mathf.Sin(t * Mathf.PI);
                    bend = side * UnityEngine.Random.Range(-0.48f, 0.48f) * envelope +
                           up * UnityEngine.Random.Range(-0.34f, 0.34f) * envelope;
                }
                points[i] = Vector3.Lerp(origin, target, t) + bend;
            }
            Color arcColor = branch == 1 ? new Color(0.92f, 0.98f, 1f) : new Color(0.36f, 0.82f, 1f);
            LineRenderer arc = CreateSpellLine(projectileRoot, "Echoing arc ribbon", points, branch == 1 ? 0.16f : 0.11f, arcColor, true);
            StartCoroutine(FadeSpellLine(arc, 0.24f));
        }
        private void CreateStormMarker(Vector3 at)
        {
            at.y = 0;
            Transform effect = new GameObject("Stormcall strike effect").transform;
            effect.SetParent(projectileRoot, false);
            effect.position = at;
            Color cloudShadow = new Color(0.17f, 0.23f, 0.34f);
            Color cloudLight = new Color(0.35f, 0.44f, 0.61f);
            AddStormCloud(effect, new Vector3(0, 8.8f, 0), new Vector3(5.8f, 1.45f, 4.2f), cloudShadow);
            AddStormCloud(effect, new Vector3(-2.35f, 8.95f, 0.25f), new Vector3(3.25f, 1.35f, 3.1f), cloudLight);
            AddStormCloud(effect, new Vector3(2.05f, 9.05f, -0.25f), new Vector3(3.55f, 1.4f, 2.9f), cloudShadow * 1.18f);
            AddStormCloud(effect, new Vector3(0.35f, 9.65f, 1.05f), new Vector3(2.75f, 1.25f, 2.25f), cloudLight * 0.9f);
            AddStormCloud(effect, new Vector3(-1.45f, 9.55f, -1.35f), new Vector3(2.55f, 1.05f, 2.5f), cloudShadow * 1.28f);
            AddStormCloud(effect, new Vector3(1.15f, 8.55f, 1.2f), new Vector3(3.1f, 1.15f, 2.6f), cloudShadow * 0.9f);

            Material wardGlow = ColorMat(new Color(0.38f, 0.75f, 1f), true);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI * 2f / 16f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 3.15f, 0.075f, Mathf.Sin(angle) * 3.15f);
                GameObject marker = MakePrimitive(PrimitiveType.Sphere, "Stormcall ward spark", effect, offset, new Vector3(0.24f, 0.09f, 0.24f), wardGlow);
                marker.GetComponent<Collider>().enabled = false;
            }

            int damage = 68 + Character.gunPower * 3;
            int struck = 0;
            HashSet<EnemyActor> enemies = new HashSet<EnemyActor>();
            HashSet<BossActor> bosses = new HashSet<BossActor>();
            Collider[] hits = Physics.OverlapSphere(at + Vector3.up * 2f, 5.8f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                EnemyActor enemy = hits[i].GetComponentInParent<EnemyActor>();
                if (enemy != null && enemies.Add(enemy))
                {
                    enemy.TakeDamage(damage);
                    struck++;
                }
                BossActor boss = hits[i].GetComponentInParent<BossActor>();
                if (boss != null && boss.health > 0 && bosses.Add(boss) && Vector3.Distance(boss.transform.position, at) <= 5.8f)
                {
                    boss.TakeDamage(damage);
                    struck++;
                }
            }
            ShowNotice(struck > 0 ? "Stormcall · lightning struck " + struck + " target(s)" : "Stormcall · lightning strikes the marked area");
            StartCoroutine(StormcallSequence(effect, at));
        }

        private IEnumerator StormcallSequence(Transform effect, Vector3 center)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 strike = center;
                if (i > 0)
                {
                    float angle = i * 2.4f;
                    float radius = i == 1 ? 2.25f : 3.6f;
                    strike += new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                }
                CreateLightningStroke("Stormcall sky-to-ground bolt", strike + Vector3.up * 9.2f, strike + Vector3.up * 0.16f, i == 0 ? 0.32f : 0.22f);
                CreateLightningStroke("Stormcall lightning fork", strike + Vector3.up * 4.4f, strike + new Vector3(1.2f, 0.12f, -0.8f), 0.12f);
                CreateStormImpactFlash(strike);
                yield return new WaitForSeconds(0.2f);
            }
            if (effect != null) Destroy(effect.gameObject, 1.35f);
        }

        private void CreateStormImpactFlash(Vector3 at)
        {
            GameObject flash = new GameObject("Stormcall impact flash");
            if (projectileRoot != null) flash.transform.SetParent(projectileRoot, false);
            flash.transform.position = at + Vector3.up * 0.18f;
            Light light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.55f, 0.78f, 1f);
            light.intensity = 8f;
            light.range = 13f;
            Destroy(flash, 0.16f);

            Material spark = ColorMat(new Color(0.7f, 0.88f, 1f), true);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * Mathf.PI * 2f / 7f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 0.8f, 0.1f + (i % 3) * 0.06f, Mathf.Sin(angle) * 0.8f);
                GameObject shard = MakePrimitive(PrimitiveType.Sphere, "Lightning impact shard", projectileRoot, at + offset, new Vector3(0.14f, 0.14f, 0.14f), spark);
                shard.GetComponent<Collider>().enabled = false;
                Destroy(shard, 0.24f);
            }
        }

        private void AddStormCloud(Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            GameObject puff = MakePrimitive(PrimitiveType.Sphere, "Storm cloud bank", parent, position, scale, ColorMat(color));
            puff.GetComponent<Collider>().enabled = false;
        }

        private void CreateLightningStroke(string label, Vector3 start, Vector3 end, float width)
        {
            GameObject bolt = new GameObject(label);
            if (projectileRoot != null) bolt.transform.SetParent(projectileRoot, false);
            LineRenderer line = bolt.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 9;
            line.widthMultiplier = width;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startColor = new Color(0.82f, 0.92f, 1f, 1f);
            line.endColor = new Color(0.43f, 0.7f, 1f, 0.85f);
            line.material = ColorMat(new Color(0.55f, 0.78f, 1f), true);
            Vector3 direction = (end - start).normalized;
            Vector3 side = Vector3.Cross(direction, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            else side.Normalize();
            Vector3 secondSide = Vector3.Cross(direction, side).normalized;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (float)(line.positionCount - 1);
                Vector3 point = Vector3.Lerp(start, end, t);
                if (i > 0 && i < line.positionCount - 1)
                    point += side * UnityEngine.Random.Range(-0.72f, 0.72f) + secondSide * UnityEngine.Random.Range(-0.42f, 0.42f);
                line.SetPosition(i, point);
            }
            Destroy(bolt, 0.42f);
        }

        private void CreateVerdantSnare(Vector3 at)
        {
            at.y = 0;
            Transform effect = new GameObject("Verdant Snare · living rune field").transform;
            effect.SetParent(projectileRoot, false);
            effect.position = at;
            Color leafGlow = new Color(0.48f, 1f, 0.52f, 1f);
            Color rootGlow = new Color(0.23f, 0.74f, 0.39f, 1f);
            Color deepRoot = new Color(0.15f, 0.36f, 0.22f, 1f);
            CreateSpellRing(effect, "Verdant outer rune ring", 2.85f, 0.035f, 64, 0.085f, leafGlow);
            CreateSpellRing(effect, "Verdant inner rune ring", 1.72f, 0.045f, 48, 0.045f, rootGlow);
            CreateSpellRing(effect, "Verdant seed circle", 0.68f, 0.055f, 36, 0.035f, new Color(0.75f, 1f, 0.57f, 0.9f));

            GameObject heart = MakePrimitive(PrimitiveType.Sphere, "Verdant heartstone", effect, new Vector3(0, 0.23f, 0), Vector3.one * 0.38f, ColorMat(new Color(0.38f, 0.88f, 0.36f), true));
            heart.GetComponent<Collider>().enabled = false;
            GameObject sprout = MakeCone("Verdant seedling", effect, new Vector3(0, 0.48f, 0), new Vector3(0.26f, 0.7f, 0.26f), ColorMat(new Color(0.48f, 0.86f, 0.38f), true));

            GameObject[] thorns = new GameObject[8];
            Vector3[] sizes = new Vector3[thorns.Length];
            for (int i = 0; i < thorns.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / thorns.Length;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 position = radial * 2.45f + Vector3.up * 0.66f;
                Vector3 vinePoints0 = Vector3.up * 0.08f;
                Vector3 vinePointsEnd = radial * 2.42f + Vector3.up * 0.12f;
                Vector3[] vinePoints = new Vector3[7];
                for (int point = 0; point < vinePoints.Length; point++)
                {
                    float t = point / (float)(vinePoints.Length - 1);
                    float curl = Mathf.Sin(t * Mathf.PI * 2f + angle) * 0.12f;
                    vinePoints[point] = Vector3.Lerp(vinePoints0, vinePointsEnd, t) + new Vector3(-radial.z, 0, radial.x) * curl;
                }
                CreateSpellLine(effect, "Living root filament", vinePoints, 0.055f, i % 2 == 0 ? rootGlow : deepRoot, false);

                thorns[i] = MakeCone("Verdant thornspire", effect, position, new Vector3(0.42f, 1.48f, 0.42f), i % 2 == 0 ? ColorMat(leafGlow, true) : ColorMat(deepRoot));
                thorns[i].transform.localRotation = Quaternion.Euler(Mathf.Sin(angle) * 12f, -angle * Mathf.Rad2Deg, Mathf.Cos(angle) * -11f);
                sizes[i] = thorns[i].transform.localScale;
                thorns[i].transform.localScale = Vector3.one * 0.015f;

                GameObject rune = MakePrimitive(PrimitiveType.Cube, "Verdant rune leaf", effect, radial * 2.9f + Vector3.up * 0.075f, new Vector3(0.2f, 0.035f, 0.46f), ColorMat(leafGlow, true));
                rune.transform.localRotation = Quaternion.Euler(0, -angle * Mathf.Rad2Deg, 0);
                rune.GetComponent<Collider>().enabled = false;
                GameObject mote = MakePrimitive(PrimitiveType.Sphere, "Verdant drifting mote", effect,
                    radial * 1.25f + Vector3.up * (0.25f + (i % 3) * 0.12f), Vector3.one * 0.09f,
                    ColorMat(new Color(0.75f, 1f, 0.6f, 1f), true));
                mote.GetComponent<Collider>().enabled = false;
            }
            StartCoroutine(VerdantSnareSequence(effect, thorns, sizes, at));
        }

        private IEnumerator VerdantSnareSequence(Transform effect, GameObject[] thorns, Vector3[] sizes, Vector3 center)
        {
            float elapsed = 0f;
            while (elapsed < 0.46f && effect != null)
            {
                elapsed += Time.deltaTime;
                effect.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);
                for (int i = 0; i < thorns.Length; i++)
                {
                    if (thorns[i] == null) continue;
                    float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - i * 0.025f) / 0.39f));
                    thorns[i].transform.localScale = Vector3.Lerp(Vector3.one * 0.015f, sizes[i], grow);
                }
                yield return null;
            }
            int struck = DamageInRadius(center, 4.4f, 52 + Character.gunPower * 2);
            ShowNotice(struck > 0 ? "Verdant Snare · roots caught " + struck + " target(s)" : "Verdant Snare · roots surge through the ground");
            yield return new WaitForSeconds(0.72f);
            float fade = 0f;
            while (fade < 0.34f && effect != null)
            {
                fade += Time.deltaTime;
                float shrink = 1f - Mathf.Clamp01(fade / 0.34f);
                effect.Rotate(0f, 110f * Time.deltaTime, 0f, Space.Self);
                for (int i = 0; i < thorns.Length; i++)
                    if (thorns[i] != null) thorns[i].transform.localScale = sizes[i] * shrink;
                yield return null;
            }
            if (effect != null) Destroy(effect.gameObject);
        }
        private void CreateCometfall(Vector3 at)
        {
            at.y = 0;
            GameObject comet = MakePrimitive(PrimitiveType.Sphere, "Cometfall · starheart", projectileRoot,
                at + Vector3.up * 14f, Vector3.one * 1.12f, ColorMat(new Color(1f, 0.4f, 0.1f), true));
            Collider cometCollider = comet.GetComponent<Collider>();
            if (cometCollider != null) cometCollider.enabled = false;
            Light coreLight = comet.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.color = new Color(1f, 0.34f, 0.1f);
            coreLight.intensity = 2.4f;
            coreLight.range = 8f;

            LineRenderer halo = CreateSpellRing(comet.transform, "Cometfall orbit · equator", 0.94f, 0f, 48, 0.075f, new Color(1f, 0.82f, 0.36f));
            halo.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            LineRenderer polarHalo = CreateSpellRing(comet.transform, "Cometfall orbit · polar", 0.78f, 0f, 48, 0.05f, new Color(1f, 0.38f, 0.11f));
            polarHalo.transform.localRotation = Quaternion.Euler(66f, 0f, 28f);

            Transform crystals = new GameObject("Cometfall · star crystal crown").transform;
            crystals.SetParent(comet.transform, false);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 2f / 5f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0.2f + (i % 2) * 0.12f, Mathf.Sin(angle));
                GameObject shard = MakeCone("Comet crystal splinter", crystals, radial * 0.52f,
                    new Vector3(0.2f, 0.72f + (i % 2) * 0.12f, 0.2f),
                    ColorMat(i % 2 == 0 ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 0.26f, 0.08f), true));
                shard.transform.localRotation = Quaternion.LookRotation(radial, Vector3.up) * Quaternion.Euler(90f, 0f, i * 31f);
                Collider shardCollider = shard.GetComponent<Collider>();
                if (shardCollider != null) shardCollider.enabled = false;
            }

            LineRenderer[] trails = new LineRenderer[3];
            Color[] trailColors =
            {
                new Color(1f, 0.78f, 0.32f),
                new Color(1f, 0.35f, 0.12f),
                new Color(0.88f, 0.95f, 1f)
            };
            for (int i = 0; i < trails.Length; i++)
            {
                Vector3[] initial = new Vector3[9];
                for (int p = 0; p < initial.Length; p++) initial[p] = comet.transform.position + Vector3.up * (p * 0.12f);
                trails[i] = CreateSpellLine(projectileRoot, "Cometfall · meteor tail", initial, i == 0 ? 0.68f : 0.3f, trailColors[i], true);
            }
            StartCoroutine(CometfallSequence(comet.transform, trails, at));
        }

        private IEnumerator CometfallSequence(Transform comet, LineRenderer[] trails, Vector3 impact)
        {
            Vector3 start = impact + Vector3.up * 14f;
            Vector3 finish = impact + Vector3.up * 0.72f;
            float elapsed = 0f;
            const float flightTime = 0.82f;
            while (elapsed < flightTime && comet != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / flightTime);
                comet.position = Vector3.Lerp(start, finish, t * t);
                comet.Rotate(new Vector3(240f, 340f, 205f) * Time.deltaTime, Space.Self);
                for (int trailIndex = 0; trailIndex < trails.Length; trailIndex++)
                {
                    LineRenderer trail = trails[trailIndex];
                    if (trail == null) continue;
                    Vector3[] points = new Vector3[trail.positionCount];
                    for (int p = 0; p < points.Length; p++)
                    {
                        float tailT = p / (float)(points.Length - 1);
                        float behind = tailT * (5f + trailIndex * 0.8f);
                        float sway = Mathf.Sin(Time.time * 17f + tailT * 9f + trailIndex * 2.4f) * 0.12f * tailT;
                        points[p] = comet.position + Vector3.up * behind + Vector3.right * (sway + (trailIndex - 1) * tailT * 0.18f);
                        trail.SetPosition(p, points[p]);
                    }
                }
                yield return null;
            }
            if (comet != null) Destroy(comet.gameObject);
            for (int i = 0; i < trails.Length; i++)
                if (trails[i] != null) StartCoroutine(FadeSpellLine(trails[i], 0.3f));
            CreateCometImpact(impact);
            int struck = DamageInRadius(impact, 5.5f, 78 + Character.gunPower * 3);
            ShowNotice(struck > 0 ? "Cometfall · starfire struck " + struck + " target(s)" : "Cometfall · starfire erupts across the ground");
        }

        private void CreateCometImpact(Vector3 impact)
        {
            Transform burst = new GameObject("Cometfall impact bloom").transform;
            if (projectileRoot != null) burst.SetParent(projectileRoot, false);
            burst.position = impact + Vector3.up * 0.12f;
            Light light = burst.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.4f, 0.12f);
            light.intensity = 11f;
            light.range = 17f;

            LineRenderer[] rings = new LineRenderer[3];
            Color[] ringColors = { new Color(1f, 0.76f, 0.28f), new Color(1f, 0.35f, 0.11f), new Color(0.6f, 0.9f, 1f) };
            for (int i = 0; i < rings.Length; i++)
                rings[i] = CreateSpellRing(burst, "Cometfall · expanding impact rune", 0.25f + i * 0.18f, 0.04f + i * 0.035f, 56, 0.14f - i * 0.025f, ringColors[i]);

            Transform[] embers = new Transform[10];
            Vector3[] directions = new Vector3[embers.Length];
            for (int i = 0; i < embers.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / embers.Length;
                directions[i] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                GameObject ember = MakeCone("Cometfall · impact ember", burst,
                    directions[i] * 0.42f + Vector3.up * 0.16f, new Vector3(0.14f, 0.52f, 0.14f),
                    ColorMat(i % 3 == 0 ? new Color(1f, 0.85f, 0.38f) : new Color(1f, 0.3f, 0.1f), true));
                ember.transform.localRotation = Quaternion.LookRotation(directions[i] + Vector3.up * 0.45f, Vector3.up);
                Collider collider = ember.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;
                embers[i] = ember.transform;
            }
            StartCoroutine(CometImpactSequence(burst, rings, embers, directions, light));
        }

        private IEnumerator CometImpactSequence(Transform burst, LineRenderer[] rings, Transform[] embers, Vector3[] directions, Light light)
        {
            float elapsed = 0f;
            const float duration = 0.62f;
            while (elapsed < duration && burst != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < rings.Length; i++)
                {
                    if (rings[i] == null) continue;
                    SetSpellRingRadius(rings[i], 0.35f + t * (5.8f - i * 0.8f), 0.04f + i * 0.035f);
                    rings[i].widthMultiplier = Mathf.Lerp(0.14f - i * 0.025f, 0.012f, t);
                }
                for (int i = 0; i < embers.Length; i++)
                {
                    if (embers[i] == null) continue;
                    float rise = 0.25f + t * (1.1f + (i % 4) * 0.22f);
                    embers[i].localPosition = directions[i] * (0.4f + t * (2.1f + (i % 3) * 0.28f)) + Vector3.up * rise;
                    embers[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.16f, t);
                }
                if (light != null) light.intensity = 11f * (1f - t);
                yield return null;
            }
            if (burst != null) Destroy(burst.gameObject);
        }

        private IEnumerator EchoingArcsSequence(Vector3 target)
        {
            Transform charge = new GameObject("Echoing Arcs · orbiting runes").transform;
            charge.SetParent(MainCamera.transform, false);
            charge.localPosition = new Vector3(0.08f, -0.08f, 0.65f);
            LineRenderer halo = CreateSpellRing(charge, "Echoing Arcs · gathering circle", 0.43f, 0f, 40, 0.045f, new Color(0.44f, 0.9f, 1f));
            halo.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            LineRenderer polarHalo = CreateSpellRing(charge, "Echoing Arcs · glyph orbit", 0.34f, 0f, 36, 0.035f, new Color(0.9f, 0.98f, 1f));
            polarHalo.transform.localRotation = Quaternion.Euler(75f, 0f, 28f);

            Transform[] shards = new Transform[3];
            for (int i = 0; i < shards.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / shards.Length;
                GameObject shard = MakeCone("Echoing rune shard", charge, new Vector3(Mathf.Cos(angle) * 0.34f, Mathf.Sin(angle) * 0.28f, 0),
                    new Vector3(0.17f, 0.52f, 0.17f), ColorMat(i == 1 ? new Color(0.9f, 0.98f, 1f) : new Color(0.38f, 0.84f, 1f), true));
                shard.transform.localRotation = Quaternion.Euler(0, 0, 90f + angle * Mathf.Rad2Deg);
                shards[i] = shard.transform;
            }
            Light chargeLight = charge.gameObject.AddComponent<Light>();
            chargeLight.type = LightType.Point;
            chargeLight.color = new Color(0.28f, 0.78f, 1f);
            chargeLight.intensity = 1.4f;
            chargeLight.range = 4.5f;

            float elapsed = 0f;
            while (elapsed < 0.4f && charge != null)
            {
                elapsed += Time.deltaTime;
                charge.localRotation = Quaternion.Euler(0, elapsed * 620f, elapsed * 88f);
                yield return null;
            }
            Vector3 forward = target - MainCamera.transform.position;
            if (forward.sqrMagnitude < 2.25f) forward = MainCamera.transform.forward * 12f;
            forward.Normalize();
            for (int i = 0; i < shards.Length; i++)
            {
                Vector3 origin = shards[i] != null ? shards[i].position : MainCamera.transform.position + MainCamera.transform.forward * 0.5f;
                CreateBolt(origin, forward, 29f, 27 + Character.gunPower * 2, false, new Color(0.4f, 0.87f, 1f), 0.27f);
                CreateEchoingArc(origin, target, i);
            }
            if (charge != null) Destroy(charge.gameObject);
            CreateEchoImpact(target);
        }

        private void CreateEchoImpact(Vector3 target)
        {
            Transform impact = new GameObject("Echoing Arcs · arrival sigil").transform;
            if (projectileRoot != null) impact.SetParent(projectileRoot, false);
            impact.position = target;
            LineRenderer ring = CreateSpellRing(impact, "Echoing Arcs · ripple", 0.22f, 0f, 40, 0.12f, new Color(0.53f, 0.92f, 1f));
            StartCoroutine(EchoImpactSequence(impact, ring));
        }

        private IEnumerator EchoImpactSequence(Transform impact, LineRenderer ring)
        {
            float elapsed = 0f;
            const float duration = 0.28f;
            while (elapsed < duration && impact != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                SetSpellRingRadius(ring, Mathf.Lerp(0.22f, 1.9f, t), 0f);
                if (ring != null) ring.widthMultiplier = Mathf.Lerp(0.12f, 0.015f, t);
                yield return null;
            }
            if (impact != null) Destroy(impact.gameObject);
        }
        private int DamageInRadius(Vector3 center, float radius, int damage)
        {
            int struck = 0;
            HashSet<EnemyActor> enemies = new HashSet<EnemyActor>();
            HashSet<BossActor> bosses = new HashSet<BossActor>();
            Collider[] hits = Physics.OverlapSphere(center + Vector3.up * 1.6f, radius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                EnemyActor enemy = hits[i].GetComponentInParent<EnemyActor>();
                if (enemy != null && enemies.Add(enemy)) { enemy.TakeDamage(damage); struck++; }
                BossActor boss = hits[i].GetComponentInParent<BossActor>();
                if (boss != null && boss.health > 0 && bosses.Add(boss) && Vector3.Distance(boss.transform.position, center) <= radius)
                { boss.TakeDamage(damage); struck++; }
            }
            return struck;
        }
        public static string SpellLabel(string id)
        {
            switch (id)
            {
                case "Emberbolt": return "Emberbolt";
                case "Aegis": return "Aegis";
                case "Stormcall": return "Stormcall";
                case "Froststep": return "Froststep";
                case "VerdantSnare": return "Verdant Snare";
                case "EchoingArcs": return "Echoing Arcs";
                case "Cometfall": return "Cometfall";
                default: return id;
            }
        }

        private void UseTonic()
        {
            if (Character.inventory.tonics <= 0) { ShowNotice("No field tonics · craft one from fiber and mooncap"); return; }
            if (PlayerHealth >= MaxHealth) { ShowNotice("Health is already full"); return; }
            Character.inventory.tonics--;
            PlayerHealth = Mathf.Min(MaxHealth, PlayerHealth + 55f);
            Character.health = Mathf.CeilToInt(PlayerHealth);
            SaveData.Save();
            ShowNotice("Field tonic · +55 health");
        }

        private float MaxHealth => 100f + (Character != null ? Character.maxHealthBonus * 15f : 0f);

        public void HurtPlayer(float amount, Vector3 attackerPosition)
        {
            if (PlayerHealth <= 0 || (Player != null && Player.IsInvulnerable)) return;
            PlayerHealth = Mathf.Max(0, PlayerHealth - amount * (1f - ArmorDamageReduction));
            hurtFlash = 0.18f;
            if (Player != null)
            {
                Vector3 incoming = attackerPosition - Player.transform.position;
                incoming.y = 0;
                if (incoming.sqrMagnitude > 0.001f)
                {
                    incoming.Normalize();
                    damageDirectionAngle = Mathf.Atan2(Vector3.Dot(incoming, Player.transform.right), Vector3.Dot(incoming, Player.transform.forward)) * Mathf.Rad2Deg;
                    damageDirectionTimer = 0.42f;
                }
            }
            if (PlayerHealth <= 0)
            {
                damageDirectionTimer = 0;
                huntStreak = 0;
                huntStreakTimer = 0f;
                PlayerHealth = MaxHealth;
                Character.health = Mathf.CeilToInt(PlayerHealth);
                Player.Teleport(altarRespawnPoint);
                if (CurrentBoss != null) { Destroy(CurrentBoss.gameObject); CurrentBoss = null; UI.SetBoss(null); }
                ShowNotice("You fell, then woke at the village waystone. Your gear is safe.");
                SaveCurrentState();
            }
        }

        public void BossDefeated(BossActor boss)
        {
            if (CurrentBoss == boss) CurrentBoss = null;
            UI.SetBoss(null);
            World.bossesDefeated++;
            int bossExperience = 120 * boss.tier;
            int skillPointsBefore = Character.skillPoints;
            AwardExperience(bossExperience);
            int bossSkillPoints = 2 + (World.bossesDefeated % 3 == 0 ? 1 : 0);
            Character.skillPoints += bossSkillPoints;
            int crystalReward = 3 + boss.tier;
            int ironReward = 4 + boss.tier;
            Collect(ResourceKind.Crystal, crystalReward, ResourceKind.Iron, ironReward);
            int totalBossExperience = bossExperience + (4 + crystalReward * 2) + (4 + ironReward * 2);
            string rewardSummary = "+" + totalBossExperience + " XP · +" + (Character.skillPoints - skillPointsBefore) + " skill point(s) · +" + crystalReward + " crystal · +" + ironReward + " iron";
            string[] spellOrder = { "Emberbolt", "Aegis", "Stormcall", "Froststep", "VerdantSnare", "EchoingArcs", "Cometfall" };
            if (World.bossesDefeated <= spellOrder.Length)
            {
                string spell = spellOrder[World.bossesDefeated - 1];
                if (!Character.learnedSpells.Contains(spell))
                {
                    Character.learnedSpells.Add(spell);
                    CurrentSpell = spell;
                    ShowNotice("Learned " + SpellLabel(spell) + " · " + rewardSummary);
                }
            }
            else ShowNotice("Boss defeated · " + rewardSummary + " · rare materials secured");
            SaveCurrentState();
        }

        private int AwardExperience(int amount)
        {
            if (Character == null || amount <= 0) return 0;
            int previousLevel = Character.level;
            Character.experience += amount;
            while (Character.level < 99 && Character.experience >= ExperienceThreshold(Character.level + 1))
            {
                Character.level++;
                Character.skillPoints++;
            }
            int levelsGained = Character.level - previousLevel;
            if (levelsGained > 0)
            {
                PlayerHealth = Mathf.Min(MaxHealth, PlayerHealth + 15f * levelsGained);
                Character.health = Mathf.CeilToInt(PlayerHealth);
            }
            return levelsGained;
        }

        private static int ExperienceThreshold(int targetLevel)
        {
            int level = Mathf.Max(1, targetLevel);
            return 50 * (level - 1) * level;
        }

        public void Collect(ResourceKind kind, int amount)
        {
            Collect(kind, amount, ResourceKind.Timber, 0);
        }

        public void Collect(ResourceKind kind, int amount, ResourceKind bonusKind, int bonusAmount)
        {
            if (Character == null) return;
            Character.inventory.Add(kind, amount);
            int experience = 4 + amount * 2;
            string reward = "+" + amount + " " + kind.ToString().ToLowerInvariant();
            if (bonusAmount > 0)
            {
                Character.inventory.Add(bonusKind, bonusAmount);
                experience += 4 + bonusAmount * 2;
                reward += " · +" + bonusAmount + " " + bonusKind.ToString().ToLowerInvariant();
            }
            int levelsGained = AwardExperience(experience);
            string notice = reward + " · +" + experience + " XP";
            if (levelsGained > 0) notice = "LEVEL UP · " + Character.level + " · +" + levelsGained + " skill point(s) · " + notice;
            ShowResourceNotice(notice, kind, bonusKind, bonusAmount > 0);
            SaveData.Save();
        }

        public bool HasRoomForWildlifeNear(Vector3 position)
        {
            if (worldRoot == null) return false;
            EnemyActor[] creatures = worldRoot.GetComponentsInChildren<EnemyActor>();
            int nearby = 0;
            for (int i = 0; i < creatures.Length; i++)
                if (Vector3.Distance(position, creatures[i].transform.position) < 34f) nearby++;
            return nearby < 8;
        }

        public void EnemyDefeated(EnemyActor enemy)
        {
            if (enemy == null || Character == null) return;
            huntStreak = huntStreakTimer > 0f ? huntStreak + 1 : 1;
            huntStreakTimer = 8f;
            int streakBonus = Mathf.Clamp(huntStreak - 1, 0, 5);
            int coins = (enemy.kind == EnemyKind.HollowWisp ? 4 : enemy.kind == EnemyKind.AshHound ? 3 : 2) + streakBonus;
            Character.coins += coins;
            string salvage;
            if (enemy.kind == EnemyKind.HollowWisp)
            {
                Character.inventory.crystal += 1;
                salvage = "+1 crystal";
                if (UnityEngine.Random.value < 0.35f) { Character.inventory.amber += 1; salvage += " · +1 amber"; }
            }
            else if (enemy.kind == EnemyKind.AshHound)
            {
                Character.inventory.iron += 1;
                salvage = "+1 iron";
                if (UnityEngine.Random.value < 0.35f) { Character.inventory.coal += 1; salvage += " · +1 coal"; }
            }
            else
            {
                Character.inventory.fiber += 1;
                salvage = "+1 fiber";
                if (UnityEngine.Random.value < 0.3f) { Character.inventory.mooncap += 1; salvage += " · +1 mooncap"; }
            }
            int experienceReward = 18 + streakBonus * 2;
            int levelsGained = AwardExperience(experienceReward);
            SaveData.Save();
            string reward = "+" + coins + " coins · +" + experienceReward + " XP · " + salvage;
            if (huntStreak > 1) reward += " · HUNT ×" + huntStreak + " · bonus +" + streakBonus;
            if (levelsGained > 0) reward = "LEVEL UP · " + Character.level + " · +" + levelsGained + " skill point(s) · " + reward;
            ShowNotice(reward);
            Destroy(enemy.gameObject);
        }

        public bool BuyOffer(string offerId)
        {
            if (Character == null) return false;
            int price;
            switch (offerId)
            {
                case "spell_stormcall": price = 16; break;
                case "spell_froststep": price = 18; break;
                case "spell_verdant": price = 20; break;
                case "spell_echoing": price = 22; break;
                case "spell_cometfall": price = 25; break;
                case "tonic": price = 6; break;
                case "iron_bundle": price = 8; break;
                case "crystal_bundle": price = 9; break;
                case "timber_bundle": price = 5; break;
                case "fiber_bundle": price = 5; break;
                case "copper_bundle": price = 8; break;
                case "coal_bundle": price = 6; break;
                case "amber_bundle": price = 11; break;
                case "mooncap_bundle": price = 5; break;
                case "ward_kit": price = 15; break;
                default: return false;
            }
            string spell = offerId == "spell_stormcall" ? "Stormcall" : offerId == "spell_froststep" ? "Froststep" : offerId == "spell_verdant" ? "VerdantSnare" : offerId == "spell_echoing" ? "EchoingArcs" : offerId == "spell_cometfall" ? "Cometfall" : string.Empty;
            if (!string.IsNullOrEmpty(spell) && Character.learnedSpells.Contains(spell))
            {
                ShowNotice("That page is already written in your grimoire");
                return false;
            }
            if (Character.coins < price)
            {
                ShowNotice("You need " + price + " coins for that offer");
                return false;
            }
            Character.coins -= price;
            if (!string.IsNullOrEmpty(spell))
            {
                Character.learnedSpells.Add(spell);
                CurrentSpell = spell;
                ShowNotice("Learned " + SpellLabel(spell) + " · added to your bound grimoire");
            }
            else if (offerId == "tonic") { Character.inventory.tonics++; ShowNotice("Field tonic added to your pack"); }
            else if (offerId == "iron_bundle") { Character.inventory.iron += 5; ShowNotice("Iron bundle added to your pack"); }
            else if (offerId == "crystal_bundle") { Character.inventory.crystal += 3; ShowNotice("Crystal bundle added to your pack"); }
            else if (offerId == "timber_bundle") { Character.inventory.timber += 5; ShowNotice("Timber bundle added to your pack"); }
            else if (offerId == "fiber_bundle") { Character.inventory.fiber += 5; ShowNotice("Fiber bundle added to your pack"); }
            else if (offerId == "copper_bundle") { Character.inventory.copper += 4; ShowNotice("Copper bundle added to your pack"); }
            else if (offerId == "coal_bundle") { Character.inventory.coal += 4; ShowNotice("Coal bundle added to your pack"); }
            else if (offerId == "amber_bundle") { Character.inventory.amber += 2; ShowNotice("Amber bundle added to your pack"); }
            else if (offerId == "mooncap_bundle") { Character.inventory.mooncap += 4; ShowNotice("Mooncap bundle added to your pack"); }
            else if (offerId == "ward_kit") { Character.inventory.wardKits++; ShowNotice("Arcane ward kit added to your pack"); }
            SaveData.Save();
            return true;
        }

        public void RemoveResource(ResourceRecord record)
        {
            if (record != null) record.hitsLeft = 0;
            if (World.resources != null && record != null && !World.resources.Contains(record)) World.resources.Add(record);
            SaveData.Save();
        }

        public bool CanAfford(ResourceInventory cost)
        {
            ResourceInventory inv = Character.inventory;
            return inv.timber >= cost.timber && inv.stone >= cost.stone && inv.iron >= cost.iron && inv.crystal >= cost.crystal && inv.fiber >= cost.fiber &&
                inv.copper >= cost.copper && inv.coal >= cost.coal && inv.amber >= cost.amber && inv.mooncap >= cost.mooncap;
        }

        public void CraftWall()
        {
            if (!HasNearbyStation(StationKind.Workbench)) { ShowNotice("Use a Field Workbench to shape stonewall kits"); return; }
            ResourceInventory cost = new ResourceInventory { timber = 3, stone = 2, copper = 1 };
            if (!CanAfford(cost)) { ShowNotice("Wall needs 3 timber, 2 stone, and 1 copper"); return; }
            Character.inventory.timber -= cost.timber; Character.inventory.stone -= cost.stone; Character.inventory.copper -= cost.copper;
            Character.inventory.wallKits++;
            SaveData.Save();
            ShowNotice("Stonewall kit crafted · B to place");
        }

        public void CraftWard()
        {
            if (!HasNearbyStation(StationKind.Arcanum)) { ShowNotice("Use a Runesmith Altar to bind a ward kit"); return; }
            ResourceInventory cost = new ResourceInventory { stone = 2, crystal = 2, amber = 1 };
            if (!CanAfford(cost)) { ShowNotice("Arcane ward needs 2 stone, 2 crystal, and 1 amber"); return; }
            Character.inventory.stone -= cost.stone; Character.inventory.crystal -= cost.crystal; Character.inventory.amber -= cost.amber;
            Character.inventory.wardKits++;
            SaveData.Save();
            ShowNotice("Arcane ward kit crafted · B to place");
        }

        public void CraftTonic()
        {
            if (!HasNearbyStation(StationKind.Arcanum)) { ShowNotice("Use a Runesmith Altar to brew a field tonic"); return; }
            ResourceInventory cost = new ResourceInventory { fiber = 2, mooncap = 1 };
            if (!CanAfford(cost)) { ShowNotice("Field tonic needs 2 fiber and 1 mooncap"); return; }
            Character.inventory.fiber -= cost.fiber; Character.inventory.mooncap -= cost.mooncap;
            Character.inventory.tonics++;
            SaveData.Save();
            ShowNotice("Field tonic crafted · H to drink");
        }

        public bool CraftStationKit(StationKind kind)
        {
            if (kind == StationKind.Forge && !HasNearbyStation(StationKind.Workbench)) { ShowNotice("Build and use a Field Workbench before making a forge"); return false; }
            if (kind == StationKind.Arcanum && !HasNearbyStation(StationKind.Forge)) { ShowNotice("Build and use a Village Forge before making a Runesmith Altar"); return false; }
            ResourceInventory cost = kind == StationKind.Workbench ?
                new ResourceInventory { timber = 8, stone = 5 } : kind == StationKind.Forge ?
                new ResourceInventory { timber = 6, stone = 8, iron = 4 } :
                new ResourceInventory { timber = 4, stone = 5, crystal = 4, amber = 2 };
            if (!CanAfford(cost)) { ShowNotice("Not enough gathered materials for " + StationLabel(kind)); return false; }
            SpendResources(cost);
            if (kind == StationKind.Workbench) Character.inventory.workbenchKits++;
            else if (kind == StationKind.Forge) Character.inventory.forgeKits++;
            else Character.inventory.arcanumKits++;
            SaveData.Save();
            ShowNotice(StationLabel(kind) + " kit crafted · place it from your pack");
            return true;
        }

        public bool CraftEquipment(string recipe)
        {
            if (Character == null) return false;
            StationKind station = recipe == "wood_sword" || recipe == "hunter_bow" || recipe == "leather_armor" ? StationKind.Workbench :
                recipe == "iron_sword" || recipe == "war_axe" || recipe == "iron_armor" ? StationKind.Forge : StationKind.Arcanum;
            if (!HasNearbyStation(station)) { ShowNotice("Stand by a " + StationLabel(station) + " to craft that"); return false; }
            bool armor = recipe.EndsWith("_armor");
            List<string> owned = armor ? Character.ownedArmors : Character.ownedWeapons;
            if (owned.Contains(recipe)) { ShowNotice("You already crafted that " + (armor ? "armor" : "weapon")); return false; }
            ResourceInventory cost;
            switch (recipe)
            {
                case "wood_sword": cost = new ResourceInventory { timber = 5, fiber = 3 }; break;
                case "hunter_bow": cost = new ResourceInventory { timber = 5, fiber = 4, copper = 1 }; break;
                case "leather_armor": cost = new ResourceInventory { timber = 2, fiber = 9 }; break;
                case "iron_sword": cost = new ResourceInventory { iron = 6, timber = 2, copper = 1 }; break;
                case "war_axe": cost = new ResourceInventory { iron = 8, timber = 3, coal = 2 }; break;
                case "iron_armor": cost = new ResourceInventory { iron = 12, coal = 4, fiber = 3 }; break;
                case "starblade": cost = new ResourceInventory { iron = 4, crystal = 6, amber = 2 }; break;
                case "aether_armor": cost = new ResourceInventory { crystal = 5, amber = 4, fiber = 6 }; break;
                default: return false;
            }
            if (!CanAfford(cost)) { ShowNotice("Not enough gathered materials for " + (armor ? ArmorLabel(recipe) : WeaponLabel(recipe, Character.gunTier))); return false; }
            SpendResources(cost);
            owned.Add(recipe);
            SaveData.Save();
            ShowNotice((armor ? ArmorLabel(recipe) : WeaponLabel(recipe, Character.gunTier)) + " crafted · equip it in the field pack");
            return true;
        }

        private void SpendResources(ResourceInventory cost)
        {
            Character.inventory.timber -= cost.timber;
            Character.inventory.stone -= cost.stone;
            Character.inventory.iron -= cost.iron;
            Character.inventory.crystal -= cost.crystal;
            Character.inventory.fiber -= cost.fiber;
            Character.inventory.copper -= cost.copper;
            Character.inventory.coal -= cost.coal;
            Character.inventory.amber -= cost.amber;
            Character.inventory.mooncap -= cost.mooncap;
        }

        public void EquipWeapon(string weaponId)
        {
            if (Character == null) return;
            if (!string.IsNullOrEmpty(weaponId) && !Character.ownedWeapons.Contains(weaponId)) { ShowNotice("That weapon is not in your pack"); return; }
            Character.equippedWeapon = weaponId ?? string.Empty;
            if (Player != null) Player.RefreshHeldWeapon(Character.equippedWeapon, Character.gunTier);
            SaveData.Save();
            ShowNotice(string.IsNullOrEmpty(weaponId) ? "Weapon unequipped" : WeaponLabel(weaponId, Character.gunTier) + " equipped");
        }

        public void EquipArmor(string armorId)
        {
            if (Character == null) return;
            if (!string.IsNullOrEmpty(armorId) && !Character.ownedArmors.Contains(armorId)) { ShowNotice("That armor is not in your pack"); return; }
            Character.equippedArmor = armorId ?? string.Empty;
            SaveData.Save();
            ShowNotice(string.IsNullOrEmpty(armorId) ? "Armor unequipped" : ArmorLabel(armorId) + " equipped · " + EquippedArmorProtection + "% damage reduction");
        }

        public bool HasNearbyStation(StationKind kind)
        {
            if (worldRoot == null || Player == null) return false;
            StationActor[] stations = worldRoot.GetComponentsInChildren<StationActor>();
            for (int i = 0; i < stations.Length; i++)
                if (stations[i].kind == kind && Vector3.Distance(Player.transform.position, stations[i].transform.position) <= 5.5f) return true;
            return false;
        }

        public void BeginStationBuild(StationKind kind)
        {
            int count = kind == StationKind.Workbench ? Character.inventory.workbenchKits : kind == StationKind.Forge ? Character.inventory.forgeKits : Character.inventory.arcanumKits;
            if (count <= 0) { ShowNotice("Craft a " + StationLabel(kind) + " kit first"); return; }
            BuildModeKind = BuildKind.Station;
            BuildStationKind = kind;
            BuildMode = true;
            BuildRotation = Player != null ? Mathf.Round(Player.transform.eulerAngles.y / 90f) * 90f : 0f;
            CreateBuildGhost();
            ShowNotice(StationLabel(kind) + " preview ready · T snap · R rotate · click to place");
        }

        public void BeginBuild(BuildKind kind)
        {
            if (kind == BuildKind.Wall && Character.inventory.wallKits <= 0) { ShowNotice("Craft a stonewall kit first"); return; }
            if (kind == BuildKind.Ward && Character.inventory.wardKits <= 0) { ShowNotice("Craft an arcane ward first"); return; }
            BuildModeKind = kind;
            BuildMode = true;
            BuildRotation = Player != null ? Mathf.Round(Player.transform.eulerAngles.y / 90f) * 90f : 0f;
            CreateBuildGhost();
            ShowNotice("Ghost preview ready · T snap · R rotate · click to place");
        }

        private void PlaceBuilding(Vector3 at)
        {
            at = SnapBuildPoint(at);
            if (!CanPlaceBuilding(at, BuildRotation, BuildModeKind, out string reason)) { ShowNotice(reason); return; }
            if (BuildModeKind == BuildKind.Wall && Character.inventory.wallKits <= 0) { BuildMode = false; RemoveBuildGhost(); return; }
            if (BuildModeKind == BuildKind.Ward && Character.inventory.wardKits <= 0) { BuildMode = false; RemoveBuildGhost(); return; }
            if (BuildModeKind == BuildKind.Station && GetStationKitCount(BuildStationKind) <= 0) { BuildMode = false; RemoveBuildGhost(); return; }
            if (BuildModeKind == BuildKind.Wall) Character.inventory.wallKits--;
            else if (BuildModeKind == BuildKind.Ward) Character.inventory.wardKits--;
            else ConsumeStationKit(BuildStationKind);
            BuildRecord record = new BuildRecord { id = System.Guid.NewGuid().ToString("N"), kind = BuildModeKind, stationKind = BuildStationKind, x = at.x, z = at.z, yaw = BuildRotation };
            World.buildings.Add(record);
            CreateBuilding(record, true);
            BuildMode = false;
            RemoveBuildGhost();
            SaveCurrentState();
            ShowNotice("Structure placed and saved");
        }

        private void ToggleBuildMode()
        {
            if (BuildMode) { BuildMode = false; RemoveBuildGhost(); ShowNotice("Build mode closed"); return; }
            if (Character.inventory.wallKits > 0) BeginBuild(BuildKind.Wall);
            else if (Character.inventory.wardKits > 0) BeginBuild(BuildKind.Ward);
            else ShowNotice("Craft a wall or ward kit before building");
        }

        private Vector3 GetBuildGroundPoint()
        {
            if (MainCamera == null || Player == null) return Vector3.zero;
            Ray ray = MainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out float enter) && enter <= 90f) return ray.GetPoint(enter);
            Vector3 forward = Player.transform.forward;
            forward.y = 0;
            return Player.transform.position + (forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward) * 8f;
        }

        private Vector3 SnapBuildPoint(Vector3 point)
        {
            if (!BuildSnapEnabled) return new Vector3(point.x, 0, point.z);
            return new Vector3(Mathf.Round(point.x) * 1f, 0, Mathf.Round(point.z) * 1f);
        }

        private bool CanPlaceBuilding(Vector3 at, float yaw, BuildKind kind, out string reason)
        {
            if (Player == null) { reason = "Player not ready"; return false; }
            if (Vector3.Distance(at, Player.transform.position) > 13f) { reason = "Move closer · within 13 m"; return false; }
            Vector3 size = PlacementSize(kind, BuildStationKind);
            Vector3 center = at + Vector3.up * (size.y * 0.5f);
            Vector3 half = size * 0.46f;
            Collider[] overlaps = Physics.OverlapBox(center, half, Quaternion.Euler(0, yaw, 0), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider c = overlaps[i];
                if (c == null || c.GetComponentInParent<PlayerAvatar>() != null) continue;
                if (c.gameObject.name == "Mosslight ground" || c.gameObject.name == "Hollowglen road" || c.gameObject.name == "Plaza stone") continue;
                reason = DescribeBuildObstacle(c);
                return false;
            }
            reason = string.Empty;
            return true;
        }

        private void CreateBuildGhost()
        {
            RemoveBuildGhost();
            if (structureRoot == null) return;
            if (BuildModeKind == BuildKind.Wall)
                buildGhost = MakePrimitive(PrimitiveType.Cube, "Wall placement preview", structureRoot, Vector3.zero, new Vector3(2f, 1.3f, 0.55f), ColorMat(new Color(0.4f, 0.95f, 0.56f, 0.6f), true));
            else if (BuildModeKind == BuildKind.Ward)
                buildGhost = MakePrimitive(PrimitiveType.Cylinder, "Ward placement preview", structureRoot, Vector3.zero, new Vector3(1.25f, 1.5f, 1.25f), ColorMat(new Color(0.35f, 0.9f, 0.95f, 0.6f), true));
            else
                buildGhost = MakePrimitive(PrimitiveType.Cube, StationLabel(BuildStationKind) + " placement preview", structureRoot, Vector3.zero, PlacementSize(BuildKind.Station, BuildStationKind), ColorMat(new Color(0.55f, 0.9f, 0.58f, 0.62f), true));
            Collider collider = buildGhost.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            buildGhostRenderer = buildGhost.GetComponent<Renderer>();
        }

        private string DescribeBuildObstacle(Collider obstacle)
        {
            if (obstacle == null) return "Something is in the way";
            if (obstacle.GetComponentInParent<NpcActor>() != null) return "Someone is standing there";
            for (Transform part = obstacle.transform; part != null && part != worldRoot; part = part.parent)
            {
                string label = part.name.ToLowerInvariant();
                if (label.Contains("tree") || label.Contains("oak") || label.Contains("pine")) return "A tree is in the way";
                if (label.Contains("rock") || label.Contains("ore")) return "A rock is in the way";
                if (label.Contains("wall") || label.Contains("house") || label.Contains("building")) return "Another structure is in the way";
                if (label.Contains("guard") || label.Contains("villager")) return "Someone is standing there";
            }
            return "Something is in the way";
        }
        private void UpdateBuildPreview(Vector3 cursorWorld)
        {
            if (buildGhost == null) CreateBuildGhost();
            if (buildGhost == null) return;
            Vector3 at = SnapBuildPoint(cursorWorld);
            BuildPreviewValid = CanPlaceBuilding(at, BuildRotation, BuildModeKind, out string reason);
            BuildPreviewReason = BuildPreviewValid ? "Ready to place" : reason;
            buildGhost.transform.position = at + Vector3.up * (PlacementSize(BuildModeKind, BuildStationKind).y * 0.5f);
            buildGhost.transform.rotation = Quaternion.Euler(0, BuildRotation, 0);
            if (buildGhostRenderer != null)
                buildGhostRenderer.sharedMaterial = BuildPreviewValid ? ColorMat(new Color(0.42f, 0.95f, 0.54f, 0.72f), true) : ColorMat(new Color(0.98f, 0.32f, 0.25f, 0.72f), true);
        }

        private void RemoveBuildGhost()
        {
            if (buildGhost != null) Destroy(buildGhost);
            buildGhost = null;
            buildGhostRenderer = null;
            BuildPreviewValid = false;
            BuildPreviewReason = "Aim at open ground";
        }

        private void CreateBuilding(BuildRecord record, bool saveNotNeeded)
        {
            GameObject build;
            if (record.kind == BuildKind.Wall)
            {
                build = MakePrimitive(PrimitiveType.Cube, "Stonewall", structureRoot, new Vector3(record.x, 0.65f, record.z), new Vector3(2f, 1.3f, 0.55f), ColorMat(new Color(0.42f, 0.47f, 0.44f)));
            }
            else if (record.kind == BuildKind.Ward)
            {
                build = MakePrimitive(PrimitiveType.Cylinder, "Arcane ward", structureRoot, new Vector3(record.x, 0.75f, record.z), new Vector3(1.25f, 1.5f, 1.25f), ColorMat(new Color(0.26f, 0.74f, 0.73f), true));
            }
            else build = CreateStationModel(record);
            build.transform.rotation = Quaternion.Euler(0, record.yaw, 0);
            if (record.kind == BuildKind.Wall)
            {
                for (int face = -1; face <= 1; face += 2)
                {
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < 3; col++)
                        {
                            float x = -0.67f + col * 0.67f + (row == 0 ? 0.12f : -0.08f);
                            float y = 0.31f + row * 0.62f;
                            Color stone = (row + col) % 2 == 0 ? new Color(0.56f, 0.59f, 0.53f) : new Color(0.48f, 0.52f, 0.47f);
                            DecorPart(PrimitiveType.Cube, "Wall face stone", build.transform, new Vector3(x, y, face * 0.29f), new Vector3(0.59f, 0.48f, 0.09f), ColorMat(stone));
                        }
                }
                DecorPart(PrimitiveType.Cube, "Wall capstone", build.transform, new Vector3(0, 0.68f, 0), new Vector3(2.08f, 0.12f, 0.62f), ColorMat(new Color(0.58f, 0.61f, 0.55f)));
            }
            else if (record.kind == BuildKind.Ward)
            {
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3f;
                    DecorPart(PrimitiveType.Sphere, "Ward rune light", build.transform,
                        new Vector3(Mathf.Cos(angle) * 0.52f, 0.86f + (i % 2) * 0.18f, Mathf.Sin(angle) * 0.52f),
                        Vector3.one * 0.18f, ColorMat(new Color(0.45f, 0.95f, 0.88f), true));
                }
                GameObject rune = DecorPart(PrimitiveType.Capsule, "Ward heart", build.transform, new Vector3(0, 1.2f, 0), new Vector3(0.22f, 0.67f, 0.22f), ColorMat(new Color(0.57f, 0.86f, 0.97f), true));
                rune.transform.localRotation = Quaternion.Euler(0, 0, 12f);
            }
            BuildingActor actor = build.AddComponent<BuildingActor>();
            actor.Initialize(record);
            if (record.kind == BuildKind.Station) build.AddComponent<StationActor>().Initialize(record.stationKind);
        }

        private GameObject CreateStationModel(BuildRecord record)
        {
            bool forge = record.stationKind == StationKind.Forge;
            bool arcanum = record.stationKind == StationKind.Arcanum;
            string label = StationLabel(record.stationKind);
            GameObject root = new GameObject(label);
            root.transform.SetParent(structureRoot, false);
            root.transform.position = new Vector3(record.x, 0, record.z);
            Material wood = ColorMat(new Color(0.35f, 0.23f, 0.14f));
            Material metal = ColorMat(new Color(0.38f, 0.44f, 0.44f));
            Material glow = ColorMat(arcanum ? new Color(0.38f, 0.82f, 0.91f) : new Color(0.97f, 0.48f, 0.2f), true);
            if (!arcanum)
            {
                for (int side = -1; side <= 1; side += 2)
                    for (int front = -1; front <= 1; front += 2)
                        DecorPart(PrimitiveType.Cube, "Station leg", root.transform, new Vector3(side * 0.9f, 0.45f, front * 0.48f), new Vector3(0.16f, 0.9f, 0.16f), wood);
                DecorPart(PrimitiveType.Cube, "Work surface", root.transform, new Vector3(0, 0.96f, 0), new Vector3(2.25f, 0.2f, 1.35f), wood);
            }
            if (forge)
            {
                DecorPart(PrimitiveType.Cube, "Forge stone hearth", root.transform, new Vector3(0, 1.35f, 0.2f), new Vector3(1.2f, 0.75f, 0.8f), metal);
                GameObject fire = DecorPart(PrimitiveType.Sphere, "Forge ember", root.transform, new Vector3(0, 1.38f, 0.62f), new Vector3(0.48f, 0.35f, 0.16f), glow);
                fire.GetComponent<Collider>().enabled = false;
                DecorPart(PrimitiveType.Cube, "Anvil block", root.transform, new Vector3(-0.7f, 1.25f, -0.15f), new Vector3(0.62f, 0.32f, 0.52f), metal);
                DecorPart(PrimitiveType.Cube, "Anvil horn", root.transform, new Vector3(-0.93f, 1.42f, -0.15f), new Vector3(0.34f, 0.1f, 0.22f), metal);
            }
            else if (arcanum)
            {
                DecorPart(PrimitiveType.Cylinder, "Runesmith altar base", root.transform, new Vector3(0, 0.35f, 0), new Vector3(2.1f, 0.35f, 2.1f), metal);
                DecorPart(PrimitiveType.Cylinder, "Runesmith altar crown", root.transform, new Vector3(0, 0.63f, 0), new Vector3(1.55f, 0.14f, 1.55f), wood);
                GameObject crystal = MakeCone("Altar crystal", root.transform, new Vector3(0, 1.25f, 0), new Vector3(0.58f, 1.15f, 0.58f), glow);
                Collider crystalCollider = crystal.GetComponent<Collider>();
                if (crystalCollider != null) crystalCollider.enabled = false;
                for (int i = 0; i < 4; i++)
                {
                    float angle = i * 90f * Mathf.Deg2Rad;
                    DecorPart(PrimitiveType.Sphere, "Orbiting rune", root.transform, new Vector3(Mathf.Cos(angle) * 0.86f, 1f, Mathf.Sin(angle) * 0.86f), Vector3.one * 0.2f, glow);
                }
            }
            else
            {
                DecorPart(PrimitiveType.Cube, "Carpenter's tool rack", root.transform, new Vector3(0, 1.2f, -0.38f), new Vector3(1.4f, 0.42f, 0.12f), metal);
                DecorPart(PrimitiveType.Cylinder, "Wooden mallet", root.transform, new Vector3(-0.42f, 1.12f, 0.12f), new Vector3(0.09f, 0.48f, 0.09f), wood);
                DecorPart(PrimitiveType.Cube, "Mallet head", root.transform, new Vector3(-0.42f, 1.38f, 0.12f), new Vector3(0.32f, 0.14f, 0.17f), wood);
            }
            BoxCollider stationCollider = root.AddComponent<BoxCollider>();
            stationCollider.center = new Vector3(0, forge ? 0.9f : arcanum ? 0.8f : 0.72f, 0);
            stationCollider.size = forge ? new Vector3(2.35f, 1.8f, 1.65f) : arcanum ? new Vector3(2.15f, 1.6f, 2.15f) : new Vector3(2.4f, 1.45f, 1.5f);
            return root;
        }

        private Vector3 PlacementSize(BuildKind kind, StationKind station)
        {
            if (kind == BuildKind.Wall) return new Vector3(2f, 1.3f, 0.55f);
            if (kind == BuildKind.Ward) return new Vector3(1.25f, 1.5f, 1.25f);
            if (station == StationKind.Forge) return new Vector3(2.4f, 1.9f, 1.7f);
            if (station == StationKind.Arcanum) return new Vector3(2.2f, 1.7f, 2.2f);
            return new Vector3(2.4f, 1.5f, 1.5f);
        }

        private int GetStationKitCount(StationKind kind)
        {
            if (Character == null) return 0;
            return kind == StationKind.Workbench ? Character.inventory.workbenchKits : kind == StationKind.Forge ? Character.inventory.forgeKits : Character.inventory.arcanumKits;
        }

        private void ConsumeStationKit(StationKind kind)
        {
            if (kind == StationKind.Workbench) Character.inventory.workbenchKits--;
            else if (kind == StationKind.Forge) Character.inventory.forgeKits--;
            else Character.inventory.arcanumKits--;
        }

        public bool Upgrade(string node)
        {
            if (Character == null) return false;
            bool firearm = node == "firearm";
            int rank = firearm ? Character.gunTier : node == "power" ? Character.gunPower : node == "speed" ? Character.gunSpeed : node == "range" ? Character.gunRange : Character.maxHealthBonus;
            int max = firearm ? 2 : node == "power" ? 5 : node == "speed" ? 5 : node == "range" ? 3 : 4;
            int pointCost = firearm ? (rank == 0 ? 2 : 3) : 1 + rank / 2;
            int ironCost = firearm ? (rank == 0 ? 6 : 10) : node == "power" ? 3 + rank * 2 : node == "speed" ? 2 + rank : node == "range" ? 2 + rank : 1 + rank;
            int crystalCost = firearm ? (rank == 0 ? 0 : 3) : node == "range" || node == "health" ? Mathf.Max(0, rank - 1) : 0;
            int coalCost = firearm ? (rank == 0 ? 3 : 5) : node == "power" ? 1 + rank : 0;
            int copperCost = firearm ? (rank == 0 ? 4 : 6) : node == "speed" ? 1 + rank : 0;
            if (rank >= max) { ShowNotice("That skill is fully trained"); return false; }
            if (Character.skillPoints < pointCost || Character.inventory.iron < ironCost || Character.inventory.crystal < crystalCost || Character.inventory.coal < coalCost || Character.inventory.copper < copperCost)
            {
                ShowNotice("Need " + pointCost + " point(s), " + ironCost + " iron" + (crystalCost > 0 ? ", " + crystalCost + " crystal" : "") +
                    (coalCost > 0 ? ", " + coalCost + " coal" : "") + (copperCost > 0 ? ", " + copperCost + " copper" : ""));
                return false;
            }
            Character.skillPoints -= pointCost;
            Character.inventory.iron -= ironCost;
            Character.inventory.crystal -= crystalCost;
            Character.inventory.coal -= coalCost;
            Character.inventory.copper -= copperCost;
            if (firearm)
            {
                Character.gunTier++;
                if (Character.equippedWeapon == "pistol" && Player != null) Player.RefreshHeldWeapon(Character.equippedWeapon, Character.gunTier);
            }
            else if (node == "power") Character.gunPower++;
            else if (node == "speed") Character.gunSpeed++;
            else if (node == "range") Character.gunRange++;
            else { Character.maxHealthBonus++; PlayerHealth += 15; }
            SaveData.Save();
            ShowNotice(firearm ? "Firearm evolved · " + WeaponLabel("pistol", Character.gunTier) : "Skill learned · " + node);
            return true;
        }

        public int DamagePerShot => (Character == null ? 10 : Character.gunTier == 0 ? 10 : Character.gunTier == 1 ? 22 : 36) + (Character != null ? Character.gunPower * 7 : 0);
        public string EquippedWeaponLabel => Character == null ? "None" : WeaponLabel(Character.equippedWeapon, Character.gunTier);
        public string EquippedArmorLabel => Character == null || string.IsNullOrEmpty(Character.equippedArmor) ? "No armor" : ArmorLabel(Character.equippedArmor);
        public int EquippedArmorProtection => Character == null ? 0 : Mathf.RoundToInt(ArmorDamageReduction * 100f);
        private float ArmorDamageReduction => Character == null ? 0f : Character.equippedArmor == "leather_armor" ? 0.12f : Character.equippedArmor == "iron_armor" ? 0.27f : Character.equippedArmor == "aether_armor" ? 0.4f : 0f;

        public static string WeaponLabel(string id, int gunTier)
        {
            if (string.IsNullOrEmpty(id)) return "Unequipped";
            switch (id)
            {
                case "pistol": return gunTier <= 0 ? "Field Revolver" : gunTier == 1 ? "Iron Repeater" : "Suncoil Handcannon";
                case "wood_sword": return "Oakwood Sword";
                case "iron_sword": return "Iron Longsword";
                case "war_axe": return "Rampart War Axe";
                case "hunter_bow": return "Hunter Bow";
                case "starblade": return "Starforged Blade";
                default: return id;
            }
        }

        public static string ArmorLabel(string id)
        {
            switch (id)
            {
                case "leather_armor": return "Trail Leather";
                case "iron_armor": return "Rampart Plate";
                case "aether_armor": return "Aetherweave";
                default: return id;
            }
        }

        public static int ArmorProtectionFor(string id)
        {
            return id == "leather_armor" ? 12 : id == "iron_armor" ? 27 : id == "aether_armor" ? 40 : 0;
        }

        public static string StationLabel(StationKind kind)
        {
            switch (kind)
            {
                case StationKind.Forge: return "Village Forge";
                case StationKind.Arcanum: return "Runesmith Altar";
                default: return "Field Workbench";
            }
        }
        public int MaxHealthDisplay => Mathf.RoundToInt(MaxHealth);
        public float HealthFraction => MaxHealth > 0 ? Mathf.Clamp01(PlayerHealth / MaxHealth) : 1;
        public int ExperienceForNextLevel => Character == null || Character.level >= 99 ? 0 : ExperienceThreshold(Character.level + 1) - ExperienceThreshold(Character.level);
        public int ExperienceInCurrentLevel => Character == null ? 0 : Mathf.Max(0, Character.experience - ExperienceThreshold(Character.level));
        public int ExperienceToNextLevel => Mathf.Max(0, ExperienceForNextLevel - ExperienceInCurrentLevel);
        public float ExperienceFraction => Character == null ? 0f : Character.level >= 99 ? 1f : Mathf.Clamp01((float)ExperienceInCurrentLevel / Mathf.Max(1, ExperienceForNextLevel));
        public float BossHealthFraction => CurrentBoss != null && CurrentBoss.maxHealth > 0 ? Mathf.Clamp01(CurrentBoss.health / CurrentBoss.maxHealth) : 0;
        public string NoticeText => noticeTimer > 0 ? Notice : string.Empty;
        public int NoticeResourceIconA => noticeTimer > 0 ? noticeResourceIconA : -1;
        public int NoticeResourceIconB => noticeTimer > 0 ? noticeResourceIconB : -1;
        public bool IsHurt => hurtFlash > 0;
        public float DamageDirectionFraction => Mathf.Clamp01(damageDirectionTimer / 0.42f);
        public float DamageDirectionAngle => damageDirectionAngle;
        public float CombatHitFraction => Mathf.Clamp01(combatHitTimer / 0.24f);
        public bool CombatTargetIsBoss => combatTargetBoss != null && combatTargetBoss.health > 0;
        public bool HasCombatTarget => (combatTargetBoss != null && combatTargetBoss.health > 0) || (combatTargetEnemy != null && combatTargetEnemy.health > 0);
        public string CombatTargetName => combatTargetBoss != null ? combatTargetBoss.DisplayName : combatTargetEnemy == null ? string.Empty : combatTargetEnemy.kind == EnemyKind.AshHound ? "Ash Hound" : combatTargetEnemy.kind == EnemyKind.HollowWisp ? "Hollow Wisp" : "Bogling";
        public float CombatTargetHealthFraction => combatTargetBoss != null ? Mathf.Clamp01(combatTargetBoss.health / Mathf.Max(1f, combatTargetBoss.maxHealth)) : combatTargetEnemy != null ? Mathf.Clamp01(combatTargetEnemy.health / Mathf.Max(1f, combatTargetEnemy.maxHealth)) : 0f;
        public string CombatTargetHealthText => combatTargetBoss != null ? Mathf.CeilToInt(combatTargetBoss.health) + " / " + Mathf.CeilToInt(combatTargetBoss.maxHealth) : combatTargetEnemy != null ? Mathf.CeilToInt(combatTargetEnemy.health) + " / " + Mathf.CeilToInt(combatTargetEnemy.maxHealth) : string.Empty;
        public bool CombatKillMarkerActive => combatKillTimer > 0;
        public int HuntStreak => huntStreak;
        public float HuntStreakFraction => Mathf.Clamp01(huntStreakTimer / 8f);
        public void RegisterCombatHit(bool killed) { combatHitTimer = 0.24f; combatKillTimer = killed ? 0.72f : 0f; }
        public string CurrentWorldName => World != null ? World.name : "";
        public int BossesDefeated => World != null ? World.bossesDefeated : 0;
        public string PortalPrompt
        {
            get
            {
                if (Player == null || World == null || Vector3.Distance(Player.transform.position, portalPosition) > 5.5f) return string.Empty;
                if (CurrentBoss != null) return "A boss already guards the gate";
                return "E  Awaken " + BossActor.BossNameForTier(World.bossesDefeated + 1) + " · Tier " + (World.bossesDefeated + 1);
            }
        }

        public void ShowNotice(string text) { Notice = text; noticeTimer = 2.5f; noticeResourceIconA = -1; noticeResourceIconB = -1; }
        private void ShowResourceNotice(string text, ResourceKind primary, ResourceKind bonus, bool hasBonus) { ShowNotice(text); noticeResourceIconA = (int)primary; noticeResourceIconB = hasBonus ? (int)bonus : -1; }

        public void ToggleDeveloperFlight()
        {
            if (Player == null) return;
            Player.SetDeveloperFlight(!Player.DeveloperFlight);
            ShowNotice(Player.DeveloperFlight ? "Developer flight on · Space rise · Ctrl descend" : "Developer flight off");
        }

        public void TeleportHome()
        {
            if (Player == null || World == null) return;
            Player.SetDeveloperFlight(false);
            Player.Teleport(WorldGenerator.VillageSpawnPoint);
            Player.transform.rotation = Quaternion.identity;
            UpdateWorldStreaming(Player.transform.position, true);
            SaveCurrentState();
            ShowNotice("Returned to Hollowglen waystone");
        }

        public void CloseVendor() => CurrentVendor = null;

        public void SaveCurrentState()
        {
            if (Character != null && World != null && Player != null)
            {
                Character.health = Mathf.RoundToInt(PlayerHealth);
                WorldVisitData visit = Character.Visit(World.id);
                visit.x = Player.transform.position.x;
                visit.z = Player.transform.position.z;
            }
            SaveData.Save();
        }

        private void CleanupWorld()
        {
            BuildMode = false;
            RemoveBuildGhost();
            if (MainCamera != null && worldRoot != null && MainCamera.transform.IsChildOf(worldRoot)) MainCamera.transform.SetParent(null, true);
            if (worldRoot != null) Destroy(worldRoot.gameObject);
            streamingChunks.Clear();
            villageResidents.Clear();
            discoveredMarkers.Clear();
            mapMarkerCacheTime = -10f;
            hasStreamedChunkCenter = false;
            worldRoot = null; resourceRoot = null; structureRoot = null; projectileRoot = null; portal = null;
            Player = null; CurrentBoss = null; CurrentVendor = null;
        }

        public void ReturnToMenu() => ShowMenu();

        public int SpellCount => Character != null && Character.learnedSpells != null ? Character.learnedSpells.Count : 0;
        public string SpellAt(int index) => index >= 0 && index < SpellCount ? Character.learnedSpells[index] : string.Empty;
        public bool IsSelectedSpell(int index) => SpellAt(index) == CurrentSpell;
        public string CurrentSpellLabel => string.IsNullOrEmpty(CurrentSpell) ? "Bound Grimoire · empty" : SpellLabel(CurrentSpell);

        private void OnDestroy()
        {
            SaveCurrentState();
        }

        private void OnApplicationPause(bool paused) { if (paused) SaveCurrentState(); }
        private void OnApplicationQuit() => SaveCurrentState();
    }
}
