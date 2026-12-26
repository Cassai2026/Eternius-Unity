using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Eternius.Data
{
    public static class EterniusCoords
    {
        // Verified against level_01_janus.glb imported via glTFast 6.22.0:
        // glTFast converts right-handed glTF to left-handed Unity by negating X and negating Y-rotation.
        public const float XSign = -1f;

        public static Vector3 ToUnityPos(float[] p)
        {
            if (p == null || p.Length < 3) return Vector3.zero;
            return new Vector3(p[0] * XSign, p[1], p[2]);
        }

        public static Quaternion ToUnityRotY(float rotYDeg)
        {
            return Quaternion.Euler(0f, -rotYDeg, 0f);
        }

        public static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }
    }

    [Serializable]
    public class LevelData
    {
        public int levelNumber;
        public SummitData summit; // only on levels built from terraces over lava
        public JourneyData journey; // only on the big connected levels made whole in Blender
        public string bossBody, bossName; // a level's own creature in place of the gate's boss
        public List<TileData> tiles; // only on levels built from square terrain tiles
        public float tileSizeMeters;
        public CaveData cave; // only on closed boss caves
        public List<PortalData> portals; // ways from one part of a tile level to the next
        public string id;
        public string placeName;
        public string gateTitle;
        public float unitsPerMeter;
        public float[] seed;
        public BiomeData biome;
        public LookColors colors;
        public TerrainInfo terrain;
        public PoseData start;
        public CourtData bossCourt;
        public PointData greatGate;
        [JsonProperty("roadSegmentsMeters")] public List<float[][]> roadSegmentsMeters { get; set; }
        [JsonProperty("fenceSegmentsMeters")] public List<float[][]> fenceSegmentsMeters { get; set; }
        public List<PlazaData> plazas;
        public List<PondData> ponds;
        public List<BarrierData> barriers;
        public List<BuildingData> buildings;
        public List<BuildingData> wells;
        public List<PropData> props;
        public List<ExtraModelData> extraModels;
        public List<TreeData> trees;
        public List<PropData> clutter;
        public List<ChestData> chests;
        public List<StageData> stages;
    }

    [Serializable]
    public class BiomeData
    {
        public string kind;
        public string ground;
        public string edge;
        public string sky;
        public string weather;
        public string flora;
        public string landmark;
        public string banner;
        public bool torches;
        public string low;
        public string high;
        public string path;
        public string moss;
        public string fog;
        public float fogDensity;
        public string sun;
        public float sunInt;
        public string hemiSky;
        public string hemiGround;
        public float[] sunDir;
    }

    [Serializable]
    public class LookColors
    {
        public string colour;
        public string dark;
        public string[] mist;
        public int note;
    }

    [Serializable]
    public class TerrainInfo
    {
        public int gridSize;
        public float worldRadiusWebUnits;
        public float worldSizeWebUnits;
        public float worldSizeMeters;
        public float minHeightWebUnits;
        public float maxHeightWebUnits;
        public float minHeightMeters;
        public float maxHeightMeters;
        public float heightRangeMeters;
        public string heightmapPng;
        public string levelMeshGlb;
    }

    [Serializable]
    public class PointData
    {
        public float[] posWeb;
        public float[] posMeters;
    }

    [Serializable]
    public class PoseData
    {
        public float[] posWeb;
        public float[] posMeters;
        public float yawRad;
        public float yawDeg;
    }

    [Serializable]
    public class CourtData
    {
        public float[] posWeb;
        public float[] posMeters;
        public float radiusWebUnits;
        public float radiusMeters;
    }

    [Serializable]
    public class PlazaData
    {
        public string name;
        public float[] posMeters;
        public float radiusMeters;
    }

    [Serializable]
    public class PondData
    {
        public float[] posMeters;
        public float radiusMeters;
    }

    [Serializable]
    public class BarrierData
    {
        public int index;
        public float[] posMeters;
        public float[] pierAMeters;
        public float[] pierBMeters;
        public float widthMeters;
        public float heightMeters;
        public float rotYRad;
        public float rotYDeg;
        public string hint;
    }

    [Serializable]
    public class BuildingData
    {
        public string kind;
        public string modelPath;
        public float[] posMeters;
        public float rotYRad;
        public float rotYDeg;
        public float scaleY = 1f;
    }

    [Serializable]
    public class PropData
    {
        public string type;
        public int variant;
        public string modelPath;
        public float[] posMeters;
        public float rotYRad;
        public float rotYDeg;
        public float scale = 1f;
        public bool isLandmark;
    }

    [Serializable]
    public class ExtraModelData
    {
        public string name;
        public string modelPath;
        public float[] posMeters;
        public float rotYRad;
        public float rotYDeg;
        public float targetHeightMeters;
        public float targetWidthMeters;
    }

    [Serializable]
    public class TreeData
    {
        public int variant;
        public string modelPath;
        public float[] posMeters;
        public float rotYRad;
        public float rotYDeg;
        public float scale = 1f;
    }

    [Serializable]
    public class ChestData
    {
        public float[] posMeters;
        public float rotYRad;
        public float rotYDeg;
        public bool rare;
        public bool gear; // the one in a hidden room that holds something to wear
    }

    [Serializable]
    public class StageData
    {
        public int index;
        public string name;
        public string kind;
        public int opensBarrierIndex;
        public float crumbleFloorWebUnits;
        public float crumbleFloorMeters;
        public float wellHpScale = 1f;
        public List<LightPoint> lights;
        public List<PointData> wells;
        public List<GuardianData> guardians;
        public HoldCircleData holdCircle;
        public List<PackData> packs;
        public string clearMessage;
    }

    [Serializable]
    public class LightPoint
    {
        public string kind;
        public float[] posWeb;
        public float[] posMeters;
    }

    [Serializable]
    public class GuardianData
    {
        public string name;
        public string kind;
        public float hpMult = 1f;
        public float sizeMult = 1f;
        public string power;
        public string body;
        public string tint;
        public float[] posWeb;
        public float[] posMeters;
    }

    [Serializable]
    public class HoldCircleData
    {
        public float radiusWebUnits;
        public float radiusMeters;
        public float durationSec;
        public float[] posWeb;
        public float[] posMeters;
        public List<float[]> spawnPointsMeters;
        public List<string> waveEnemyKinds;
    }

    [Serializable]
    public class PackData
    {
        public float[] posWeb;
        public float[] posMeters;
        public int size;
        public List<string> kinds;
    }

    [Serializable]
    public class EnemiesDatabase
    {
        public float unitsPerMeter;
        public List<EnemyArchetype> archetypes;
        public List<BossData> bosses;
    }

    [Serializable]
    public class EnemyArchetype
    {
        public string id;
        public string displayName;
        public float hp;
        public float speedWebUnits;
        public float speedMetersPerSec;
        public float sizeScale;
        public float reachWebUnits;
        public float reachMeters;
        public float damageLives;
        public int damageHp;
        public float preferredDistanceWebUnits;
        public float preferredDistanceMeters;
        public int xpReward;
        public int coinReward;
        public string modelPath;
    }

    [Serializable]
    public class BossData
    {
        public int gateNumber;
        public string id;
        public string name;
        public string shadowName;
        public float healthMultiplier = 1f;
        public bool hasTwinIllusion;
        public string breathType;
        public List<string> moves;
        public BossMovementStyle movementStyle;
        public BossSpecialData special;
        public LookColors colors;
        public int bossCoinReward;
        public int bossXpReward;
        public string proceduralModelPath;
        public BossLookData bossLook;
    }

    [Serializable]
    public class BossMovementStyle
    {
        public string move;
        public float min;
        public float max;
        public float speed;
        public float hover;
        public float step;
    }

    [Serializable]
    public class BossSpecialData
    {
        public string id;
        public string name;
        public float durationSec;
        public string description;
    }

    [Serializable]
    public class BossLookData
    {
        public string bodyId;
        public string skinnedBodyModelPath;
        public bool keepProceduralHead;
        public string tintHex;
        public string headAttachNote;
    }

    [Serializable]
    public class HeroesDatabase
    {
        public int maxLevel;
        public int baseLives;
        public int hpPerLife;
        public List<int> abilityUnlockLevels;
        public List<int> abilityUpgradeLevels;
        public List<HeroData> heroes;
    }

    [Serializable]
    public class HeroData
    {
        public string id;
        public string displayName;
        public string powerSummary;
        public int bonusLives;
        public float speedMultiplier = 1f;
        public float jumpMultiplier = 1f;
        public LookColors colors;
        public HeroAttackData attack;
        public List<HeroAbilityData> abilities;
        public string skinnedModelPath;
        public string proceduralModelPath;

        // only the classes set these; for everyone else they change nothing
        public bool isClass;
        public string role, weapon, about, attackKind;
        public float healthMult = 1f, manaMult = 1f, damageMult = 1f, rateMult = 1f, rangeMult = 1f, guard;
    }

    [Serializable]
    public class HeroAttackData
    {
        public string name;
        public int count = 1;
        public float spread;
        public float damage = 15f;
        public float rate = 2.5f;
        public float speed = 900f;
        public float range = 1000f;
        public float size = 18f;
        public bool pierce;
        public float homing;
        public float blast;
    }

    [Serializable]
    public class HeroAbilityData
    {
        public string slot;
        public int unlockLevel;
        public int upgradeLevel;
        public string name;
        public string kind;
        public float manaCost;
        public float cooldownSec;
        [JsonProperty("power")] public Dictionary<string, object> power { get; set; }
    }

    [Serializable]
    public class ItemsDatabase
    {
        public List<ChestGearItem> chestGear;
        public List<ShopWeaponItem> shopWeapons;
        public List<ShopGearItem> shopGear;
        public CoinRewardsData coinRewards;
    }

    [Serializable]
    public class ChestGearItem
    {
        public string id;
        public string name;
        public string description;
        public int maxStacks;
        public string svgIconPath;
    }

    [Serializable]
    public class ShopWeaponItem
    {
        public string id;
        public string name;
        public string description;
        public int costCoins;
        public int requiredLevel;
        public string rarity;
        public string svgIconPath;
        public WeaponModifiers modifiers;

        public string fits;  // Sword, Staff, Bow or Mace: only that class can use it. Empty suits everyone
        public string model; // what is seen in the hand
        public bool reward;  // won from bosses and rare chests, never sold
    }

    [Serializable]
    public class WeaponModifiers
    {
        public float damageMult = 1f;
        public float rateMult = 1f;
        public float sizeMult = 1f;
        public float rangeMult = 1f;
        public int extraShots;
        public bool pierce;
        public float blastRadiusWebUnits;
        public float blastRadiusMeters;
    }

    [Serializable]
    public class ShopGearItem
    {
        public string id;
        public string slot;
        public string name;
        public string description;
        public int costCoins;
        public int requiredLevel;
        public string rarity;
        public string svgIconPath;
        public bool found; // only in hidden rooms, never sold
        [JsonProperty("statBonuses")] public Dictionary<string, int> statBonuses { get; set; }
    }

    [Serializable]
    public class CoinRewardsData
    {
        [JsonProperty("enemyKills")] public Dictionary<string, int> enemyKills { get; set; }
        public int rareKillMultiplier = 4;
        public int eliteKillMultiplier = 3;
        public int wellDestroyed = 15;
        public int bossDefeated = 150;
        public int normalChest = 25;
        public int rareChest = 60;
    }

    [Serializable]
    public class CaveData
    {
        public float radius; // real metres
        public string style; // "hollow", "scales", "forge", "archive"
        public float entryWidth; // optional corridor/split/bridge width in metres
        public float entryLength; // optional corridor/split/bridge length extending south from -radius
    }

    [Serializable]
    public class PortalData
    {
        public float[] posMeters;
        public float[] toPosMeters;
        public int afterStage; // opens once this stage is cleared
        public bool secret; // no arch: a faint shimmer you have to find
        public string title; // what the hidden place is called
        public bool doorway; // no arch: the glow sits inside a doorway that is already there
        public float lookUp, lookAhead, lookWide = 1f, lookTall = 1f; // where in that doorway, in world metres
    }

    [Serializable]
    public class TileData
    {
        public string model;
        public float[] posMeters;
        public float rotYDeg;
        public float rise; // metres the tile climbs from one side to the other
        public float climb; // heading it climbs towards, in degrees (0 north, 90 east)
        public string tint; // optional colour wash, to match the other tiles
        public float round; // for a round piece: how far out you can walk, as a share of the tile's width
        public bool dress; // scatter real grass, stones, bushes and pines over it
        public bool arena; // a whole arena floor: clear its middle, lower its near rim, put a slab under any holes
        public bool floorMiddle; // the floor is the middle of the room, not the ledge round it
        public float grow; // this piece is bigger than the rest by this much
        public string wall; // round pieces: fire, ice, void or stone spikes round the edge
        public int joins; // round pieces: walks straight through into this tile (counted from 1), standing beside it
        public float[] skew; // straightens a model that came out slanted: x += skew[0]*z, z += skew[1]*x
    }

    [Serializable]
    public class JourneyData
    {
        public string model, walk; // what you see, and what you stand on
        public float wider = 1f; // stretches it sideways, never upwards
        public float[] tint; // multiplies the grey stone
        public string fog;
        public float fogDensity;
        public string sun, sky, glow; // colours of the sunlight, the light from above, and the crystals and lamps
        public string element; // what the gates between parts are made of: Ice, Fire, Root, Sand, Shadow, Storm, Water, Light
        public float exposure; // 0 leaves it as it is
        public float arenaLight; // brightens or darkens the boss arena's own colours; 0 leaves them nearly as they are
        public float[] court; // the boss arena: x, z, floor height; real metres
        public List<string> hide; // pieces of the model left out, by the start of their name
        public List<float[]> stairs; // up to a raised middle: x and z of the top, x and z of the foot, floor height, climb; real metres
        public List<float[]> lamps; // glowing ice: x, z, floor height
        public List<float[]> gates; // ice across the way: x, z, turn, width, floor height; real metres
    }

    [Serializable]
    public class SummitData
    {
        public float lavaY = -9f;
        public List<SummitShape> shapes;
    }

    [Serializable]
    public class SummitShape
    {
        public string name;
        public string kind; // ground, stair or bridge
        public List<float[]> pts;
    }

    [Serializable]
    public class LevelsCatalog
    {
        public float unitsPerMeter;
        public float worldRadiusWebUnits;
        public float worldSizeMeters;
        public List<DifficultyTier> difficultyTiers;
        public List<GateCatalogEntry> gates;
    }

    [Serializable]
    public class DifficultyTier
    {
        public string name;
        public float health = 1f;
        public float speed = 1f;
        public float foes = 1f;
        public int extra;
        public int lives;
        public string text;
    }

    [Serializable]
    public class GateCatalogEntry
    {
        public int levelNumber;
        public string id;
        public string name;
        public string gateTitle;
        public string mentor;
        public string guardianTitle;
        public string shadowName;
        public string virtue;
        public string sin;
        public string rule;
        public string hint;
        public string skyboxTexture;
        public string layoutDataJson;
        public bool alwaysOpen;
        public string layoutMeshGlb;
        public string heightmapPng;
    }
}
