using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MosslightFrontier
{
    public enum ResourceKind { Timber, Stone, Iron, Crystal, Fiber, Copper, Coal, Amber, Mooncap }
    public enum NodeKind { Tree, Boulder, IronVein, CrystalCluster, Brush, CopperVein, CoalSeam, AmberCluster, MooncapPatch }
    public enum BuildKind { Wall, Ward, Station }
    public enum StationKind { Workbench, Forge, Arcanum }

    [Serializable]
    public sealed class ResourceInventory
    {
        public int timber;
        public int stone;
        public int iron;
        public int crystal;
        public int fiber;
        public int copper;
        public int coal;
        public int amber;
        public int mooncap;
        public int tonics;
        public int wallKits;
        public int wardKits;
        public int workbenchKits;
        public int forgeKits;
        public int arcanumKits;

        public int Get(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.Timber: return timber;
                case ResourceKind.Stone: return stone;
                case ResourceKind.Iron: return iron;
                case ResourceKind.Crystal: return crystal;
                case ResourceKind.Fiber: return fiber;
                case ResourceKind.Copper: return copper;
                case ResourceKind.Coal: return coal;
                case ResourceKind.Amber: return amber;
                default: return mooncap;
            }
        }

        public void Add(ResourceKind kind, int amount)
        {
            switch (kind)
            {
                case ResourceKind.Timber: timber = Mathf.Max(0, timber + amount); break;
                case ResourceKind.Stone: stone = Mathf.Max(0, stone + amount); break;
                case ResourceKind.Iron: iron = Mathf.Max(0, iron + amount); break;
                case ResourceKind.Crystal: crystal = Mathf.Max(0, crystal + amount); break;
                case ResourceKind.Fiber: fiber = Mathf.Max(0, fiber + amount); break;
                case ResourceKind.Copper: copper = Mathf.Max(0, copper + amount); break;
                case ResourceKind.Coal: coal = Mathf.Max(0, coal + amount); break;
                case ResourceKind.Amber: amber = Mathf.Max(0, amber + amount); break;
                case ResourceKind.Mooncap: mooncap = Mathf.Max(0, mooncap + amount); break;
            }
        }
    }

    [Serializable]
    public sealed class WorldVisitData
    {
        public string worldId;
        public float x;
        public float z;
        // Places the player has discovered in this world (serialized MapMarker strings).
        public List<string> mapMarkers = new List<string>();
        public List<string> visitedLandmarks = new List<string>();
    }

    [Serializable]
    public sealed class CharacterData
    {
        public string id;
        public string name;
        public int level = 1;
        public int experience;
        public int skillPoints;
        public int coins = 10;
        public int gunPower;
        public int gunSpeed;
        public int gunRange;
        public int gunTier;
        public int maxHealthBonus;
        public int health = 100;
        public string equippedWeapon = "pistol";
        public string equippedArmor = "";
        public List<string> ownedWeapons = new List<string>();
        public List<string> ownedArmors = new List<string>();
        public ResourceInventory inventory = new ResourceInventory();
        public List<string> learnedSpells = new List<string>();
        public List<WorldVisitData> visits = new List<WorldVisitData>();

        public WorldVisitData Visit(string worldId)
        {
            if (visits == null) visits = new List<WorldVisitData>();
            WorldVisitData found = visits.Find(v => v != null && v.worldId == worldId);
            if (found == null)
            {
                found = new WorldVisitData { worldId = worldId, x = 0, z = 0 };
                visits.Add(found);
            }
            return found;
        }
    }

    [Serializable]
    public sealed class ResourceRecord
    {
        public string id;
        public NodeKind kind;
        public float x;
        public float z;
        public int hitsLeft;
    }

    [Serializable]
    public sealed class BuildRecord
    {
        public string id;
        public BuildKind kind;
        public float x;
        public float z;
        public float yaw;
        public StationKind stationKind;
    }

    [Serializable]
    public sealed class WorldData
    {
        public string id;
        public string name;
        public int seed;
        public int bossesDefeated;
        public int resourceContentVersion;
        public List<ResourceRecord> resources = new List<ResourceRecord>();
        public List<BuildRecord> buildings = new List<BuildRecord>();
        public List<string> openedChests = new List<string>();
    }

    [Serializable]
    public sealed class SaveRoot
    {
        public int version = 3;
        public List<CharacterData> characters = new List<CharacterData>();
        public List<WorldData> worlds = new List<WorldData>();
    }

    public static class SaveData
    {
        private static readonly string SavePath = Path.Combine(Application.persistentDataPath, "MosslightFrontier.json");
        public static SaveRoot Root { get; private set; }

        public static void LoadOrCreate()
        {
            try
            {
                if (File.Exists(SavePath))
                    Root = JsonUtility.FromJson<SaveRoot>(File.ReadAllText(SavePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read Mosslight save; starting a fresh one. " + e.Message);
            }

            if (Root == null) Root = new SaveRoot();
            if (Root.characters == null) Root.characters = new List<CharacterData>();
            if (Root.worlds == null) Root.worlds = new List<WorldData>();

            if (Root.version < 2)
            {
                foreach (CharacterData legacyCharacter in Root.characters)
                    if (legacyCharacter != null && legacyCharacter.coins <= 0) legacyCharacter.coins = 10;
                Root.version = 2;
            }

            for (int i = 0; i < Root.characters.Count; i++)
            {
                CharacterData c = Root.characters[i];
                if (c == null) continue;
                if (c.inventory == null) c.inventory = new ResourceInventory();
                if (c.learnedSpells == null) c.learnedSpells = new List<string>();
                if (c.visits == null) c.visits = new List<WorldVisitData>();
                if (c.ownedWeapons == null)
                {
                    c.ownedWeapons = new List<string>();
                    c.ownedWeapons.Add("pistol");
                    c.equippedWeapon = "pistol";
                }
                if (c.ownedArmors == null) c.ownedArmors = new List<string>();
                if (c.equippedWeapon == null) c.equippedWeapon = "pistol";
                if (c.equippedArmor == null) c.equippedArmor = string.Empty;
                if (!c.ownedWeapons.Contains("pistol")) c.ownedWeapons.Add("pistol");
                c.gunTier = Mathf.Clamp(c.gunTier, 0, 2);
            }
            for (int i = 0; i < Root.worlds.Count; i++)
            {
                WorldData w = Root.worlds[i];
                if (w == null) continue;
                if (w.resources == null) w.resources = new List<ResourceRecord>();
                if (w.buildings == null) w.buildings = new List<BuildRecord>();
                if (w.openedChests == null) w.openedChests = new List<string>();
            }
            Root.version = 3;

            if (Root.characters.Count == 0)
                Root.characters.Add(new CharacterData { id = Guid.NewGuid().ToString("N"), name = "Wanderer" });
            if (Root.worlds.Count == 0)
                CreateWorld("Mosslight Vale");
            Save();
        }

        public static CharacterData CreateCharacter(string name)
        {
            CharacterData c = new CharacterData
            {
                id = Guid.NewGuid().ToString("N"),
                name = string.IsNullOrWhiteSpace(name) ? "Wanderer" : name.Trim(),
                coins = 10,
                inventory = new ResourceInventory(),
                learnedSpells = new List<string>(),
                ownedWeapons = new List<string> { "pistol" },
                ownedArmors = new List<string>(),
                equippedWeapon = "pistol",
                equippedArmor = string.Empty,
                visits = new List<WorldVisitData>()
            };
            Root.characters.Add(c);
            Save();
            return c;
        }

        public static WorldData CreateWorld(string name)
        {
            WorldData w = new WorldData
            {
                id = Guid.NewGuid().ToString("N"),
                name = string.IsNullOrWhiteSpace(name) ? "Untitled Wilds" : name.Trim(),
                seed = Guid.NewGuid().GetHashCode(),
                resources = new List<ResourceRecord>(),
                buildings = new List<BuildRecord>()
            };
            WorldGenerator.FillResources(w);
            if (Root != null) Root.worlds.Add(w);
            Save();
            return w;
        }

        public static void Save()
        {
            if (Root == null) return;
            try
            {
                string directory = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(SavePath, JsonUtility.ToJson(Root, true));
            }
            catch (Exception e)
            {
                Debug.LogError("Could not save Mosslight Frontier: " + e.Message);
            }
        }

        public static CharacterData FindCharacter(string id) => Root.characters.Find(c => c != null && c.id == id);
        public static WorldData FindWorld(string id) => Root.worlds.Find(w => w != null && w.id == id);
    }
}
