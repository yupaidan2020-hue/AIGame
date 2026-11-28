using System;
using System.Collections.Generic;
using UnityEngine;

namespace MosslightFrontier
{
    public enum BossArchetype { Mireheart, Stoneback, Cinderwing, ThornMatriarch, HollowKnight }
    public enum NpcKind { Spellkeeper, Apothecary, Smith, Trader, Villager, Guard }
    public enum EnemyKind { Bogling, AshHound, HollowWisp }

    public static class WorldGenerator
    {
        public static readonly Vector2 VillageCenter = new Vector2(-21f, -18f);
        public const int ChunkSize = 32;
        public const float VillageSafeRadius = 29f;
        public static Vector3 VillageSpawnPoint => new Vector3(VillageCenter.x, 0, VillageCenter.y + 3.2f);

        public static void FillResources(WorldData world)
        {
            if (world.resources == null) world.resources = new List<ResourceRecord>();
            if (world.resourceContentVersion < 6)
            {
                // Older saves placed resource nodes almost on top of one another. Keep
                // mined-state records and a spaced subset so revisiting stays consistent.
                List<ResourceRecord> spaced = new List<ResourceRecord>();
                for (int i = 0; i < world.resources.Count; i++)
                {
                    ResourceRecord record = world.resources[i];
                    if (record == null) continue;
                    bool crowded = false;
                    for (int kept = 0; kept < spaced.Count; kept++)
                    {
                        float dx = spaced[kept].x - record.x;
                        float dz = spaced[kept].z - record.z;
                        if (dx * dx + dz * dz < 6.5f * 6.5f) { crowded = true; break; }
                    }
                    if (!crowded || record.hitsLeft <= 0) spaced.Add(record);
                }
                world.resources = spaced;
                world.resourceContentVersion = 6;
            }
        }

        public static Vector2Int ChunkOf(float x, float z)
        {
            return new Vector2Int(Mathf.FloorToInt(x / ChunkSize), Mathf.FloorToInt(z / ChunkSize));
        }

        public static int ChunkSeed(int worldSeed, int chunkX, int chunkZ)
        {
            unchecked { return worldSeed ^ (chunkX * 73856093) ^ (chunkZ * 19349663); }
        }

        public static bool IsSafeArea(Vector3 point)
        {
            return Vector2.Distance(new Vector2(point.x, point.z), VillageCenter) <= VillageSafeRadius;
        }

        public static List<ResourceRecord> EnsureChunkResources(WorldData world, int chunkX, int chunkZ)
        {
            if (world.resources == null) world.resources = new List<ResourceRecord>();
            int seed = ChunkSeed(world.seed, chunkX, chunkZ);
            int targetCount = new System.Random(seed ^ 0x3A71).Next(2, 5);
            string idPrefix = "chunk_" + chunkX + "_" + chunkZ + "_";
            int placed = 0;
            for (int i = 0; i < world.resources.Count; i++)
                if (world.resources[i] != null && world.resources[i].id != null && world.resources[i].id.StartsWith(idPrefix, StringComparison.Ordinal)) placed++;

            for (int attempt = 0; placed < targetCount && attempt < targetCount * 18; attempt++)
            {
                string id = idPrefix + attempt;
                bool alreadyExists = false;
                for (int i = 0; i < world.resources.Count; i++)
                    if (world.resources[i] != null && world.resources[i].id == id) { alreadyExists = true; break; }
                if (alreadyExists) { placed++; continue; }

                System.Random candidate = new System.Random(unchecked(seed ^ (attempt * 83492791) ^ 0x3A71));
                float x = chunkX * ChunkSize + 2.5f + (float)candidate.NextDouble() * (ChunkSize - 5f);
                float z = chunkZ * ChunkSize + 2.5f + (float)candidate.NextDouble() * (ChunkSize - 5f);
                if (IsReserved(x, z)) continue;
                bool crowded = false;
                for (int i = 0; i < world.resources.Count; i++)
                {
                    ResourceRecord existing = world.resources[i];
                    if (existing != null && (existing.x - x) * (existing.x - x) + (existing.z - z) * (existing.z - z) < 6.5f * 6.5f)
                    { crowded = true; break; }
                }
                if (crowded) continue;
                int roll = candidate.Next(100);
                NodeKind kind = roll < 28 ? NodeKind.Tree : roll < 48 ? NodeKind.Boulder : roll < 58 ? NodeKind.IronVein :
                    roll < 68 ? NodeKind.CopperVein : roll < 76 ? NodeKind.CoalSeam : roll < 84 ? NodeKind.CrystalCluster :
                    roll < 90 ? NodeKind.Brush : roll < 95 ? NodeKind.MooncapPatch : NodeKind.AmberCluster;
                world.resources.Add(NewResource(kind, x, z, id));
                placed++;
            }
            List<ResourceRecord> chunkResources = new List<ResourceRecord>();
            for (int i = 0; i < world.resources.Count; i++)
            {
                ResourceRecord record = world.resources[i];
                if (record == null) continue;
                Vector2Int position = ChunkOf(record.x, record.z);
                if (position.x == chunkX && position.y == chunkZ) chunkResources.Add(record);
            }
            return chunkResources;
        }

        private static ResourceRecord NewResource(NodeKind kind, float x, float z, string id = null)
        {
            return new ResourceRecord
            {
                id = id ?? Guid.NewGuid().ToString("N"),
                kind = kind,
                x = x,
                z = z,
                hitsLeft = kind == NodeKind.Tree || kind == NodeKind.Brush || kind == NodeKind.MooncapPatch ? 2 : 3
            };
        }

        public static bool ReserveLandmarks(WorldData world)
        {
            if (world == null || world.resources == null) return false;
            bool changed = false;
            System.Random random = new System.Random(world.seed ^ 0x45A17);
            for (int i = 0; i < world.resources.Count; i++)
            {
                ResourceRecord record = world.resources[i];
                if (record == null || !IsReserved(record.x, record.z)) continue;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float radius = 10f + (float)random.NextDouble() * 24f;
                    float x = Mathf.Cos(angle) * radius;
                    float z = Mathf.Sin(angle) * radius;
                    if (IsReserved(x, z)) continue;
                    record.x = x;
                    record.z = z;
                    changed = true;
                    break;
                }
            }
            return changed;
        }

        public static bool IsReserved(float x, float z)
        {
            Vector2 point = new Vector2(x, z);
            if (Vector2.Distance(point, VillageCenter) < VillageSafeRadius) return true;
            if (Mathf.Abs(x) < 1.8f && z > -19f && z < 29f) return true;
            if (Mathf.Abs(z - VillageCenter.y) < 1.4f && x > VillageCenter.x + 10f && x < 1f) return true;
            return Vector2.Distance(point, new Vector2(0, 28)) < 4.2f;
        }
    }

    public sealed class PlayerAvatar : MonoBehaviour
    {
        public CharacterController controller;
        public Transform gun;
        public GameManager game;
        private float verticalVelocity;
        private float pitch;
        private float weaponSwingTimer;
        private Vector3 dodgeDirection;
        private float dodgeTimer;
        private float dodgeCooldownTimer;
        private Transform viewWeaponRoot;
        public float LookSensitivity { get; private set; } = 0.12f;
        public bool DeveloperFlight { get; private set; }
        public bool IsInvulnerable => dodgeTimer > 0f;

        public void Initialize(GameManager owner)
        {
            game = owner;
            controller = gameObject.AddComponent<CharacterController>();
            controller.height = 1.85f;
            controller.radius = 0.42f;
            controller.center = new Vector3(0, 0.92f, 0);
            Camera camera = game.MainCamera;
            camera.transform.SetParent(transform, false);
            camera.transform.localPosition = new Vector3(0, 1.62f, 0);
            pitch = 8f;
            camera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            SetLookSensitivity(PlayerPrefs.GetFloat("MosslightFrontier.LookSensitivity", 0.12f));
            camera.fieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat("MosslightFrontier.CameraFov", 75f), 60f, 100f);
            RefreshHeldWeapon(game.Character.equippedWeapon, game.Character.gunTier);
        }

        public void RefreshHeldWeapon(string weaponId, int gunTier)
        {
            if (viewWeaponRoot != null) Destroy(viewWeaponRoot.gameObject);
            viewWeaponRoot = null;
            gun = null;
            if (string.IsNullOrEmpty(weaponId) || game == null || game.MainCamera == null) return;
            GameObject viewModel = new GameObject("First person " + GameManager.WeaponLabel(weaponId, gunTier));
            viewWeaponRoot = viewModel.transform;
            viewWeaponRoot.SetParent(game.MainCamera.transform, false);
            viewWeaponRoot.localPosition = new Vector3(0.34f, -0.28f, 0.62f);
            gun = viewWeaponRoot;
            Material steel = GameManager.ColorMat(new Color(0.19f, 0.26f, 0.27f));
            Material brass = GameManager.ColorMat(new Color(0.74f, 0.49f, 0.2f));
            Material wood = GameManager.ColorMat(new Color(0.3f, 0.16f, 0.1f));
            Material glove = GameManager.ColorMat(new Color(0.44f, 0.34f, 0.22f));
            HeldPart(PrimitiveType.Cube, "Ranger cuff", new Vector3(-0.08f, -0.2f, -0.18f), new Vector3(0.17f, 0.22f, 0.23f), GameManager.ColorMat(new Color(0.14f, 0.28f, 0.24f)));
            HeldPart(PrimitiveType.Sphere, "Gloved hand", new Vector3(0, -0.1f, -0.015f), new Vector3(0.16f, 0.12f, 0.16f), glove);

            if (weaponId == "pistol")
            {
                float length = gunTier == 0 ? 0.31f : gunTier == 1 ? 0.43f : 0.37f;
                HeldPart(PrimitiveType.Cube, "Firearm receiver", new Vector3(0, 0.04f, 0.08f), new Vector3(0.14f, 0.14f, length), steel);
                GameObject barrel = HeldPart(PrimitiveType.Cylinder, gunTier == 2 ? "Suncoil barrel" : "Reinforced barrel", new Vector3(0, 0.08f, 0.12f + length * 0.52f), new Vector3(0.05f, length * 0.45f, 0.05f), steel);
                barrel.transform.localRotation = Quaternion.Euler(90, 0, 0);
                HeldPart(PrimitiveType.Cylinder, gunTier == 0 ? "Brass revolver cylinder" : "Repeater drum", new Vector3(0, 0.02f, 0.02f), new Vector3(0.078f, 0.074f, 0.078f), brass);
                HeldPart(PrimitiveType.Cube, "Walnut grip", new Vector3(0, -0.12f, -0.01f), new Vector3(0.1f, 0.19f, 0.12f), wood);
                if (gunTier > 0)
                {
                    HeldPart(PrimitiveType.Cube, "Sight rail", new Vector3(0, 0.13f, 0.14f), new Vector3(0.045f, 0.055f, length * 0.76f), brass);
                    HeldPart(PrimitiveType.Sphere, "Arcane charge", new Vector3(0.1f, 0.08f, 0.18f), Vector3.one * 0.11f, GameManager.ColorMat(new Color(0.38f, 0.86f, 0.91f), true));
                }
                if (gunTier > 1)
                    HeldPart(PrimitiveType.Cylinder, "Second focusing barrel", new Vector3(-0.075f, 0.045f, 0.31f), new Vector3(0.032f, 0.2f, 0.032f), brass).transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            else if (weaponId == "hunter_bow")
            {
                HeldPart(PrimitiveType.Capsule, "Ashwood bow stave", new Vector3(0, 0.12f, 0.15f), new Vector3(0.055f, 0.72f, 0.055f), wood).transform.localRotation = Quaternion.Euler(0, 0, -12);
                HeldPart(PrimitiveType.Capsule, "Upper bow limb", new Vector3(-0.15f, 0.12f, 0.15f), new Vector3(0.045f, 0.36f, 0.045f), brass).transform.localRotation = Quaternion.Euler(0, 0, -28);
                HeldPart(PrimitiveType.Capsule, "Lower bow limb", new Vector3(0.15f, 0.12f, 0.15f), new Vector3(0.045f, 0.36f, 0.045f), brass).transform.localRotation = Quaternion.Euler(0, 0, 28);
                LineRenderer bowstring = viewWeaponRoot.gameObject.AddComponent<LineRenderer>();
                bowstring.useWorldSpace = false;
                bowstring.positionCount = 2;
                bowstring.startWidth = 0.018f;
                bowstring.endWidth = 0.018f;
                bowstring.material = GameManager.ColorMat(new Color(0.88f, 0.79f, 0.61f));
                bowstring.SetPosition(0, new Vector3(-0.23f, 0.48f, 0.15f));
                bowstring.SetPosition(1, new Vector3(0.23f, -0.24f, 0.15f));
            }
            else
            {
                HeldPart(PrimitiveType.Cube, "Weapon grip", new Vector3(0, -0.05f, 0.11f), new Vector3(0.095f, 0.17f, 0.14f), wood);
                if (weaponId == "war_axe")
                {
                    HeldPart(PrimitiveType.Cylinder, "Axe haft", new Vector3(0, 0.1f, 0.34f), new Vector3(0.05f, 0.49f, 0.05f), wood).transform.localRotation = Quaternion.Euler(90, 0, 0);
                    HeldPart(PrimitiveType.Cube, "Broad axe head", new Vector3(-0.18f, 0.12f, 0.62f), new Vector3(0.34f, 0.25f, 0.13f), steel);
                    HeldPart(PrimitiveType.Cube, "Axe edge", new Vector3(-0.31f, 0.12f, 0.62f), new Vector3(0.06f, 0.3f, 0.15f), brass);
                }
                else
                {
                    Color blade = weaponId == "starblade" ? new Color(0.41f, 0.86f, 0.95f) : weaponId == "iron_sword" ? new Color(0.65f, 0.73f, 0.73f) : new Color(0.58f, 0.48f, 0.32f);
                    HeldPart(PrimitiveType.Capsule, "Forged blade", new Vector3(0, 0.14f, 0.58f), new Vector3(0.075f, weaponId == "wood_sword" ? 0.43f : 0.6f, 0.055f), GameManager.ColorMat(blade, weaponId == "starblade")).transform.localRotation = Quaternion.Euler(90, 0, 0);
                    HeldPart(PrimitiveType.Cube, "Cross guard", new Vector3(0, 0.1f, 0.25f), new Vector3(0.32f, 0.07f, 0.08f), brass);
                }
            }
        }

        private GameObject HeldPart(PrimitiveType type, string label, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameManager.MakePrimitive(type, label, viewWeaponRoot, position, scale, material);
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            return part;
        }

        public void AnimateWeaponSwing()
        {
            weaponSwingTimer = 0.24f;
        }

        private void Update()
        {
            if (gun == null) return;
            if (weaponSwingTimer > 0)
            {
                weaponSwingTimer -= Time.deltaTime;
                float phase = Mathf.Clamp01(1f - weaponSwingTimer / 0.24f);
                gun.localRotation = Quaternion.Euler(-22f * (1f - phase), -18f + phase * 36f, -25f * Mathf.Sin(phase * Mathf.PI));
            }
            else gun.localRotation = Quaternion.identity;
        }

        public void Look(Vector2 mouseDelta)
        {
            transform.Rotate(Vector3.up, mouseDelta.x * LookSensitivity, Space.Self);
            pitch = Mathf.Clamp(pitch - mouseDelta.y * LookSensitivity, -78f, 78f);
            if (game.MainCamera != null) game.MainCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        public bool TryDodge(Vector2 input)
        {
            if (controller == null || DeveloperFlight || dodgeCooldownTimer > 0f) return false;
            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
            dodgeDirection = direction.normalized;
            dodgeTimer = 0.2f;
            dodgeCooldownTimer = 1.15f;
            return true;
        }

        public void Move(Vector2 input, float speed, bool jump, bool ascend = false, bool descend = false)
        {
            if (controller == null) return;
            dodgeCooldownTimer = Mathf.Max(0f, dodgeCooldownTimer - Time.deltaTime);
            Vector3 move = transform.right * input.x + transform.forward * input.y;
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (DeveloperFlight)
            {
                verticalVelocity = 0;
                float vertical = (ascend ? 1f : 0f) - (descend ? 1f : 0f);
                controller.Move((move * speed + Vector3.up * vertical * speed) * Time.deltaTime);
                return;
            }
            bool dodging = dodgeTimer > 0f;
            if (dodging)
            {
                controller.Move(dodgeDirection * 14f * Time.deltaTime);
                dodgeTimer = Mathf.Max(0f, dodgeTimer - Time.deltaTime);
            }
            if (controller.isGrounded && verticalVelocity < 0) verticalVelocity = -2f;
            if (controller.isGrounded && jump) verticalVelocity = 6.8f;
            verticalVelocity -= 18f * Time.deltaTime;
            controller.Move((move * (dodging ? 0f : speed) + Vector3.up * verticalVelocity) * Time.deltaTime);
        }

        public void SetLookSensitivity(float value)
        {
            LookSensitivity = Mathf.Clamp(value, 0.04f, 0.32f);
        }

        public void Teleport(Vector3 destination)
        {
            if (controller != null) controller.enabled = false;
            transform.position = destination;
            verticalVelocity = -2f;
            if (controller != null) controller.enabled = true;
        }

        public void SetDeveloperFlight(bool enabled)
        {
            DeveloperFlight = enabled;
            verticalVelocity = enabled ? 0 : -2f;
        }
    }

    public sealed class NpcActor : MonoBehaviour
    {
        private static int nextRoutineOrder;
        public GameManager game;
        public string displayName;
        public NpcKind kind;
        private TextMesh label;
        private TextMesh chatLabel;
        private CharacterController controller;
        private NpcActor[] peers;
        private Vector3[] route;
        private int routeIndex;
        private float verticalVelocity;
        private float pauseTimer;
        private float socialCheckTimer;
        private float chatTimer;
        private float blockedTimer;
        private int routineOrder;
        private NpcActor talkingTo;
        private Vector3 homePosition;
        private Transform leftLeg;
        private Transform rightLeg;
        private Transform leftArm;
        private Transform rightArm;
        private Transform packedVisual;
        private Vector3 packedVisualOrigin;

        public void Initialize(GameManager owner, string name, NpcKind npcKind)
        {
            game = owner;
            displayName = name;
            kind = npcKind;
            homePosition = transform.position;
            routineOrder = ++nextRoutineOrder;
            GameObject text = new GameObject("Nameplate");
            text.transform.SetParent(transform, false);
            text.transform.localPosition = new Vector3(0, 2.35f, 0);
            label = text.AddComponent<TextMesh>();
            label.text = displayName;
            label.fontSize = 48;
            label.characterSize = 0.035f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(0.98f, 0.9f, 0.7f);
            GameObject chat = new GameObject("Conversation cue");
            chat.transform.SetParent(transform, false);
            chat.transform.localPosition = new Vector3(0, 2.75f, 0);
            chatLabel = chat.AddComponent<TextMesh>();
            chatLabel.text = "...";
            chatLabel.fontSize = 48;
            chatLabel.characterSize = 0.075f;
            chatLabel.anchor = TextAnchor.MiddleCenter;
            chatLabel.alignment = TextAlignment.Center;
            chatLabel.color = new Color(1f, 0.79f, 0.43f);
            chat.GetComponent<MeshRenderer>().enabled = false;
            controller = gameObject.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0, 0.88f, 0);
            controller.stepOffset = 0.24f;
            pauseTimer = UnityEngine.Random.Range(0.5f, 2.5f);
            socialCheckTimer = UnityEngine.Random.Range(1f, 3f);
        }

        public void SetVillageRoutine(NpcActor[] villagers, Vector3[] waypoints)
        {
            peers = villagers;
            route = waypoints;
            routeIndex = 0;
            pauseTimer = UnityEngine.Random.Range(0.5f, 2.5f);
        }

        public void SetLimbRig(Transform legA, Transform legB, Transform armA, Transform armB)
        {
            leftLeg = legA;
            rightLeg = legB;
            leftArm = armA;
            rightArm = armB;
        }

        public void SetPackedVisual(Transform visual)
        {
            packedVisual = visual;
            packedVisualOrigin = visual != null ? visual.localPosition : Vector3.zero;
        }

        /// <summary>True if the NPC has dropped out of the world (e.g. the ground chunk under it was unloaded).</summary>
        public bool HasFallen => transform.position.y < -4f;

        /// <summary>Puts the NPC back where it was created and restarts its routine.</summary>
        public void ReturnHome()
        {
            if (controller != null) controller.enabled = false;
            transform.position = homePosition;
            verticalVelocity = 0f;
            routeIndex = 0;
            blockedTimer = 0f;
            pauseTimer = UnityEngine.Random.Range(0.5f, 2f);
            if (talkingTo != null) EndConversation();
            if (controller != null) controller.enabled = true;
        }

        private void Update()
        {
            if (game == null || controller == null) return;
            if (HasFallen) ReturnHome();
            ApplyGravity();
            if (talkingTo != null)
            {
                if (!talkingTo.isActiveAndEnabled) { EndConversation(); return; }
                Vector3 toward = talkingTo.transform.position - transform.position;
                toward.y = 0;
                if (toward.sqrMagnitude > 0.02f) Face(toward.normalized);
                chatTimer -= Time.deltaTime;
                AnimateWalk(false);
                if (chatTimer <= 0) EndConversation();
                return;
            }

            socialCheckTimer -= Time.deltaTime;
            if (socialCheckTimer <= 0)
            {
                socialCheckTimer = UnityEngine.Random.Range(1.2f, 2.8f);
                TryStartConversation();
            }
            if (game.Player != null)
            {
                Vector3 playerward = game.Player.transform.position - transform.position;
                playerward.y = 0;
                if (playerward.sqrMagnitude < 3.1f * 3.1f)
                {
                    Face(playerward.normalized);
                    pauseTimer = Mathf.Max(pauseTimer, 0.35f);
                    AnimateWalk(false);
                    return;
                }
            }
            if (route == null || route.Length == 0 || pauseTimer > 0)
            {
                pauseTimer = Mathf.Max(0, pauseTimer - Time.deltaTime);
                AnimateWalk(false);
                return;
            }

            Vector3 target = route[routeIndex];
            Vector3 towardPoint = target - transform.position;
            towardPoint.y = 0;
            if (towardPoint.magnitude < 0.48f)
            {
                routeIndex = (routeIndex + 1) % route.Length;
                pauseTimer = UnityEngine.Random.Range(1.2f, 3.6f);
                AnimateWalk(false);
                TryStartConversation();
                return;
            }
            Vector3 direction = towardPoint.normalized;
            direction = SteerAroundObstacles(direction);
            Face(direction);
            Vector3 beforeMove = transform.position;
            controller.Move(direction * 1.15f * Time.deltaTime);
            if ((transform.position - beforeMove).sqrMagnitude < 0.0001f)
            {
                blockedTimer += Time.deltaTime;
                if (blockedTimer > 1.2f)
                {
                    blockedTimer = 0;
                    routeIndex = (routeIndex + 1) % route.Length;
                    pauseTimer = 0.45f;
                }
            }
            else blockedTimer = 0;
            AnimateWalk(true);
        }

        private Vector3 SteerAroundObstacles(Vector3 desired)
        {
            Vector3 origin = transform.position + Vector3.up * 0.86f;
            if (!Physics.SphereCast(origin, 0.28f, desired, out RaycastHit obstacle, 1.05f, ~0, QueryTriggerInteraction.Ignore) ||
                obstacle.collider.transform.IsChildOf(transform)) return desired;

            float turn = routineOrder % 2 == 0 ? 68f : -68f;
            Vector3 first = Quaternion.Euler(0, turn, 0) * desired;
            if (!Physics.SphereCast(origin, 0.25f, first, out RaycastHit firstObstacle, 0.9f, ~0, QueryTriggerInteraction.Ignore) || firstObstacle.collider.transform.IsChildOf(transform)) return first;
            Vector3 second = Quaternion.Euler(0, -turn, 0) * desired;
            if (!Physics.SphereCast(origin, 0.25f, second, out RaycastHit secondObstacle, 0.9f, ~0, QueryTriggerInteraction.Ignore) || secondObstacle.collider.transform.IsChildOf(transform)) return second;
            return -desired;
        }

        private void ApplyGravity()
        {
            if (controller.isGrounded && verticalVelocity < 0) verticalVelocity = -2f;
            verticalVelocity -= 18f * Time.deltaTime;
            controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
        }

        private void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 260f * Time.deltaTime);
        }

        private void AnimateWalk(bool walking)
        {
            if (packedVisual != null)
            {
                float phase = Time.time * (walking ? 8f : 1.8f) + routineOrder * 1.7f;
                float bob = walking ? Mathf.Abs(Mathf.Sin(phase)) * 0.055f : Mathf.Sin(phase) * 0.012f;
                packedVisual.localPosition = packedVisualOrigin + Vector3.up * bob;
                packedVisual.localRotation = Quaternion.Euler(walking ? Mathf.Sin(phase) * 2.2f : 0f, 0f, walking ? Mathf.Sin(phase) * 1.5f : 0f);
                return;
            }
            float swing = walking ? Mathf.Sin(Time.time * 7.2f + routineOrder * 1.7f) * 23f : 0f;
            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.65f, 0, 0);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.65f, 0, 0);
        }

        private void TryStartConversation()
        {
            if (talkingTo != null || peers == null || pauseTimer <= 0) return;
            NpcActor nearest = null;
            float best = 2.1f;
            for (int i = 0; i < peers.Length; i++)
            {
                NpcActor candidate = peers[i];
                if (candidate == null || candidate == this || candidate.talkingTo != null || routineOrder > candidate.routineOrder) continue;
                float distance = Vector3.Distance(transform.position, candidate.transform.position);
                if (distance < best) { best = distance; nearest = candidate; }
            }
            if (nearest == null || UnityEngine.Random.value > 0.3f) return;
            float duration = UnityEngine.Random.Range(3.2f, 5.2f);
            BeginConversation(nearest, duration);
            nearest.BeginConversation(this, duration);
        }

        private void BeginConversation(NpcActor partner, float duration)
        {
            talkingTo = partner;
            chatTimer = duration;
            pauseTimer = duration;
            if (chatLabel != null)
            {
                chatLabel.text = ConversationLine(partner);
                chatLabel.GetComponent<MeshRenderer>().enabled = true;
            }
        }

        private string ConversationLine(NpcActor partner)
        {
            if (kind == NpcKind.Guard) return "All quiet on the ramparts.";
            if (kind == NpcKind.Villager) return "The castle lanterns look bright tonight.";
            if (kind == NpcKind.Spellkeeper) return "The old wards are humming.";
            if (kind == NpcKind.Apothecary) return "The mooncap blooms tonight.";
            if (kind == NpcKind.Smith) return "Keep the edge bright.";
            if (partner != null && partner.kind == NpcKind.Trader) return "Any news from the road?";
            return "Good day, friend.";
        }

        private void EndConversation()
        {
            NpcActor partner = talkingTo;
            talkingTo = null;
            pauseTimer = UnityEngine.Random.Range(0.8f, 2.2f);
            if (chatLabel != null) chatLabel.GetComponent<MeshRenderer>().enabled = false;
            if (partner != null && partner.talkingTo == this) partner.EndConversation();
        }

        private void LateUpdate()
        {
            if (label == null || game == null || game.MainCamera == null) return;
            Vector3 toCamera = game.MainCamera.transform.position - label.transform.position;
            float distance = toCamera.magnitude;
            MeshRenderer textRenderer = label.GetComponent<MeshRenderer>();
            if (textRenderer != null) textRenderer.enabled = distance <= 9f;
            if (chatLabel != null)
            {
                MeshRenderer chatRenderer = chatLabel.GetComponent<MeshRenderer>();
                if (chatRenderer != null) chatRenderer.enabled = talkingTo != null && distance <= 16f;
            }
            toCamera.y = 0;
            if (toCamera.sqrMagnitude > 0.001f)
            {
                Quaternion facing = Quaternion.LookRotation(toCamera.normalized, Vector3.up) * Quaternion.Euler(0, 180f, 0);
                label.transform.rotation = facing;
                if (chatLabel != null) chatLabel.transform.rotation = facing;
            }
        }
    }

    public sealed class EnemySpawnPoint : MonoBehaviour
    {
        public GameManager game;
        public EnemyKind kind;
        public int limit = 1;
        private float respawnTimer;

        public void Initialize(GameManager owner, EnemyKind enemyKind, int maxAlive = 1)
        {
            game = owner;
            kind = enemyKind;
            limit = Mathf.Max(1, maxAlive);
            respawnTimer = UnityEngine.Random.Range(0.6f, 2.6f);
        }

        private void Update()
        {
            if (game == null || game.Player == null || Vector3.Distance(game.Player.transform.position, transform.position) > 40f) return;
            if (WorldGenerator.IsSafeArea(transform.position) || WorldGenerator.IsSafeArea(game.Player.transform.position))
            {
                respawnTimer = Mathf.Max(respawnTimer, 4f);
                return;
            }
            respawnTimer -= Time.deltaTime;
            if (respawnTimer > 0) return;
            int alive = GetComponentsInChildren<EnemyActor>().Length;
            if (alive >= limit) { respawnTimer = 2f; return; }
            if (!game.HasRoomForWildlifeNear(transform.position)) { respawnTimer = 4f; return; }
            int groupSize = limit > 1 && UnityEngine.Random.value < 0.62f ? 2 : 1;
            for (int i = 0; i < groupSize && alive < limit; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * UnityEngine.Random.Range(3.5f, 6.5f);
                GameObject enemy = new GameObject(kind.ToString());
                enemy.transform.SetParent(transform, false);
                enemy.transform.position = transform.position + new Vector3(offset.x, 0, offset.y);
                enemy.AddComponent<EnemyActor>().Initialize(game, kind, transform.position);
                alive++;
            }
            respawnTimer = UnityEngine.Random.Range(19f, 34f);
        }
    }

    public sealed class EnemyActor : MonoBehaviour
    {
        public GameManager game;
        public EnemyKind kind;
        public float health;
        public float maxHealth;
        private Vector3 home;
        private float attackTimer;
        private float wanderTimer;
        private float verticalVelocity;
        private Vector3 wanderTarget;
        private Renderer bodyRenderer;
        private Color bodyBaseColor;
        private CharacterController controller;
        private Transform visualRoot;
        private float animationPhase;

        public void Initialize(GameManager owner, EnemyKind enemyKind, Vector3 origin)
        {
            game = owner;
            kind = enemyKind;
            home = origin;
            health = maxHealth = 36f + game.BossesDefeated * 5f;
            attackTimer = 1f;
            animationPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            Color hide = kind == EnemyKind.Bogling ? new Color(0.31f, 0.5f, 0.34f) : kind == EnemyKind.AshHound ? new Color(0.61f, 0.28f, 0.21f) : new Color(0.36f, 0.48f, 0.72f);
            hide *= UnityEngine.Random.Range(0.9f, 1.12f);
            visualRoot = new GameObject("Creature silhouette").transform;
            visualRoot.SetParent(transform, false);
            if (kind == EnemyKind.Bogling) BuildBogling(hide);
            else if (kind == EnemyKind.AshHound) BuildAshHound(hide);
            else BuildHollowWisp(hide);
            bodyBaseColor = bodyRenderer != null ? bodyRenderer.material.color : hide;
            controller = gameObject.AddComponent<CharacterController>();
            controller.height = 1.72f;
            controller.radius = 0.4f;
            controller.center = new Vector3(0, 0.86f, 0);
            controller.stepOffset = 0.24f;
            controller.slopeLimit = 45f;
        }

        private void BuildBogling(Color hide)
        {
            bodyRenderer = CreaturePart(PrimitiveType.Sphere, "Moss hide", new Vector3(0, 0.78f, 0), new Vector3(0.92f, 0.86f, 0.74f), hide).GetComponent<Renderer>();
            CreaturePart(PrimitiveType.Sphere, "Pale throat", new Vector3(0, 0.8f, 0.49f), new Vector3(0.52f, 0.48f, 0.3f), new Color(0.56f, 0.63f, 0.43f));
            CreaturePart(PrimitiveType.Sphere, "Brow and skull", new Vector3(0, 1.43f, 0.2f), new Vector3(0.67f, 0.57f, 0.62f), new Color(0.27f, 0.43f, 0.3f));
            CreaturePart(PrimitiveType.Sphere, "Jaw", new Vector3(0, 1.22f, 0.52f), new Vector3(0.42f, 0.22f, 0.27f), new Color(0.23f, 0.36f, 0.25f));
            CreaturePart(PrimitiveType.Cube, "Mouth", new Vector3(0, 1.2f, 0.73f), new Vector3(0.32f, 0.055f, 0.035f), new Color(0.12f, 0.16f, 0.12f));
            for (int side = -1; side <= 1; side += 2)
            {
                CreaturePart(PrimitiveType.Sphere, "Amber eye", new Vector3(side * 0.22f, 1.48f, 0.66f), new Vector3(0.13f, 0.15f, 0.09f), new Color(1f, 0.62f, 0.22f), true);
                GameObject horn = CreaturePart(PrimitiveType.Capsule, "Bone brow horn", new Vector3(side * 0.31f, 1.78f, 0.03f), new Vector3(0.13f, 0.34f, 0.13f), new Color(0.7f, 0.65f, 0.48f));
                horn.transform.localRotation = Quaternion.Euler(0, 0, side * -23f);
                GameObject arm = CreaturePart(PrimitiveType.Capsule, "Long forearm", new Vector3(side * 0.58f, 0.66f, 0.19f), new Vector3(0.17f, 0.42f, 0.18f), new Color(0.28f, 0.44f, 0.3f));
                arm.transform.localRotation = Quaternion.Euler(0, 0, side * -18f);
                CreaturePart(PrimitiveType.Cube, "Black claw", new Vector3(side * 0.64f, 0.35f, 0.37f), new Vector3(0.09f, 0.24f, 0.12f), new Color(0.15f, 0.2f, 0.15f));
                GameObject leg = CreaturePart(PrimitiveType.Capsule, "Thick hind leg", new Vector3(side * 0.25f, 0.26f, -0.02f), new Vector3(0.24f, 0.35f, 0.25f), new Color(0.25f, 0.4f, 0.28f));
                leg.transform.localRotation = Quaternion.Euler(0, 0, side * 12f);
            }
            for (int i = 0; i < 3; i++)
            {
                GameObject spine = CreaturePart(PrimitiveType.Capsule, "Back thorn", new Vector3((i - 1) * 0.24f, 1.12f, -0.49f), new Vector3(0.12f, 0.32f, 0.12f), new Color(0.66f, 0.58f, 0.37f));
                spine.transform.localRotation = Quaternion.Euler(0, 0, (i - 1) * -16f);
            }
        }

        private void BuildAshHound(Color hide)
        {
            bodyRenderer = CreaturePart(PrimitiveType.Sphere, "Ash colored flank", new Vector3(0, 0.66f, -0.04f), new Vector3(1.2f, 0.59f, 0.78f), hide).GetComponent<Renderer>();
            CreaturePart(PrimitiveType.Sphere, "Shoulder mantle", new Vector3(0, 0.78f, 0.34f), new Vector3(0.77f, 0.54f, 0.58f), new Color(0.46f, 0.24f, 0.19f));
            CreaturePart(PrimitiveType.Sphere, "Hound skull", new Vector3(0, 0.91f, 0.62f), new Vector3(0.57f, 0.48f, 0.5f), new Color(0.55f, 0.25f, 0.19f));
            CreaturePart(PrimitiveType.Sphere, "Muzzle", new Vector3(0, 0.71f, 0.99f), new Vector3(0.36f, 0.22f, 0.42f), new Color(0.28f, 0.19f, 0.17f));
            CreaturePart(PrimitiveType.Sphere, "Nose", new Vector3(0, 0.76f, 1.29f), new Vector3(0.16f, 0.12f, 0.12f), new Color(0.09f, 0.08f, 0.08f));
            CreaturePart(PrimitiveType.Cube, "Bared teeth", new Vector3(0, 0.61f, 1.13f), new Vector3(0.34f, 0.06f, 0.07f), new Color(0.88f, 0.8f, 0.64f));
            for (int side = -1; side <= 1; side += 2)
            {
                CreaturePart(PrimitiveType.Sphere, "Ember eye", new Vector3(side * 0.21f, 1.01f, 0.98f), new Vector3(0.12f, 0.12f, 0.08f), new Color(1f, 0.34f, 0.12f), true);
                GameObject ear = CreaturePart(PrimitiveType.Cube, "Ragged ear", new Vector3(side * 0.3f, 1.27f, 0.43f), new Vector3(0.2f, 0.4f, 0.16f), new Color(0.34f, 0.18f, 0.16f));
                ear.transform.localRotation = Quaternion.Euler(0, 0, side * -20f);
                for (int front = -1; front <= 1; front += 2)
                {
                    CreaturePart(PrimitiveType.Capsule, "Hound leg", new Vector3(side * 0.42f, 0.31f, front * 0.37f), new Vector3(0.16f, 0.34f, 0.17f), new Color(0.39f, 0.2f, 0.16f));
                    CreaturePart(PrimitiveType.Cube, "Hound claws", new Vector3(side * 0.42f, 0.12f, front * 0.37f + 0.12f), new Vector3(0.22f, 0.08f, 0.22f), new Color(0.13f, 0.12f, 0.12f));
                }
            }
            for (int i = 0; i < 3; i++)
            {
                GameObject tail = CreaturePart(PrimitiveType.Capsule, "Segmented tail", new Vector3(0, 0.73f - i * 0.09f, -0.58f - i * 0.24f), new Vector3(0.15f - i * 0.025f, 0.31f, 0.15f - i * 0.025f), new Color(0.39f, 0.2f, 0.16f));
                tail.transform.localRotation = Quaternion.Euler(72f, 0, (i - 1) * 12f);
            }
            for (int i = 0; i < 4; i++)
                CreaturePart(PrimitiveType.Capsule, "Dorsal ridge", new Vector3(0, 1.04f, 0.24f - i * 0.25f), new Vector3(0.1f, 0.22f, 0.1f), new Color(0.68f, 0.3f, 0.18f));
        }

        private void BuildHollowWisp(Color hide)
        {
            bodyRenderer = CreaturePart(PrimitiveType.Sphere, "Veiled mantle", new Vector3(0, 1.05f, 0), new Vector3(0.88f, 1.02f, 0.72f), hide).GetComponent<Renderer>();
            CreaturePart(PrimitiveType.Sphere, "Shadow hood", new Vector3(0, 1.77f, 0.08f), new Vector3(0.68f, 0.62f, 0.59f), new Color(0.18f, 0.25f, 0.37f));
            CreaturePart(PrimitiveType.Sphere, "Face hollow", new Vector3(0, 1.72f, 0.47f), new Vector3(0.43f, 0.4f, 0.2f), new Color(0.07f, 0.12f, 0.2f));
            CreaturePart(PrimitiveType.Sphere, "Spectral core", new Vector3(0, 1.13f, 0.42f), new Vector3(0.4f, 0.49f, 0.22f), new Color(0.32f, 0.79f, 0.96f), true);
            for (int side = -1; side <= 1; side += 2)
            {
                CreaturePart(PrimitiveType.Sphere, "Wisp eye", new Vector3(side * 0.17f, 1.79f, 0.61f), new Vector3(0.12f, 0.095f, 0.07f), new Color(0.54f, 0.89f, 1f), true);
                GameObject shoulder = CreaturePart(PrimitiveType.Sphere, "Drifting shoulder", new Vector3(side * 0.62f, 1.18f, -0.02f), new Vector3(0.37f, 0.48f, 0.35f), new Color(0.34f, 0.54f, 0.71f), true);
                shoulder.transform.localRotation = Quaternion.Euler(0, 0, side * 15f);
                GameObject wispArm = CreaturePart(PrimitiveType.Capsule, "Trailing wisp arm", new Vector3(side * 0.67f, 0.68f, 0.18f), new Vector3(0.17f, 0.48f, 0.16f), new Color(0.29f, 0.47f, 0.65f));
                wispArm.transform.localRotation = Quaternion.Euler(0, 0, side * -22f);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.32f;
                GameObject hem = CreaturePart(PrimitiveType.Capsule, "Tattered veil", new Vector3(x, 0.38f, -0.12f), new Vector3(0.17f, 0.47f, 0.18f), new Color(0.22f, 0.36f, 0.52f));
                hem.transform.localRotation = Quaternion.Euler(0, 0, (i - 1) * -12f);
            }
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                GameObject shard = CreaturePart(PrimitiveType.Capsule, "Orbiting rune shard", new Vector3(Mathf.Cos(angle) * 0.82f, 1.34f + (i % 2) * 0.2f, Mathf.Sin(angle) * 0.42f), new Vector3(0.12f, 0.3f, 0.12f), new Color(0.48f, 0.79f, 0.97f), true);
                shard.transform.localRotation = Quaternion.Euler(0, i * 45f, (i % 2 == 0 ? 18f : -18f));
            }
        }

        private GameObject CreaturePart(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color, bool emissive = false)
        {
            GameObject part = GameManager.MakePrimitive(type, name, visualRoot, position, scale, GameManager.ColorMat(color, emissive));
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            return part;
        }

        private void Update()
        {
            if (game == null || game.Player == null) return;
            if (visualRoot != null)
            {
                if (kind == EnemyKind.HollowWisp)
                {
                    float phase = Time.time * 2.3f + animationPhase;
                    visualRoot.localPosition = Vector3.up * (0.08f + Mathf.Sin(phase) * 0.12f);
                    visualRoot.localRotation = Quaternion.Euler(0, Mathf.Sin(phase * 0.62f) * 7f, 0);
                }
                else
                {
                    float breathe = Mathf.Sin(Time.time * (kind == EnemyKind.AshHound ? 3.7f : 2.8f) + animationPhase) * 0.018f;
                    visualRoot.localScale = new Vector3(1f, 1f + breathe, 1f);
                }
            }
            Vector3 toPlayer = game.Player.transform.position - transform.position;
            toPlayer.y = 0;
            float distance = toPlayer.magnitude;
            if (controller != null)
            {
                if (controller.isGrounded && verticalVelocity < 0) verticalVelocity = -2f;
                verticalVelocity -= 18f * Time.deltaTime;
                controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
            }
            if (WorldGenerator.IsSafeArea(game.Player.transform.position) || WorldGenerator.IsSafeArea(transform.position))
            {
                Vector3 homeward = home - transform.position;
                homeward.y = 0;
                if (homeward.sqrMagnitude > 1.2f * 1.2f)
                {
                    MoveHorizontally(homeward.normalized, 2.2f);
                    transform.forward = Vector3.Slerp(transform.forward, homeward.normalized, 5f * Time.deltaTime);
                }
                return;
            }
            bool attackReady = kind == EnemyKind.HollowWisp ? distance >= 7f && distance < 19f : distance <= 1.65f;
            float windup = attackReady ? 1f - Mathf.Clamp01(attackTimer / 0.55f) : 0f;
            if (bodyRenderer != null)
            {
                float pulse = 0.82f + Mathf.Sin(Time.time * 26f + animationPhase) * 0.18f;
                Color warningColor = kind == EnemyKind.HollowWisp ? new Color(0.7f, 0.95f, 1f) : new Color(1f, 0.36f, 0.15f);
                bodyRenderer.material.color = Color.Lerp(bodyBaseColor, warningColor, windup * pulse);
            }
            if (kind == EnemyKind.HollowWisp && distance >= 7f && distance < 19f)
            {
                attackTimer -= Time.deltaTime;
                transform.forward = Vector3.Slerp(transform.forward, toPlayer.normalized, 4f * Time.deltaTime);
                if (attackTimer <= 0)
                {
                    attackTimer = 2.5f;
                    Vector3 origin = transform.position + Vector3.up * 1.2f;
                    Vector3 aim = (game.Player.transform.position + Vector3.up * 0.8f - origin).normalized;
                    game.CreateBolt(origin, aim, 8.5f, 7 + game.BossesDefeated, true, new Color(0.46f, 0.62f, 0.96f), 0.22f);
                }
            }
            else if (distance < 15f)
            {
                if (distance > 1.65f)
                {
                    MoveHorizontally(toPlayer.normalized, kind == EnemyKind.AshHound ? 3.6f : 2.5f);
                    transform.forward = Vector3.Slerp(transform.forward, toPlayer.normalized, 9f * Time.deltaTime);
                }
                else
                {
                    attackTimer -= Time.deltaTime;
                    if (attackTimer <= 0)
                    {
                        attackTimer = kind == EnemyKind.AshHound ? 1.05f : 1.35f;
                        game.HurtPlayer(5f + game.BossesDefeated * 0.45f, transform.position);
                    }
                }
            }
            else
            {
                wanderTimer -= Time.deltaTime;
                if (wanderTimer <= 0)
                {
                    wanderTimer = 2.5f + UnityEngine.Random.value * 3f;
                    Vector2 roam = UnityEngine.Random.insideUnitCircle * 3.5f;
                    wanderTarget = home + new Vector3(roam.x, 0, roam.y);
                }
                Vector3 toward = wanderTarget - transform.position;
                toward.y = 0;
                if (toward.sqrMagnitude > 0.25f)
                {
                    MoveHorizontally(toward.normalized, 1.1f);
                    transform.forward = Vector3.Slerp(transform.forward, toward.normalized, 4f * Time.deltaTime);
                }
            }
        }

        private void MoveHorizontally(Vector3 direction, float speed)
        {
            if (controller != null) controller.Move(direction * speed * Time.deltaTime);
        }

        public void TakeDamage(float amount)
        {
            if (health <= 0) return;
            bool killed = health <= amount;
            game.RegisterCombatHit(killed);
            health -= amount;
            if (bodyRenderer != null) bodyRenderer.material.color = Color.white;
            if (health <= 0) game.EnemyDefeated(this);
        }
    }

    public sealed class CampfireActor : MonoBehaviour
    {
        private Transform outerFlame;
        private Transform innerFlame;
        private Light firelight;
        private Vector3 outerScale;
        private Vector3 innerScale;

        public void Initialize(Transform outer, Transform inner, Light lightSource)
        {
            outerFlame = outer;
            innerFlame = inner;
            firelight = lightSource;
            if (outerFlame != null) outerScale = outerFlame.localScale;
            if (innerFlame != null) innerScale = innerFlame.localScale;
        }

        private void Update()
        {
            float time = Time.time * 7.5f + transform.position.x * 0.7f + transform.position.z * 0.35f;
            float pulse = 1f + Mathf.Sin(time) * 0.11f + Mathf.Sin(time * 1.77f) * 0.045f;
            if (outerFlame != null)
            {
                outerFlame.localScale = outerScale * pulse;
                outerFlame.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.73f) * 7f, time * 8f, Mathf.Cos(time) * 6f);
            }
            if (innerFlame != null)
            {
                innerFlame.localScale = innerScale * (1f + Mathf.Sin(time * 1.3f) * 0.12f);
                innerFlame.localRotation = Quaternion.Euler(0, -time * 13f, Mathf.Sin(time) * 5f);
            }
            if (firelight != null) firelight.intensity = 1.55f + Mathf.Sin(time * 1.3f) * 0.25f + Mathf.Sin(time * 2.1f) * 0.1f;
        }
    }

    public sealed class LootChestActor : MonoBehaviour
    {
        public string chestId;
        public bool IsOpened { get; private set; }
        private Transform lid;

        public void Initialize(string id, bool opened, Transform lidTransform)
        {
            chestId = id;
            lid = lidTransform;
            IsOpened = opened;
            if (IsOpened) SetOpenVisual();
        }

        public void Open()
        {
            if (IsOpened) return;
            IsOpened = true;
            SetOpenVisual();
        }

        private void SetOpenVisual()
        {
            if (lid != null)
            {
                lid.localPosition = new Vector3(0, 0.43f, -0.04f);
                lid.localRotation = Quaternion.Euler(-58f, 0, 0);
            }
        }
    }

    public sealed class ResourceNode : MonoBehaviour
    {
        public ResourceRecord record;
        public GameManager game;
        private Renderer nodeRenderer;
        private Vector3 originalScale;

        public void Initialize(GameManager owner, ResourceRecord data)
        {
            game = owner;
            record = data;
            originalScale = transform.localScale;
            nodeRenderer = GetComponentInChildren<Renderer>();
        }

        public void Mine()
        {
            if (record == null || game == null) return;
            record.hitsLeft--;
            transform.localScale = originalScale * 0.84f;
            Invoke(nameof(RestoreScale), 0.12f);
            SaveData.Save();
            game.ShowNotice("Mining " + KindName(record.kind) + " · " + Mathf.Max(0, record.hitsLeft) + " strikes left");
            if (record.hitsLeft <= 0)
            {
                int amount = record.kind == NodeKind.CrystalCluster || record.kind == NodeKind.AmberCluster || record.kind == NodeKind.MooncapPatch ? 2 :
                    record.kind == NodeKind.IronVein || record.kind == NodeKind.CopperVein || record.kind == NodeKind.CoalSeam || record.kind == NodeKind.Boulder ? 3 : 2;
                ResourceKind rewardKind = RewardKind(record.kind);
                if (record.kind == NodeKind.Tree) game.Collect(rewardKind, amount, ResourceKind.Fiber, 1);
                else if (record.kind == NodeKind.Brush) game.Collect(rewardKind, amount, ResourceKind.Fiber, 2);
                else game.Collect(rewardKind, amount);
                game.RemoveResource(record);
                Destroy(gameObject);
            }
        }

        private void RestoreScale()
        {
            if (this != null) transform.localScale = originalScale;
        }

        public static string KindName(NodeKind kind)
        {
            switch (kind)
            {
                case NodeKind.Tree: return "pine";
                case NodeKind.Boulder: return "stone";
                case NodeKind.IronVein: return "iron";
                case NodeKind.CrystalCluster: return "crystal";
                case NodeKind.CopperVein: return "copper";
                case NodeKind.CoalSeam: return "coal";
                case NodeKind.AmberCluster: return "amber";
                case NodeKind.MooncapPatch: return "mooncap";
                default: return "fiber brush";
            }
        }

        private static ResourceKind RewardKind(NodeKind kind)
        {
            switch (kind)
            {
                case NodeKind.Tree: return ResourceKind.Timber;
                case NodeKind.Boulder: return ResourceKind.Stone;
                case NodeKind.IronVein: return ResourceKind.Iron;
                case NodeKind.CrystalCluster: return ResourceKind.Crystal;
                case NodeKind.CopperVein: return ResourceKind.Copper;
                case NodeKind.CoalSeam: return ResourceKind.Coal;
                case NodeKind.AmberCluster: return ResourceKind.Amber;
                case NodeKind.MooncapPatch: return ResourceKind.Mooncap;
                default: return ResourceKind.Fiber;
            }
        }
    }

    public sealed class BossActor : MonoBehaviour
    {
        public GameManager game;
        public float health;
        public float maxHealth;
        public float touchDamage;
        public int tier;
        public BossArchetype archetype;
        public string DisplayName => BossNameForTier(tier) + " · Tier " + tier;
        private float attackTimer;
        private float pulseTimer;
        private Vector3 home;
        private Transform model;
        private Rigidbody movementBody;
        private Renderer attackTellRenderer;
        private Color attackTellBaseEmission;
        private Vector3 attackTellBaseScale;

        public static string BossNameForTier(int bossTier)
        {
            string[] names = { "Mireheart", "Stoneback Colossus", "Cinderwing", "Thorn Matriarch", "Hollow Knight" };
            string name = names[Mathf.Abs(bossTier - 1) % names.Length];
            return bossTier <= names.Length ? name : "Awakened " + name;
        }

        public void Initialize(GameManager owner, int bossTier)
        {
            game = owner;
            tier = bossTier;
            home = transform.position;
            archetype = (BossArchetype)((tier - 1) % 5);
            maxHealth = 175f + tier * 115f;
            health = maxHealth;
            touchDamage = 10f + tier * 3.2f;
            SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
            sphere.radius = archetype == BossArchetype.Stoneback ? 1.35f : 1.1f;
            sphere.center = Vector3.up * 1.05f;
            movementBody = gameObject.AddComponent<Rigidbody>();
            movementBody.isKinematic = true;
            movementBody.useGravity = false;
            movementBody.interpolation = RigidbodyInterpolation.Interpolate;
            movementBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            movementBody.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;

            model = new GameObject("Boss body").transform;
            model.SetParent(transform, false);
            BuildDistinctModel();
            attackTimer = 1.45f;
        }

        private void BuildDistinctModel()
        {
            Color bodyColor;
            Color accent;
            switch (archetype)
            {
                case BossArchetype.Stoneback: bodyColor = new Color(0.35f, 0.4f, 0.38f); accent = new Color(0.78f, 0.63f, 0.36f); break;
                case BossArchetype.Cinderwing: bodyColor = new Color(0.5f, 0.2f, 0.15f); accent = new Color(1f, 0.51f, 0.2f); break;
                case BossArchetype.ThornMatriarch: bodyColor = new Color(0.2f, 0.38f, 0.26f); accent = new Color(0.82f, 0.69f, 0.38f); break;
                case BossArchetype.HollowKnight: bodyColor = new Color(0.24f, 0.31f, 0.38f); accent = new Color(0.41f, 0.77f, 0.84f); break;
                default: bodyColor = new Color(0.3f, 0.23f, 0.37f); accent = new Color(0.9f, 0.6f, 0.32f); break;
            }
            Material hide = GameManager.ColorMat(bodyColor);
            Material glow = GameManager.ColorMat(accent, true);
            if (archetype == BossArchetype.HollowKnight)
            {
                BossPart(PrimitiveType.Capsule, "Armored torso", new Vector3(0, 1.1f, 0), new Vector3(1.0f, 1.15f, 0.72f), hide);
                BossPart(PrimitiveType.Sphere, "Visored helm", new Vector3(0, 2.05f, 0.1f), new Vector3(0.75f, 0.75f, 0.7f), hide);
                BossPart(PrimitiveType.Cube, "Shoulder mantle", new Vector3(-0.62f, 1.48f, 0), new Vector3(0.48f, 0.42f, 0.9f), glow);
                BossPart(PrimitiveType.Cube, "Long blade", new Vector3(0.88f, 1.05f, 0.08f), new Vector3(0.18f, 1.7f, 0.2f), glow).transform.localRotation = Quaternion.Euler(0, 0, -18);
            }
            else if (archetype == BossArchetype.Stoneback)
            {
                BossPart(PrimitiveType.Sphere, "Stone bulk", new Vector3(0, 1.05f, 0), new Vector3(2.3f, 1.75f, 1.8f), hide);
                BossPart(PrimitiveType.Sphere, "Rock shell", new Vector3(0, 1.78f, -0.24f), new Vector3(1.8f, 1.15f, 1.1f), GameManager.ColorMat(new Color(0.48f, 0.52f, 0.49f)));
                BossPart(PrimitiveType.Cube, "Stone horn left", new Vector3(-0.72f, 2.12f, 0.38f), new Vector3(0.38f, 0.9f, 0.38f), glow).transform.localRotation = Quaternion.Euler(0, 0, 25);
                BossPart(PrimitiveType.Cube, "Stone horn right", new Vector3(0.72f, 2.12f, 0.38f), new Vector3(0.38f, 0.9f, 0.38f), glow).transform.localRotation = Quaternion.Euler(0, 0, -25);
            }
            else if (archetype == BossArchetype.Cinderwing)
            {
                BossPart(PrimitiveType.Capsule, "Cinder body", new Vector3(0, 1.12f, 0), new Vector3(1.12f, 1.35f, 0.82f), hide);
                BossPart(PrimitiveType.Sphere, "Coal crown", new Vector3(0, 2.35f, 0.1f), new Vector3(0.88f, 0.85f, 0.78f), glow);
                BossPart(PrimitiveType.Cube, "Left ember wing", new Vector3(-1.02f, 1.48f, -0.12f), new Vector3(1.05f, 0.16f, 0.7f), hide).transform.localRotation = Quaternion.Euler(0, 0, 28);
                BossPart(PrimitiveType.Cube, "Right ember wing", new Vector3(1.02f, 1.48f, -0.12f), new Vector3(1.05f, 0.16f, 0.7f), hide).transform.localRotation = Quaternion.Euler(0, 0, -28);
            }
            else if (archetype == BossArchetype.ThornMatriarch)
            {
                BossPart(PrimitiveType.Cylinder, "Root trunk", new Vector3(0, 1.2f, 0), new Vector3(0.66f, 1.2f, 0.66f), hide);
                BossPart(PrimitiveType.Sphere, "Canopy crown", new Vector3(0, 2.45f, 0), new Vector3(1.3f, 1.1f, 1.3f), glow);
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * 72f * Mathf.Deg2Rad;
                    Vector3 thorn = new Vector3(Mathf.Cos(angle) * 0.68f, 2.8f, Mathf.Sin(angle) * 0.68f);
                    BossPart(PrimitiveType.Cube, "Bramble crown", thorn, new Vector3(0.18f, 0.9f, 0.18f), hide).transform.localRotation = Quaternion.Euler(0, i * 72f, -24);
                }
            }
            else
            {
                BossPart(PrimitiveType.Sphere, "Mire core", new Vector3(0, 1.1f, 0), new Vector3(1.8f, 2f, 1.5f), hide);
                BossPart(PrimitiveType.Sphere, "Amber crown", new Vector3(0, 2.1f, 0.18f), new Vector3(1f, 0.9f, 0.9f), glow);
            }
            GameObject eyes = BossPart(PrimitiveType.Sphere, "Luminous eyes", new Vector3(0, 2.03f, 0.63f), new Vector3(0.43f, 0.19f, 0.12f), glow);
            attackTellRenderer = eyes.GetComponent<Renderer>();
            attackTellBaseScale = eyes.transform.localScale;
            attackTellBaseEmission = accent * 0.75f;
        }

        private GameObject BossPart(PrimitiveType type, string partName, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameManager.MakePrimitive(type, partName, model, position, scale, material);
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            return part;
        }

        private void Update()
        {
            if (game == null || game.Player == null) return;
            Vector3 target = game.Player.transform.position;
            Vector3 toward = target - transform.position;
            toward.y = 0;
            if (WorldGenerator.IsSafeArea(target) || WorldGenerator.IsSafeArea(transform.position))
            {
                Vector3 homeward = home - transform.position;
                homeward.y = 0;
                if (homeward.sqrMagnitude > 1.5f * 1.5f)
                {
                    Vector3 retreat = homeward.normalized * (2.6f + tier * 0.08f) * Time.deltaTime;
                    if (movementBody != null) movementBody.MovePosition(transform.position + retreat);
                    else transform.position += retreat;
                }
                return;
            }
            float dist = toward.magnitude;
            bool enraged = health / maxHealth < 0.48f;
            float speed = 2.15f + tier * 0.13f + (enraged ? 1.1f : 0f);
            if (dist > 2.6f)
            {
                Vector3 move = toward.normalized * speed * Time.deltaTime;
                if (movementBody != null) movementBody.MovePosition(transform.position + move);
                else transform.position += move;
                transform.forward = Vector3.Slerp(transform.forward, toward.normalized, 8f * Time.deltaTime);
            }
            else
            {
                game.HurtPlayer(touchDamage * Time.deltaTime, transform.position);
            }

            attackTimer -= Time.deltaTime;
            float attackWindup = 1f - Mathf.Clamp01(attackTimer / 0.62f);
            float windupPulse = 0.8f + Mathf.Sin(Time.time * 25f) * 0.2f;
            if (attackTellRenderer != null)
            {
                attackTellRenderer.transform.localScale = attackTellBaseScale * (1f + attackWindup * 0.6f);
                Material tellMaterial = attackTellRenderer.material;
                if (tellMaterial.HasProperty("_EmissionColor")) tellMaterial.SetColor("_EmissionColor", Color.Lerp(attackTellBaseEmission, Color.white * 1.8f, attackWindup * windupPulse));
            }
            if (attackTimer <= 0)
            {
                attackTimer = Mathf.Max(0.8f, 3.25f - tier * 0.08f) * (enraged ? 0.72f : 1f);
                Vector3 origin = transform.position + Vector3.up * 1.55f;
                Vector3 aim = (game.Player.transform.position + Vector3.up * 0.8f - origin).normalized;
                if (archetype == BossArchetype.Stoneback)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 radial = Quaternion.Euler(0, i * (360f / 7f), 0) * Vector3.forward;
                        game.CreateBolt(origin, radial, 7.5f + tier * 0.5f, 7 + tier * 2, true, new Color(0.72f, 0.57f, 0.36f), 0.31f);
                    }
                }
                else if (archetype == BossArchetype.Cinderwing)
                {
                    int fan = enraged ? 5 : 3;
                    for (int i = 0; i < fan; i++)
                    {
                        float spread = i - (fan - 1) * 0.5f;
                        game.CreateBolt(origin, Quaternion.Euler(0, spread * 13f, 0) * aim, 11f + tier, 8 + tier * 2, true, new Color(1f, 0.35f, 0.17f), 0.25f);
                    }
                }
                else if (archetype == BossArchetype.ThornMatriarch || (enraged && tier >= 2))
                {
                    for (int i = -1; i <= 1; i++)
                        game.CreateBolt(origin, Quaternion.Euler(0, i * 20f, 0) * aim, 8.5f + tier, 8 + tier * 2, true, new Color(0.69f, 0.34f, 0.39f));
                }
                else
                {
                    Color boltColor = archetype == BossArchetype.HollowKnight ? new Color(0.38f, 0.76f, 0.86f) : new Color(0.69f, 0.36f, 0.84f);
                    game.CreateBolt(origin, aim, 9f + tier, 8 + tier * 2, true, boltColor);
                }
            }

            pulseTimer += Time.deltaTime;
            if (model != null)
            {
                float pulse = 1f + Mathf.Sin(pulseTimer * 3.2f) * 0.035f;
                model.localScale = Vector3.one * pulse;
            }
        }

        public void TakeDamage(float amount)
        {
            if (game == null || health <= 0) return;
            bool killed = health <= amount;
            game.RegisterCombatHit(killed);
            health -= amount;
            if (health <= 0)
            {
                game.BossDefeated(this);
                Destroy(gameObject);
            }
        }
    }

    public sealed class CombatBolt : MonoBehaviour
    {
        public GameManager game;
        public Vector3 direction;
        public float speed;
        public int damage;
        public bool hostile;
        public float remaining = 4f;
        private float radius;
        private float visualPhase;

        public void Initialize(GameManager owner, Vector3 heading, float velocity, int hitDamage, bool isHostile, Color color, float size = 0.24f, bool arrow = false)
        {
            game = owner;
            direction = heading.normalized;
            speed = velocity;
            damage = hitDamage;
            hostile = isHostile;
            radius = size * 0.65f;
            visualPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            Material glow = GameManager.ColorMat(color, true);
            if (arrow)
            {
                float arrowLength = Mathf.Max(0.62f, size * 4.8f);
                Material shaft = GameManager.ColorMat(new Color(0.42f, 0.27f, 0.16f));
                GameObject body = GameManager.MakePrimitive(PrimitiveType.Cylinder, "Arrow shaft", transform, Vector3.zero, new Vector3(0.018f, arrowLength * 0.5f, 0.018f), shaft);
                body.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                GameObject point = GameManager.MakePrimitive(PrimitiveType.Capsule, "Arrowhead", transform, new Vector3(0, 0, arrowLength * 0.47f), new Vector3(0.045f, 0.11f, 0.045f), glow);
                point.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                GameManager.MakePrimitive(PrimitiveType.Cube, "Arrow fletching", transform, new Vector3(0, 0, -arrowLength * 0.39f), new Vector3(0.13f, 0.055f, 0.04f), GameManager.ColorMat(new Color(0.72f, 0.34f, 0.2f)));
                foreach (Collider part in GetComponentsInChildren<Collider>()) part.enabled = false;
            }
            else
            {
                Color pale = Color.Lerp(color, Color.white, 0.58f);
                GameObject shell = GameManager.MakePrimitive(PrimitiveType.Sphere, "Spellglass shell", transform, Vector3.zero, Vector3.one * (size * 0.78f), glow);
                shell.GetComponent<Collider>().enabled = false;
                GameObject core = GameManager.MakePrimitive(PrimitiveType.Sphere, "Spellheart", transform, new Vector3(0, 0, size * 0.38f), Vector3.one * size * 0.42f, GameManager.ColorMat(pale, true));
                core.GetComponent<Collider>().enabled = false;
                for (int shard = 0; shard < 3; shard++)
                {
                    float angle = shard * 120f;
                    Vector3 offset = Quaternion.Euler(0, angle, 0) * new Vector3(size * 0.5f, 0, -size * 0.15f);
                    GameObject mote = GameManager.MakePrimitive(PrimitiveType.Capsule, "Runic flight shard", transform, offset,
                        new Vector3(size * 0.12f, size * 0.3f, size * 0.12f), glow);
                    mote.transform.localRotation = Quaternion.Euler(90f, 0, shard * 48f + 18f);
                    mote.GetComponent<Collider>().enabled = false;
                }
            }

            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.28f;
            trail.minVertexDistance = Mathf.Max(0.015f, size * 0.08f);
            trail.widthMultiplier = size * (arrow ? 0.24f : 0.72f);
            trail.widthCurve = AnimationCurve.EaseInOut(0, 1, 1, 0);
            trail.material = GameManager.SpellTrailMaterial();
            trail.startColor = Color.Lerp(color, Color.white, 0.35f);
            trail.endColor = new Color(color.r, color.g, color.b, 0);
            trail.numCornerVertices = 3;
            trail.numCapVertices = 3;
            transform.forward = direction;
        }

        private void Update()
        {
            if (game == null) { Destroy(gameObject); return; }
            visualPhase += Time.deltaTime * 7f;
            transform.Rotate(0, 0, Mathf.Sin(visualPhase) * 24f * Time.deltaTime, Space.Self);
            float step = speed * Time.deltaTime;
            remaining -= Time.deltaTime;
            if (remaining <= 0) { Destroy(gameObject); return; }
            if (hostile)
            {
                if (WorldGenerator.IsSafeArea(game.Player.transform.position)) { Destroy(gameObject); return; }
                Vector3 toPlayer = game.Player.transform.position + Vector3.up * 0.85f - transform.position;
                if (toPlayer.magnitude <= step + 0.55f)
                {
                    game.HurtPlayer(damage, transform.position);
                    Destroy(gameObject);
                    return;
                }
            }
            Vector3 next = transform.position + direction * step;
            if (Physics.Raycast(transform.position, direction, out RaycastHit hit, step + radius, ~0, QueryTriggerInteraction.Ignore))
            {
                BossActor boss = hit.collider.GetComponentInParent<BossActor>();
                EnemyActor enemy = hit.collider.GetComponentInParent<EnemyActor>();
                if (!hostile && boss != null) boss.TakeDamage(damage);
                else if (!hostile && enemy != null) enemy.TakeDamage(damage);
                Destroy(gameObject);
                return;
            }
            transform.position = next;
        }
    }

    public sealed class BuildingActor : MonoBehaviour
    {
        public BuildRecord record;
        public void Initialize(BuildRecord data) { record = data; }
    }

    public sealed class StationActor : MonoBehaviour
    {
        public StationKind kind;
        public void Initialize(StationKind stationKind) { kind = stationKind; }
    }
}
