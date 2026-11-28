using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using Duckov.Modding;
using Duckov;
using Duckov.Economy;
using Duckov.Scenes;
using Duckov.UI;
using Duckov.UI.DialogueBubbles;
using Duckov.MiniMaps;
using Duckov.Utilities;
using Duckov.Quests;
using Duckov.DeathLotteries;
using Duckov.Rules;
using Duckov.UI.Animations;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using TMPro;
using FMOD;
using Debug = UnityEngine.Debug;
namespace ZHENGYI
{
    public enum MapDifficulty
    {
        Normal,
        Confidential,
        TopSecret,
        NightRampart
    }
    enum ArmorLevel
    {
        None = 0,
        Level1 = 1,
        Level2 = 2,
        Level3 = 3,
        Level4 = 4,
        Level5 = 5,
        Level6 = 6,
        Level7 = 7,
        Level8 = 8
    }
    internal enum ArmorPiece
    {
        None = 0,
        Helmet = 1,
        Body = 2
    }
    [Serializable]
    public class DifficultyPreset
    {
        public float lootMultiplier = 1f;
        public float qualityMultiplier = 1f;
        public float detectionRange = 15f;
        public float combatRange = 20f;
        public float detectionAngle = 60f;
        public int minArmorLevel = 0;
        public int minAmmoQuality = 0;
    }
    [Serializable]
    public class AIConfig
    {
        public float detectionRange = 15f;
        public float detectionAngle = 60f;
        public float combatRange = 20f;
    }
    [Serializable]
    public class ThrowableFuseOverrideEntry
    {
        public int typeId;
        public float fuseSeconds = 3.2f;
    }
    [Serializable]
    public class ThrowableFuseSettings
    {
        public bool enableHoldToCook = true;
        public bool showFuseCountdown = true;
        public float defaultFuseSeconds = 3.2f;
        public float minimalFuseSeconds = 0.05f;
        public int[] throwableWhitelist = new[] { 67, 66, 660, 933, 941, 942, 23, 24 };
        public List<ThrowableFuseOverrideEntry> fuseOverrides = new List<ThrowableFuseOverrideEntry>();
    }
    [Serializable]
    public class ModConfig
    {
        public AIConfig aiConfig = new AIConfig();
        public MapDifficulty currentDifficulty = MapDifficulty.Normal;
        public bool isDifficultyLocked = false;
        public MapDifficulty lockedDifficulty = MapDifficulty.Normal;
        public bool useEnglish = false;
        public ArmorRestrictionConfig armorRestriction = new ArmorRestrictionConfig();
        public bool enableWorkshopRepair = true; // default ON;
        public ThrowableFuseSettings throwableFuse = new ThrowableFuseSettings();
    }
    [Serializable]
    public class ArmorRestrictionConfig
    {
        public bool enableArmorRestrictions = true;
        public bool showRestrictionNotifications = true;
        public int normalMinArmor = 0;
        public int normalMaxArmor = (int)ArmorLevel.Level8;
        public int confidentialMinArmor = 3;
        public int confidentialMaxArmor = 8;
        public int topSecretMinArmor = 5;
        public int topSecretMaxArmor = 8;
    }
    internal sealed class ThrowableFuseRuntime
    {
        private readonly Dictionary<int, float> fuseOverrides = new Dictionary<int, float>();
        private readonly HashSet<int> allowedTypes = new HashSet<int>();
        private bool enabled;
        private bool showCountdown;
        private float defaultFuse;
        private float minimumFuse;
        public bool Enabled => enabled;
        public bool ShowCountdown => showCountdown;
        public float DefaultFuseSeconds => defaultFuse;
        public float MinimalFuseSeconds => minimumFuse;
        public void Apply(ThrowableFuseSettings settings)
        {
            fuseOverrides.Clear();
            allowedTypes.Clear();
            if (settings == null)
            {
                enabled = false;
                showCountdown = false;
                defaultFuse = 3f;
                minimumFuse = 0.05f;
                return;
            }
            enabled = settings.enableHoldToCook;
            showCountdown = settings.showFuseCountdown;
            defaultFuse = Mathf.Max(settings.minimalFuseSeconds, settings.defaultFuseSeconds);
            minimumFuse = Mathf.Max(0.01f, settings.minimalFuseSeconds);
            if (settings.throwableWhitelist != null && settings.throwableWhitelist.Length > 0)
            {
                for (int i = 0; i < settings.throwableWhitelist.Length; i++)
                {
                    allowedTypes.Add(settings.throwableWhitelist[i]);
                }
            }
            if (settings.fuseOverrides != null)
            {
                for (int i = 0; i < settings.fuseOverrides.Count; i++)
                {
                    ThrowableFuseOverrideEntry entry = settings.fuseOverrides[i];
                    if (entry == null) continue;
                    fuseOverrides[entry.typeId] = Mathf.Max(minimumFuse, entry.fuseSeconds);
                }
            }
        }
        public bool IsAllowed(int typeId)
        {
            if (!enabled) return false;
            if (allowedTypes.Count == 0) return true;
            return allowedTypes.Contains(typeId);
        }
        public float GetFuseForType(int typeId)
        {
            if (typeId != 0 && fuseOverrides.TryGetValue(typeId, out float value))
            {
                return Mathf.Max(minimumFuse, value);
            }
            return Mathf.Max(minimumFuse, defaultFuse);
        }
    }
    internal class ArmorDetectionSystem
    {
        private readonly ArmorRestrictionConfig armorConfig;
        private readonly Action<string> showNotification;
        private readonly Func<object, ArmorInspectionResult> armorInspector;
        private ArmorLevel trackedHelmetLevel = ArmorLevel.None;
        private ArmorLevel trackedBodyLevel = ArmorLevel.None;
        private ArmorLevel cachedCombinedLevel = ArmorLevel.None;
        internal readonly struct ArmorInspectionResult
        {
            public ArmorInspectionResult(bool hasHelmetTag, bool hasArmorTag, int rarity)
            {
                HasHelmetTag = hasHelmetTag;
                HasArmorTag = hasArmorTag;
                Rarity = rarity;
            }
            public bool HasHelmetTag { get; }
            public bool HasArmorTag { get; }
            public int Rarity { get; }
            public bool HasAnyTag => HasHelmetTag || HasArmorTag;
        }
        public ArmorDetectionSystem(
            ArmorRestrictionConfig armorConfig,
            Action<string> showNotification,
            Func<object, ArmorInspectionResult> armorInspector)
        {
            this.armorConfig = armorConfig ?? new ArmorRestrictionConfig();
            this.showNotification = showNotification;
            this.armorInspector = armorInspector;
        }
        public void ResetPlayerArmorState()
        {
            trackedHelmetLevel = ArmorLevel.None;
            trackedBodyLevel = ArmorLevel.None;
            cachedCombinedLevel = ArmorLevel.None;
        }
        public void UpdateEquippedArmor(ArmorPiece piece, object item)
        {
            if (piece == ArmorPiece.None)
            {
                return;
            }
            ArmorLevel level = EvaluateArbitraryItem(item, piece);
            if (level == ArmorLevel.None)
            {
                ClearEquippedArmor(piece);
                return;
            }
            if (piece == ArmorPiece.Helmet)
            {
                trackedHelmetLevel = level;
            }
            else
            {
                trackedBodyLevel = level;
            }
            RecalculateCombinedLevel();
        }
        public void ClearEquippedArmor(ArmorPiece piece)
        {
            if (piece == ArmorPiece.None)
            {
                return;
            }
            if (piece == ArmorPiece.Helmet)
            {
                trackedHelmetLevel = ArmorLevel.None;
            }
            else
            {
                trackedBodyLevel = ArmorLevel.None;
            }
            RecalculateCombinedLevel();
        }
        public ArmorLevel GetPlayerArmorLevel()
        {
            return cachedCombinedLevel;
        }
        internal ArmorLevel EvaluateArbitraryItem(object item, ArmorPiece slotPiece = ArmorPiece.None)
        {
            if (item == null || armorInspector == null)
            {
                return ArmorLevel.None;
            }
            ArmorInspectionResult inspection;
            try
            {
                inspection = armorInspector(item);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI][Armor] Failed to inspect item: " + ex.Message);
                return ArmorLevel.None;
            }
            bool treatAsHelmet = inspection.HasHelmetTag || slotPiece == ArmorPiece.Helmet;
            bool treatAsArmor = inspection.HasArmorTag || slotPiece == ArmorPiece.Body;
            if (!treatAsHelmet && !treatAsArmor)
            {
                return ArmorLevel.None;
            }
            int rarity = Mathf.Clamp(inspection.Rarity, 0, (int)ArmorLevel.Level8);
            if (rarity <= 0)
            {
                return ArmorLevel.Level1;
            }
            return (ArmorLevel)rarity;
        }
        private void RecalculateCombinedLevel()
        {
            cachedCombinedLevel = trackedHelmetLevel >= trackedBodyLevel ? trackedHelmetLevel : trackedBodyLevel;
        }
        public bool IsDifficultyAllowed(MapDifficulty difficulty, ArmorLevel armorLevel)
        {
            if (!armorConfig.enableArmorRestrictions) return true;
            int armorInt = (int)armorLevel;
            switch (difficulty)
            {
                case MapDifficulty.Normal:
                    return armorInt >= armorConfig.normalMinArmor && armorInt <= armorConfig.normalMaxArmor;
                case MapDifficulty.Confidential:
                    return armorInt >= armorConfig.confidentialMinArmor && armorInt <= armorConfig.confidentialMaxArmor;
                case MapDifficulty.TopSecret:
                    return armorInt >= armorConfig.topSecretMinArmor && armorInt <= armorConfig.topSecretMaxArmor;
                case MapDifficulty.NightRampart:
                    int nightMin = Math.Max(armorConfig.topSecretMinArmor, (int)ArmorLevel.Level6);
                    return armorInt >= nightMin && armorInt <= armorConfig.topSecretMaxArmor;
                default:
                    return true;
            }
        }
        public int GetMinimumArmorRequirement(MapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MapDifficulty.Confidential: return armorConfig.confidentialMinArmor;
                case MapDifficulty.TopSecret: return armorConfig.topSecretMinArmor;
                case MapDifficulty.NightRampart: return Math.Max(armorConfig.topSecretMinArmor, (int)ArmorLevel.Level6);
                default: return armorConfig.normalMinArmor;
            }
        }
        public int GetMaximumArmorRequirement(MapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MapDifficulty.Confidential: return armorConfig.confidentialMaxArmor;
                case MapDifficulty.TopSecret: return armorConfig.topSecretMaxArmor;
                case MapDifficulty.NightRampart: return armorConfig.topSecretMaxArmor;
                default: return armorConfig.normalMaxArmor;
            }
        }
        public string GetArmorRestrictionMessage(MapDifficulty difficulty, ArmorLevel currentArmor, bool useEnglish)
        {
            int armorValue = (int)currentArmor;
            int minArmor = GetMinimumArmorRequirement(difficulty);
            int maxArmor = GetMaximumArmorRequirement(difficulty);
            if (armorValue < minArmor)
            {
                return useEnglish
                    ? $"Requires at least Level {minArmor} armor for {difficulty} difficulty"
                    : $"\u9700\u8981\u81f3\u5c11{minArmor}\u7ea7\u62a4\u7532\u624d\u80fd\u8fdb\u5165{GetChineseDifficultyName(difficulty)}\u96be\u5ea6";
            }
            if (armorValue > maxArmor)
            {
                return useEnglish
                    ? $"{difficulty} difficulty allows up to Level {maxArmor} armor"
                    : $"{GetChineseDifficultyName(difficulty)}\u96be\u5ea6\u6700\u591a\u5141\u8bb8{maxArmor}\u7ea7\u62a4\u7532";
            }
            return string.Empty;
        }
        public void ShowArmorRestrictionNotification(MapDifficulty attemptedDifficulty, bool useEnglish)
        {
            if (!armorConfig.showRestrictionNotifications) return;
            ArmorLevel armor = GetPlayerArmorLevel();
            string message = GetArmorRestrictionMessage(attemptedDifficulty, armor, useEnglish);
            if (!string.IsNullOrEmpty(message))
            {
                showNotification?.Invoke(message);
            }
        }
        private string GetChineseDifficultyName(MapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MapDifficulty.Confidential: return "\u5c01\u9501";
                case MapDifficulty.TopSecret: return "\u5f3a\u5316\u5c01\u9501";
                case MapDifficulty.NightRampart: return "\u591c\u5e55\u94c1\u56f4";
                default: return "\u666e\u901a";
            }
        }
    }
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private const float ArmorScanInterval = 0.25f;
        private const int MaxArmorScanDepth = 4;
        private const int MaxEnumerableCheck = 32;
        private const float TeleportCheckInterval = 0.5f;
        private const float SimpleMenuWidth = 1880f;
        private const float SimpleMenuHeight = 440f;
        private const float SimpleMenuTopOffset = 60f;
        private const float SimpleMenuColumnWidth = 340f;
        private const float SimpleMenuColumnSpacing = 16f;
        private const float TeleportMenuActivationDelay = 1.25f;
        private const int DumpMaxDepth = 3;
        private const int DumpMaxEnumerableItems = 8;
        private const ArmorLevel MaxTrackedArmorLevel = ArmorLevel.Level8;
        private const bool EnableStatDebugLogs = true;
        private const bool ArmorWatcherDebugLogs = true;
        private const float ConfidentialEnemySpawnMultiplier = 1.5f;
        private const float TopSecretEnemySpawnMultiplier = 1.5f;
        private const float NightRampartEnemySpawnMultiplier = 2f;
        private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private sealed class LocalReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly LocalReferenceEqualityComparer Instance = new LocalReferenceEqualityComparer();
            private LocalReferenceEqualityComparer() { }
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => obj != null ? RuntimeHelpers.GetHashCode(obj) : 0;
        }
        private static readonly string[] FriendlyKeywords =
        {
            "merchant","trader","shop","friendly","civilian","npc","vendor"
        };
        private static readonly HashSet<int> LoggedInspectionItems = new HashSet<int>();
        private static readonly HashSet<int> LoggedAgentUtilities = new HashSet<int>();
        private static readonly HashSet<int> LoggedAgentPrefabLookups = new HashSet<int>();
        private static readonly HashSet<int> LoggedSlots = new HashSet<int>();
        private static readonly string[] ItemTraversalMembers =
        {
            "content","Content",
            "items","Items",
            "inventory","Inventory","_inventory","innerInventory","InnerInventory","ownerInventory","OwnerInventory",
            "slots","Slots","slot","Slot","attachmentSlots","AttachmentSlots",
            "children","Children","SubItems","subItems","subItem","SubItem",
            "mods","Mods","attachments","Attachments","attachment","Attachment",
            "magazine","Magazine","ammo","Ammo","ammoItem","AmmoItem",
            "item","Item","itemAgent","ItemAgent","itemContainer","ItemContainer",
            "generatedItems","GeneratedItems","loot","Loot","lootItems","LootItems",
            "itemsToGenerate","ItemsToGenerate","entries","Entries","randomEntries","RandomEntries"
        };
        private static Type cachedSlotType;
        private static FieldInfo ResolveItemMetaDataField(string fieldName)
        {
            if (string.IsNullOrEmpty(fieldName)) return null;
            Type metaType = AccessTools.TypeByName("ItemStatsSystem.ItemMetaData");
            if (metaType == null)
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length && metaType == null; i++)
                {
                    Assembly assembly = assemblies[i];
                    if (assembly == null) continue;
                    Type[] types;
                    try
                    {
                        types = assembly.GetTypes();
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        types = ex.Types;
                    }
                    if (types == null) continue;
                    for (int t = 0; t < types.Length; t++)
                    {
                        Type candidate = types[t];
                        if (candidate == null) continue;
                        string name = candidate.Name;
                        if (string.Equals(name, "ItemMetaData", StringComparison.OrdinalIgnoreCase) ||
                            (candidate.FullName != null && candidate.FullName.EndsWith(".ItemMetaData", StringComparison.OrdinalIgnoreCase)))
                        {
                            metaType = candidate;
                            break;
                        }
                    }
                }
            }
            if (metaType == null) return null;
            string transformed = char.ToUpperInvariant(fieldName[0]) + fieldName.Substring(1);
            string[] candidates =
            {
                fieldName,
                "_" + fieldName,
                "m_" + fieldName,
                transformed,
                "_" + transformed,
                "m_" + transformed,
                $"<{transformed}>k__BackingField"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string candidate = candidates[i];
                FieldInfo field = metaType.GetField(candidate, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null) return field;
            }
            return null;
        }
        private static Type ResolveSlotType()
        {
            if (cachedSlotType != null) return cachedSlotType;
            Type direct = AccessTools.TypeByName("ItemStatsSystem.Items.Slot");
            if (direct != null)
            {
                cachedSlotType = direct;
                return cachedSlotType;
            }
            string[] candidateNames = { "Slot", "ItemSlot", "EquipmentSlot", "GearSlot" };
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int a = 0; a < assemblies.Length; a++)
            {
                Assembly assembly = assemblies[a];
                if (assembly == null) continue;
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                if (types == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type == null) continue;
                    string name = type.Name;
                    if (string.IsNullOrEmpty(name)) continue;
                    bool matches = false;
                    for (int c = 0; c < candidateNames.Length; c++)
                    {
                        string candidate = candidateNames[c];
                        if (name.Equals(candidate, StringComparison.OrdinalIgnoreCase) ||
                            name.EndsWith(candidate, StringComparison.OrdinalIgnoreCase))
                        {
                            matches = true;
                            break;
                        }
                    }
                    if (!matches) continue;
                    FieldInfo itemField = type.GetField("item", InstanceFlags)
                        ?? type.GetField("_item", InstanceFlags)
                        ?? type.GetField("Item", InstanceFlags);
                    PropertyInfo itemProperty = type.GetProperty("item", InstanceFlags)
                        ?? type.GetProperty("Item", InstanceFlags);
                    if (itemField == null && (itemProperty == null || !itemProperty.CanRead)) continue;
                    cachedSlotType = type;
                    return cachedSlotType;
                }
            }
            return null;
        }
        private readonly KeyCode menuToggleKey = KeyCode.Home;
        private const string HarmonyId = "com.ZHENGYI.lockdown.enforcer";
        private const int TotalHarmonyPatchTargets = 9;
        private static ModBehaviour instance;
        public static ModBehaviour Instance => instance;
        internal static ThrowableFuseRuntime FuseRuntime => instance?.throwableFuseRuntime;
        private Harmony harmonyInstance;
        private bool isModEnabled = true;
        private bool showMenu = false;
        private bool showSimpleMenu = false;
        private MapDifficulty pendingSimpleDifficulty = MapDifficulty.Normal;
        private bool simpleSelectionDirty = false;
        private Rect mainMenuWindowRect = new Rect(50f, 50f, 980f, 680f);
        private const int MainMenuWindowId = 0x2A2A;
        private string configDirectory = string.Empty;
        private string configPath = string.Empty;
        private string currentSceneName = string.Empty;
        private bool isInBaseScene = false;
        private bool isDifficultyLocked = false;
        private MapDifficulty lockedDifficulty = MapDifficulty.Normal;
        private int selectedTab = 0;
        private Vector2 scrollPosition = Vector2.zero;
        private Vector2 enemyDumpScroll = Vector2.zero;
        private bool useEnglish = false;
        private bool guiStylesInitialized = false;
        private GUIStyle themedWindowStyle = new GUIStyle();
        private GUIStyle headerLabelStyle = new GUIStyle();
        private GUIStyle lockArmorLabelStyle = new GUIStyle();
        private GUIStyle cardHeaderStyle = new GUIStyle();
        private GUIStyle tabButtonStyle = new GUIStyle();
        private GUIStyle cardStyle = new GUIStyle();
        private GUIStyle contentStyle = new GUIStyle();
        private GUIStyle statusEnabledStyle = new GUIStyle();
        private GUIStyle statusDisabledStyle = new GUIStyle();
        private GUIStyle smallButtonStyle = new GUIStyle();
        private GUIStyle toggleStyle = new GUIStyle();
        private GUIStyle largeStatusStyle = new GUIStyle();
        private GUIStyle simplePanelStyle = new GUIStyle();
        private GUIStyle simpleHeaderStyle = new GUIStyle();
        private GUIStyle simpleButtonStyle = new GUIStyle();
        private GUIStyle selectedSimpleButtonStyle;
        private GUIStyle lockActionButtonStyle;
        private GUIStyle simpleStatusStyle = new GUIStyle();
        private GUIStyle lockdownStatusStyle;
        private GUIStyle topSecretStatusStyle;
        private GUIStyle nightRampartStatusStyle;
        private GUIStyle sliderValueStyle = new GUIStyle();
        private GUIStyle optionLabelStyle = new GUIStyle();
        private GUIStyle overlayPanelStyle = new GUIStyle();
        private GUIStyle overlayTextStyle = new GUIStyle();
        private GUIStyle overlayTimerLabelStyle = new GUIStyle();
        private GUIStyle overlayTimerValueStyle = new GUIStyle();
        private GUIStyle overlayTimerWarningStyle = new GUIStyle();
        private GUIStyle simpleInfoStyle = new GUIStyle();
        private GUIStyle summaryLabelStyle = new GUIStyle();
        private GUIStyle lockdownButtonStyle = new GUIStyle();
        private GUIStyle topSecretButtonStyle = new GUIStyle();
        private GUIStyle nightRampartButtonStyle = new GUIStyle();
        private GUIStyle lockdownSelectedButtonStyle;
        private GUIStyle topSecretSelectedButtonStyle;
        private GUIStyle nightRampartSelectedButtonStyle;
        private GUIStyle simpleCardWrapperStyle;
        private GUIStyle simpleCardWrapperSelectedStyle;
        private GUIStyle topSecretNoteStyle;
        private GUIStyle simpleSelectionLabelStyle;
        private int difficultyDetailPage;
        private bool playerDiedInRaid;
        private CharacterMainControl subscribedPlayerCharacter;
        private Delegate subscribedPlayerDeathHandler;
        private EventInfo playerDeathEventInfo;
        private Texture2D windowBackgroundTexture;
        private Texture2D cardBackgroundTexture;
        private Texture2D cardHighlightTexture;
        private Texture2D infoHighlightTexture;
        private Texture2D tabNormalTexture;
        private Texture2D tabSelectedTexture;
        private Texture2D buttonTexture;
        private Texture2D buttonHoverTexture;
        private Texture2D labelBackgroundTexture;
        private float nextTeleportCheckTime = 0f;
        private float teleportMenuActivationGuardUntil = 0f;
        private Coroutine delayedComplianceCoroutine;
        private const float DelayedComplianceSeconds = 5f;
        private static readonly TimeSpan ManualDifficultyGracePeriod = TimeSpan.FromSeconds(20);
        private DateTime lastManualDifficultySetUtc = DateTime.MinValue;
        private DateTime autoDowngradeGuardUntilUtc = DateTime.MinValue;
        public MapDifficulty currentDifficulty = MapDifficulty.Normal;
        private readonly Dictionary<MapDifficulty, DifficultyPreset> difficultyPresets = new Dictionary<MapDifficulty, DifficultyPreset>();
        private AIConfig aiConfig = new AIConfig();
        private ModConfig modConfig = new ModConfig();
        private ArmorDetectionSystem armorDetectionSystem;
        private ThrowableFuseRuntime throwableFuseRuntime = new ThrowableFuseRuntime();
        private NightRampartEnvironmentController nightRampartController;
        private ArmorLevel cachedArmorLevel = ArmorLevel.None;
        private Component cachedPlayerEquipmentController;
        private float nextArmorHeartbeatTime = 0f;
        private float raidStartTime = 0f;
        private readonly Dictionary<object, ArmorSlotTrackingInfo> trackedArmorSlots = new Dictionary<object, ArmorSlotTrackingInfo>(LocalReferenceEqualityComparer.Instance);
        private readonly HashSet<int> upgradedEnemies = new HashSet<int>();
        private readonly HashSet<int> queuedEnemyIds = new HashSet<int>();
        private readonly System.Random exitRandom = new System.Random();
        private const float ExitScanInterval = 5f;
        private MethodInfo dialogueBubbleShowMethod;
        private sealed class ArmorSlotTrackingInfo
        {
            public ArmorPiece Piece;
            public object Slot;
            public string SlotName;
            public object LastContent;
            public int LastContentTypeId;
        }
        private FieldInfo lootCountField;
        private FieldInfo lootQualityField;
        private CharacterMainControl cachedPlayerCharacter;
        private float nextPlayerSearchTime = 0f;
        private Coroutine playerEventWatcherCoroutine;
        private WaitForSeconds playerEventWatcherWait;
        private readonly Dictionary<Type, Dictionary<string, MemberInfo>> memberCache = new Dictionary<Type, Dictionary<string, MemberInfo>>();
        private readonly HashSet<string> loggedEquipmentSlotTypes = new HashSet<string>();
        private bool assetDumpCompleted = false;
        private bool hasShownRaidMenuNotice = false;
        private static readonly Dictionary<Type, MethodInfo> ItemGetStatMethodCache = new Dictionary<Type, MethodInfo>();
        private static readonly Type ItemAssetsCollectionType = AccessTools.TypeByName("ItemStatsSystem.ItemAssetsCollection");
        private static readonly MethodInfo ItemAssetsCollectionInstantiateSync = ItemAssetsCollectionType?.GetMethod("InstantiateSync", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(int) }, null);
        private static readonly PropertyInfo ItemAssetsCollectionInstanceProp = ItemAssetsCollectionType?.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
        private static readonly FieldInfo ItemAssetsCollectionEntriesField = AccessTools.Field(ItemAssetsCollectionType, "entries");
        private static readonly Type ItemEntryType = AccessTools.TypeByName("ItemStatsSystem.ItemAssetsCollection+Entry");
        private static readonly FieldInfo ItemEntryTypeIdField = AccessTools.Field(ItemEntryType, "typeID");
        private static readonly FieldInfo ItemEntryPrefabField = AccessTools.Field(ItemEntryType, "prefab");
        private static readonly FieldInfo ItemEntryMetaField = AccessTools.Field(ItemEntryType, "metaData");
        private static readonly Type ItemMetaDataType = AccessTools.TypeByName("ItemStatsSystem.ItemMetaData");
        private static readonly PropertyInfo ItemMetaDataNameProp = ItemMetaDataType?.GetProperty("Name", BindingFlags.Instance | BindingFlags.Public);
        private static readonly PropertyInfo ItemMetaDataQualityProp = ItemMetaDataType?.GetProperty("quality", BindingFlags.Instance | BindingFlags.Public);
        private static readonly PropertyInfo ItemMetaDataTagsProp = ItemMetaDataType?.GetProperty("tags", BindingFlags.Instance | BindingFlags.Public);
        private static readonly PropertyInfo ItemMetaDataCategoryProp = ItemMetaDataType?.GetProperty("Catagory", BindingFlags.Instance | BindingFlags.Public);
        private static readonly PropertyInfo ItemMetaDataDisplayNameProp = ItemMetaDataType?.GetProperty("DisplayName", BindingFlags.Instance | BindingFlags.Public);
        private static readonly PropertyInfo ItemMetaDataCaliberProp = ItemMetaDataType?.GetProperty("caliber", BindingFlags.Instance | BindingFlags.Public);
        private static readonly MethodInfo ItemAssetsCollectionGetMetaDataMethod = ItemAssetsCollectionType?.GetMethod("GetMetaData", BindingFlags.Static | BindingFlags.Public);
        private static readonly Type ItemType = AccessTools.TypeByName("ItemStatsSystem.Item");
        private static readonly Type SlotType = AccessTools.TypeByName("ItemStatsSystem.Items.Slot");
        private static readonly Type CharacterEquipmentControllerType = AccessTools.TypeByName("CharacterEquipmentController");
        private static readonly Type AICharacterControllerType = AccessTools.TypeByName("AICharacterController");
        private static readonly MethodInfo SlotUnplugMethod = ResolveSlotType()?.GetMethod("Unplug", InstanceFlags);
        private static readonly MethodInfo SlotPlugMethod = ResolveSlotPlugMethod();
        private static readonly FieldInfo RuleReactionFactorField = AccessTools.Field(typeof(Ruleset), "enemyReactionTimeFactor");
        private static readonly FieldInfo RuleAttackIntervalField = AccessTools.Field(typeof(Ruleset), "enemyAttackTimeSpaceFactor");
        private static readonly FieldInfo RuleAttackDurationField = AccessTools.Field(typeof(Ruleset), "enemyAttackTimeFactor");
        private static readonly string[] ArmorSlotMemberNames =
        {
            "armorSlot","ArmorSlot","bodyArmorSlot","BodyArmorSlot","vestSlot","VestSlot","armor","Armor","bodyArmor","BodyArmor"
        };
        private static readonly string[] HelmetSlotMemberNames =
        {
            "helmatSlot","HelmatSlot","helmetSlot","HelmetSlot","headSlot","HeadSlot","helmet","Helmet"
        };
        private static readonly string[] ElementFactorStatNames =
        {
            "ElementFactor_Physics",
            "ElementFactor_Fire",
            "ElementFactor_Poison",
            "ElementFactor_Electricity",
            "ElementFactor_Space",
            "ElementFactor_Ghost"
        };
        private static readonly string[] ElementFactorLabelsZh =
        {
            "\u5143\u7d20\u6297\u6027(\u7269\u7406)",
            "\u5143\u7d20\u6297\u6027(\u706b\u7130)",
            "\u5143\u7d20\u6297\u6027(\u6bd2\u7eaa)",
            "\u5143\u7d20\u6297\u6027(\u96f7\u7535)",
            "\u5143\u7d20\u6297\u6027(\u7a7a\u95f4)",
            "\u5143\u7d20\u6297\u6027(\u5e7d\u7075)"
        };
        private static readonly string[] ElementFactorLabelsEn =
        {
            "Element Resist (Physical)",
            "Element Resist (Fire)",
            "Element Resist (Poison)",
            "Element Resist (Electricity)",
            "Element Resist (Space)",
            "Element Resist (Ghost)"
        };
        private static readonly string[] ArmorTagKeywords = { "armor", "bodyarmor", "vest", "plate", "\u62a4\u7532", "\u9632\u5f39", "\u9632\u5f39\u8863", "\u88c5\u7532" };
        private static readonly string[] HelmetTagKeywords = { "helmet", "helmat", "head", "visor", "\u5934\u76d4", "\u9762\u7f69", "\u62a4\u76ee", "\u62a4\u8138" };
        private static readonly string[] ArmorNameKeywords = { "armor", "vest", "plate", "carrier", "\u62a4\u7532", "\u9632\u5f39", "\u88c5\u7532", "\u80cc\u5fc3" };
        private static readonly string[] HelmetNameKeywords = { "helmet", "helmat", "head", "visor", "\u9762\u7f69", "\u5934\u76d4", "\u62a4\u76ee", "\u62a4\u8138" };
        private static readonly Dictionary<ArmorLevel, int[]> ArmorReplacementPools = new Dictionary<ArmorLevel, int[]>
        {
            { ArmorLevel.Level1, new[] { 32 } },
            { ArmorLevel.Level2, new[] { 33 } },
            { ArmorLevel.Level3, new[] { 2, 1142, 1139 } },
            { ArmorLevel.Level4, new[] { 34, 1140, 1138 } },
            { ArmorLevel.Level5, new[] { 35, 1141, 1137 } },
            { ArmorLevel.Level6, new[] { 885 } }
        };
        private static readonly Dictionary<ArmorLevel, int[]> HelmetReplacementPools = new Dictionary<ArmorLevel, int[]>
        {
            { ArmorLevel.Level1, new[] { 1143, 41 } },
            { ArmorLevel.Level2, new[] { 1144, 42 } },
            { ArmorLevel.Level3, new[] { 1145, 43, 1146 } },
            { ArmorLevel.Level4, new[] { 1147, 44 } },
            { ArmorLevel.Level5, new[] { 1148, 1149, 45 } }
        };
        private static readonly Dictionary<int, ArmorLevel> ArmorTypeIdToLevel = BuildArmorTypeLookup(ArmorReplacementPools);
        private static readonly Dictionary<int, ArmorLevel> HelmetTypeIdToLevel = BuildArmorTypeLookup(HelmetReplacementPools);
        private string latestEnemyDump = string.Empty;
        private sealed class EnemyUpgradeRule
        {
            public ArmorLevel MinArmorLevel;
            public ArmorLevel MaxArmorLevel;
            public ArmorLevel MinHelmetLevel;
            public ArmorLevel MaxHelmetLevel;
            public int MinAmmoTier;
            public int MaxAmmoTier;
        }
        private sealed class EnemyStatScaling
        {
            public float healthMultiplier = 1f;
            public float moveMultiplier = 1f;
            public float gunDamageMultiplier = 1f;
            public float meleeDamageMultiplier = 1f;
            public float bulletSpeedMultiplier = 1f;
            public float gunScatterMultiplier = 1f;
            public float elementPhysical = 1f;
            public float elementFire = 1f;
            public float elementPoison = 1f;
            public float elementElectricity = 1f;
            public float elementSpace = 1f;
            public float elementGhost = 1f;
            public float hearingMultiplier = 1f;
            public bool HasEffect =>
                !ApproximatelyOne(healthMultiplier) ||
                !ApproximatelyOne(moveMultiplier) ||
                !ApproximatelyOne(gunDamageMultiplier) ||
                !ApproximatelyOne(meleeDamageMultiplier) ||
                !ApproximatelyOne(bulletSpeedMultiplier) ||
                !ApproximatelyOne(gunScatterMultiplier) ||
                !ApproximatelyOne(elementPhysical) ||
                !ApproximatelyOne(elementFire) ||
                !ApproximatelyOne(elementPoison) ||
                !ApproximatelyOne(elementElectricity) ||
                !ApproximatelyOne(elementSpace) ||
                !ApproximatelyOne(elementGhost) ||
                !ApproximatelyOne(hearingMultiplier);
        }
        private sealed class AmmoCatalogEntry
        {
            public string Caliber;
            public int Tier;
        }
        private static readonly Dictionary<MapDifficulty, EnemyUpgradeRule> EnemyUpgradeRules = new Dictionary<MapDifficulty, EnemyUpgradeRule>
        {
            {
                MapDifficulty.Confidential,
                new EnemyUpgradeRule
                {
                    MinArmorLevel = ArmorLevel.Level3,
                    MaxArmorLevel = ArmorLevel.Level4,
                    MinHelmetLevel = ArmorLevel.Level3,
                    MaxHelmetLevel = ArmorLevel.Level4,
                    MinAmmoTier = 3,
                    MaxAmmoTier = 4
                }
            },
            {
                MapDifficulty.TopSecret,
                new EnemyUpgradeRule
                {
                    MinArmorLevel = ArmorLevel.Level4,
                    MaxArmorLevel = ArmorLevel.Level5,
                    MinHelmetLevel = ArmorLevel.Level4,
                    MaxHelmetLevel = ArmorLevel.Level5,
                    MinAmmoTier = 4,
                    MaxAmmoTier = 5
                }
            },
            {
                MapDifficulty.NightRampart,
                new EnemyUpgradeRule
                {
                    MinArmorLevel = ArmorLevel.Level4,
                    MaxArmorLevel = ArmorLevel.Level5,
                    MinHelmetLevel = ArmorLevel.Level4,
                    MaxHelmetLevel = ArmorLevel.Level5,
                    MinAmmoTier = 5,
                    MaxAmmoTier = 6
                }
            }
        };
        private static readonly Dictionary<MapDifficulty, EnemyStatScaling> EnemyStatScalings = new Dictionary<MapDifficulty, EnemyStatScaling>
        {
            {
                MapDifficulty.Normal,
                new EnemyStatScaling()
            },
            {
                MapDifficulty.Confidential,
                new EnemyStatScaling
                {
                    healthMultiplier = 1.5f,
                    elementPhysical = 0.9f,
                    elementFire = 1f,
                    elementPoison = 1f,
                    elementElectricity = 1f,
                    elementSpace = 1f,
                    elementGhost = 1f,
                    meleeDamageMultiplier = 3f,
                    moveMultiplier = 1f,
                    gunDamageMultiplier = 1.2f,
                    bulletSpeedMultiplier = 1.5f,
                    gunScatterMultiplier = 0.5f,
                    hearingMultiplier = 1.2f
                }
            },
            {
                MapDifficulty.TopSecret,
                new EnemyStatScaling
                {
                    healthMultiplier = 2f,
                    elementPhysical = 0.8f,
                    elementFire = 1f,
                    elementPoison = 1f,
                    elementElectricity = 1f,
                    elementSpace = 1f,
                    elementGhost = 1f,
                    meleeDamageMultiplier = 5f,
                    moveMultiplier = 1.2f,
                    gunDamageMultiplier = 1.6f,
                    bulletSpeedMultiplier = 2f,
                    gunScatterMultiplier = 0.2f,
                    hearingMultiplier = 1.5f
                }
            },
            {
                MapDifficulty.NightRampart,
                new EnemyStatScaling
                {
                    healthMultiplier = 2f,
                    elementPhysical = 0.8f,
                    elementFire = 1f,
                    elementPoison = 1f,
                    elementElectricity = 1f,
                    elementSpace = 1f,
                    elementGhost = 1f,
                    meleeDamageMultiplier = 5f,
                    moveMultiplier = 1.2f,
                    gunDamageMultiplier = 2f,
                    bulletSpeedMultiplier = 2.5f,
                    gunScatterMultiplier = 0.2f,
                    hearingMultiplier = 8f
                }
            }
        };
        private readonly Dictionary<MapDifficulty, float> ReactionTimeMultipliers = new Dictionary<MapDifficulty, float>
        {
            { MapDifficulty.Normal, 1f },
            { MapDifficulty.Confidential, 0.8f },
            { MapDifficulty.TopSecret, 0.4f },
            { MapDifficulty.NightRampart, 0.3f }
        };
        private readonly Dictionary<MapDifficulty, float> AttackIntervalMultipliers = new Dictionary<MapDifficulty, float>
        {
            { MapDifficulty.Normal, 1f },
            { MapDifficulty.Confidential, 0.8f },
            { MapDifficulty.TopSecret, 0.4f },
            { MapDifficulty.NightRampart, 0.3f }
        };
        private readonly Dictionary<MapDifficulty, float> AttackDurationMultipliers = new Dictionary<MapDifficulty, float>
        {
            { MapDifficulty.Normal, 1f },
            { MapDifficulty.Confidential, 2f },
            { MapDifficulty.TopSecret, 2.5f },
            { MapDifficulty.NightRampart, 2.5f }
        };
        private static readonly Dictionary<string, Dictionary<int, int[]>> AmmoReplacementPools = new Dictionary<string, Dictionary<int, int[]>>(StringComparer.OrdinalIgnoreCase)
        {
            ["S"] = new Dictionary<int, int[]>
            {
                { 1, new[] { 594 } },
                { 2, new[] { 595 } },
                { 3, new[] { 597 } },
                { 4, new[] { 598 } },
                { 5, new[] { 691 } },
                { 6, new[] { 4300003 } }
            },
            ["AR"] = new Dictionary<int, int[]>
            {
                { 1, new[] { 603 } },
                { 2, new[] { 604 } },
                { 3, new[] { 606 } },
                { 4, new[] { 607 } },
                { 5, new[] { 694 } },
                { 6, new[] { 4300001 } }
            },
            ["L"] = new Dictionary<int, int[]>
            {
                { 1, new[] { 612 } },
                { 2, new[] { 613 } },
                { 3, new[] { 615 } },
                { 4, new[] { 616 } },
                { 5, new[] { 698 } },
                { 6, new[] { 4300002 } }
            },
            ["SG"] = new Dictionary<int, int[]>
            {
                { 1, new[] { 630 } },
                { 2, new[] { 631 } },
                { 3, new[] { 633 } },
                { 4, new[] { 634 } },
                { 5, new[] { 707 } },
                { 6, new[] { 4300004 } }
            },
            ["SN"] = new Dictionary<int, int[]>
            {
                { 1, new[] { 621 } },
                { 2, new[] { 622 } },
                { 3, new[] { 700 } },
                { 4, new[] { 701 } },
                { 5, new[] { 702 } },
                { 6, new[] { 4300005 } }
            },
            ["MAG"] = new Dictionary<int, int[]>
            {
                { 2, new[] { 640 } },
                { 3, new[] { 708 } },
                { 4, new[] { 709 } },
                { 5, new[] { 710 } },
                { 6, new[] { 4300006 } }
            }
        };
        private static readonly Dictionary<int, AmmoCatalogEntry> AmmoCatalog = BuildAmmoCatalog();
        private static Dictionary<int, ArmorLevel> BuildArmorTypeLookup(Dictionary<ArmorLevel, int[]> pools)
        {
            Dictionary<int, ArmorLevel> lookup = new Dictionary<int, ArmorLevel>();
            if (pools == null) return lookup;
            foreach (KeyValuePair<ArmorLevel, int[]> entry in pools)
            {
                if (entry.Value == null) continue;
                for (int i = 0; i < entry.Value.Length; i++)
                {
                    int typeId = entry.Value[i];
                    if (typeId <= 0) continue;
                    lookup[typeId] = entry.Key;
                }
            }
            return lookup;
        }
        private static Dictionary<int, AmmoCatalogEntry> BuildAmmoCatalog()
        {
            Dictionary<int, AmmoCatalogEntry> catalog = new Dictionary<int, AmmoCatalogEntry>();
            foreach (KeyValuePair<string, Dictionary<int, int[]>> caliberEntry in AmmoReplacementPools)
            {
                string caliber = caliberEntry.Key;
                Dictionary<int, int[]> tiers = caliberEntry.Value;
                if (tiers == null) continue;
                foreach (KeyValuePair<int, int[]> tierEntry in tiers)
                {
                    int tier = tierEntry.Key;
                    int[] ids = tierEntry.Value;
                    if (ids == null) continue;
                    for (int i = 0; i < ids.Length; i++)
                    {
                        int typeId = ids[i];
                        if (typeId <= 0) continue;
                        catalog[typeId] = new AmmoCatalogEntry { Caliber = caliber, Tier = tier };
                    }
                }
            }
            return catalog;
        }
        private static readonly string[] RarityMemberCandidates =
        {
            "armorLevel","ArmorLevel","level","Level","quality","Quality","tier","Tier"
        };
        private static MethodInfo ResolveSlotPlugMethod()
        {
            Type slotType = ResolveSlotType();
            if (slotType == null) return null;
            MethodInfo candidate = null;
            try
            {
                MethodInfo[] methods = slotType.GetMethods(InstanceFlags);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (!string.Equals(method.Name, "Plug", StringComparison.OrdinalIgnoreCase)) continue;
                    ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length == 2)
                    {
                        candidate = method;
                        break;
                    }
                }
            }
            catch
            {
                candidate = null;
            }
            return candidate;
        }
        private void Awake()
        {
            instance = this;
            playerEventWatcherWait = new WaitForSeconds(0.5f);
            configDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            configPath = Path.Combine(configDirectory, "ZHENGYI_Config.json");
            LoadConfig();
            EnsureConfigDefaults();
            SyncThrowableFuseSettings();
            armorDetectionSystem = new ArmorDetectionSystem(modConfig.armorRestriction, ShowNotification, InspectArmorItemMeta);
            nightRampartController = new NightRampartEnvironmentController(this);
            InitializeDifficultyPresets();
            SceneManager.sceneLoaded += OnSceneLoaded;
            playerEventWatcherCoroutine = StartCoroutine(PlayerEventWatcherCoroutine());
            InitializeHarmonyPatches();
            Debug.Log("[ZHENGYI] Mod \u521d\u59cb\u5316\u5b8c\u6210");
            DumpItemAssetCollection();
        }
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            CancelDelayedComplianceCheck();
            if (playerEventWatcherCoroutine != null)
            {
                StopCoroutine(playerEventWatcherCoroutine);
                playerEventWatcherCoroutine = null;
            }
            if (harmonyInstance != null)
            {
                try
                {
                    harmonyInstance.UnpatchAll(harmonyInstance.Id);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI] Harmony \u5378\u8f7d\u8865\u4e01\u5931\u8d25: " + ex.Message);
                }
                harmonyInstance = null;
            }
            if (instance == this)
            {
                instance = null;
            }
            cachedPlayerCharacter = null;
            nextPlayerSearchTime = 0f;
            upgradedEnemies.Clear();
            queuedEnemyIds.Clear();
            ResetArmorTrackingState();
            nextArmorHeartbeatTime = 0f;
            nightRampartController?.Dispose();
            WorkshopRepairSystem.ClearCache();
            DetachPlayerDeathWatcher();
            SaveConfig();
            ReleaseGuiTextures();
            Debug.Log("[ZHENGYI] Mod \u5df2\u5378\u8f7d");
        }
        private void InitializeHarmonyPatches()
        {
            if (harmonyInstance != null) return;
            try
            {
                harmonyInstance = new Harmony(HarmonyId);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ZHENGYI] ??????? Harmony ???: " + ex);
                harmonyInstance = null;
                return;
            }
            int appliedCount = 0;
            appliedCount += ApplyHarmonyPatchSafely("EnemySpawnMultiplier", () => EnemySpawnMultiplierPatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("CharacterAddBullet", () => CharacterAddBulletPatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("CharacterGenerateItems", () => CharacterGenerateItemsPatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("ArmorSlotWatcher", () => ArmorSlotWatcherPatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("WorkshopRepair", () => WorkshopRepairSystem.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("ThrowableAimWatcher", () => ThrowableInputPatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("ThrowableRelease", () => ThrowableReleasePatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("ThrowableLaunch", () => ThrowableLaunchPatch.Apply(harmonyInstance));
            appliedCount += ApplyHarmonyPatchSafely("ThrowableUpdate", () => ThrowableUpdatePatch.Apply(harmonyInstance));
            Debug.Log($"[ZHENGYI] Harmony patches enabled: {appliedCount}/{TotalHarmonyPatchTargets}");
            UpdateTeleportWatcher();
            UpdateArmorScanHeartbeat();
        }
        private int ApplyHarmonyPatchSafely(string patchName, Action applyAction)
        {
            if (harmonyInstance == null || applyAction == null) return 0;
            try
            {
                applyAction();
                Debug.Log($"[ZHENGYI] {patchName} patch enabled");
                return 1;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ZHENGYI] {patchName} patch skipped: {ex.Message}");
                return 0;
            }
        }
        private void DumpItemAssetCollection()
        {
            if (assetDumpCompleted) return;
            try
            {
                Type collectionType = AccessTools.TypeByName("ItemStatsSystem.ItemAssetsCollection");
                if (collectionType == null)
                {
                    Debug.LogWarning("[ZHENGYI][AssetDump] \u672a\u627e\u5230 ItemAssetsCollection \u7c7b\u578b");
                    return;
                }
                PropertyInfo instanceProp = collectionType.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
                object collection = instanceProp?.GetValue(null, null);
                if (collection == null)
                {
                    Debug.LogWarning("[ZHENGYI][AssetDump] ItemAssetsCollection.Instance \u4e3a null");
                    return;
                }
                FieldInfo entriesField = AccessTools.Field(collectionType, "entries");
                IEnumerable entries = entriesField?.GetValue(collection) as IEnumerable;
                if (entries == null)
                {
                    Debug.LogWarning("[ZHENGYI][AssetDump] \u65e0\u6cd5\u8bfb\u53d6 ItemAssetsCollection.entries");
                    return;
                }
                Type entryType = AccessTools.TypeByName("ItemStatsSystem.ItemAssetsCollection+Entry");
                FieldInfo typeIdField = AccessTools.Field(entryType, "typeID");
                FieldInfo prefabField = AccessTools.Field(entryType, "prefab");
                FieldInfo metaField = AccessTools.Field(entryType, "metaData");
                Type metaType = AccessTools.TypeByName("ItemStatsSystem.ItemMetaData");
                PropertyInfo metaNameProp = metaType?.GetProperty("Name", BindingFlags.Instance | BindingFlags.Public);
                PropertyInfo metaQualityProp = metaType?.GetProperty("quality", BindingFlags.Instance | BindingFlags.Public);
                PropertyInfo metaTagsProp = metaType?.GetProperty("tags", BindingFlags.Instance | BindingFlags.Public);
                foreach (object entry in entries)
                {
                    if (entry == null) continue;
                    int typeId = typeIdField != null ? (int)typeIdField.GetValue(entry) : 0;
                    object prefab = prefabField?.GetValue(entry);
                    object meta = metaField?.GetValue(entry);
                    string metaName = meta != null && metaNameProp != null ? metaNameProp.GetValue(meta, null) as string : "null";
                    string prefabName = prefab != null ? ((prefab as UnityEngine.Object)?.name ?? prefab.ToString()) : "null";
                    string quality = meta != null && metaQualityProp != null ? metaQualityProp.GetValue(meta, null)?.ToString() ?? "null" : "null";
                    string tags = "null";
                    if (meta != null && metaTagsProp != null)
                    {
                        object tagsValue = metaTagsProp.GetValue(meta, null);
                        if (tagsValue is IEnumerable tagEnumerable && !(tagsValue is string))
                        {
                            List<string> tagNames = new List<string>();
                            foreach (object tag in tagEnumerable)
                            {
                                tagNames.Add(tag != null ? tag.ToString() : "null");
                            }
                            tags = string.Join("|", tagNames);
                        }
                    }
                    Debug.Log($"[ZHENGYI][AssetDump] typeID={typeId} name={metaName} prefab={prefabName} quality={quality} tags={tags}");
                }
                assetDumpCompleted = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI][AssetDump] \u6253\u5370\u7269\u54c1\u8d44\u4ea7\u4fe1\u606f\u5931\u8d25: " + ex);
            }
            UpdateTeleportWatcher();
            UpdateArmorScanHeartbeat();
        }
        private IEnumerator PlayerEventWatcherCoroutine()
        {
            while (true)
            {
                yield return playerEventWatcherWait ?? (playerEventWatcherWait = new WaitForSeconds(0.5f));
                if (!isModEnabled) continue;
                try
                {
                    bool subscribed = UpdatePlayerEventSubscription();
                    if (!subscribed)
                    {
                        MonitorPlayerDeathState();
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI] Player watcher update failed: " + ex.Message);
                }
            }
        }
        private bool UpdatePlayerEventSubscription()
        {
            CharacterMainControl player = GetPlayerCharacter();
            if (player == null)
            {
                DetachPlayerDeathWatcher();
                return false;
            }
            if (player == subscribedPlayerCharacter && subscribedPlayerDeathHandler != null)
            {
                return true;
            }
            DetachPlayerDeathWatcher();
            return AttachPlayerDeathWatcher(player);
        }
        private bool AttachPlayerDeathWatcher(CharacterMainControl player)
        {
            if (player == null) return false;
            EventInfo eventInfo = player.GetType().GetEvent("BeforeCharacterSpawnLootOnDead", InstanceFlags);
            if (eventInfo == null)
            {
                return false;
            }
            MethodInfo handlerMethod = AccessTools.Method(typeof(ModBehaviour), nameof(HandlePlayerBeforeLootOnDead));
            if (handlerMethod == null) return false;
            Delegate handler = null;
            try
            {
                handler = Delegate.CreateDelegate(eventInfo.EventHandlerType, this, handlerMethod, false);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] Failed to bind player death delegate: " + ex.Message);
                handler = null;
            }
            if (handler == null) return false;
            try
            {
                eventInfo.AddEventHandler(player, handler);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] Failed to subscribe player death event: " + ex.Message);
                return false;
            }
            subscribedPlayerCharacter = player;
            subscribedPlayerDeathHandler = handler;
            playerDeathEventInfo = eventInfo;
            return true;
        }
        private void DetachPlayerDeathWatcher()
        {
            if (subscribedPlayerCharacter == null) return;
            if (playerDeathEventInfo != null && subscribedPlayerDeathHandler != null)
            {
                try
                {
                    playerDeathEventInfo.RemoveEventHandler(subscribedPlayerCharacter, subscribedPlayerDeathHandler);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI] Failed to detach player death handler: " + ex.Message);
                }
            }
            subscribedPlayerCharacter = null;
            subscribedPlayerDeathHandler = null;
            playerDeathEventInfo = null;
        }
        private void HandlePlayerBeforeLootOnDead(object damageInfo)
        {
            if (isInBaseScene) return;
            playerDiedInRaid = true;
            Debug.Log("[ZHENGYI] Player death detected during raid - downgrade pending (event).");
        }
        private void MonitorPlayerDeathState()
        {
            if (isInBaseScene || playerDiedInRaid) return;
            CharacterMainControl player = GetPlayerCharacter();
            if (player == null) return;
            if (IsCharacterDead(player))
            {
                playerDiedInRaid = true;
                Debug.Log("[ZHENGYI] Player death detected during raid - downgrade pending.");
            }
        }
        private bool IsCharacterDead(CharacterMainControl player)
        {
            if (player == null) return false;
            if (TryReadBoolMembers(player, out bool isDead,
                    "isDead", "IsDead", "dead", "Dead", "isCharacterDead", "IsCharacterDead"))
            {
                if (isDead) return true;
            }
            Component health = FindComponent(player, "Health") ?? FindComponent(player, "PlayerHealthController");
            if (health != null)
            {
                if (TryReadBoolMembers(health, out bool healthDead, "isDead", "IsDead", "dead", "Dead"))
                {
                    if (healthDead) return true;
                }
                if (TryReadFloatMembers(health, out float hp,
                        "currentHP", "CurrentHP", "currentHealth", "CurrentHealth", "hp", "HP", "health", "Health"))
                {
                    if (hp <= 0f) return true;
                }
            }
            return false;
        }
        private object InstantiateItemByTypeId(int typeId)
        {
            if (typeId <= 0) return null;
            try
            {
                if (ItemAssetsCollectionInstantiateSync != null)
                {
                    return ItemAssetsCollectionInstantiateSync.Invoke(null, new object[] { typeId });
                }
                if (ItemAssetsCollectionType == null) return null;
                object collection = ItemAssetsCollectionInstanceProp?.GetValue(null, null);
                if (collection == null) return null;
                object prefab = null;
                IEnumerable entries = ItemAssetsCollectionEntriesField?.GetValue(collection) as IEnumerable;
                if (entries != null)
                {
                    foreach (object entry in entries)
                    {
                        if (entry == null) continue;
                        if (ItemEntryTypeIdField != null)
                        {
                            int entryTypeId = (int)ItemEntryTypeIdField.GetValue(entry);
                            if (entryTypeId != typeId) continue;
                        }
                        prefab = ItemEntryPrefabField?.GetValue(entry);
                        break;
                    }
                }
                if (prefab is UnityEngine.Object unityPrefab)
                {
                    return UnityEngine.Object.Instantiate(unityPrefab);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] Instantiate armor item failed: " + ex);
            }
            return null;
        }
        private string GetTagName(object tagObj)
        {
            if (tagObj == null) return null;
            if (tagObj is UnityEngine.Object unityObj)
            {
                try
                {
                    return unityObj.name;
                }
                catch
                {
                }
            }
            return tagObj.ToString();
        }
        private object ResolveItemMetaData(object item)
        {
            if (item == null) return null;
            object meta = GetMemberValue(item, "itemMetaData") ?? GetMemberValue(item, "ItemMetaData");
            if (meta != null) return meta;
            if (TryGetItemTypeId(item, out int typeId) && typeId > 0 && ItemAssetsCollectionGetMetaDataMethod != null)
            {
                try
                {
                    return ItemAssetsCollectionGetMetaDataMethod.Invoke(null, new object[] { typeId });
                }
                catch
                {
                }
            }
            return null;
        }
        private ArmorDetectionSystem.ArmorInspectionResult InspectArmorItemMeta(object item)
        {
            if (item == null) return default;
            object meta = ResolveItemMetaData(item);
            if (meta == null) return default;
            bool hasHelmetTag = false;
            bool hasArmorTag = false;
            if (ItemMetaDataTagsProp != null)
            {
                try
                {
                    if (ItemMetaDataTagsProp.GetValue(meta) is IEnumerable tags)
                    {
                        foreach (object tag in tags)
                        {
                            string tagName = GetTagName(tag);
                            if (string.IsNullOrEmpty(tagName)) continue;
                            if (!hasHelmetTag && MatchesArmorTag(tagName, HelmetTagKeywords))
                            {
                                hasHelmetTag = true;
                            }
                            if (!hasArmorTag && MatchesArmorTag(tagName, ArmorTagKeywords))
                            {
                                hasArmorTag = true;
                            }
                            if (hasHelmetTag && hasArmorTag)
                            {
                                break;
                            }
                        }
                    }
                }
                catch
                {
                }
            }
            if (!hasHelmetTag)
            {
                if (MatchesKeyword(GetMetaString(meta, ItemMetaDataDisplayNameProp), HelmetNameKeywords) ||
                    MatchesKeyword(GetMetaString(meta, ItemMetaDataNameProp), HelmetNameKeywords) ||
                    MatchesKeyword(GetMetaString(meta, ItemMetaDataCategoryProp), HelmetNameKeywords))
                {
                    hasHelmetTag = true;
                }
            }
            if (!hasArmorTag)
            {
                if (MatchesKeyword(GetMetaString(meta, ItemMetaDataDisplayNameProp), ArmorNameKeywords) ||
                    MatchesKeyword(GetMetaString(meta, ItemMetaDataNameProp), ArmorNameKeywords) ||
                    MatchesKeyword(GetMetaString(meta, ItemMetaDataCategoryProp), ArmorNameKeywords))
                {
                    hasArmorTag = true;
                }
            }
            int rarity = GetMetaInt(meta, ItemMetaDataQualityProp);
            if (rarity <= 0)
            {
                rarity = ResolveItemRarityFromMembers(item);
            }
            return new ArmorDetectionSystem.ArmorInspectionResult(hasHelmetTag, hasArmorTag, rarity);
        }
        private int ResolveItemRarityFromMembers(object item)
        {
            if (item == null) return 0;
            for (int i = 0; i < RarityMemberCandidates.Length; i++)
            {
                string member = RarityMemberCandidates[i];
                if (TryGetIntMember(item, member, out int value) && value > 0)
                {
                    return value;
                }
            }
            return 0;
        }
        private bool MatchesArmorTag(string tagName, string[] keywords)
        {
            return MatchesKeyword(tagName, keywords);
        }
        private bool MatchesKeyword(string value, string[] keywords)
        {
            if (string.IsNullOrEmpty(value) || keywords == null) return false;
            string lowered = value.ToLowerInvariant();
            for (int i = 0; i < keywords.Length; i++)
            {
                string keyword = keywords[i];
                if (string.IsNullOrEmpty(keyword)) continue;
                if (lowered.Contains(keyword.ToLowerInvariant()))
                {
                    return true;
                }
            }
            return false;
        }
        private bool IsBackpackItem(object item)
        {
            object meta = ResolveItemMetaData(item);
            if (meta == null) return false;
            string category = GetMetaString(meta, ItemMetaDataCategoryProp);
            if (ContainsBackpackKeyword(category)) return true;
            string displayName = GetMetaString(meta, ItemMetaDataDisplayNameProp);
            if (ContainsBackpackKeyword(displayName)) return true;
            string name = GetMetaString(meta, ItemMetaDataNameProp);
            if (ContainsBackpackKeyword(name)) return true;
            if (ItemMetaDataTagsProp != null)
            {
                try
                {
                    object tagsObj = ItemMetaDataTagsProp.GetValue(meta);
                    if (tagsObj is IEnumerable tags)
                    {
                        foreach (object tag in tags)
                        {
                            string tagName = GetTagName(tag);
                            if (ContainsBackpackKeyword(tagName))
                            {
                                return true;
                            }
                        }
                    }
                }
                catch
                {
                }
            }
            return false;
        }
        private bool ContainsBackpackKeyword(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return value.IndexOf("backpack", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private bool RequiresArmorMaterial(Item item)
        {
            return item != null && (HasTag(item, "Armor") || HasTag(item, "Helmat") || HasTag(item, "Helmet") || HasTag(item, "FaceMask"));
        }
        private bool HasTag(Item item, string tag)
        {
            if (item?.Tags == null || string.IsNullOrEmpty(tag)) return false;
            foreach (object t in item.Tags)
            {
                string tagName = t as string ?? t?.ToString();
                if (string.IsNullOrEmpty(tagName)) continue;
                if (string.Equals(tagName, tag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
        private string GetItemDisplayName(int typeId)
        {
            if (typeId <= 0) return "ID " + typeId.ToString();
            if (ItemAssetsCollectionGetMetaDataMethod == null) return "ID " + typeId.ToString();
            try
            {
                object meta = ItemAssetsCollectionGetMetaDataMethod.Invoke(null, new object[] { typeId });
                if (meta == null) return "ID " + typeId.ToString();
                string display = GetMetaString(meta, ItemMetaDataDisplayNameProp);
                if (!string.IsNullOrEmpty(display)) return display;
                string name = GetMetaString(meta, ItemMetaDataNameProp);
                if (!string.IsNullOrEmpty(name)) return name;
            }
            catch
            {
            }
            return "ID " + typeId.ToString();
        }
        private string GetMetaString(object metaData, PropertyInfo property)
        {
            if (metaData == null || property == null) return null;
            try
            {
                object value = property.GetValue(metaData, null);
                return value?.ToString();
            }
            catch
            {
                return null;
            }
        }
        private int GetMetaInt(object metaData, PropertyInfo property, int defaultValue = 0)
        {
            if (metaData == null || property == null) return defaultValue;
            try
            {
                object value = property.GetValue(metaData, null);
                if (TryConvertToInt(value, out int result))
                {
                    return result;
                }
            }
            catch
            {
            }
            return defaultValue;
        }
        private bool TryGetItemTypeId(object item, out int typeId)
        {
            return TryGetIntMember(item, "typeID", out typeId)
                   || TryGetIntMember(item, "TypeID", out typeId)
                   || TryGetIntMember(item, "typeId", out typeId)
                   || TryGetIntMember(item, "TypeId", out typeId)
                   || TryGetIntMember(item, "id", out typeId)
                   || TryGetIntMember(item, "Id", out typeId);
        }
        private int ResolveItemTypeId(object item)
        {
            if (item != null && TryGetItemTypeId(item, out int typeId))
            {
                return typeId;
            }
            return 0;
        }
        private bool TryReadBoolMembers(object target, out bool value, params string[] memberNames)
        {
            value = false;
            if (target == null || memberNames == null) return false;
            for (int i = 0; i < memberNames.Length; i++)
            {
                string member = memberNames[i];
                if (string.IsNullOrEmpty(member)) continue;
                object raw = GetMemberValue(target, member);
                if (raw == null) continue;
                if (raw is bool boolValue)
                {
                    value = boolValue;
                    return true;
                }
                try
                {
                    value = Convert.ToBoolean(raw);
                    return true;
                }
                catch
                {
                }
            }
            return false;
        }
        private bool TryReadFloatMembers(object target, out float value, params string[] memberNames)
        {
            value = 0f;
            if (target == null || memberNames == null) return false;
            for (int i = 0; i < memberNames.Length; i++)
            {
                string member = memberNames[i];
                if (string.IsNullOrEmpty(member)) continue;
                object raw = GetMemberValue(target, member);
                if (raw == null) continue;
                try
                {
                    value = Convert.ToSingle(raw);
                    return true;
                }
                catch
                {
                }
            }
            return false;
        }
        private bool TryReadString(object target, string memberName, out string value)
        {
            value = null;
            if (target == null || string.IsNullOrEmpty(memberName)) return false;
            Type type = target.GetType();
            FieldInfo field = type.GetField(memberName, InstanceFlags);
            if (field != null)
            {
                try
                {
                    object raw = field.GetValue(target);
                    if (raw is string s)
                    {
                        value = s;
                        return true;
                    }
                }
                catch { }
            }
            PropertyInfo property = type.GetProperty(memberName, InstanceFlags);
            if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
            {
                try
                {
                    object raw = property.GetValue(target, null);
                    if (raw is string s)
                    {
                        value = s;
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }
        private bool TryConvertToInt(object raw, out int value)
        {
            value = 0;
            if (raw == null) return false;
            switch (raw)
            {
                case int i:
                    value = i;
                    return true;
                case long l:
                    value = (int)l;
                    return true;
                case float f:
                    value = Mathf.RoundToInt(f);
                    return true;
                case double d:
                    value = (int)Math.Round(d);
                    return true;
                case string s:
                    return int.TryParse(s, out value);
                default:
                    try
                    {
                        value = Convert.ToInt32(raw);
                        return true;
                    }
                    catch
                    {
                        return false;
                    }
            }
        }
        private void CopyCommonItemState(object source, object target)
        {
            if (source == null || target == null) return;
            if (TryGetIntMember(source, "StackCount", out int stackCount) && stackCount > 1)
            {
                TrySetIntMember(target, "StackCount", stackCount);
            }
            if (TryGetFloatMember(source, "Durability", out float durability) && durability > 0f)
            {
                TrySetFloatMember(target, "Durability", durability);
            }
            object sourceInventory = GetMemberValue(source, "Inventory");
            object targetInventory = GetMemberValue(target, "Inventory");
            if (sourceInventory != null && targetInventory != null)
            {
                TryCopyInventoryItems(sourceInventory, targetInventory);
            }
        }
        private void TryCopyInventoryItems(object sourceInventory, object targetInventory)
        {
            try
            {
                IDictionary targetDic = targetInventory as IDictionary;
                IDictionary sourceDic = sourceInventory as IDictionary;
                if (targetDic != null && sourceDic != null)
                {
                    targetDic.Clear();
                    foreach (DictionaryEntry entry in sourceDic)
                    {
                        targetDic[entry.Key] = entry.Value;
                    }
                    return;
                }
                IList targetList = targetInventory as IList;
                IList sourceList = sourceInventory as IList;
                if (targetList != null && sourceList != null)
                {
                    targetList.Clear();
                    for (int i = 0; i < sourceList.Count; i++)
                    {
                        targetList.Add(sourceList[i]);
                    }
                    return;
                }
            }
            catch
            {
                // ignore
            }
        }
        private static class EnemySpawnMultiplierPatch
        {
            private class SpawnLoopState
            {
                public int pendingLoops;
                public float fractionalCarry;
                public bool isRecursing;
                public bool coroutineRunning;
            }
            private static readonly Dictionary<RandomCharacterSpawner, SpawnLoopState> SpawnStates = new Dictionary<RandomCharacterSpawner, SpawnLoopState>();
            private static readonly object StateLock = new object();
            private static FieldInfo masterGroupField;
            private static FieldInfo hasLeaderField;
            public static void Apply(Harmony harmony)
            {
                MethodInfo target = AccessTools.Method(typeof(RandomCharacterSpawner), "StartSpawn");
                if (target == null)
                {
                    Debug.LogWarning("[ZHENGYI] \u672a\u627e\u5230 RandomCharacterSpawner.StartSpawn");
                    return;
                }
                HarmonyMethod prefix = new HarmonyMethod(typeof(EnemySpawnMultiplierPatch), nameof(Prefix));
                HarmonyMethod postfix = new HarmonyMethod(typeof(EnemySpawnMultiplierPatch), nameof(Postfix));
                harmony.Patch(target, prefix: prefix, postfix: postfix);
                masterGroupField = AccessTools.Field(typeof(RandomCharacterSpawner), "masterGroup");
                if (masterGroupField != null)
                {
                    Type masterType = masterGroupField.FieldType;
                    if (masterType != null)
                    {
                        hasLeaderField = AccessTools.Field(masterType, "hasLeader");
                    }
                }
            }
            private static bool Prefix(RandomCharacterSpawner __instance)
            {
                if (__instance == null) return true;
                float multiplier = GetDesiredMultiplier(__instance);
                SpawnLoopState state = GetOrCreateState(__instance);
                if (multiplier <= 1.0001f)
                {
                    ResetState(state, resetFractional: true);
                    return true;
                }
                if (state.isRecursing)
                {
                    return true;
                }
                float loops = multiplier + Mathf.Max(0f, state.fractionalCarry);
                int iterations = Mathf.Max(1, Mathf.FloorToInt(loops));
                state.fractionalCarry = Mathf.Clamp01(loops - iterations);
                state.pendingLoops = iterations - 1;
                state.isRecursing = state.pendingLoops > 0;
                if (EnableStatDebugLogs)
                {
                    string spawnerName = __instance != null ? __instance.name ?? "Spawner" : "Spawner";
                    Debug.Log($"[ZHENGYI][Spawn] {spawnerName} multiplier={multiplier:F2} iterations={iterations} fractionalCarry={state.fractionalCarry:F2}");
                }
                return true;
            }
            private static void Postfix(RandomCharacterSpawner __instance)
            {
                if (__instance == null) return;
                float multiplier = GetDesiredMultiplier(__instance);
                SpawnLoopState state = GetOrCreateState(__instance);
                if (multiplier <= 1.0001f)
                {
                    ResetState(state, resetFractional: true);
                    return;
                }
                if (state.pendingLoops > 0 && !state.coroutineRunning)
                {
                    __instance.StartCoroutine(SpawnExtraWaves(__instance, state));
                }
                else if (state.pendingLoops <= 0)
                {
                    state.isRecursing = false;
                }
            }
            private static IEnumerator SpawnExtraWaves(RandomCharacterSpawner spawner, SpawnLoopState state)
            {
                if (state == null) yield break;
                state.coroutineRunning = true;
                while (state.pendingLoops > 0)
                {
                    yield return null;
                    if (spawner == null) break;
                    state.pendingLoops--;
                    try
                    {
                        spawner.StartSpawn();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[ZHENGYI] Enemy spawn multiplier deferred StartSpawn failed: " + ex.Message);
                        state.pendingLoops = 0;
                        break;
                    }
                }
                state.coroutineRunning = false;
                state.isRecursing = false;
            }
            private static float GetDesiredMultiplier(RandomCharacterSpawner spawner)
            {
                ModBehaviour owner = instance;
                if (owner == null)
                {
                    return 1f;
                }
                float multiplier = owner.GetEnemySpawnMultiplierValue();
                if (multiplier <= 1f)
                {
                    return 1f;
                }
                if (owner.isInBaseScene || !owner.isModEnabled)
                {
                    return 1f;
                }
                if (IsBossSpawner(spawner))
                {
                    return 1f;
                }
                return multiplier;
            }
            private static bool IsBossSpawner(RandomCharacterSpawner spawner)
            {
                try
                {
                    if (spawner == null || masterGroupField == null) return false;
                    object masterGroup = masterGroupField.GetValue(spawner);
                    if (masterGroup == null) return false;
                    if (hasLeaderField != null && hasLeaderField.FieldType == typeof(bool))
                    {
                        bool hasLeader = (bool)hasLeaderField.GetValue(masterGroup);
                        // \u5728\u793a\u4f8b MOD \u4e2d\uff0chasLeader == false \u8868\u793a Boss \u5237\u602a\u7ec4
                        return !hasLeader;
                    }
                    string name = masterGroup.ToString();
                    return !string.IsNullOrEmpty(name) && name.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                catch
                {
                    return false;
                }
            }
            private static SpawnLoopState GetOrCreateState(RandomCharacterSpawner spawner)
            {
                lock (StateLock)
                {
                    SpawnLoopState state;
                    if (!SpawnStates.TryGetValue(spawner, out state) || state == null)
                    {
                        state = new SpawnLoopState();
                        SpawnStates[spawner] = state;
                    }
                    return state;
                }
            }
            private static void ResetState(SpawnLoopState state, bool resetFractional)
            {
                if (state == null) return;
                state.pendingLoops = 0;
                state.isRecursing = false;
                state.coroutineRunning = false;
                if (resetFractional)
                {
                    state.fractionalCarry = 0f;
                }
            }
        }
        private static class CharacterAddBulletPatch
        {
            private static MethodInfo ResolveTarget()
            {
                MethodInfo method = AccessTools.Method(typeof(CharacterRandomPreset), "AddBullet", new[] { typeof(CharacterMainControl) });
                if (method == null)
                {
                    method = AccessTools.Method(typeof(CharacterRandomPreset), "AddBullet");
                }
                return method;
            }
            public static void Apply(Harmony harmony)
            {
                MethodInfo target = ResolveTarget();
                if (target == null)
                {
                    Debug.LogWarning("[ZHENGYI] \u03b4??? CharacterRandomPreset.AddBullet??????????");
                    return;
                }
                MethodInfo postfix = AccessTools.Method(typeof(CharacterAddBulletPatch), nameof(Postfix));
                try
                {
                    harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI] AddBullet ???????: " + ex.Message);
                }
            }
            private static void Postfix(CharacterRandomPreset __instance, [HarmonyArgument(0)] CharacterMainControl character)
            {
                if (instance == null || __instance == null || character == null) return;
                if (!instance.isModEnabled || instance.isInBaseScene) return;
                if (!instance.IsHostileEnemy(character)) return;
                instance.ScheduleEnemyUpgrade(character);
            }
        }
        private static class CharacterGenerateItemsPatch
        {
            public static void Apply(Harmony harmony)
            {
                bool patched = false;
                MethodInfo targetWithChar = AccessTools.Method(typeof(CharacterRandomPreset), "GenerateItems", new[] { typeof(CharacterMainControl) });
                if (targetWithChar != null)
                {
                    try
                    {
                        harmony.Patch(targetWithChar, postfix: new HarmonyMethod(typeof(CharacterGenerateItemsPatch), nameof(PostfixWithCharacter)));
                        patched = true;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[ZHENGYI] GenerateItems(Character) patch failed: " + ex.Message);
                    }
                }
                MethodInfo targetWithoutChar = AccessTools.Method(typeof(CharacterRandomPreset), "GenerateItems", Type.EmptyTypes);
                if (targetWithoutChar != null)
                {
                    try
                    {
                        harmony.Patch(targetWithoutChar, postfix: new HarmonyMethod(typeof(CharacterGenerateItemsPatch), nameof(PostfixWithoutCharacter)));
                        patched = true;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[ZHENGYI] GenerateItems() patch failed: " + ex.Message);
                    }
                }
                if (!patched)
                {
                    Debug.LogWarning("[ZHENGYI] CharacterRandomPreset.GenerateItems patch not applied");
                }
            }
            private static void PostfixWithCharacter(CharacterRandomPreset __instance, [HarmonyArgument(0)] CharacterMainControl character)
            {
                if (instance == null || __instance == null || character == null) return;
                if (!instance.isModEnabled || instance.isInBaseScene) return;
                try
                {
                    if (__instance.team == Teams.player) return;
                }
                catch
                {
                }
                instance.ScheduleEnemyUpgrade(character);
            }
            private static void PostfixWithoutCharacter(CharacterRandomPreset __instance)
            {
                if (instance == null || __instance == null) return;
                if (!instance.isModEnabled || instance.isInBaseScene) return;
                try
                {
                    if (__instance.team == Teams.player) return;
                }
                catch
                {
                }
                // Without a CharacterMainControl reference we cannot safely upgrade.
            }
        }
        private static class ArmorSlotWatcherPatch
        {
            public static void Apply(Harmony harmony)
            {
                bool patched = false;
                if (SlotPlugMethod == null)
                {
                    Debug.LogWarning("[ZHENGYI][ArmorWatcher] Slot.Plug method not found; cannot hook equip events.");
                }
                if (SlotPlugMethod != null)
                {
                    MethodInfo postfix = AccessTools.Method(typeof(ArmorSlotWatcherPatch), nameof(AfterSlotMutated));
                    if (postfix != null)
                    {
                        harmony.Patch(SlotPlugMethod, postfix: new HarmonyMethod(postfix));
                        patched = true;
                        Debug.Log("[ZHENGYI][ArmorWatcher] Hooked Slot.Plug");
                    }
                }
                if (SlotUnplugMethod == null)
                {
                    Debug.LogWarning("[ZHENGYI][ArmorWatcher] Slot.Unplug method not found; unequip events may be delayed.");
                }
                if (SlotUnplugMethod != null)
                {
                    MethodInfo postfix = AccessTools.Method(typeof(ArmorSlotWatcherPatch), nameof(AfterSlotMutated));
                    if (postfix != null)
                    {
                        harmony.Patch(SlotUnplugMethod, postfix: new HarmonyMethod(postfix));
                        patched = true;
                        Debug.Log("[ZHENGYI][ArmorWatcher] Hooked Slot.Unplug");
                    }
                }
                if (!patched)
                {
                    Debug.LogWarning("[ZHENGYI] ArmorSlotWatcher patch skipped - Slot methods not found");
                }
            }
            private static void AfterSlotMutated(object __instance)
            {
                instance?.HandleSlotContentMutation(__instance);
            }
        }
        private void LoadConfig()
        {
            if (!File.Exists(configPath))
            {
                EnsureConfigDefaults();
                SaveConfig();
                return;
            }
            try
            {
                string json = File.ReadAllText(configPath);
                ModConfig loaded = JsonUtility.FromJson<ModConfig>(json);
                if (loaded != null)
                {
                    modConfig = loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] ??????????: " + ex.Message);
                modConfig = new ModConfig();
            }
            EnsureConfigDefaults();
            currentDifficulty = modConfig.currentDifficulty;
            isDifficultyLocked = modConfig.isDifficultyLocked;
            lockedDifficulty = modConfig.lockedDifficulty;
            useEnglish = modConfig.useEnglish;
            aiConfig = modConfig.aiConfig ?? new AIConfig();
            SyncThrowableFuseSettings();
        }
        private void SaveConfig()
        {
            modConfig.aiConfig = aiConfig;
            modConfig.currentDifficulty = currentDifficulty;
            modConfig.isDifficultyLocked = isDifficultyLocked;
            modConfig.lockedDifficulty = lockedDifficulty;
            modConfig.useEnglish = useEnglish;
            EnsureConfigDefaults();
            try
            {
                string json = JsonUtility.ToJson(modConfig, true);
                File.WriteAllText(configPath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] \u4fdd\u5b58\u914d\u7f6e\u5931\u8d25: " + ex.Message);
            }
        }
        private void EnsureConfigDefaults()
        {
            if (modConfig == null)
            {
                modConfig = new ModConfig();
            }
            if (modConfig.armorRestriction == null)
            {
                modConfig.armorRestriction = new ArmorRestrictionConfig();
            }
            if (modConfig.throwableFuse == null)
            {
                modConfig.throwableFuse = new ThrowableFuseSettings();
            }
            if (modConfig.throwableFuse.throwableWhitelist == null || modConfig.throwableFuse.throwableWhitelist.Length == 0)
            {
                modConfig.throwableFuse.throwableWhitelist = new[] { 67, 66, 660, 933, 941, 942, 23, 24 };
            }
            if (modConfig.throwableFuse.fuseOverrides == null)
            {
                modConfig.throwableFuse.fuseOverrides = new List<ThrowableFuseOverrideEntry>();
            }
        }
        private void SyncThrowableFuseSettings()
        {
            EnsureConfigDefaults();
            if (throwableFuseRuntime == null)
            {
                throwableFuseRuntime = new ThrowableFuseRuntime();
            }
            throwableFuseRuntime.Apply(modConfig.throwableFuse);
        }
        private void InitializeDifficultyPresets()
        {
            difficultyPresets[MapDifficulty.Normal] = new DifficultyPreset
            {
                lootMultiplier = 1f,
                qualityMultiplier = 1f,
                detectionRange = 15f,
                combatRange = 20f,
                detectionAngle = 60f,
                minArmorLevel = 0,
                minAmmoQuality = 0
            };
            difficultyPresets[MapDifficulty.Confidential] = new DifficultyPreset
            {
                lootMultiplier = 1.5f,
                qualityMultiplier = 1.8f,
                detectionRange = 35f,
                combatRange = 25f,
                detectionAngle = 90f,
                minArmorLevel = 4,
                minAmmoQuality = 4
            };
            difficultyPresets[MapDifficulty.TopSecret] = new DifficultyPreset
            {
                lootMultiplier = 1.5f,
                qualityMultiplier = 2.5f,
                detectionRange = 70f,
                combatRange = 45f,
                detectionAngle = 190f,
                minArmorLevel = 6,
                minAmmoQuality = 5
            };
            difficultyPresets[MapDifficulty.NightRampart] = new DifficultyPreset
            {
                lootMultiplier = 2f,
                qualityMultiplier = 4f,
                detectionRange = 120f,
                combatRange = 45f,
                detectionAngle = 190f,
                minArmorLevel = 4,
                minAmmoQuality = 5
            };
        }
        private bool TrySetDifficulty(MapDifficulty difficulty)
        {
            if (!isModEnabled)
            {
                ShowNotification(T("MOD \u5f53\u524d\u5df2\u7981\u7528\uff0c\u65e0\u6cd5\u5207\u6362\u96be\u5ea6", "MOD disabled - enable it first"));
                return false;
            }
            ArmorLevel armorLevel = GetPlayerArmorLevel(true);
            if (!IsArmorRequirementMet(difficulty, armorLevel))
            {
                string requirementMessage = GetArmorRequirementMessage(difficulty, armorLevel);
                if (string.IsNullOrEmpty(requirementMessage) && armorDetectionSystem != null)
                {
                    requirementMessage = armorDetectionSystem.GetArmorRestrictionMessage(difficulty, armorLevel, useEnglish);
                }
                if (string.IsNullOrEmpty(requirementMessage))
                {
                    requirementMessage = T("\u62a4\u7532\u4e0d\u8db3\uff0c\u65e0\u6cd5\u5207\u6362\u5f53\u524d\u96be\u5ea6", "Armor level insufficient for the selected difficulty");
                }
                ShowNotification(requirementMessage);
                return false;
            }
            currentDifficulty = difficulty;
            lockedDifficulty = difficulty;
            DateTime now = DateTime.UtcNow;
            lastManualDifficultySetUtc = now;
            autoDowngradeGuardUntilUtc = now + ManualDifficultyGracePeriod;
            ApplyAllSettings();
            SaveConfig();
            ScheduleDelayedComplianceCheck();
            pendingSimpleDifficulty = currentDifficulty;
            simpleSelectionDirty = false;
            string confirmationMessage = string.Concat(
                T("\u96be\u5ea6\u5df2\u8bbe\u7f6e\u4e3a: ", "Difficulty set to "),
                GetDifficultyDisplayName(currentDifficulty),
                T("\uff08\u5f53\u524d\u62a4\u7532: ", " (Armor: "),
                ArmorLevelToDisplay(armorLevel),
                ")");
            ShowNotification(confirmationMessage);
            ShowDifficultyChangeBubble(currentDifficulty);
            RefreshNightRampartState();
            return true;
        }
        private bool IsArmorRequirementMet(MapDifficulty difficulty, ArmorLevel level)
        {
            if (armorDetectionSystem != null && modConfig?.armorRestriction != null && modConfig.armorRestriction.enableArmorRestrictions)
            {
                return armorDetectionSystem.IsDifficultyAllowed(difficulty, level);
            }
            if (difficulty == MapDifficulty.Confidential && level < ArmorLevel.Level4) return false;
            if (difficulty == MapDifficulty.TopSecret && level < ArmorLevel.Level5) return false;
            if (difficulty == MapDifficulty.NightRampart && level < ArmorLevel.Level6) return false;
            return true;
        }
        private string GetArmorRequirementMessage(MapDifficulty difficulty, ArmorLevel current)
        {
            if (armorDetectionSystem != null && modConfig?.armorRestriction != null && modConfig.armorRestriction.enableArmorRestrictions)
            {
                return armorDetectionSystem.GetArmorRestrictionMessage(difficulty, current, useEnglish);
            }
            if (difficulty == MapDifficulty.Confidential)
            {
                return T(
                    "\u9700\u8981\u81f3\u5c11 4 \u7ea7\u62a4\u7532\u624d\u80fd\u8fdb\u5165\u5c01\u9501\u96be\u5ea6",
                    "Lockdown requires Level 4 armor");
            }
            if (difficulty == MapDifficulty.TopSecret)
            {
                return T(
                    "\u9700\u8981\u81f3\u5c11 5 \u7ea7\u62a4\u7532\u624d\u80fd\u8fdb\u5165\u5f3a\u5316\u5c01\u9501\u96be\u5ea6",
                    "Reinforced Lockdown requires Level 5 armor");
            }
            if (difficulty == MapDifficulty.NightRampart)
            {
                return T(
                    "\u9700\u8981\u81f3\u5c11 6 \u7ea7\u62a4\u7532\u624d\u80fd\u8fdb\u5165\u591c\u5e55\u94c1\u56f4\u96be\u5ea6",
                    "Night Rampart requires Level 6 armor");
            }
            return string.Empty;
        }
        private string ArmorLevelToDisplay(ArmorLevel level)
        {
            if (level == ArmorLevel.None) return T("\u65e0", "None");
            return "Lv" + (int)level;
        }
        private void ForceSetDifficulty(MapDifficulty difficulty, bool saveConfig)
        {
            if (currentDifficulty == difficulty && !saveConfig)
            {
                return;
            }
            currentDifficulty = difficulty;
            lockedDifficulty = difficulty;
            ApplyAllSettings();
            RefreshNightRampartState();
            if (saveConfig)
            {
                SaveConfig();
            }
        }
        private void EnsureDifficultyCompliance(ArmorLevel armorLevel, bool allowAutoDowngrade = true)
        {
            DateTime now = DateTime.UtcNow;
            Debug.Log($"[ZHENGYI] EnsureDifficultyCompliance allowAutoDowngrade={allowAutoDowngrade}, armor={armorLevel}, current={currentDifficulty}, guardUntil={autoDowngradeGuardUntilUtc:O}, lastManualSet={lastManualDifficultySetUtc:O}");
            bool shouldDowngrade = false;
            string message = null;
            if (armorDetectionSystem != null &&
                modConfig?.armorRestriction != null &&
                modConfig.armorRestriction.enableArmorRestrictions)
            {
                if (!armorDetectionSystem.IsDifficultyAllowed(currentDifficulty, armorLevel))
                {
                    shouldDowngrade = true;
                    message = armorDetectionSystem.GetArmorRestrictionMessage(currentDifficulty, armorLevel, useEnglish);
                }
            }
            else
            {
                DifficultyPreset preset = GetCurrentPreset();
                if (preset != null && currentDifficulty != MapDifficulty.Normal)
                {
                    int requiredLevel = Mathf.Max(0, preset.minArmorLevel);
                    if (requiredLevel > 0 && (int)armorLevel < requiredLevel)
                    {
                        shouldDowngrade = true;
                        message = T("???????????\u043b?????????", "Armor insufficient, switching to Normal difficulty");
                    }
                }
            }
            if (!shouldDowngrade)
            {
                Debug.Log("[ZHENGYI] Difficulty requirements satisfied; no downgrade needed.");
                return;
            }
            if (allowAutoDowngrade && now < autoDowngradeGuardUntilUtc)
            {
                Debug.Log("[ZHENGYI] Auto downgrade blocked because guard window is active.");
                allowAutoDowngrade = false;
            }
            if (allowAutoDowngrade)
            {
                Debug.Log("[ZHENGYI] Auto downgrading to Normal difficulty due to armor check failure.");
                ForceSetDifficulty(MapDifficulty.Normal, true);
            }
            else
            {
                Debug.Log("[ZHENGYI] Auto downgrade skipped; notifying player only.");
            }
            if (string.IsNullOrEmpty(message))
            {
                message = T("???????????\u043b?????????", "Armor insufficient, switching to Normal difficulty");
            }
            ShowNotification(message);
        }
        private void ScheduleDelayedComplianceCheck()
        {
            CancelDelayedComplianceCheck();
            if (!isActiveAndEnabled) return;
            delayedComplianceCoroutine = StartCoroutine(DelayedComplianceCheckCoroutine());
        }
        private void CancelDelayedComplianceCheck()
        {
            if (delayedComplianceCoroutine != null)
            {
                StopCoroutine(delayedComplianceCoroutine);
                delayedComplianceCoroutine = null;
            }
        }
        private IEnumerator DelayedComplianceCheckCoroutine()
        {
            yield return new WaitForSecondsRealtime(DelayedComplianceSeconds);
            delayedComplianceCoroutine = null;
            ArmorLevel armorLevel = GetPlayerArmorLevel(true);
            Debug.Log($"[ZHENGYI] Running delayed compliance check. GuardUntil={autoDowngradeGuardUntilUtc:O}");
            EnsureDifficultyCompliance(armorLevel);
        }
        private ArmorLevel GetPlayerArmorLevel()
        {
            return GetPlayerArmorLevel(false);
        }
        private ArmorLevel GetPlayerArmorLevel(bool forceRefresh)
        {
            if (armorDetectionSystem == null) return ArmorLevel.None;
            if (forceRefresh)
            {
                ForceArmorSlotReevaluation();
            }
            cachedArmorLevel = armorDetectionSystem.GetPlayerArmorLevel();
            return cachedArmorLevel;
        }
        private void ForceArmorSlotReevaluation()
        {
            if (!EnsureTrackedArmorSlots(true))
            {
                cachedArmorLevel = ArmorLevel.None;
                return;
            }
            foreach (ArmorSlotTrackingInfo info in trackedArmorSlots.Values)
            {
                info.LastContent = GetSlotContent(info.Slot);
                info.LastContentTypeId = ResolveItemTypeId(info.LastContent);
                ProcessArmorSlotChange(info.Piece, info.LastContent, true);
            }
        }
        private bool EnsureTrackedArmorSlots(bool forceRefresh = false)
        {
            Component equipment = GetPlayerEquipmentController(forceRefresh);
            if (equipment == null)
            {
                LogArmorWatcher("Player equipment controller not found; skipping armor tracking.");
                if (trackedArmorSlots.Count > 0)
                {
                    ResetArmorTrackingState();
                }
                return false;
            }
            Dictionary<object, ArmorSlotTrackingInfo> snapshot = new Dictionary<object, ArmorSlotTrackingInfo>(LocalReferenceEqualityComparer.Instance);
            PopulateArmorSlots(equipment, ArmorPiece.Body, ArmorSlotMemberNames, snapshot);
            PopulateArmorSlots(equipment, ArmorPiece.Helmet, HelmetSlotMemberNames, snapshot);
            bool layoutChanged = forceRefresh || snapshot.Count != trackedArmorSlots.Count;
            if (!layoutChanged)
            {
                foreach (object key in snapshot.Keys)
                {
                    if (!trackedArmorSlots.ContainsKey(key))
                    {
                        layoutChanged = true;
                        break;
                    }
                }
            }
            if (layoutChanged)
            {
                trackedArmorSlots.Clear();
                foreach (KeyValuePair<object, ArmorSlotTrackingInfo> entry in snapshot)
                {
                    trackedArmorSlots[entry.Key] = entry.Value;
                }
                armorDetectionSystem?.ResetPlayerArmorState();
                foreach (ArmorSlotTrackingInfo info in trackedArmorSlots.Values)
                {
                    info.LastContent = GetSlotContent(info.Slot);
                    info.LastContentTypeId = ResolveItemTypeId(info.LastContent);
                    ProcessArmorSlotChange(info.Piece, info.LastContent, true);
                }
                cachedArmorLevel = armorDetectionSystem?.GetPlayerArmorLevel() ?? ArmorLevel.None;
                if (trackedArmorSlots.Count > 0)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("Tracked slots: ");
                    bool first = true;
                    foreach (ArmorSlotTrackingInfo info in trackedArmorSlots.Values)
                    {
                        if (!first) sb.Append(", ");
                        sb.Append(info.SlotName ?? info.Slot?.GetType().Name ?? "Unknown");
                        sb.Append('=');
                        sb.Append(info.Piece);
                        first = false;
                    }
                    LogArmorWatcher(sb.ToString());
                }
            }
            return trackedArmorSlots.Count > 0;
        }
        private void PopulateArmorSlots(Component equipment, ArmorPiece piece, string[] memberNames, Dictionary<object, ArmorSlotTrackingInfo> target)
        {
            if (equipment == null || memberNames == null || target == null) return;
            for (int i = 0; i < memberNames.Length; i++)
            {
                object slot = GetMemberValue(equipment, memberNames[i]);
                if (slot == null) continue;
                if (target.ContainsKey(slot)) continue;
                target[slot] = new ArmorSlotTrackingInfo
                {
                    Piece = piece,
                    Slot = slot,
                    SlotName = memberNames[i]
                };
            }
        }
        private void ProcessArmorSlotChange(ArmorPiece piece, object content, bool immediateUpdate)
        {
            if (armorDetectionSystem == null) return;
            string slotLabel = piece.ToString();
            if (content == null)
            {
                armorDetectionSystem.ClearEquippedArmor(piece);
                LogArmorWatcher($"Slot {slotLabel} cleared.");
            }
            else
            {
                armorDetectionSystem.UpdateEquippedArmor(piece, content);
                LogArmorWatcher($"Slot {slotLabel} equipped item={FormatMemberValue(content)}");
            }
            if (immediateUpdate)
            {
                cachedArmorLevel = armorDetectionSystem.GetPlayerArmorLevel();
                LogArmorWatcher($"Immediate armor level refresh -> {cachedArmorLevel}");
            }
        }
        private object GetSlotContent(object slot)
        {
            if (slot == null) return null;
            return GetMemberValue(slot, "Content") ?? GetMemberValue(slot, "content");
        }
        private void HandleSlotContentMutation(object slot)
        {
            if (!isModEnabled || armorDetectionSystem == null || slot == null) return;
            if (!trackedArmorSlots.ContainsKey(slot))
            {
                if (!EnsureTrackedArmorSlots(true) || !trackedArmorSlots.ContainsKey(slot))
                {
                    LogArmorWatcher($"Mutation from untracked slot {slot.GetType().Name}; ignored.");
                    return;
                }
            }
            ArmorSlotTrackingInfo info = trackedArmorSlots[slot];
            object content = GetSlotContent(slot);
            int typeId = ResolveItemTypeId(content);
            if (ReferenceEquals(content, info.LastContent) && typeId == info.LastContentTypeId)
            {
                LogArmorWatcher($"Slot {info.SlotName ?? slot.GetType().Name} mutated but content unchanged.");
                return;
            }
            info.LastContent = content;
            info.LastContentTypeId = typeId;
            LogArmorWatcher($"Slot {info.SlotName ?? slot.GetType().Name} mutation detected. typeID={typeId}");
            ProcessArmorSlotChange(info.Piece, content, true);
        }
        private Component GetPlayerEquipmentController(bool forceRefresh = false)
        {
            if (!forceRefresh && cachedPlayerEquipmentController != null && !cachedPlayerEquipmentController.Equals(null))
            {
                return cachedPlayerEquipmentController;
            }
            CharacterMainControl player = GetPlayerCharacter();
            if (player == null)
            {
                cachedPlayerEquipmentController = null;
                return null;
            }
            Component bestMatch = null;
            if (CharacterEquipmentControllerType != null)
            {
                try
                {
                    bestMatch = player.GetComponent(CharacterEquipmentControllerType);
                }
                catch { }
                if (bestMatch == null)
                {
                    try
                    {
                        Component[] found = player.GetComponentsInChildren(CharacterEquipmentControllerType, true);
                        if (found != null && found.Length > 0)
                        {
                            bestMatch = found[0];
                        }
                    }
                    catch { }
                }
            }
            if (bestMatch == null)
            {
                Component[] components = null;
                try
                {
                    components = player.GetComponentsInChildren<Component>(true);
                }
                catch { }
                if (components != null && components.Length > 0)
                {
                    for (int i = 0; i < components.Length; i++)
                    {
                        Component component = components[i];
                        if (component == null) continue;
                        string name = component.GetType().Name ?? string.Empty;
                        if (name.IndexOf("Equipment", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Inventory", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            bestMatch = component;
                            if (string.Equals(name, "CharacterEquipmentController", StringComparison.OrdinalIgnoreCase))
                            {
                                break;
                            }
                        }
                    }
                }
            }
            cachedPlayerEquipmentController = bestMatch;
            if (cachedPlayerEquipmentController == null)
            {
                LogArmorWatcher("Player equipment controller still missing after scanning hierarchy.");
            }
            else
            {
                LogArmorWatcher($"Player equipment controller resolved: {cachedPlayerEquipmentController.GetType().FullName}");
            }
            return cachedPlayerEquipmentController;
        }
        private void ResetArmorTrackingState()
        {
            trackedArmorSlots.Clear();
            cachedPlayerEquipmentController = null;
            armorDetectionSystem?.ResetPlayerArmorState();
            cachedArmorLevel = ArmorLevel.None;
            LogArmorWatcher("Armor tracking state reset.");
        }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            currentSceneName = scene != null ? scene.name ?? string.Empty : string.Empty;
            isInBaseScene = IsBaseScene(currentSceneName);
            upgradedEnemies.Clear();
            queuedEnemyIds.Clear();
            ResetArmorTrackingState();
            nextArmorHeartbeatTime = 0f;
            UpdatePlayerEventSubscription();
            hasShownRaidMenuNotice = false;
            teleportMenuActivationGuardUntil = isInBaseScene ? Time.time + TeleportMenuActivationDelay : 0f;
            if (isInBaseScene)
            {
                isDifficultyLocked = false;
                showMenu = false;
                showSimpleMenu = false;
                autoDowngradeGuardUntilUtc = DateTime.UtcNow + ManualDifficultyGracePeriod;
                raidStartTime = 0f;
                if (currentDifficulty != MapDifficulty.Normal)
                {
                    ForceSetDifficulty(MapDifficulty.Normal, true);
                    ShowNotification(T("\u5df2\u56de\u5230\u57fa\u5730\uff0c\u81ea\u52a8\u6062\u590d\u666e\u901a\u96be\u5ea6", "Returned to base - difficulty reset to Normal"));
                }
                playerDiedInRaid = false;
                ArmorLevel armorLevel = GetPlayerArmorLevel(true);
                EnsureDifficultyCompliance(armorLevel, false);
                ShowNotification(T("\u8FD4\u56DE\u57FA\u5730\uFF0C\u96BE\u5EA6\u5DF2\u89E3\u9501", "Returned to base - difficulty unlocked"));
                CancelDelayedComplianceCheck();
            }
            else
            {
                isDifficultyLocked = true;
                lockedDifficulty = currentDifficulty;
                showMenu = false;
                showSimpleMenu = false;
                autoDowngradeGuardUntilUtc = DateTime.UtcNow + ManualDifficultyGracePeriod;
                playerDiedInRaid = false;
                raidStartTime = Time.time;
                ApplyAllSettings();
                ArmorLevel armorLevel = GetPlayerArmorLevel(true);
                EnsureDifficultyCompliance(armorLevel, false);
                ScheduleDelayedComplianceCheck();
                ShowNotification(T(
                    "\u8FDB\u5165\u6218\u6597\u5730\u56FE\uFF0C\u96BE\u5EA6\u9501\u5B9A: " + GetDifficultyDisplayName(currentDifficulty),
                    "Entered raid, difficulty locked: " + GetDifficultyDisplayName(currentDifficulty, true)));
            }
            UpdateTeleportWatcher();
            UpdateArmorScanHeartbeat();
            bool enableNight = ShouldUseNightRampartMode();
            nightRampartController?.OnSceneLoaded(scene, mode, enableNight);
            nightRampartController?.SetNightModeEnabled(enableNight);
        }
        private bool IsBaseScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            if (sceneName == "Base_SceneV2") return true;
            string lower = sceneName.ToLowerInvariant();
            if (lower.Contains("base")) return true;
            if (lower.Contains("home")) return true;
            if (lower.Contains("hideout")) return true;
            return false;
        }
        private bool ShouldUseNightRampartMode()
        {
            return isModEnabled && currentDifficulty == MapDifficulty.NightRampart && !isInBaseScene;
        }
        private void RefreshNightRampartState()
        {
            nightRampartController?.SetNightModeEnabled(ShouldUseNightRampartMode());
        }
        private void Update()
        {
            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(menuToggleKey))
            {
                ToggleMainMenu();
            }
            if (Input.GetKeyDown(KeyCode.F12))
            {
                CaptureNearestEnemyData();
                ShowNotification(T("\u5df2\u6355\u6349\u6700\u8fd1\u654c\u4eba\u6570\u636e", "Captured nearest enemy data"));
            }
            UpdateTeleportWatcher();
            UpdateArmorScanHeartbeat();
            nightRampartController?.Update();
        }
        private void ToggleMainMenu()
        {
            bool opening = !showMenu;
            showMenu = !showMenu;
            if (showMenu)
            {
                showSimpleMenu = false;
                GetPlayerArmorLevel(true);
                if (opening && isDifficultyLocked && !isInBaseScene && !hasShownRaidMenuNotice)
                {
                    ShowNotification(T("\u5730\u56fe\u5185\u4ec5\u53ef\u67e5\u770b HOME \u83dc\u5355\uff0c\u96be\u5ea6\u4ecd\u4fdd\u6301\u9501\u5b9a\u3002", "Home menu is view-only in raids; difficulty remains locked."));
                    hasShownRaidMenuNotice = true;
                }
            }
            else if (isInBaseScene)
            {
                hasShownRaidMenuNotice = false;
            }
        }
        private void UpdateTeleportWatcher()
        {
            if (!isInBaseScene)
            {
                if (showSimpleMenu)
                {
                    showSimpleMenu = false;
                }
                teleportMenuActivationGuardUntil = 0f;
                return;
            }
            if (Time.time < teleportMenuActivationGuardUntil)
            {
                if (showSimpleMenu)
                {
                    showSimpleMenu = false;
                }
                return;
            }
            if (Time.time < nextTeleportCheckTime) return;
            nextTeleportCheckTime = Time.time + TeleportCheckInterval;
            GameObject teleportUI = GameObject.Find("DestinationSelectionView");
            bool shouldShow = IsTeleportMenuVisible(teleportUI);
            if (shouldShow != showSimpleMenu)
            {
                showSimpleMenu = shouldShow;
                if (showSimpleMenu)
                {
                    showMenu = false;
                    GetPlayerArmorLevel(true);
                    OnSimpleMenuOpened();
                }
            }
        }
        private void OnSimpleMenuOpened()
        {
            pendingSimpleDifficulty = currentDifficulty;
            simpleSelectionDirty = false;
        }
        private void UpdateArmorScanHeartbeat()
        {
            if (armorDetectionSystem == null || !isModEnabled) return;
            if (Time.unscaledTime < nextArmorHeartbeatTime) return;
            nextArmorHeartbeatTime = Time.unscaledTime + ArmorScanInterval;
            if (!EnsureTrackedArmorSlots())
            {
                return;
            }
            bool stateChanged = false;
            foreach (ArmorSlotTrackingInfo info in trackedArmorSlots.Values)
            {
                object content = GetSlotContent(info.Slot);
                int typeId = ResolveItemTypeId(content);
                if (ReferenceEquals(content, info.LastContent) && typeId == info.LastContentTypeId)
                {
                    continue;
                }
                info.LastContent = content;
                info.LastContentTypeId = typeId;
                ProcessArmorSlotChange(info.Piece, content, false);
                stateChanged = true;
            }
            if (stateChanged)
            {
                cachedArmorLevel = armorDetectionSystem.GetPlayerArmorLevel();
            }
        }
        private bool IsTeleportMenuVisible(GameObject teleportUI)
        {
            if (teleportUI == null || !teleportUI.activeInHierarchy)
            {
                return false;
            }
            CanvasGroup group = teleportUI.GetComponent<CanvasGroup>();
            if (group != null)
            {
                if (group.alpha < 0.01f || !group.interactable || !group.blocksRaycasts)
                {
                    return false;
                }
            }
            return true;
        }
        private void OnGUI()
        {
            if (!guiStylesInitialized)
            {
                InitializeGuiStyles();
            }
            if (!guiStylesInitialized) return;
            DrawDifficultyOverlay();
            if (showSimpleMenu)
            {
                DrawSimpleMenu();
            }
            if (showMenu)
            {
                mainMenuWindowRect = GUI.Window(MainMenuWindowId, mainMenuWindowRect, DrawMainMenuWindow, GUIContent.none, themedWindowStyle);
            }
        }
        private void InitializeGuiStyles()
        {
            if (guiStylesInitialized) return;
            windowBackgroundTexture = CreateSolidTexture(8, 8, new Color(0.07f, 0.09f, 0.12f, 0.95f));
            cardBackgroundTexture = CreateSolidTexture(8, 8, new Color(0.12f, 0.16f, 0.22f, 0.9f));
            cardHighlightTexture = CreateSolidTexture(8, 8, new Color(0.20f, 0.32f, 0.45f, 0.95f));
            infoHighlightTexture = CreateSolidTexture(8, 8, new Color(0.30f, 0.48f, 0.74f, 0.92f));
            tabNormalTexture = CreateSolidTexture(4, 4, new Color(0.16f, 0.2f, 0.27f, 0.85f));
            tabSelectedTexture = CreateSolidTexture(4, 4, new Color(0.22f, 0.32f, 0.45f, 0.95f));
            buttonTexture = CreateSolidTexture(4, 4, new Color(0.23f, 0.36f, 0.48f, 0.95f));
            buttonHoverTexture = CreateSolidTexture(4, 4, new Color(0.28f, 0.45f, 0.60f, 0.95f));
            labelBackgroundTexture = CreateSolidTexture(2, 2, new Color(0f, 0f, 0f, 0.55f));
            themedWindowStyle = new GUIStyle(GUI.skin.box);
            themedWindowStyle.normal.background = windowBackgroundTexture;
            themedWindowStyle.padding = new RectOffset(20, 20, 20, 20);
            themedWindowStyle.border = new RectOffset(10, 10, 10, 10);
            headerLabelStyle = new GUIStyle(GUI.skin.label);
            headerLabelStyle.fontSize = 28;
            headerLabelStyle.fontStyle = FontStyle.Bold;
            headerLabelStyle.normal.textColor = Color.white;
            lockArmorLabelStyle = new GUIStyle(GUI.skin.label);
            lockArmorLabelStyle.fontSize = 36;
            lockArmorLabelStyle.fontStyle = FontStyle.Bold;
            lockArmorLabelStyle.normal.textColor = new Color(0.93f, 0.96f, 1f);
            lockArmorLabelStyle.alignment = TextAnchor.UpperLeft;
            cardHeaderStyle = new GUIStyle(GUI.skin.label);
            cardHeaderStyle.fontSize = 22;
            cardHeaderStyle.fontStyle = FontStyle.Bold;
            cardHeaderStyle.normal.textColor = Color.white;
            cardStyle = new GUIStyle(GUI.skin.box);
            cardStyle.normal.background = cardBackgroundTexture;
            cardStyle.padding = new RectOffset(16, 16, 16, 16);
            contentStyle = new GUIStyle(GUI.skin.label);
            contentStyle.fontSize = 18;
            contentStyle.normal.textColor = new Color(0.85f, 0.9f, 0.95f);
            contentStyle.wordWrap = true;
            statusEnabledStyle = new GUIStyle(GUI.skin.label);
            statusEnabledStyle.normal.textColor = new Color(0.62f, 0.87f, 0.52f);
            statusEnabledStyle.fontSize = 18;
            statusEnabledStyle.normal.background = labelBackgroundTexture;
            statusEnabledStyle.padding = new RectOffset(8, 8, 4, 4);
            statusEnabledStyle.wordWrap = true;
            statusEnabledStyle.clipping = TextClipping.Overflow;
            statusEnabledStyle.alignment = TextAnchor.UpperCenter;
            statusDisabledStyle = new GUIStyle(statusEnabledStyle);
            statusDisabledStyle.normal.textColor = new Color(0.95f, 0.55f, 0.45f);
            largeStatusStyle = new GUIStyle(GUI.skin.label);
            largeStatusStyle.fontSize = 20;
            largeStatusStyle.normal.textColor = Color.white;
            largeStatusStyle.alignment = TextAnchor.MiddleCenter;
            largeStatusStyle.normal.background = labelBackgroundTexture;
            largeStatusStyle.padding = new RectOffset(10, 10, 6, 6);
            smallButtonStyle = new GUIStyle(GUI.skin.button);
            smallButtonStyle.fontSize = 18;
            smallButtonStyle.normal.background = buttonTexture;
            smallButtonStyle.hover.background = buttonHoverTexture;
            smallButtonStyle.active.background = buttonHoverTexture;
            smallButtonStyle.normal.textColor = Color.white;
            smallButtonStyle.hover.textColor = Color.white;
            smallButtonStyle.active.textColor = Color.white;
            smallButtonStyle.padding = new RectOffset(12, 12, 6, 6);
            toggleStyle = new GUIStyle(GUI.skin.toggle);
            toggleStyle.fontSize = 18;
            toggleStyle.normal.textColor = Color.white;
            toggleStyle.onNormal.textColor = Color.white;
            tabButtonStyle = new GUIStyle(GUI.skin.button);
            tabButtonStyle.fontSize = 20;
            tabButtonStyle.normal.background = tabNormalTexture;
            tabButtonStyle.onNormal.background = tabSelectedTexture;
            tabButtonStyle.normal.textColor = Color.white;
            tabButtonStyle.onNormal.textColor = Color.white;
            tabButtonStyle.padding = new RectOffset(12, 12, 8, 8);
            simplePanelStyle = new GUIStyle(GUI.skin.box);
            simplePanelStyle.normal.background = windowBackgroundTexture;
            simplePanelStyle.padding = new RectOffset(24, 24, 24, 24);
            simplePanelStyle.border = new RectOffset(18, 18, 18, 18);
            simpleHeaderStyle = new GUIStyle(GUI.skin.label);
            simpleHeaderStyle.fontSize = 40;
            simpleHeaderStyle.fontStyle = FontStyle.Bold;
            simpleHeaderStyle.alignment = TextAnchor.MiddleCenter;
            simpleHeaderStyle.normal.textColor = Color.white;
            simpleButtonStyle = new GUIStyle(GUI.skin.button);
            simpleButtonStyle.fontSize = 34;
            simpleButtonStyle.normal.background = buttonTexture;
            simpleButtonStyle.hover.background = buttonHoverTexture;
            simpleButtonStyle.active.background = buttonHoverTexture;
            simpleButtonStyle.normal.textColor = Color.white;
            simpleButtonStyle.hover.textColor = Color.white;
            simpleButtonStyle.active.textColor = Color.white;
            simpleButtonStyle.padding = new RectOffset(14, 14, 12, 12);
            simpleButtonStyle.clipping = TextClipping.Overflow;
            selectedSimpleButtonStyle = new GUIStyle(simpleButtonStyle);
            selectedSimpleButtonStyle.normal.background = buttonHoverTexture;
            selectedSimpleButtonStyle.hover.background = buttonHoverTexture;
            selectedSimpleButtonStyle.active.background = buttonHoverTexture;
            lockActionButtonStyle = new GUIStyle(selectedSimpleButtonStyle);
            lockActionButtonStyle.fontSize = 52;
            lockActionButtonStyle.fontStyle = FontStyle.Bold;
            lockActionButtonStyle.alignment = TextAnchor.MiddleCenter;
            lockdownButtonStyle = new GUIStyle(simpleButtonStyle);
            Color lockdownColor = new Color(0.98f, 0.88f, 0.35f);
            lockdownButtonStyle.normal.textColor = lockdownColor;
            lockdownButtonStyle.hover.textColor = lockdownColor;
            lockdownButtonStyle.active.textColor = lockdownColor;
            topSecretButtonStyle = new GUIStyle(simpleButtonStyle);
            Color topSecretColor = new Color(0.95f, 0.4f, 0.4f);
            topSecretButtonStyle.normal.textColor = topSecretColor;
            topSecretButtonStyle.hover.textColor = topSecretColor;
            topSecretButtonStyle.active.textColor = topSecretColor;
            topSecretButtonStyle.fontStyle = FontStyle.Bold;
            nightRampartButtonStyle = new GUIStyle(simpleButtonStyle);
            Color nightRampartColor = new Color(0.36f, 0.46f, 0.92f);
            nightRampartButtonStyle.normal.textColor = nightRampartColor;
            nightRampartButtonStyle.hover.textColor = nightRampartColor;
            nightRampartButtonStyle.active.textColor = nightRampartColor;
            nightRampartButtonStyle.fontStyle = FontStyle.Bold;
            lockdownSelectedButtonStyle = new GUIStyle(selectedSimpleButtonStyle);
            lockdownSelectedButtonStyle.normal.textColor = lockdownColor;
            lockdownSelectedButtonStyle.hover.textColor = lockdownColor;
            lockdownSelectedButtonStyle.active.textColor = lockdownColor;
            topSecretSelectedButtonStyle = new GUIStyle(selectedSimpleButtonStyle);
            topSecretSelectedButtonStyle.normal.textColor = topSecretColor;
            topSecretSelectedButtonStyle.hover.textColor = topSecretColor;
            topSecretSelectedButtonStyle.active.textColor = topSecretColor;
            topSecretSelectedButtonStyle.fontStyle = FontStyle.Bold;
            nightRampartSelectedButtonStyle = new GUIStyle(selectedSimpleButtonStyle);
            nightRampartSelectedButtonStyle.normal.textColor = nightRampartColor;
            nightRampartSelectedButtonStyle.hover.textColor = nightRampartColor;
            nightRampartSelectedButtonStyle.active.textColor = nightRampartColor;
            nightRampartSelectedButtonStyle.fontStyle = FontStyle.Bold;
            simpleStatusStyle = new GUIStyle(GUI.skin.label);
            simpleStatusStyle.fontSize = 24;
            simpleStatusStyle.normal.textColor = new Color(0.86f, 0.9f, 0.95f);
            simpleStatusStyle.alignment = TextAnchor.MiddleCenter;
            simpleStatusStyle.padding = new RectOffset(6, 6, 4, 4);
            simpleStatusStyle.wordWrap = true;
            simpleStatusStyle.clipping = TextClipping.Clip;
            topSecretNoteStyle = new GUIStyle(simpleStatusStyle);
            topSecretNoteStyle.fontSize = 26;
            topSecretNoteStyle.fontStyle = FontStyle.Bold;
            topSecretNoteStyle.normal.textColor = new Color(0.98f, 0.44f, 0.35f);
            topSecretNoteStyle.alignment = TextAnchor.MiddleCenter;
            simpleSelectionLabelStyle = new GUIStyle(statusEnabledStyle);
            simpleSelectionLabelStyle.alignment = TextAnchor.MiddleCenter;
            simpleSelectionLabelStyle.fontSize = 20;
            simpleSelectionLabelStyle.margin = new RectOffset(0, 0, 6, 0);
            simpleSelectionLabelStyle.stretchWidth = true;
            simpleInfoStyle = new GUIStyle(GUI.skin.box);
            summaryLabelStyle = new GUIStyle(contentStyle);
            summaryLabelStyle.wordWrap = true;
            summaryLabelStyle.alignment = TextAnchor.UpperLeft;
            summaryLabelStyle.fontSize = Mathf.Max(12, contentStyle.fontSize - 1);
            simpleInfoStyle.fontSize = 28;
            simpleInfoStyle.normal.background = infoHighlightTexture;
            simpleInfoStyle.normal.textColor = Color.white;
            simpleInfoStyle.alignment = TextAnchor.MiddleCenter;
            simpleInfoStyle.padding = new RectOffset(24, 24, 18, 18);
            simpleInfoStyle.wordWrap = true;
            simpleCardWrapperStyle = new GUIStyle(GUI.skin.box);
            simpleCardWrapperStyle.normal.background = cardBackgroundTexture;
            simpleCardWrapperStyle.padding = new RectOffset(12, 12, 12, 12);
            simpleCardWrapperStyle.margin = new RectOffset(6, 6, 6, 6);
            simpleCardWrapperStyle.border = new RectOffset(12, 12, 12, 12);
            simpleCardWrapperSelectedStyle = new GUIStyle(simpleCardWrapperStyle);
            simpleCardWrapperSelectedStyle.normal.background = cardHighlightTexture;
            sliderValueStyle = new GUIStyle(GUI.skin.label);
            sliderValueStyle.fontSize = 20;
            sliderValueStyle.normal.textColor = Color.white;
            sliderValueStyle.normal.background = labelBackgroundTexture;
            sliderValueStyle.alignment = TextAnchor.MiddleRight;
            sliderValueStyle.padding = new RectOffset(8, 8, 4, 4);
            optionLabelStyle = new GUIStyle(contentStyle);
            optionLabelStyle.alignment = TextAnchor.MiddleLeft;
            overlayPanelStyle = new GUIStyle(GUI.skin.box);
            overlayPanelStyle.normal.background = labelBackgroundTexture;
            overlayPanelStyle.padding = new RectOffset(16, 20, 14, 14);
            overlayPanelStyle.border = new RectOffset(6, 6, 6, 6);
            overlayTextStyle = new GUIStyle(contentStyle);
            overlayTextStyle.fontSize = 26;
            overlayTextStyle.fontStyle = FontStyle.Bold;
            overlayTextStyle.alignment = TextAnchor.MiddleCenter;
            overlayTextStyle.wordWrap = false;
            overlayTimerLabelStyle = new GUIStyle(overlayTextStyle);
            overlayTimerLabelStyle.fontSize = 18;
            overlayTimerLabelStyle.fontStyle = FontStyle.Normal;
            overlayTimerLabelStyle.normal.textColor = Color.white;
            overlayTimerLabelStyle.alignment = TextAnchor.UpperCenter;
            overlayTimerValueStyle = new GUIStyle(overlayTextStyle);
            overlayTimerValueStyle.fontSize = 38;
            overlayTimerValueStyle.fontStyle = FontStyle.Bold;
            overlayTimerValueStyle.normal.textColor = Color.white;
            overlayTimerWarningStyle = new GUIStyle(overlayTimerValueStyle);
            overlayTimerWarningStyle.normal.textColor = new Color(0.95f, 0.3f, 0.3f);
            guiStylesInitialized = true;
        }
        private void DrawMainMenuWindow(int windowId)
        {
            float width = mainMenuWindowRect.width;
            float height = mainMenuWindowRect.height;
            GUILayout.BeginVertical();
            DrawMenuHeader();
            GUILayout.Space(12f);
            DrawTabBar();
            GUILayout.Space(10f);
            float scrollHeight = height - 200f;
            scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUILayout.Height(scrollHeight));
            if (selectedTab == 0)
            {
                DrawDifficultyTab();
            }
            else if (selectedTab == 1)
            {
                DrawLootTab();
            }
            else
            {
                DrawOptionsTab();
            }
            GUILayout.EndScrollView();
            GUILayout.Space(12f);
            DrawMenuFooter();
            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, width, 40f));
        }
        private void DrawMenuHeader()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("\u9e2d\u533a\u7a81\u56f4\u7efc\u5408\u8c03\u6574\u9762\u677f", "Duckov Comprehensive Control Panel"), headerLabelStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(useEnglish ? "\u4e2d\u6587" : "English", smallButtonStyle, GUILayout.Width(110f), GUILayout.Height(36f)))
            {
                useEnglish = !useEnglish;
                SaveConfig();
                ShowNotification(useEnglish ? "Language switched to English" : "\u5df2\u5207\u6362\u4e3a\u4e2d\u6587");
            }
            string toggleLabel = isModEnabled ? T("\u7981\u7528 MOD", "Disable MOD") : T("\u542f\u7528 MOD", "Enable MOD");
            if (GUILayout.Button(toggleLabel, smallButtonStyle, GUILayout.Width(120f), GUILayout.Height(36f)))
            {
                isModEnabled = !isModEnabled;
                ShowNotification(isModEnabled ? T("MOD \u5df2\u542f\u7528", "MOD enabled") : T("MOD \u5df2\u7981\u7528", "MOD disabled"));
                SaveConfig();
                RefreshNightRampartState();
            }
            GUILayout.EndHorizontal();
        }
        private void DrawTabBar()
        {
            string[] tabs = useEnglish
                ? new[] { "Difficulty", "Data Capture", "Options" }
                : new[] { "\u96be\u5ea6", "\u6570\u636e\u6293\u53d6", "\u9009\u9879" };

            GUILayout.BeginHorizontal();
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = selectedTab == i;
                bool pressed = GUILayout.Toggle(selected, tabs[i], tabButtonStyle, GUILayout.Height(36f));
                if (pressed && !selected)
                {
                    selectedTab = i;
                }
            }
            GUILayout.EndHorizontal();
        }
        private void DrawDifficultyTab()
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("\u5f53\u524d\u72b6\u6001", "Current Status"), cardHeaderStyle);
            GUILayout.Space(8f);
            string status = string.Concat(
                T("\u96be\u5ea6: ", "Difficulty: "),
                GetDifficultyDisplayName(currentDifficulty),
                "  |  ",
                T("\u62a4\u7532: ", "Armor: "),
                ArmorLevelToDisplay(GetPlayerArmorLevel()),
                "  |  ",
                T("\u573a\u666f: ", "Scene: "),
                string.IsNullOrEmpty(currentSceneName) ? T("\u672a\u77e5", "Unknown") : currentSceneName);
            GUILayout.Label(status, largeStatusStyle);
            GUILayout.Space(10f);
            if (isDifficultyLocked && !isInBaseScene)
            {
                GUILayout.Label(T("\u6218\u6597\u4e2d\u65e0\u6cd5\u4fee\u6539\u96be\u5ea6", "Difficulty locked during raid"), statusDisabledStyle);
            }
            else
            {
                GUILayout.Label(T("\u5728\u57fa\u5730\u5185\uff0c\u53ef\u81ea\u7531\u8c03\u6574", "In base - settings adjustable"), statusEnabledStyle);
            }
            GUILayout.Space(14f);
            DrawDifficultyCard(MapDifficulty.Normal, new Color(0.35f, 0.82f, 0.64f));
            GUILayout.Space(10f);
            DrawDifficultyCard(MapDifficulty.Confidential, new Color(0.94f, 0.76f, 0.32f));
            GUILayout.Space(10f);
            DrawDifficultyCard(MapDifficulty.TopSecret, new Color(0.92f, 0.45f, 0.45f));
            GUILayout.Space(10f);
            DrawDifficultyCard(MapDifficulty.NightRampart, new Color(0.36f, 0.46f, 0.92f));
            GUILayout.Space(14f);
            DrawDifficultyDetailTabs();
            GUILayout.Space(8f);
            DrawDifficultyInfoWindows();
            GUILayout.EndVertical();
        }
        private void DrawDifficultyCard(MapDifficulty difficulty, Color accent)
        {
            DifficultyPreset preset = GetPreset(difficulty);
            ArmorLevel armorLevel = GetPlayerArmorLevel();
            bool allowed = IsArmorRequirementMet(difficulty, armorLevel);
            bool isCurrent = difficulty == currentDifficulty;
            GUIStyle titleStyle = new GUIStyle(cardHeaderStyle);
            titleStyle.normal.textColor = accent;
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(GetDifficultyDisplayName(difficulty), titleStyle);
            float displayLoot = preset.lootMultiplier;
            float displayQuality = preset.qualityMultiplier;
            string lootLabel = T("\u7269\u8d44\u500d\u7387", "Loot Multiplier");
            string qualityLabel = T("\u8d28\u91cf", "Quality");
            const string bulletPrefix = "- ";
            GUILayout.Label(
                string.Concat(bulletPrefix, lootLabel, ": x", displayLoot.ToString("F1"),
                              "  |  ", qualityLabel, ": x", displayQuality.ToString("F1")),
                contentStyle);
            if (difficulty == MapDifficulty.Confidential)
            {
                GUILayout.Label(T("- \u9700\u8981 Lv4 \u53ca\u4ee5\u4e0a\u62a4\u7532", "- Requires Level 4 armor or above"), contentStyle);
            }
            else if (difficulty == MapDifficulty.TopSecret)
            {
                GUILayout.Label(T("- \u9700\u8981 Lv5 \u53ca\u4ee5\u4e0a\u62a4\u7532", "- Requires Level 5 armor or above"), contentStyle);
            }
            else if (difficulty == MapDifficulty.NightRampart)
            {
                GUILayout.Label(T("- \u9700\u8981 Lv6 \u53ca\u4ee5\u4e0a\u62a4\u7532", "- Requires Level 6 armor or above"), contentStyle);
            }
            else
            {
                GUILayout.Label(T("- \u65e0\u62a4\u7532\u9650\u5236\uff0c\u9002\u5408\u65e5\u5e38", "- No armor requirement, standard raid"), contentStyle);
            }
            GUILayout.Space(6f);
            bool canChange = !isDifficultyLocked || isInBaseScene;
            bool enabled = canChange && allowed && !isCurrent;
            GUI.enabled = enabled;
            if (GUILayout.Button(isCurrent ? T("> \u5f53\u524d\u96be\u5ea6 <", "> Current <") : T("\u9009\u62e9\u6b64\u96be\u5ea6", "Select"), smallButtonStyle, GUILayout.Height(34f)))
            {
                if (TrySetDifficulty(difficulty))
                {
                    showSimpleMenu = false;
                }
            }
            GUI.enabled = true;
            if (!allowed)
            {
                GUILayout.Label(GetArmorRequirementMessage(difficulty, armorLevel), statusDisabledStyle);
            }
            else if (isCurrent)
            {
                GUILayout.Label(T("\u5df2\u751f\u6548", "Active"), statusEnabledStyle);
            }
            GUILayout.EndVertical();
        }
        private void DrawDifficultyDetailTabs()
        {
            string[] tabs = useEnglish
                ? new[] { "Difficulty Rules", "Enemy Parameters", "Enemy Equipment" }
                : new[] { "\u96be\u5ea6\u89c4\u5219", "\u654c\u4eba\u53c2\u6570", "\u654c\u4eba\u88c5\u5907" };
            GUILayout.BeginHorizontal();
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = difficultyDetailPage == i;
                bool pressed = GUILayout.Toggle(selected, tabs[i], tabButtonStyle, GUILayout.Height(30f));
                if (pressed && !selected)
                {
                    difficultyDetailPage = i;
                }
            }
            GUILayout.EndHorizontal();
        }
        private void DrawDifficultyInfoWindows()
        {
            switch (difficultyDetailPage)
            {
                case 0:
                    DrawComparisonWindow(T("\u96be\u5ea6\u89c4\u5219", "Difficulty Rules"), BuildDifficultyRuleText);
                    break;
                case 1:
                    DrawComparisonWindow(T("\u654c\u4eba\u53c2\u6570", "Enemy Parameters"), BuildEnemyParameterText);
                    break;
                default:
                    DrawComparisonWindow(T("\u654c\u4eba\u88c5\u5907", "Enemy Equipment"), BuildEnemyEquipmentText);
                    break;
            }
        }
        private void DrawComparisonWindow(string title, Func<MapDifficulty, string> builder)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, cardHeaderStyle);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            DrawDifficultyInfoColumn(MapDifficulty.Normal, builder);
            GUILayout.Space(8f);
            DrawDifficultyInfoColumn(MapDifficulty.Confidential, builder);
            GUILayout.Space(8f);
            DrawDifficultyInfoColumn(MapDifficulty.TopSecret, builder);
            GUILayout.Space(8f);
            DrawDifficultyInfoColumn(MapDifficulty.NightRampart, builder);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }
        private void DrawDifficultyInfoColumn(MapDifficulty difficulty, Func<MapDifficulty, string> builder)
        {
            GUILayout.BeginVertical(simpleInfoStyle, GUILayout.ExpandWidth(true));
            GUILayout.Label(GetDifficultyDisplayName(difficulty), GetDifficultyStatusStyle(difficulty));
            GUILayout.Label(builder(difficulty), summaryLabelStyle, GUILayout.ExpandHeight(true));
            GUILayout.EndVertical();
        }
        private string BuildEnemyParameterText(MapDifficulty difficulty)
        {
            DifficultyPreset preset = GetPreset(difficulty);
            EnemyStatScaling scaling = GetEnemyStatScaling(difficulty);
            StringBuilder sb = new StringBuilder(256);
            sb.AppendLine(string.Format(
                T("\u6700\u5927\u751f\u547d\u503c\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Max Health: {0} (percent)"),
                FormatPercentValue(scaling.healthMultiplier)));
            sb.AppendLine(string.Format(
                T("\u79fb\u52a8\u901f\u5ea6\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Move Speed: {0} (percent)"),
                FormatPercentValue(scaling.moveMultiplier)));
            sb.AppendLine(string.Format(
                T("\u7d22\u6545\u8ddd\u79bb\uff1a{0}\uff08\u7c73\uff09", "Detection Range: {0} (m)"),
                preset.detectionRange.ToString("0")));
            sb.AppendLine(string.Format(
                T("\u6218\u6597\u8ddd\u79bb\uff1a{0}\uff08\u7c73\uff09", "Combat Distance: {0} (m)"),
                preset.combatRange.ToString("0")));
            sb.AppendLine(string.Format(
                T("\u6575\u4eba\u89c6\u89d2\u5927\u5c0f\uff1a{0}\uff08\u5ea6\uff09", "Enemy FOV: {0} (deg)"),
                preset.detectionAngle.ToString("0")));
            sb.AppendLine(string.Format(
                T("\u67aa\u68b3\u4f24\u5bb3\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Gun Damage: {0} (percent)"),
                FormatPercentValue(scaling.gunDamageMultiplier)));
            sb.AppendLine(string.Format(
                T("\u67aa\u68b3\u6563\u5ea6\uff1a{0}\uff08\u767e\u5206\u6bd4\uff0c\u503c\u8d8a\u5c0f\u8d8a\u7a33\uff09", "Gun Scatter: {0} (percent, lower=better)"),
                FormatPercentValue(scaling.gunScatterMultiplier)));
            sb.AppendLine(string.Format(
                T("\u8fd1\u6218\u4f24\u5bb3\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Melee Damage: {0} (percent)"),
                FormatPercentValue(scaling.meleeDamageMultiplier)));
            sb.AppendLine(string.Format(
                T("\u5b50\u5f39\u901f\u5ea6\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Bullet Speed: {0} (percent)"),
                FormatPercentValue(scaling.bulletSpeedMultiplier)));
            sb.AppendLine(string.Format(
                T("\u542c\u529b\u8303\u56f4\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Hearing Range: {0} (percent)"),
                FormatPercentValue(scaling.hearingMultiplier)));
            sb.AppendLine(string.Format(
                T("\u5143\u7d20\u6297\u6027\u603b\u89c8\uff1a", "Element Resist:")));
            for (int i = 0; i < ElementFactorStatNames.Length; i++)
            {
                float factor = GetElementFactorMultiplier(scaling, i);
                string label = useEnglish ? ElementFactorLabelsEn[i] : ElementFactorLabelsZh[i];
                sb.AppendLine(string.Format("  - {0}: {1}", label, FormatPercentValue(factor)));
            }
            sb.AppendLine(string.Format(
                T("\u53cd\u5e94\u901f\u5ea6\uff1a{0}", "Reaction Speed: {0}"),
                FormatPercentValue(GetReactionFactor(difficulty))));
            sb.AppendLine(string.Format(
                T("\u5c04\u51fb\u95f4\u9694\uff1a{0}", "Attack Interval: {0}"),
                FormatPercentValue(GetAttackIntervalFactor(difficulty))));
            sb.AppendLine(string.Format(
                T("\u653b\u51fb\u65f6\u957f\uff1a{0}", "Attack Duration: {0}"),
                FormatPercentValue(GetAttackDurationFactor(difficulty))));
            sb.Append(string.Format(
                T("\u5237\u602a\u500d\u7387\uff1a{0}\uff08\u767e\u5206\u6bd4\uff09", "Spawn Multiplier: {0} (percent)"),
                FormatPercentValue(GetEnemySpawnMultiplierForDifficulty(difficulty))));
            return sb.ToString();
        }
        private string BuildEnemyEquipmentText(MapDifficulty difficulty)
        {
            StringBuilder sb = new StringBuilder(256);
            if (!EnemyUpgradeRules.TryGetValue(difficulty, out EnemyUpgradeRule rule))
            {
                sb.AppendLine(T("\u6700\u4f4eLv0\u5934\u76d4\uff08\u9ed8\u8ba4\u914d\u7f6e\uff09", "Min Lv0 Helmet (default)"));
                sb.AppendLine(T("\u6700\u4f4eLv0\u62a4\u7532\uff08\u9ed8\u8ba4\u914d\u7f6e\uff09", "Min Lv0 Armor (default)"));
                sb.AppendLine(T("\u6700\u4f4eT1\u5f39\u836f\uff08\u9ed8\u8ba4\u914d\u7f6e\uff09", "Min T1 Ammo (default)"));
                sb.Append(T("\u6ce8\u660e\uff1a\u4f7f\u7528\u6e38\u620f\u9ed8\u8ba4\u6b66\u5668\u914d\u7f6e", "Note: Uses default weapon loadout"));
                return sb.ToString();
            }
            sb.AppendLine(string.Format(
                T("\u6700\u4f4e{0}\u7ea7\u5934\u76d4\uff08{1}\uff09", "Min Lv{0} Helmet ({1})"),
                FormatLevelLabel(rule.MinHelmetLevel),
                GetHelmetDistributionText(difficulty)));
            sb.AppendLine(string.Format(
                T("\u6700\u4f4e{0}\u7ea7\u62a4\u7532\uff08{1}\uff09", "Min Lv{0} Armor ({1})"),
                FormatLevelLabel(rule.MinArmorLevel),
                GetArmorDistributionText(difficulty)));
            sb.AppendLine(string.Format(
                T("\u6700\u4f4eT{0}\u7ea7\u5f39\u836f\uff08{1}\uff09", "Min T{0} Ammo ({1})"),
                Mathf.Max(1, rule.MinAmmoTier),
                GetAmmoDistributionText(difficulty)));
            sb.AppendLine(T("\u6ce8\u660e\uff1a\u624b\u67aa\u66ff\u6362\u4e3a\u51b2\u950b\u67aa", "Note: Pistols are replaced with SMGs"));
            sb.Append(T("\u4e0d\u5bf9\u6ee1\u8db3\u8981\u6c42\u7684\u81ea\u7136\u6389\u843d\u9805\u8fdb\u884c\u5e72\u6d89", "Natural spawns that meet the minimum rules are left untouched"));
            return sb.ToString();
        }
        private string BuildDifficultyRuleText(MapDifficulty difficulty)
        {
            DifficultyPreset preset = GetPreset(difficulty);
            StringBuilder sb = new StringBuilder(160);
            sb.AppendLine(string.Format(
                T("\u73a9\u5bb6\u62a4\u7532\u9700\u6c42: Lv{0}-Lv{1}\uff08\u7ea7\u522b\uff09", "Armor Requirement: Lv{0}-Lv{1}"),
                GetDisplayMinArmorRequirement(difficulty), GetDisplayMaxArmorRequirement(difficulty)));
            sb.AppendLine(string.Format(
                T("\u5237\u602a\u500d\u7387: {0}", "Spawn Multiplier: {0}"),
                FormatPercentValue(GetEnemySpawnMultiplierForDifficulty(difficulty))));
            sb.AppendLine(string.Format(
                T("\u7269\u54c1\u500d\u7387: {0}", "Loot Multiplier: {0}"),
                FormatPercentValue(preset.lootMultiplier)));
            sb.Append(string.Format(
                T("\u7269\u54c1\u54c1\u8d28: {0}", "Loot Quality: {0}"),
                FormatPercentValue(preset.qualityMultiplier)));
            return sb.ToString();
        }
        private int GetDisplayMinArmorRequirement(MapDifficulty difficulty)
        {
            ArmorRestrictionConfig config = modConfig?.armorRestriction ?? new ArmorRestrictionConfig();
            switch (difficulty)
            {
                case MapDifficulty.Confidential: return config.confidentialMinArmor;
                case MapDifficulty.TopSecret: return config.topSecretMinArmor;
                case MapDifficulty.NightRampart: return Math.Max(config.topSecretMinArmor, (int)ArmorLevel.Level6);
                default: return config.normalMinArmor;
            }
        }
        private int GetDisplayMaxArmorRequirement(MapDifficulty difficulty)
        {
            ArmorRestrictionConfig config = modConfig?.armorRestriction ?? new ArmorRestrictionConfig();
            switch (difficulty)
            {
                case MapDifficulty.Confidential: return config.confidentialMaxArmor;
                case MapDifficulty.TopSecret: return config.topSecretMaxArmor;
                case MapDifficulty.NightRampart: return config.topSecretMaxArmor;
                default: return config.normalMaxArmor;
            }
        }
        private string GetHelmetDistributionText(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.Confidential)
            {
                return T("70%\u4e09\u7ea7\u5934\u76d4 30%\u56db\u7ea7\u5934\u76d4", "70% Lv3 / 30% Lv4");
            }
            if (difficulty == MapDifficulty.TopSecret)
            {
                return T("90%\u56db\u7ea7\u5934\u76d4 10%\u4e94\u7ea7\u5934\u76d4", "90% Lv4 / 10% Lv5");
            }
            if (difficulty == MapDifficulty.NightRampart)
            {
                return T("70%\u56db\u7ea7\u5934\u76d4 30%\u4e94\u7ea7\u5934\u76d4", "70% Lv4 / 30% Lv5");
            }
            return T("\u9ed8\u8ba4\u5934\u76d4", "Default helmets");
        }
        private string GetArmorDistributionText(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.Confidential)
            {
                return T("70%\u4e09\u7ea7\u62a4\u7532 30%\u56db\u7ea7\u62a4\u7532", "70% Lv3 / 30% Lv4");
            }
            if (difficulty == MapDifficulty.TopSecret)
            {
                return T("90%\u56db\u7ea7\u62a4\u7532 10%\u4e94\u7ea7\u62a4\u7532", "90% Lv4 / 10% Lv5");
            }
            if (difficulty == MapDifficulty.NightRampart)
            {
                return T("70%\u56db\u7ea7\u62a4\u7532 30%\u4e94\u7ea7\u62a4\u7532", "70% Lv4 / 30% Lv5");
            }
            return T("\u9ed8\u8ba4\u62a4\u7532", "Default armor");
        }
        private string GetAmmoDistributionText(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.Confidential)
            {
                return T("70% T3 30% T4", "70% T3 / 30% T4");
            }
            if (difficulty == MapDifficulty.TopSecret)
            {
                return T("50% T4 50% T5", "50% T4 / 50% T5");
            }
            if (difficulty == MapDifficulty.NightRampart)
            {
                return T("50% T5 50% T6", "50% T5 / 50% T6");
            }
            return T("\u9ed8\u8ba4\u5f39\u836f", "Default ammo");
        }
        private void DrawLootTab()
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("\u6355\u6349\u6700\u8fd1\u654c\u4eba\u6570\u636e", "Capture Nearest Enemy Data"), cardHeaderStyle);
            GUILayout.Space(8f);
            if (GUILayout.Button(T("\u83b7\u53d6\u6570\u636e", "Fetch Data"), smallButtonStyle, GUILayout.Height(36f)))
            {
                CaptureNearestEnemyData();
            }
            GUILayout.Space(8f);
            if (!string.IsNullOrEmpty(latestEnemyDump))
            {
                enemyDumpScroll = GUILayout.BeginScrollView(enemyDumpScroll, GUILayout.ExpandHeight(true));
                GUILayout.TextArea(latestEnemyDump, GUILayout.ExpandHeight(true));
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.Label(T("\u6682\u65e0\u654c\u4eba\u6570\u636e\uff0c\u8bf7\u5728\u96be\u5ea6\u4e2d\u5f00\u59cb\u6218\u6597\u5e76\u70b9\u51fb\u201c\u83b7\u53d6\u6570\u636e\u201d", "No enemy data yet. Enter a raid and click 'Fetch Data'."), contentStyle);
            }
            GUILayout.EndVertical();
        }
        private void DrawOptionsTab()
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("\u5176\u5b83\u9009\u9879", "Additional Options"), cardHeaderStyle);
            GUILayout.Space(8f);
            GUILayout.Label(T("\u9762\u677f\u76f8\u5173", "UI"), optionLabelStyle);
            GUILayout.Space(4f);
            bool showSimple = GUILayout.Toggle(showSimpleMenu, T("  \u5f3a\u5236\u663e\u793a\u4f20\u9001\u96be\u5ea6\u9762\u677f", "  Force show teleport difficulty panel"), toggleStyle);
            if (showSimple != showSimpleMenu)
            {
                showSimpleMenu = showSimple;
                if (showSimpleMenu)
                {
                    showMenu = false;
                    OnSimpleMenuOpened();
                }
            }
            GUILayout.Space(6f);
            GUILayout.Label(T("\u64cd\u4f5c", "Actions"), optionLabelStyle);
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("\u5e94\u7528\u5f53\u524d\u8bbe\u7f6e", "Apply Settings"), smallButtonStyle, GUILayout.Height(34f)))
            {
                ApplyAllSettings();
                ShowNotification(T("\u8bbe\u7f6e\u5df2\u91cd\u65b0\u5e94\u7528", "Settings applied"));
            }
            if (GUILayout.Button(T("\u4fdd\u5b58\u914d\u7f6e", "Save Config"), smallButtonStyle, GUILayout.Height(34f)))
            {
                SaveConfig();
                ShowNotification(T("\u914d\u7f6e\u5df2\u4fdd\u5b58", "Config saved"));
            }
            if (GUILayout.Button(T("\u5173\u95ed\u83dc\u5355", "Close Menu"), smallButtonStyle, GUILayout.Height(34f)))
            {
                showMenu = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);
            if (GUILayout.Button(T("\u6062\u590d\u9ed8\u8ba4\u6570\u503c", "Restore defaults"), smallButtonStyle, GUILayout.Height(34f)))
            {
                ResetToDefaults();
                ShowNotification(T("\u5df2\u6062\u590d\u9ed8\u8ba4\u914d\u7f6e", "Defaults restored"));
            }
            GUILayout.EndVertical();
        }
        private void DrawMenuFooter()
        {
            GUILayout.BeginVertical();
            GUILayout.Label(T("\u63d0\u793a: \u53ea\u80fd\u5728\u57fa\u5730\u5185\u8c03\u8282\u96be\u5ea6, \u6218\u6597\u4e2d\u4f1a\u81ea\u52a8\u9501\u5b9a", "Tip: Difficulty can only be changed in base; raids lock the selection."), contentStyle);
            GUILayout.EndVertical();
        }
        private void DrawSimpleMenu()
        {
            Rect area = new Rect(
                (Screen.width - SimpleMenuWidth) * 0.5f,
                SimpleMenuTopOffset,
                SimpleMenuWidth,
                SimpleMenuHeight);
            GUI.Box(area, GUIContent.none, simplePanelStyle);
            Rect contentRect = new Rect(area.x + 24f, area.y + 24f, area.width - 48f, area.height - 48f);
            GUILayout.BeginArea(contentRect);
            GUILayout.Label(T("\u7a81\u56f4\u96be\u5ea6.Zy", "Select Raid Difficulty"), simpleHeaderStyle);
            GUILayout.Space(18f);
            ArmorLevel currentArmor = GetPlayerArmorLevel();
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(SimpleMenuColumnWidth * 4f + SimpleMenuColumnSpacing * 3f));
            GUILayout.BeginHorizontal();
            DrawSimpleDifficultyColumn(
                MapDifficulty.Normal,
                T("/\u666e\u901a/", "/Normal/"),
                T("\u65e0\u62a4\u7532\u8981\u6c42\n\u98ce\u548c\u65e5\u4e3d\n\u6b63\u5e38\u7684\u7269\u8d44\n\u5c11\u91cf\u5a01\u80c1\n\u654c\u4eba\u88c5\u5907\u4e00\u822c",
                  "No armor requirement\nFair weather\nRegular supplies\nMinor threats\nOrdinary gear"),
                currentArmor);
            GUILayout.Space(SimpleMenuColumnSpacing);
            DrawSimpleDifficultyColumn(
                MapDifficulty.Confidential,
                T("//\u5c01\u9501//", "//Lockdown//"),
                T("\u56db\u7ea7\u62a4\u7532\u95e8\u69db\n\u98ce\u9669\u4e0e\u6536\u76ca\n\u7269\u8d44\u9887\u4e30\n\u6697\u85cf\u6740\u673a\n\u654c\u4eba\u88c5\u5907\u7cbe\u826f",
                  "Level 4 armor gate\nRisk & reward\nGenerous loot\nHidden dangers\nWell-equipped foes"),
                currentArmor);
            GUILayout.Space(SimpleMenuColumnSpacing);
            DrawSimpleDifficultyColumn(
                MapDifficulty.TopSecret,
                T("////\u5f3a\u5316\u5c01\u9501////", "////Reinforced Lockdown////"),
                T("\u4e94\u7ea7\u62a4\u7532\u95e8\u69db\n\u6b7b\u5730\u5bfb\u91d1\n\u7269\u8d44\u4f18\u8d28\n\u547d\u60ac\u4e00\u7ebf\n\u6574\u5907\u9f50\u5168",
                  "Level 5 armor gate\nRisk for riches\nPremium loot\nLife on the edge\nFully geared foes"),
                currentArmor);
            GUILayout.Space(SimpleMenuColumnSpacing);
            DrawSimpleDifficultyColumn(
                MapDifficulty.NightRampart,
                T("/////\u591c\u5e55\u94c1\u56f4/////", "/////Night Rampart/////"),
                T("\u516d\u7ea7\u62a4\u7532\u95e8\u69db\n\u5982\u58a8\u5929\u7a79\n\u5806\u91d1\u79ef\u7389\n\u4e5d\u6b7b\u4e00\u751f\n\u7cbe\u5de5\u7ec6\u4f5c",
                  "Level 6 armor gate\nInky heavens\nPiles of riches\nNine deaths, one life\nMastercrafted gear"),
                currentArmor);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(SimpleMenuColumnSpacing);
            GUILayout.BeginVertical(GUILayout.Width(SimpleMenuColumnWidth));
            DrawSimpleLockCard(currentArmor);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
        private void DrawSimpleDifficultyColumn(MapDifficulty difficulty, string title, string description, ArmorLevel currentArmor)
        {
            bool isSelected = pendingSimpleDifficulty == difficulty;
            GUIStyle wrapper = isSelected ? simpleCardWrapperSelectedStyle : simpleCardWrapperStyle;
            GUILayout.BeginVertical(wrapper, GUILayout.Width(SimpleMenuColumnWidth));
            bool allowed = IsArmorRequirementMet(difficulty, currentArmor);
            bool canChange = !isDifficultyLocked || isInBaseScene;
            GUI.enabled = allowed && canChange;
            GUIStyle buttonStyle = isSelected ? selectedSimpleButtonStyle : simpleButtonStyle;
            if (difficulty == MapDifficulty.Confidential)
            {
                buttonStyle = isSelected ? (lockdownSelectedButtonStyle ?? selectedSimpleButtonStyle) : lockdownButtonStyle;
            }
            else if (difficulty == MapDifficulty.TopSecret)
            {
                buttonStyle = isSelected ? (topSecretSelectedButtonStyle ?? selectedSimpleButtonStyle) : topSecretButtonStyle;
            }
            else if (difficulty == MapDifficulty.NightRampart)
            {
                buttonStyle = isSelected ? (nightRampartSelectedButtonStyle ?? selectedSimpleButtonStyle) : nightRampartButtonStyle;
            }
            if (GUILayout.Button(title, buttonStyle, GUILayout.Height(84f)))
            {
                pendingSimpleDifficulty = difficulty;
                simpleSelectionDirty = pendingSimpleDifficulty != currentDifficulty;
            }
            GUI.enabled = true;
            GUILayout.Space(6f);
            GUIStyle statusStyle = GetDifficultyStatusStyle(difficulty);
            GUILayout.Label(description, statusStyle, GUILayout.ExpandHeight(true));
            if (difficulty == MapDifficulty.TopSecret || difficulty == MapDifficulty.NightRampart)
            {
                GUILayout.Space(4f);
            }
            if (isSelected)
            {
                GUILayout.Label(T("\u5df2\u9009\u62e9", "Selected"), simpleSelectionLabelStyle, GUILayout.ExpandWidth(true), GUILayout.Height(28f));
            }
            GUILayout.EndVertical();
        }
        private void DrawSimpleLockCard(ArmorLevel currentArmor)
        {
            GUILayout.BeginVertical(simpleCardWrapperStyle, GUILayout.Width(SimpleMenuColumnWidth));
            GUILayout.Label(T("\u9501\u5b9a\u96be\u5ea6", "Lock Difficulty"), headerLabelStyle);
            GUILayout.Space(6f);
            GUILayout.Label(string.Format(T("\u5f53\u524d\u62a4\u7532: {0}", "Current Armor: {0}"), ArmorLevelToDisplay(currentArmor)), lockArmorLabelStyle, GUILayout.ExpandWidth(true));
            bool allowedSelection = IsArmorRequirementMet(pendingSimpleDifficulty, currentArmor);
            bool canConfirm = allowedSelection && (pendingSimpleDifficulty != currentDifficulty || simpleSelectionDirty) && (!isDifficultyLocked || isInBaseScene);
            if (!allowedSelection)
            {
                GUILayout.Label(GetArmorRequirementMessage(pendingSimpleDifficulty, currentArmor), statusDisabledStyle);
            }
            else if (isDifficultyLocked && !isInBaseScene)
            {
                GUILayout.Label(T("\u6218\u6597\u4e2d\u65e0\u6cd5\u91cd\u65b0\u9501\u5b9a", "Cannot change difficulty during raid"), statusDisabledStyle);
            }
            GUILayout.FlexibleSpace();
            GUI.enabled = canConfirm;
            if (GUILayout.Button(T("\u9501\u5b9a", "LOCK"), lockActionButtonStyle, GUILayout.Height(140f), GUILayout.ExpandWidth(true)))
            {
                if (TrySetDifficulty(pendingSimpleDifficulty))
                {
                    ShowNotification(T("\u96be\u5ea6\u5df2\u9501\u5b9a", "Difficulty locked"));
                }
            }
            GUI.enabled = true;
            GUILayout.EndVertical();
        }
        private GUIStyle GetDifficultyStatusStyle(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.Confidential)
            {
                return lockdownStatusStyle ?? (lockdownStatusStyle = CloneStatusStyle(new Color(0.98f, 0.88f, 0.35f)));
            }
            if (difficulty == MapDifficulty.TopSecret)
            {
                return topSecretStatusStyle ?? (topSecretStatusStyle = CloneStatusStyle(new Color(0.95f, 0.4f, 0.4f)));
            }
            if (difficulty == MapDifficulty.NightRampart)
            {
                return nightRampartStatusStyle ?? (nightRampartStatusStyle = CloneStatusStyle(new Color(0.36f, 0.46f, 0.92f)));
            }
            return simpleStatusStyle;
        }
        private GUIStyle CloneStatusStyle(Color color)
        {
            GUIStyle clone = new GUIStyle(simpleStatusStyle);
            clone.normal.textColor = color;
            clone.hover.textColor = color;
            clone.active.textColor = color;
            clone.normal.background = null;
            clone.hover.background = null;
            clone.active.background = null;
            clone.alignment = TextAnchor.MiddleCenter;
            clone.wordWrap = true;
            clone.clipping = TextClipping.Clip;
            return clone;
        }
        private void DrawSliderWithValue(string label, ref float value, float min, float max, string unit)
        {
            GUILayout.Label(label, contentStyle);
            GUILayout.BeginHorizontal();
            float newValue = GUILayout.HorizontalSlider(value, min, max, GUILayout.Height(26f));
            GUILayout.Space(12f);
            GUILayout.Label(newValue.ToString("F2") + unit, sliderValueStyle, GUILayout.Width(100f));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(newValue - value) > 0.0001f)
            {
                value = newValue;
                SaveConfig();
            }
        }
        private void ApplyAllSettings()
        {
            if (!isModEnabled) return;
            DifficultyPreset preset = GetCurrentPreset();
            ApplyLootSettings(preset);
            ApplyGlobalRuleSettings();
        }
        private float GetEnemySpawnMultiplierValue()
        {
            if (!isModEnabled || isInBaseScene)
            {
                return 1f;
            }
            if (currentDifficulty == MapDifficulty.Confidential)
            {
                return ConfidentialEnemySpawnMultiplier;
            }
            if (currentDifficulty == MapDifficulty.TopSecret)
            {
                return TopSecretEnemySpawnMultiplier;
            }
            if (currentDifficulty == MapDifficulty.NightRampart)
            {
                return NightRampartEnemySpawnMultiplier;
            }
            return 1f;
        }
        private float GetEnemySpawnMultiplierForDifficulty(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.Confidential)
            {
                return ConfidentialEnemySpawnMultiplier;
            }
            if (difficulty == MapDifficulty.TopSecret)
            {
                return TopSecretEnemySpawnMultiplier;
            }
            if (difficulty == MapDifficulty.NightRampart)
            {
                return NightRampartEnemySpawnMultiplier;
            }
            return 1f;
        }
        private void ApplyGlobalRuleSettings()
        {
            Ruleset rule = LevelManager.Rule;
            if (rule == null) return;
            MapDifficulty diff = currentDifficulty;
            float reaction = GetReactionFactor(diff);
            float interval = GetAttackIntervalFactor(diff);
            float duration = GetAttackDurationFactor(diff);
            try
            {
                RuleReactionFactorField?.SetValue(rule, reaction);
                RuleAttackIntervalField?.SetValue(rule, interval);
                RuleAttackDurationField?.SetValue(rule, duration);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI][Ruleset] Failed to apply rule settings: " + ex.Message);
            }
        }
        private float GetReactionFactor(MapDifficulty difficulty)
        {
            if (ReactionTimeMultipliers.TryGetValue(difficulty, out float value))
            {
                return value;
            }
            return 1f;
        }
        private float GetAttackIntervalFactor(MapDifficulty difficulty)
        {
            if (AttackIntervalMultipliers.TryGetValue(difficulty, out float value))
            {
                return value;
            }
            return 1f;
        }
        private float GetAttackDurationFactor(MapDifficulty difficulty)
        {
            if (AttackDurationMultipliers.TryGetValue(difficulty, out float value))
            {
                return value;
            }
            return 1f;
        }
        private void ApplyLootSettings(DifficultyPreset preset)
        {
            LevelConfig config = LevelConfig.Instance;
            if (config == null) return;
            EnsureLootFields();
            if (lootCountField == null || lootQualityField == null) return;
            float dropMultiplier = Mathf.Max(0.01f, preset.lootMultiplier);
            float qualityMultiplier = Mathf.Max(0.01f, preset.qualityMultiplier);
            try
            {
                lootCountField.SetValue(config, dropMultiplier);
                lootQualityField.SetValue(config, qualityMultiplier);
                if (EnableStatDebugLogs)
                {
                    Debug.Log(string.Format("[ZHENGYI][Loot] apply dropMultiplier={0:F2} qualityMultiplier={1:F2}", dropMultiplier, qualityMultiplier));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] \u5e94\u7528\u7269\u8d44\u8bbe\u7f6e\u5931\u8d25: " + ex.Message);
            }
        }
        private void EnsureLootFields()
        {
            if (lootCountField != null && lootQualityField != null) return;
            Type type = typeof(LevelConfig);
            lootCountField = lootCountField ?? type.GetField("lootboxItemCountMultiplier", BindingFlags.Instance | BindingFlags.NonPublic);
            lootQualityField = lootQualityField ?? type.GetField("lootBoxHighQualityChanceMultiplier", BindingFlags.Instance | BindingFlags.NonPublic);
        }
        private float ConvertToFloat(object value, float fallback)
        {
            if (value == null) return fallback;
            if (value is float f) return f;
            if (value is double d) return (float)d;
            if (value is int i) return i;
            if (value is string s && float.TryParse(s, out float parsed)) return parsed;
            return fallback;
        }
        private bool TryGetFloatMember(object target, string memberName, out float value)
        {
            value = 0f;
            if (target == null || string.IsNullOrEmpty(memberName)) return false;
            MemberInfo member = ResolveFloatMember(target.GetType(), memberName, forWrite: false);
            if (member == null) return false;
            if (member is FieldInfo field)
            {
                value = ConvertToFloat(field.GetValue(target), 0f);
                return true;
            }
            if (member is PropertyInfo property && property.CanRead)
            {
                value = ConvertToFloat(property.GetValue(target, null), 0f);
                return true;
            }
            return false;
        }
        private bool TrySetFloatMember(object target, string memberName, float value)
        {
            if (target == null) return false;
            MemberInfo member = ResolveFloatMember(target.GetType(), memberName, forWrite: true);
            if (member == null) return false;
            if (member is FieldInfo field)
            {
                field.SetValue(target, value);
                return true;
            }
            if (member is PropertyInfo property)
            {
                property.SetValue(target, value, null);
                return true;
            }
            return false;
        }
        private MemberInfo ResolveFloatMember(Type type, string memberName, bool forWrite)
        {
            if (type == null || string.IsNullOrEmpty(memberName)) return null;
            Dictionary<string, MemberInfo> typeCache;
            if (!memberCache.TryGetValue(type, out typeCache))
            {
                typeCache = new Dictionary<string, MemberInfo>();
                memberCache[type] = typeCache;
            }
            string cacheKey = forWrite ? memberName + "#set" : memberName + "#get";
            if (typeCache.TryGetValue(cacheKey, out MemberInfo cached))
            {
                return cached;
            }
            foreach (string candidate in EnumerateMemberNameCandidates(memberName))
            {
                FieldInfo field = type.GetField(candidate, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(float))
                {
                    typeCache[cacheKey] = field;
                    return field;
                }
                PropertyInfo property = type.GetProperty(candidate, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (property != null && property.PropertyType == typeof(float) && property.GetIndexParameters().Length == 0)
                {
                    if (!forWrite || property.CanWrite)
                    {
                        typeCache[cacheKey] = property;
                        return property;
                    }
                }
            }
            typeCache[cacheKey] = null;
            return null;
        }
        private Component FindComponent(object source, string typeName)
        {
            if (source == null || string.IsNullOrEmpty(typeName)) return null;
            Type resolvedType = AccessTools.TypeByName(typeName) ?? Type.GetType(typeName);
            Component ResolveFromGameObject(GameObject go)
            {
                if (go == null) return null;
                if (resolvedType != null)
                {
                    Component typed = go.GetComponent(resolvedType)
                                     ?? go.GetComponentInChildren(resolvedType, true)
                                     ?? go.GetComponentInParent(resolvedType);
                    if (typed != null) return typed;
                }
                Component direct = go.GetComponent(typeName);
                if (direct != null) return direct;
                Component[] children = go.GetComponentsInChildren<Component>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    Component child = children[i];
                    if (child == null) continue;
                    Type childType = child.GetType();
                    if (string.Equals(childType.Name, typeName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(childType.FullName, typeName, StringComparison.OrdinalIgnoreCase))
                    {
                        return child;
                    }
                }
                Component[] parents = go.GetComponentsInParent<Component>(true);
                for (int i = 0; i < parents.Length; i++)
                {
                    Component parent = parents[i];
                    if (parent == null) continue;
                    Type parentType = parent.GetType();
                    if (string.Equals(parentType.Name, typeName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(parentType.FullName, typeName, StringComparison.OrdinalIgnoreCase))
                    {
                        return parent;
                    }
                }
                return null;
            }
            if (source is Component component)
            {
                Component resolved = ResolveFromGameObject(component.gameObject);
                if (resolved != null) return resolved;
            }
            else if (source is GameObject go)
            {
                Component resolved = ResolveFromGameObject(go);
                if (resolved != null) return resolved;
            }
            return GetMemberValue(source, typeName) as Component;
        }
        private object GetMemberValue(object target, string memberName)
        {
            if (target == null || string.IsNullOrEmpty(memberName)) return null;
            Type type = target.GetType();
            foreach (string candidate in EnumerateMemberNameCandidates(memberName))
            {
                FieldInfo field = type.GetField(candidate, InstanceFlags);
                if (field != null)
                {
                    try
                    {
                        return field.GetValue(target);
                    }
                    catch { }
                }
                PropertyInfo property = SafeGetProperty(type, candidate);
                if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
                {
                    try
                    {
                        return property.GetValue(target, null);
                    }
                    catch { }
                }
            }
            return null;
        }
        private PropertyInfo SafeGetProperty(Type type, string candidate)
        {
            if (type == null || string.IsNullOrEmpty(candidate))
            {
                return null;
            }
            try
            {
                return type.GetProperty(candidate, InstanceFlags);
            }
            catch (AmbiguousMatchException)
            {
                PropertyInfo[] candidates = type.GetProperties(InstanceFlags);
                for (int i = 0; i < candidates.Length; i++)
                {
                    PropertyInfo prop = candidates[i];
                    if (prop == null) continue;
                    if (!prop.CanRead || prop.GetIndexParameters().Length != 0) continue;
                    if (string.Equals(prop.Name, candidate, StringComparison.Ordinal) ||
                        string.Equals(prop.Name, candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        return prop;
                    }
                }
            }
            catch
            {
            }
            return null;
        }
        private bool TryGetIntMember(object target, string memberName, out int value)
        {
            value = 0;
            if (target == null || string.IsNullOrEmpty(memberName)) return false;
            object raw = GetMemberValue(target, memberName);
            return TryConvertToInt(raw, out value);
        }
        private bool TrySetIntMember(object target, string memberName, int newValue)
        {
            if (target == null || string.IsNullOrEmpty(memberName)) return false;
            Type type = target.GetType();
            foreach (string candidate in EnumerateMemberNameCandidates(memberName))
            {
                FieldInfo field = type.GetField(candidate, InstanceFlags);
                if (field != null && field.FieldType == typeof(int))
                {
                    field.SetValue(target, newValue);
                    return true;
                }
                PropertyInfo property = type.GetProperty(candidate, InstanceFlags);
                if (property != null && property.PropertyType == typeof(int) && property.CanWrite && property.GetIndexParameters().Length == 0)
                {
                    property.SetValue(target, newValue, null);
                    return true;
                }
            }
            return false;
        }
        private string FormatMemberValue(object value)
        {
            if (value == null) return "null";
            if (value is UnityEngine.Object unityObj)
            {
                string objectName = string.IsNullOrEmpty(unityObj.name) ? "(unnamed)" : unityObj.name;
                return $"{unityObj.GetType().Name}:{objectName}";
            }
            return value.ToString();
        }
        private void LogArmorWatcher(string message)
        {
            if (!ArmorWatcherDebugLogs || string.IsNullOrEmpty(message)) return;
            Debug.Log("[ZHENGYI][ArmorWatcher] " + message);
        }
        private void DestroyItemObject(object item)
        {
            if (item is UnityEngine.Object unityObj)
            {
                try
                {
                    UnityEngine.Object.Destroy(unityObj);
                }
                catch
                {
                }
            }
        }
        private void ScheduleEnemyUpgrade(CharacterMainControl enemy)
        {
            if (enemy == null || !isModEnabled || isInBaseScene) return;
            int id = enemy.GetInstanceID();
            if (!queuedEnemyIds.Add(id))
            {
                return;
            }
            StartCoroutine(EnemyUpgradeDeferred(enemy, id));
        }
        private IEnumerator EnemyUpgradeDeferred(CharacterMainControl enemy, int id)
        {
            yield return null;
            queuedEnemyIds.Remove(id);
            if (enemy == null) yield break;
            ApplyEnemyUpgradeRules(enemy);
        }
        private bool TryPlugSlot(object slot, object newItem)
        {
            if (slot == null || newItem == null || SlotPlugMethod == null) return false;
            object[] args = new object[] { newItem, null };
            bool success = true;
            try
            {
                object result = SlotPlugMethod.Invoke(slot, args);
                if (result is bool boolean)
                {
                    success = boolean;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI] Slot plug failed: " + ex.Message);
                success = false;
            }
            if (!success)
            {
                DestroyItemObject(newItem);
                return false;
            }
            object removed = args.Length > 1 ? args[1] : null;
            if (removed != null && !ReferenceEquals(removed, newItem))
            {
                DestroyItemObject(removed);
            }
            return true;
        }
        private void TrySetMemberValue(object target, string memberName, object value)
        {
            if (target == null || string.IsNullOrEmpty(memberName)) return;
            Type type = target.GetType();
            foreach (string candidate in EnumerateMemberNameCandidates(memberName))
            {
                FieldInfo field = type.GetField(candidate, InstanceFlags);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
                PropertyInfo property = type.GetProperty(candidate, InstanceFlags);
                if (property != null && property.CanWrite && property.GetIndexParameters().Length == 0)
                {
                    property.SetValue(target, value, null);
                    return;
                }
            }
        }
        private IEnumerable<string> EnumerateMemberNameCandidates(string memberName)
        {
            yield return memberName;
            if (string.IsNullOrEmpty(memberName)) yield break;
            string camel = char.ToLowerInvariant(memberName[0]) + memberName.Substring(1);
            if (camel != memberName) yield return camel;
            yield return "_" + memberName;
            yield return "_" + camel;
            yield return "m_" + memberName;
            yield return "m_" + camel;
            yield return "<" + memberName + ">k__BackingField";
        }
        private void CaptureNearestEnemyData()
        {
            latestEnemyDump = DumpNearestEnemyInfoToString();
            if (string.IsNullOrEmpty(latestEnemyDump))
            {
                ShowNotification(T("\u672a\u627e\u5230\u654c\u4eba\u6570\u636e", "No enemy data available"));
            }
        }
        private const int AmmoTraversalMaxDepth = 4;
        private static readonly int[] HandgunTypeIds = { 254, 784, 783 };
        private static readonly HashSet<int> HandgunTypeIdSet = new HashSet<int>(HandgunTypeIds);
        private static readonly int[] SmgReplacementTypeIds = { 260, 258, 736, 734, 262 };
        private const int TopSecretOverrideSourceTypeId = 252;
        private const int TopSecretOverrideReplacementTypeId = 737;
        private const string PistolTagName = "GunType_PST";
        private void ApplyEnemyUpgradeRules(CharacterMainControl enemy)
        {
            if (enemy == null || !isModEnabled || isInBaseScene) return;
            if (!EnemyUpgradeRules.TryGetValue(currentDifficulty, out EnemyUpgradeRule rule)) return;
            int enemyId = enemy.GetInstanceID();
            if (!upgradedEnemies.Add(enemyId))
            {
                return;
            }
            Component equipment = FindComponent(enemy, "CharacterEquipmentController");
            if (equipment != null)
            {
                UpgradeArmorSlots(equipment, ArmorPiece.Body, ArmorSlotMemberNames, rule.MinArmorLevel, rule.MaxArmorLevel);
                UpgradeArmorSlots(equipment, ArmorPiece.Helmet, HelmetSlotMemberNames, rule.MinHelmetLevel, rule.MaxHelmetLevel);
            }
            object characterItem = null;
            if (rule.MinAmmoTier > 0 && rule.MaxAmmoTier >= rule.MinAmmoTier)
            {
                characterItem = GetCharacterItem(enemy);
                if (characterItem != null)
                {
                    try
                    {
                        UpgradeEnemyAmmo(characterItem, rule.MinAmmoTier, rule.MaxAmmoTier);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[ZHENGYI][AmmoUpgrade] Failed to upgrade ammo: " + ex.Message);
                    }
                }
                else
                {
                    Debug.LogWarning("[ZHENGYI][AmmoUpgrade] Failed to resolve character item for enemy " + (enemy.name ?? "Unknown"));
                }
            }
            if (currentDifficulty == MapDifficulty.Confidential || currentDifficulty == MapDifficulty.TopSecret || currentDifficulty == MapDifficulty.NightRampart)
            {
                TryReplacePistolWeapons(enemy);
            }
            if (currentDifficulty == MapDifficulty.TopSecret || currentDifficulty == MapDifficulty.NightRampart)
            {
                ApplyTopSecretWeaponOverrides(enemy);
            }
            EnemyStatScaling scaling = GetEnemyStatScaling(currentDifficulty);
            if (scaling != null && scaling.HasEffect)
            {
                if (characterItem == null)
                {
                    characterItem = GetCharacterItem(enemy);
                }
                ApplyEnemyStatScaling(enemy, characterItem, scaling);
            }
        }
        private void UpgradeArmorSlots(Component equipment, ArmorPiece piece, string[] memberNames, ArmorLevel minLevel, ArmorLevel maxLevel)
        {
            if (equipment == null || memberNames == null || minLevel == ArmorLevel.None) return;
            for (int i = 0; i < memberNames.Length; i++)
            {
                object slot = GetMemberValue(equipment, memberNames[i]);
                if (slot == null) continue;
                UpgradeArmorSlotContent(slot, piece, minLevel, maxLevel);
            }
        }
        private void UpgradeArmorSlotContent(object slot, ArmorPiece piece, ArmorLevel minLevel, ArmorLevel maxLevel)
        {
            if (slot == null || minLevel == ArmorLevel.None) return;
            object content = GetSlotContent(slot);
            ArmorLevel currentLevel = DetermineArmorLevel(content, piece);
            if (content != null && currentLevel != ArmorLevel.None && currentLevel >= minLevel)
            {
                return;
            }
            ArmorLevel targetLevel = SelectArmorTargetLevel(piece, minLevel, maxLevel);
            if (targetLevel == ArmorLevel.None) return;
            int typeId = GetRandomArmorTypeId(piece, targetLevel);
            if (typeId <= 0) return;
            object newItem = InstantiateItemByTypeId(typeId);
            if (newItem == null) return;
            if (!TryPlugSlot(slot, newItem))
            {
                DestroyItemObject(newItem);
                return;
            }
            LogArmorWatcher($"Enemy {piece} upgraded -> Lv{(int)targetLevel} (typeID={typeId})");
        }
        private ArmorLevel DetermineArmorLevel(object item, ArmorPiece piece)
        {
            if (item == null) return ArmorLevel.None;
            if (armorDetectionSystem != null)
            {
                ArmorLevel detected = armorDetectionSystem.EvaluateArbitraryItem(item, piece);
                if (detected != ArmorLevel.None)
                {
                    return detected;
                }
            }
            int typeId = ResolveItemTypeId(item);
            if (typeId <= 0) return ArmorLevel.None;
            if (piece == ArmorPiece.Helmet && HelmetTypeIdToLevel.TryGetValue(typeId, out ArmorLevel helmetLevel))
            {
                return helmetLevel;
            }
            if (piece == ArmorPiece.Body && ArmorTypeIdToLevel.TryGetValue(typeId, out ArmorLevel armorLevel))
            {
                return armorLevel;
            }
            return ArmorLevel.None;
        }
        private ArmorLevel SelectArmorTargetLevel(ArmorPiece piece, ArmorLevel minLevel, ArmorLevel maxLevel)
        {
            if (minLevel == ArmorLevel.None) return ArmorLevel.None;
            Dictionary<ArmorLevel, int[]> pool = piece == ArmorPiece.Helmet ? HelmetReplacementPools : ArmorReplacementPools;
            List<ArmorLevel> availableLevels = new List<ArmorLevel>();
            for (int level = (int)minLevel; level <= (int)maxLevel; level++)
            {
                ArmorLevel armorLevel = (ArmorLevel)level;
                if (pool.TryGetValue(armorLevel, out int[] ids) && ids != null && ids.Length > 0)
                {
                    availableLevels.Add(armorLevel);
                }
            }
            if (availableLevels.Count == 0)
            {
                return ArmorLevel.None;
            }
            if ((currentDifficulty == MapDifficulty.TopSecret || currentDifficulty == MapDifficulty.NightRampart) && (piece == ArmorPiece.Body || piece == ArmorPiece.Helmet))
            {
                bool hasLv4 = availableLevels.Contains(ArmorLevel.Level4);
                bool hasLv5 = availableLevels.Contains(ArmorLevel.Level5);
                if (hasLv4 || hasLv5)
                {
                    if (!hasLv5)
                    {
                        return ArmorLevel.Level4;
                    }
                    if (!hasLv4)
                    {
                        return ArmorLevel.Level5;
                    }
                    int roll = UnityEngine.Random.Range(0, 100);
                    if (currentDifficulty == MapDifficulty.TopSecret)
                    {
                        return roll < 90 ? ArmorLevel.Level4 : ArmorLevel.Level5;
                    }
                    if (currentDifficulty == MapDifficulty.NightRampart)
                    {
                        return roll < 70 ? ArmorLevel.Level4 : ArmorLevel.Level5;
                    }
                }
            }
            int index = UnityEngine.Random.Range(0, availableLevels.Count);
            return availableLevels[index];
        }
        private int GetRandomArmorTypeId(ArmorPiece piece, ArmorLevel level)
        {
            Dictionary<ArmorLevel, int[]> pool = piece == ArmorPiece.Helmet ? HelmetReplacementPools : ArmorReplacementPools;
            if (!pool.TryGetValue(level, out int[] candidates) || candidates == null || candidates.Length == 0)
            {
                return 0;
            }
            int index = UnityEngine.Random.Range(0, candidates.Length);
            return candidates[index];
        }
        private void TryReplacePistolWeapons(CharacterMainControl enemy)
        {
            if (enemy == null) return;
            Item root = enemy.CharacterItem;
            if (root == null || root.Slots == null) return;
            try
            {
                foreach (Slot slot in root.Slots)
                {
                    ReplacePistolInSlot(slot);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI][WeaponUpgrade] Failed to upgrade pistols: " + ex.Message);
            }
        }
        private void ApplyTopSecretWeaponOverrides(CharacterMainControl enemy)
        {
            Item root = enemy?.CharacterItem;
            if (root == null) return;
            ReplaceSpecificWeaponRecursive(root);
        }
        private void ReplaceSpecificWeaponRecursive(Item item)
        {
            if (item == null || item.Slots == null) return;
            foreach (Slot slot in item.Slots)
            {
                if (slot == null) continue;
                ReplaceWeaponInSlot(slot, TopSecretOverrideSourceTypeId, TopSecretOverrideReplacementTypeId);
                Item child = slot.Content;
                if (child != null && !ReferenceEquals(child, item))
                {
                    ReplaceSpecificWeaponRecursive(child);
                }
            }
        }
        private void ReplaceWeaponInSlot(Slot slot, int targetTypeId, int replacementTypeId)
        {
            if (slot == null) return;
            Item current = slot.Content;
            if (current == null || !IsWeaponItem(current)) return;
            int typeId = ResolveItemTypeId(current);
            if (typeId != targetTypeId) return;
            Item replacement = InstantiateItemByTypeId(replacementTypeId) as Item;
            if (replacement == null) return;
            if (!TryPlugSlot(slot, replacement))
            {
                DestroyItemObject(replacement);
                return;
            }
            LogArmorWatcher($"[WeaponUpgrade] TopSecret override {typeId}->{replacementTypeId}");
        }
        private void ReplacePistolInSlot(Slot slot)
        {
            if (slot == null) return;
            Item current = slot.Content;
            if (!IsWeaponItem(current)) return;
            if (!IsPistolItem(current)) return;
            int newTypeId = SmgReplacementTypeIds[UnityEngine.Random.Range(0, SmgReplacementTypeIds.Length)];
            Item newItem = InstantiateItemByTypeId(newTypeId) as Item;
            if (newItem == null) return;
            if (!TryPlugSlot(slot, newItem))
            {
                DestroyItemObject(newItem);
                return;
            }
            LogArmorWatcher($"[WeaponUpgrade] Replaced pistol with SMG typeID={newTypeId}");
        }
        private bool IsWeaponItem(Item item)
        {
            if (item == null) return false;
            try
            {
                return item.Tags != null && item.Tags.Contains("Weapon");
            }
            catch
            {
                return false;
            }
        }
        private bool IsPistolItem(Item item)
        {
            if (item == null) return false;
            int typeId = ResolveItemTypeId(item);
            if (typeId > 0 && HandgunTypeIdSet.Contains(typeId))
            {
                return true;
            }
            if (ItemMetaDataTagsProp == null)
            {
                return false;
            }
            object meta = ResolveItemMetaData(item);
            if (meta == null) return false;
            try
            {
                object tagsObj = ItemMetaDataTagsProp.GetValue(meta);
                if (tagsObj is IEnumerable tags)
                {
                    foreach (object tag in tags)
                    {
                        string tagName = GetTagName(tag);
                        if (!string.IsNullOrEmpty(tagName) && tagName.IndexOf(PistolTagName, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }
        private object GetCharacterItem(CharacterMainControl enemy)
        {
            if (enemy == null) return null;
            object value = GetMemberValue(enemy, "characterItem") ?? GetMemberValue(enemy, "CharacterItem");
            if (value != null) return value;
            Component equipment = FindComponent(enemy, "CharacterEquipmentController");
            if (equipment != null)
            {
                value = GetMemberValue(equipment, "characterItem")
                        ?? GetMemberValue(equipment, "CharacterItem")
                        ?? GetMemberValue(equipment, "rootItem")
                        ?? GetMemberValue(equipment, "RootItem");
                if (value != null) return value;
            }
            Component inventory = FindComponent(enemy, "CharacterInventory")
                                  ?? FindComponent(enemy, "CharacterItemInventory")
                                  ?? FindComponent(enemy, "InventoryController");
            if (inventory != null)
            {
                value = GetMemberValue(inventory, "characterItem")
                        ?? GetMemberValue(inventory, "CharacterItem")
                        ?? GetMemberValue(inventory, "rootItem")
                        ?? GetMemberValue(inventory, "RootItem");
                if (value != null) return value;
            }
            Component holder = FindComponent(enemy, "ItemAgentHolder");
            if (holder != null)
            {
                value = GetMemberValue(holder, "characterItem")
                        ?? GetMemberValue(holder, "CharacterItem")
                        ?? GetMemberValue(holder, "rootItem")
                        ?? GetMemberValue(holder, "RootItem")
                        ?? GetMemberValue(holder, "inventory")
                        ?? GetMemberValue(holder, "Inventory");
                if (value != null) return value;
            }
            return null;
        }
        private void UpgradeEnemyAmmo(object root, int minTier, int maxTier)
        {
            if (root == null) return;
            HashSet<int> visited = new HashSet<int>();
            UpgradeAmmoInObject(root, minTier, maxTier, visited, 0);
        }
        private void UpgradeAmmoInObject(object target, int minTier, int maxTier, HashSet<int> visited, int depth)
        {
            if (target == null || depth > AmmoTraversalMaxDepth) return;
            int id = RuntimeHelpers.GetHashCode(target);
            if (!visited.Add(id)) return;
            object replacement = UpgradeAmmoItemIfNeeded(target, minTier, maxTier);
            if (!ReferenceEquals(replacement, target) && replacement != null)
            {
                return;
            }
            if (target is IList list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    object element = list[i];
                    object upgraded = UpgradeAmmoItemIfNeeded(element, minTier, maxTier);
                    if (upgraded != null && !ReferenceEquals(upgraded, element))
                    {
                        list[i] = upgraded;
                    }
                    else
                    {
                        UpgradeAmmoInObject(element, minTier, maxTier, visited, depth + 1);
                    }
                }
                return;
            }
            if (target is IDictionary dictionary)
            {
                ArrayList keys = new ArrayList(dictionary.Keys);
                foreach (object key in keys)
                {
                    object value = dictionary[key];
                    object upgraded = UpgradeAmmoItemIfNeeded(value, minTier, maxTier);
                    if (upgraded != null && !ReferenceEquals(upgraded, value))
                    {
                        dictionary[key] = upgraded;
                    }
                    else
                    {
                        UpgradeAmmoInObject(value, minTier, maxTier, visited, depth + 1);
                    }
                }
                return;
            }
            foreach (string member in ItemTraversalMembers)
            {
                object child = GetMemberValue(target, member);
                if (child == null || child is string) continue;
                if (child is IList || child is IDictionary)
                {
                    UpgradeAmmoInObject(child, minTier, maxTier, visited, depth + 1);
                }
                else
                {
                    object upgraded = UpgradeAmmoItemIfNeeded(child, minTier, maxTier);
                    if (upgraded != null && !ReferenceEquals(upgraded, child))
                    {
                        TrySetMemberValue(target, member, upgraded);
                    }
                    else
                    {
                        UpgradeAmmoInObject(child, minTier, maxTier, visited, depth + 1);
                    }
                }
            }
        }
        private object UpgradeAmmoItemIfNeeded(object candidate, int minTier, int maxTier)
        {
            if (candidate == null) return null;
            int typeId = ResolveItemTypeId(candidate);
            if (typeId <= 0) return null;
            if (!AmmoCatalog.TryGetValue(typeId, out AmmoCatalogEntry entry)) return null;
            if (entry.Tier >= minTier) return null;
            int replacementTypeId = GetRandomAmmoTypeId(entry.Caliber, minTier, maxTier);
            if (replacementTypeId <= 0 || replacementTypeId == typeId) return null;
            object newItem = InstantiateItemByTypeId(replacementTypeId);
            if (newItem == null) return null;
            CopyCommonItemState(candidate, newItem);
            DestroyItemObject(candidate);
            return newItem;
        }
        private int GetRandomAmmoTypeId(string caliber, int minTier, int maxTier)
        {
            if (string.IsNullOrEmpty(caliber)) return 0;
            if (!AmmoReplacementPools.TryGetValue(caliber, out Dictionary<int, int[]> tiers)) return 0;
            if (currentDifficulty == MapDifficulty.TopSecret && minTier <= 4 && maxTier >= 5)
            {
                List<int> tier4 = null;
                List<int> tier5 = null;
                if (tiers.TryGetValue(4, out int[] t4) && t4 != null && t4.Length > 0)
                {
                    tier4 = new List<int>(t4);
                }
                if (tiers.TryGetValue(5, out int[] t5) && t5 != null && t5.Length > 0)
                {
                    tier5 = new List<int>(t5);
                }
                if ((tier4 != null && tier4.Count > 0) || (tier5 != null && tier5.Count > 0))
                {
                    if (tier4 == null || tier4.Count == 0)
                    {
                        return tier5[UnityEngine.Random.Range(0, tier5.Count)];
                    }
                    if (tier5 == null || tier5.Count == 0)
                    {
                        return tier4[UnityEngine.Random.Range(0, tier4.Count)];
                    }
                    bool useTier4 = UnityEngine.Random.Range(0f, 1f) < 0.5f;
                    List<int> selectedPool = useTier4 ? tier4 : tier5;
                    return selectedPool[UnityEngine.Random.Range(0, selectedPool.Count)];
                }
            }
            if (currentDifficulty == MapDifficulty.NightRampart && minTier <= 5 && maxTier >= 6)
            {
                List<int> tier5 = null;
                List<int> tier6 = null;
                if (tiers.TryGetValue(5, out int[] t5) && t5 != null && t5.Length > 0)
                {
                    tier5 = new List<int>(t5);
                }
                if (tiers.TryGetValue(6, out int[] t6) && t6 != null && t6.Length > 0)
                {
                    tier6 = new List<int>(t6);
                }
                if ((tier5 != null && tier5.Count > 0) || (tier6 != null && tier6.Count > 0))
                {
                    if (tier5 == null || tier5.Count == 0)
                    {
                        return tier6[UnityEngine.Random.Range(0, tier6.Count)];
                    }
                    if (tier6 == null || tier6.Count == 0)
                    {
                        return tier5[UnityEngine.Random.Range(0, tier5.Count)];
                    }
                    bool useTier5 = UnityEngine.Random.Range(0f, 1f) < 0.5f;
                    List<int> selectedPool = useTier5 ? tier5 : tier6;
                    return selectedPool[UnityEngine.Random.Range(0, selectedPool.Count)];
                }
            }
            List<int> candidates = new List<int>();
            for (int tier = minTier; tier <= maxTier; tier++)
            {
                if (tiers.TryGetValue(tier, out int[] ids) && ids != null && ids.Length > 0)
                {
                    candidates.AddRange(ids);
                }
            }
            if (candidates.Count == 0)
            {
                for (int tier = maxTier; tier >= 1; tier--)
                {
                    if (tiers.TryGetValue(tier, out int[] ids) && ids != null && ids.Length > 0)
                    {
                        candidates.AddRange(ids);
                        break;
                    }
                }
            }
            if (candidates.Count == 0)
            {
                return 0;
            }
            int index = UnityEngine.Random.Range(0, candidates.Count);
            return candidates[index];
        }
        private EnemyStatScaling GetEnemyStatScaling(MapDifficulty difficulty)
        {
            if (EnemyStatScalings.TryGetValue(difficulty, out EnemyStatScaling scaling))
            {
                return scaling;
            }
            return EnemyStatScalings[MapDifficulty.Normal];
        }
        private void ApplyEnemyStatScaling(CharacterMainControl enemy, object characterItem, EnemyStatScaling scaling)
        {
            if (scaling == null) return;
            if (characterItem == null)
            {
                characterItem = GetCharacterItem(enemy);
            }
            if (characterItem == null) return;
            bool healthChanged = MultiplyItemStat(characterItem, "MaxHealth", scaling.healthMultiplier);
            MultiplyItemStat(characterItem, "WalkSpeed", scaling.moveMultiplier);
            MultiplyItemStat(characterItem, "RunSpeed", scaling.moveMultiplier);
            MultiplyItemStat(characterItem, "GunDamageMultiplier", scaling.gunDamageMultiplier);
            MultiplyItemStat(characterItem, "MeleeDamageMultiplier", scaling.meleeDamageMultiplier);
            MultiplyItemStat(characterItem, "BulletSpeedMultiplier", scaling.bulletSpeedMultiplier);
            MultiplyItemStat(characterItem, "GunScatterMultiplier", scaling.gunScatterMultiplier);
            for (int i = 0; i < ElementFactorStatNames.Length; i++)
            {
                float factor = GetElementFactorMultiplier(scaling, i);
                if (!ApproximatelyOne(factor))
                {
                    MultiplyItemStat(characterItem, ElementFactorStatNames[i], factor);
                }
            }
            if (!ApproximatelyOne(scaling.hearingMultiplier))
            {
                MultiplyItemStat(characterItem, "HearingAbility", scaling.hearingMultiplier);
                ApplyEnemyHearingScaling(enemy, scaling.hearingMultiplier);
            }
            if (healthChanged && enemy != null)
            {
                try
                {
                    Health healthComponent = enemy.Health;
                    if (healthComponent != null)
                    {
                        float newMax = healthComponent.MaxHealth;
                        float scaledCurrent = healthComponent.CurrentHealth * scaling.healthMultiplier;
                        healthComponent.CurrentHealth = Mathf.Clamp(scaledCurrent, 0f, newMax);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI][Stats] Failed to sync health component: " + ex.Message);
                }
            }
        }
        private void ApplyEnemyHearingScaling(CharacterMainControl enemy, float multiplier)
        {
            if (enemy == null || ApproximatelyOne(multiplier) || AICharacterControllerType == null) return;
            try
            {
                Component controller = enemy.GetComponent(AICharacterControllerType);
                if (controller == null) return;
                FieldInfo hearingField = AICharacterControllerType.GetField("hearingAbility", InstanceFlags);
                if (hearingField == null) return;
                float baseValue = ConvertToFloat(hearingField.GetValue(controller), 1f);
                if (baseValue <= 0f) baseValue = 1f;
                float newValue = baseValue * multiplier;
                hearingField.SetValue(controller, newValue);
            }
            catch
            {
            }
        }
        private bool MultiplyItemStat(object characterItem, string statName, float multiplier)
        {
            if (characterItem == null || string.IsNullOrEmpty(statName) || ApproximatelyOne(multiplier)) return false;
            if (multiplier <= 0f) return false;
            object stat = GetItemStat(characterItem, statName);
            if (stat == null) return false;
            if (!TryReadFloatMembers(stat, out float baseValue, "BaseValue")) return false;
            float newValue = baseValue * multiplier;
            if (float.IsNaN(newValue) || float.IsInfinity(newValue)) return false;
            if (!TrySetFloatMember(stat, "BaseValue", newValue)) return false;
            return true;
        }
        private object GetItemStat(object characterItem, string statName)
        {
            if (characterItem == null || string.IsNullOrEmpty(statName)) return null;
            Type type = characterItem.GetType();
            if (!ItemGetStatMethodCache.TryGetValue(type, out MethodInfo method))
            {
                method = type.GetMethod("GetStat", InstanceFlags, null, new[] { typeof(int) }, null);
                ItemGetStatMethodCache[type] = method;
            }
            if (method == null) return null;
            try
            {
                return method.Invoke(characterItem, new object[] { statName.GetHashCode() });
            }
            catch
            {
                return null;
            }
        }
        private static bool ApproximatelyOne(float value)
        {
            return Mathf.Abs(value - 1f) <= 0.0001f;
        }
        // Cleared for upcoming custom equipment logic.
        private string DumpNearestEnemyInfoToString()
        {
            CharacterMainControl[] enemies = GameObject.FindObjectsOfType<CharacterMainControl>();
            if (enemies == null || enemies.Length == 0)
            {
                return T("\u672a\u627e\u5230\u4efb\u4f55\u654c\u4eba", "No enemies found");
            }
            CharacterMainControl player = GetPlayerCharacter();
            Vector3 playerPosition = player != null ? player.transform.position : Vector3.zero;
            CharacterMainControl closestEnemy = null;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < enemies.Length; i++)
            {
                CharacterMainControl candidate = enemies[i];
                if (!IsHostileEnemy(candidate)) continue;
                float distance = player != null
                    ? Vector3.Distance(playerPosition, candidate.transform.position)
                    : 0f;
                if (closestEnemy == null || distance < closestDistance)
                {
                    closestEnemy = candidate;
                    closestDistance = distance;
                }
            }
            if (closestEnemy == null)
            {
                return T("\u672a\u627e\u5230\u654c\u5bf9\u89d2\u8272", "No hostile enemies found");
            }
            return DumpEnemyInfoToString(closestEnemy, closestDistance);
        }
        private string DumpEnemyInfoToString(CharacterMainControl enemy, float distance)
        {
            if (enemy == null)
            {
                return T("\u76ee\u6807\u654c\u4eba\u4e3a\u7a7a", "Enemy target is null");
            }
            StringBuilder sb = new StringBuilder(512);
            sb.AppendLine(string.Format(T("\u654c\u4eba: {0}", "Enemy: {0}"), enemy.name ?? "Unknown"));
            sb.AppendLine(string.Format(T("\u8ddd\u79bb: {0:0.0}\u7c73", "Distance: {0:0.0}m"), distance));
            try
            {
                sb.AppendLine(string.Format(T("\u9635\u8425: {0}", "Team: {0}"), enemy.Team));
            }
            catch
            {
            }
            Health health = null;
            try
            {
                health = enemy.Health;
            }
            catch
            {
            }
            if (health != null)
            {
                sb.AppendLine(string.Format(T("\u751f\u547d: {0:0.0} / {1:0.0}", "Health: {0:0.0} / {1:0.0}"), health.CurrentHealth, health.MaxHealth));
            }
            object characterItem = GetCharacterItem(enemy);
            if (characterItem != null)
            {
                sb.AppendLine(T("\u5b9e\u9645 Stat \u6570\u636e:", "Stat Snapshot:"));
                AppendStatLine(sb, characterItem, "MaxHealth", T(" - \u6700\u5927\u751f\u547d: ", " - Max Health: "));
                AppendStatLine(sb, characterItem, "WalkSpeed", T(" - \u6b65\u884c\u901f\u5ea6: ", " - Walk Speed: "));
                AppendStatLine(sb, characterItem, "RunSpeed", T(" - \u5954\u8dd1\u901f\u5ea6: ", " - Run Speed: "));
                AppendStatLine(sb, characterItem, "GunDamageMultiplier", T(" - \u67aa\u68b3\u4f24\u5bb3\u500d\u7387: ", " - Gun Damage Mult: "));
                AppendStatLine(sb, characterItem, "MeleeDamageMultiplier", T(" - \u8fd1\u6218\u4f24\u5bb3\u500d\u7387: ", " - Melee Damage Mult: "));
                AppendStatLine(sb, characterItem, "BulletSpeedMultiplier", T(" - \u5b50\u5f39\u901f\u5ea6\u500d\u7387: ", " - Bullet Speed Mult: "));
                AppendStatLine(sb, characterItem, "GunScatterMultiplier", T(" - \u67aa\u68b3\u6563\u5ea6\u500d\u7387: ", " - Gun Scatter Mult: "));
                AppendStatLine(sb, characterItem, "ElementFactor_Physics", T(" - \u5143\u7d20\u6297\u6027(\u7269\u7406): ", " - Element Resist (Physics): "));
                AppendStatLine(sb, characterItem, "ElementFactor_Fire", T(" - \u5143\u7d20\u6297\u6027(\u706b\u7130): ", " - Element Resist (Fire): "));
                AppendStatLine(sb, characterItem, "ElementFactor_Poison", T(" - \u5143\u7d20\u6297\u6027(\u6bd2\u7f18): ", " - Element Resist (Poison): "));
                AppendStatLine(sb, characterItem, "ElementFactor_Electricity", T(" - \u5143\u7d20\u6297\u6027(\u7535\u51fb): ", " - Element Resist (Electricity): "));
                AppendStatLine(sb, characterItem, "ElementFactor_Space", T(" - \u5143\u7d20\u6297\u6027(\u7a7a\u95f4): ", " - Element Resist (Space): "));
                AppendStatLine(sb, characterItem, "ElementFactor_Ghost", T(" - \u5143\u7d20\u6297\u6027(\u5e7d\u7075): ", " - Element Resist (Ghost): "));
            }
            else
            {
                sb.AppendLine(T("\u672a\u627e\u5230\u654c\u4eba\u8ba1\u7b97\u8d44\u6599", "Character item not found"));
            }
            try
            {
                Ruleset rule = LevelManager.Rule;
                if (rule != null)
                {
                    float reaction = Convert.ToSingle(RuleReactionFactorField?.GetValue(rule) ?? GetReactionFactor(currentDifficulty));
                    float interval = Convert.ToSingle(RuleAttackIntervalField?.GetValue(rule) ?? GetAttackIntervalFactor(currentDifficulty));
                    float duration = Convert.ToSingle(RuleAttackDurationField?.GetValue(rule) ?? GetAttackDurationFactor(currentDifficulty));
                    sb.AppendLine(T("\u7cfb\u7edf\u65f6\u95f4\u7cfb\u6570:", "Time Factors:"));
                    sb.AppendLine(string.Format(T(" - \u53cd\u5e94\u901f\u5ea6\u500d\u7387: {0}", " - Reaction Mult: {0}"), reaction.ToString("0.##")));
                    sb.AppendLine(string.Format(T(" - \u5c04\u51fb\u95f4\u9694\u500d\u7387: {0}", " - Attack Interval Mult: {0}"), interval.ToString("0.##")));
                    sb.AppendLine(string.Format(T(" - \u653b\u51fb\u65f6\u957f\u500d\u7387: {0}", " - Attack Duration Mult: {0}"), duration.ToString("0.##")));
                }
            }
            catch
            {
            }
            return sb.ToString();
        }
        private void AppendStatLine(StringBuilder sb, object characterItem, string statName, string label)
        {
            if (characterItem == null) return;
            object stat = GetItemStat(characterItem, statName);
            if (stat == null) return;
            if (TryReadFloatMembers(stat, out float value, "BaseValue"))
            {
                sb.AppendLine(label + value.ToString("0.##"));
            }
        }
        private bool IsSimpleDumpType(Type type)
        {
            if (type.IsPrimitive || type.IsEnum) return true;
            if (type == typeof(string) || type == typeof(decimal)) return true;
            if (type == typeof(Vector2) || type == typeof(Vector3) || type == typeof(Vector4)) return true;
            if (type == typeof(Color) || type == typeof(Color32)) return true;
            return false;
        }
        private void DrawDifficultyOverlay()
        {
            DifficultyPreset preset = GetCurrentPreset();
            if (preset == null) return;
            string headerText = GetOverlayDifficultyLabel(currentDifficulty);
            Color headerColor = Color.white;
            switch (currentDifficulty)
            {
                case MapDifficulty.Confidential:
                    headerColor = new Color(0.95f, 0.82f, 0.18f);
                    break;
                case MapDifficulty.TopSecret:
                    headerColor = new Color(0.9f, 0.23f, 0.23f);
                    break;
                case MapDifficulty.NightRampart:
                    headerColor = new Color(0.36f, 0.46f, 0.92f);
                    break;
            }
            overlayTextStyle.normal.textColor = headerColor;
            float paddingX = 18f;
            float paddingY = 12f;
            float minContentWidth = 220f;
            float maxContentWidth = Mathf.Clamp(Screen.width * 0.25f, 240f, 360f);
            GUIContent headerContent = new GUIContent(headerText);
            float headerWidth = overlayTextStyle.CalcSize(headerContent).x;
            float contentWidth = Mathf.Clamp(Mathf.Max(headerWidth, minContentWidth), minContentWidth, maxContentWidth);
            float headerHeight = overlayTextStyle.CalcHeight(headerContent, contentWidth);
            float panelWidth = contentWidth + paddingX * 2f;
            float panelHeight = headerHeight + paddingY * 2f;
            Rect panelRect = new Rect(Screen.width - panelWidth - 20f, 20f, panelWidth, panelHeight);
            GUI.Box(panelRect, GUIContent.none, overlayPanelStyle);
            Rect headerRect = new Rect(panelRect.x + paddingX, panelRect.y + paddingY, contentWidth, headerHeight);
            GUI.Label(headerRect, headerText, overlayTextStyle);
        }
        private string GetOverlayDifficultyLabel(MapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MapDifficulty.Confidential:
                    return T("//\u5c01\u9501//", "//Lockdown//");
                case MapDifficulty.TopSecret:
                    return T("////\u5f3a\u5316\u5c01\u9501////", "////Reinforced Lockdown////");
                case MapDifficulty.NightRampart:
                    return T("////\u591c\u5e55\u94c1\u56f4////", "////Night Rampart////");
                default:
                    return T("/\u666e\u901a/", "/Normal/");
            }
        }
        private string FormatLevelLabel(ArmorLevel level)
        {
            int lvl = Mathf.Max(0, (int)level);
            if (lvl <= 0)
            {
                return T("\u65e0", "N/A");
            }
            return "Lv" + lvl.ToString();
        }
        private string FormatAmmoTierRange(int minTier, int maxTier)
        {
            int min = Mathf.Max(0, minTier);
            int max = Mathf.Max(min, maxTier);
            Func<int, string> formatTier = tier => "T" + Mathf.Clamp(tier, 1, 99).ToString();
            if (max <= 0)
            {
                return T("\u65e0", "None");
            }
            if (min <= 0 || min == max)
            {
                return formatTier(max);
            }
            return string.Concat(formatTier(min), "-", formatTier(max));
        }
        private string FormatPercentValue(float multiplier)
        {
            return (multiplier * 100f).ToString("0.#") + "%";
        }
        private string FormatMultiplierLabel(float multiplier)
        {
            if (ApproximatelyOne(multiplier))
            {
                return "\u00d71.0";
            }
            if (multiplier < 1f)
            {
                float inverse = 1f / Mathf.Max(multiplier, 0.0001f);
                return "\u00f7" + inverse.ToString("0.0");
            }
            return "\u00d7" + multiplier.ToString("0.0");
        }
        private string BuildDifficultyDetailText(DifficultyPreset preset)
        {
            if (preset == null) return string.Empty;
            float displayLoot = preset.lootMultiplier;
            float displayQuality = preset.qualityMultiplier;
            float spawnMultiplier = GetEnemySpawnMultiplierValue();
            StringBuilder builder = new StringBuilder(192);
            builder.Append(T("\u5f53\u524d\u96be\u5ea6: ", "Current Difficulty: "));
            builder.Append(GetDifficultyDisplayName(currentDifficulty));
            builder.AppendLine();
            builder.Append(T("\u5f53\u524d\u62a4\u7532: ", "Current Armor: "));
            builder.Append(ArmorLevelToDisplay(GetPlayerArmorLevel()));
            builder.AppendLine();
            builder.Append(T("\u6389\u843d/\u54c1\u8d28\u500d\u7387", "Loot/Quality"));
            builder.Append(": x").Append(displayLoot.ToString("0.0"));
            builder.Append(" / x").Append(displayQuality.ToString("0.0"));
            builder.AppendLine();
            builder.Append(T("\u5237\u602a\u500d\u7387", "Enemy Spawn Multiplier"));
            builder.Append(": x").Append(spawnMultiplier.ToString("0.0"));
            builder.AppendLine();
            builder.Append(T("\u654c\u4eba\u6700\u4f4e\u62a4\u7532/\u5f39\u836f", "Enemy Min Armor/Ammo"));
            builder.Append(": ");
            builder.Append(FormatRequirementLevel(preset.minArmorLevel));
            builder.Append(" / ");
            builder.Append(FormatRequirementLevel(preset.minAmmoQuality));
            return builder.ToString().TrimEnd();
        }
        private string FormatRequirementLevel(int level)
        {
            if (level <= 0)
            {
                return T("\u4e0d\u9650", "None");
            }
            int clamped = Mathf.Clamp(level, 1, 99);
            return "Lv" + clamped.ToString();
        }
        private void ResetToDefaults()
        {
            aiConfig = new AIConfig();
            currentDifficulty = MapDifficulty.Normal;
            isDifficultyLocked = false;
            lockedDifficulty = MapDifficulty.Normal;
            SaveConfig();
            ApplyAllSettings();
        }
        private DifficultyPreset GetCurrentPreset()
        {
            return GetPreset(currentDifficulty);
        }
        private DifficultyPreset GetPreset(MapDifficulty difficulty)
        {
            DifficultyPreset preset;
            if (!difficultyPresets.TryGetValue(difficulty, out preset))
            {
                preset = difficultyPresets[MapDifficulty.Normal];
            }
            return preset;
        }
        private string GetDifficultyDisplayName(MapDifficulty difficulty)
        {
            return GetDifficultyDisplayName(difficulty, useEnglish);
        }
        private string GetDifficultyDisplayName(MapDifficulty difficulty, bool englishOverride)
        {
            if (!englishOverride)
            {
                if (difficulty == MapDifficulty.Normal) return "\u666e\u901a";
                if (difficulty == MapDifficulty.Confidential) return "\u5c01\u9501";
                if (difficulty == MapDifficulty.TopSecret) return "\u5f3a\u5316\u5c01\u9501";
                if (difficulty == MapDifficulty.NightRampart) return "\u591c\u5e55\u94c1\u56f4";
                return "\u666e\u901a";
            }
            if (difficulty == MapDifficulty.Normal) return "Normal";
            if (difficulty == MapDifficulty.Confidential) return "Lockdown";
            if (difficulty == MapDifficulty.TopSecret) return "Reinforced";
            if (difficulty == MapDifficulty.NightRampart) return "Night Rampart";
            return "Normal";
        }
        private Texture2D CreateSolidTexture(int width, int height, Color color)
        {
            Texture2D texture = new Texture2D(width, height);
            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.DontSave;
            return texture;
        }
        private void ReleaseGuiTextures()
        {
            DestroyTexture(windowBackgroundTexture);
            DestroyTexture(cardBackgroundTexture);
            DestroyTexture(cardHighlightTexture);
            DestroyTexture(infoHighlightTexture);
            DestroyTexture(tabNormalTexture);
            DestroyTexture(tabSelectedTexture);
            DestroyTexture(buttonTexture);
            DestroyTexture(buttonHoverTexture);
            DestroyTexture(labelBackgroundTexture);
        }
        private void DestroyTexture(Texture2D texture)
        {
            if (texture == null) return;
            Destroy(texture);
        }
        private CharacterMainControl GetPlayerCharacter()
        {
            if (cachedPlayerCharacter != null)
            {
                if (!cachedPlayerCharacter.Equals(null))
                {
                    return cachedPlayerCharacter;
                }
                cachedPlayerCharacter = null;
                cachedPlayerEquipmentController = null;
            }
            if (Time.time < nextPlayerSearchTime)
            {
                return null;
            }
            nextPlayerSearchTime = Time.time + 1f;
            LevelManager manager = LevelManager.Instance;
            if (manager != null && manager.MainCharacter != null)
            {
                cachedPlayerCharacter = manager.MainCharacter;
                return cachedPlayerCharacter;
            }
            CharacterMainControl[] candidates = GameObject.FindObjectsOfType<CharacterMainControl>();
            for (int i = 0; i < candidates.Length; i++)
            {
                CharacterMainControl candidate = candidates[i];
                if (candidate == null) continue;
                try
                {
                    if (candidate.Team == Teams.player)
                    {
                        cachedPlayerCharacter = candidate;
                        return cachedPlayerCharacter;
                    }
                }
                catch
                {
                    // ignore
                }
            }
            return null;
        }
        private bool IsHostileEnemy(CharacterMainControl enemy)
        {
            if (enemy == null) return false;
            try
            {
                if (enemy.Team == Teams.player) return false;
            }
            catch
            {
                // ignore missing team info
            }
            string name = enemy.name;
            if (!string.IsNullOrEmpty(name))
            {
                string lower = name.ToLowerInvariant();
                for (int i = 0; i < FriendlyKeywords.Length; i++)
                {
                    if (lower.Contains(FriendlyKeywords[i]))
                    {
                        return false;
                    }
                }
            }
            return true;
        }
        private float GetElementFactorMultiplier(EnemyStatScaling scaling, int index)
        {
            switch (index)
            {
                case 0: return scaling.elementPhysical;
                case 1: return scaling.elementFire;
                case 2: return scaling.elementPoison;
                case 3: return scaling.elementElectricity;
                case 4: return scaling.elementSpace;
                case 5: return scaling.elementGhost;
                default: return 1f;
            }
        }
        private string T(string zh, string en)
        {
            return useEnglish ? en : zh;
        }
        private void ShowDifficultyChangeBubble(MapDifficulty difficulty)
        {
            string msg = string.Format(
                T("\u7a81\u56f4\u96be\u5ea6: {0}", "Raid difficulty: {0}"),
                GetDifficultyDisplayName(difficulty));
            ShowPlayerBubble(msg, 3f);
        }
        private void ShowNotification(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Debug.Log("[ZHENGYI] " + message);
        }
        private void ShowPlayerBubble(string message, float duration = 3f)
        {
            ShowBubble(GetPlayerAnchor(), message, duration);
        }
        private Transform GetPlayerAnchor()
        {
            LevelManager level = LevelManager.Instance;
            return level?.MainCharacter?.transform;
        }
        private void ShowBubble(Transform anchor, string message, float duration = 3f)
        {
            if (anchor == null || string.IsNullOrEmpty(message)) return;
            try
            {
                if (dialogueBubbleShowMethod == null)
                {
                    dialogueBubbleShowMethod = typeof(DialogueBubblesManager).GetMethod("Show", BindingFlags.Static | BindingFlags.Public);
                }
                dialogueBubbleShowMethod?.Invoke(null, new object[] { message, anchor, -1f, false, false, 20f, duration });
            }
            catch
            {
            }
        }
        private static class ThrowableFuseState
        {
            private static int pendingTypeId;
            private static float pendingCharge;
            public static void Clear()
            {
                pendingTypeId = 0;
                pendingCharge = 0f;
            }
            public static void Set(int typeId, float charge)
            {
                pendingTypeId = typeId;
                pendingCharge = Mathf.Max(0f, charge);
            }
            public static int GetTypeId() => pendingTypeId;
            public static float GetCharge() => pendingCharge;
        }
        private static class ThrowableInputPatch
        {
            public static void Apply(Harmony harmony)
            {
                MethodInfo startAim = AccessTools.Method(typeof(InputManager), "StartItemSkillAim");
                if (startAim != null)
                {
                    try
                    {
                        harmony.Patch(startAim, postfix: new HarmonyMethod(typeof(ThrowableInputPatch), nameof(OnStartItemSkillAim)));
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[ZHENGYI][ThrowableFuse] StartItemSkillAim patch failed: " + ex.Message);
                    }
                }
                MethodInfo setAimType = AccessTools.Method(typeof(InputManager), "SetAimType", new[] { typeof(AimTypes) });
                if (setAimType != null)
                {
                    try
                    {
                        harmony.Patch(setAimType, postfix: new HarmonyMethod(typeof(ThrowableInputPatch), nameof(OnSetAimType)));
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[ZHENGYI][ThrowableFuse] SetAimType patch failed: " + ex.Message);
                    }
                }
            }
            private static void OnStartItemSkillAim(InputManager __instance)
            {
                ThrowableFuseRuntime runtime = FuseRuntime;
                if (runtime == null || !runtime.Enabled)
                {
                    return;
                }
                EnsureTrackerExists();
                if (!IsGrenadeAimActive(__instance))
                {
                    return;
                }
                float readyTime = 0f;
                float fuseTime = runtime.DefaultFuseSeconds;
                try
                {
                    CharacterMainControl control = __instance?.characterMainControl;
                    SkillBase runningSkill = control?.skillAction?.CurrentRunningSkill;
                    Skill_Grenade grenadeSkill = runningSkill as Skill_Grenade;
                    if (grenadeSkill == null)
                    {
                        return;
                    }
                    try
                    {
                        readyTime = grenadeSkill.SkillContext.skillReadyTime;
                    }
                    catch
                    {
                        readyTime = 0f;
                    }
                    if (grenadeSkill.fromItem == null)
                    {
                        Debug.LogWarning("[ZHENGYI][ThrowableFuse] Missing grenade item; fallback to vanilla behaviour.");
                        return;
                    }
                    int typeId = grenadeSkill.fromItem.TypeID;
                    if (!runtime.IsAllowed(typeId))
                    {
                        return;
                    }
                    fuseTime = runtime.GetFuseForType(typeId);
                    ThrowableChargeTracker.Instance?.BeginTracking(fuseTime, readyTime);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] StartItemSkillAim inspect failed: " + ex.Message);
                }
            }
            private static void OnSetAimType(AimTypes aimType)
            {
                if (aimType == AimTypes.handheldSkill) return;
                ThrowableChargeTracker.Instance?.CancelTracking();
            }
            private static void EnsureTrackerExists()
            {
                if (ThrowableChargeTracker.Instance != null) return;
                GameObject trackerHost = new GameObject("ThrowableChargeTracker");
                trackerHost.AddComponent<ThrowableChargeTracker>();
            }
            private static bool IsGrenadeAimActive(InputManager manager)
            {
                if (manager == null) return false;
                if (!InputManager.InputActived) return false;
                CharacterMainControl control = manager.characterMainControl;
                if (control?.skillAction == null || !control.skillAction.Running) return false;
                return control.skillAction.CurrentRunningSkill is Skill_Grenade;
            }
        }
        private static class ThrowableReleasePatch
        {
            public static void Apply(Harmony harmony)
            {
                MethodInfo onRelease = AccessTools.Method(typeof(Skill_Grenade), "OnRelease");
                if (onRelease == null)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] Skill_Grenade.OnRelease not found");
                    return;
                }
                try
                {
                    harmony.Patch(onRelease,
                        prefix: new HarmonyMethod(typeof(ThrowableReleasePatch), nameof(Prefix)),
                        postfix: new HarmonyMethod(typeof(ThrowableReleasePatch), nameof(Postfix)));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] OnRelease patch failed: " + ex.Message);
                }
            }
            private static void Prefix(Skill_Grenade __instance)
            {
                ThrowableFuseState.Clear();
                ThrowableFuseRuntime runtime = FuseRuntime;
                if (runtime == null || !runtime.Enabled) return;
                if (__instance?.fromItem == null) return;
                int typeId = __instance.fromItem.TypeID;
                if (!runtime.IsAllowed(typeId)) return;
                float charge = 0f;
                if (ThrowableChargeTracker.Instance != null && ThrowableChargeTracker.Instance.IsTracking)
                {
                    charge = ThrowableChargeTracker.Instance.GetCurrentChargeDuration();
                }
                ThrowableFuseState.Set(typeId, charge);
            }
            private static void Postfix()
            {
                ThrowableChargeTracker.Instance?.FinishTracking();
            }
        }
        private static class ThrowableLaunchPatch
        {
            public static void Apply(Harmony harmony)
            {
                MethodInfo launch = AccessTools.Method(typeof(Grenade), "Launch");
                if (launch == null)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] Grenade.Launch not found");
                    return;
                }
                try
                {
                    harmony.Patch(launch,
                        prefix: new HarmonyMethod(typeof(ThrowableLaunchPatch), nameof(Prefix)),
                        postfix: new HarmonyMethod(typeof(ThrowableLaunchPatch), nameof(Postfix)));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] Launch patch failed: " + ex.Message);
                }
            }
            private static void Prefix(Grenade __instance)
            {
                if (__instance == null) return;
                ThrowableFuseRuntime runtime = FuseRuntime;
                if (runtime == null || !runtime.Enabled) return;
                if (__instance.GetComponent<ThrowableFuseBehaviour>() != null) return;
                int pendingType = ThrowableFuseState.GetTypeId();
                if (pendingType == 0 || !runtime.IsAllowed(pendingType))
                {
                    ThrowableFuseState.Clear();
                    return;
                }
                float pendingCharge = ThrowableFuseState.GetCharge();
                float configuredFuse = runtime.GetFuseForType(pendingType);
                ThrowableFuseBehaviour behaviour = __instance.gameObject.AddComponent<ThrowableFuseBehaviour>();
                behaviour.MaxTimer = configuredFuse;
                behaviour.Initialize(pendingCharge, runtime.MinimalFuseSeconds);
                ThrowableFuseState.Clear();
            }
            private static void Postfix(Grenade __instance)
            {
                __instance?.GetComponent<ThrowableFuseBehaviour>()?.OnThrown();
            }
        }
        private static class ThrowableUpdatePatch
        {
            public static void Apply(Harmony harmony)
            {
                MethodInfo update = AccessTools.Method(typeof(Grenade), "Update");
                if (update == null)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] Grenade.Update not found");
                    return;
                }
                try
                {
                    harmony.Patch(update, prefix: new HarmonyMethod(typeof(ThrowableUpdatePatch), nameof(Prefix)));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI][ThrowableFuse] Update patch failed: " + ex.Message);
                }
            }
            private static bool Prefix(Grenade __instance)
            {
                if (__instance == null) return true;
                return __instance.GetComponent<ThrowableFuseBehaviour>() == null;
            }
        }
        private static class WorkshopRepairSystem
        {
            private const string ToggleRowName = "ZHENGYI_WorkshopToggle";
            private const int WeaponMaterialId = 4220020;
            private const int ArmorMaterialId = 4220021;
            private const float PriceMultiplier = 2f;
            private const int MaintenanceCoinCost = 4000;
            private const float MaintenanceRestoreFraction = 0.5f;
            private static readonly Color WorkshopButtonColor = new Color(0.78f, 0.62f, 0.33f, 1f);
            private static readonly Dictionary<int, Cost> CostCache = new Dictionary<int, Cost>();
            private static MethodInfo repairMethod;
            private static MethodInfo refreshSelectedItemInfoMethod;
            private static Sprite toggleCheckmarkSprite;
            private static Sprite toggleBackgroundSprite;
            private static Toggle workshopToggle;
            private static TextMeshProUGUI consumeStatusText;
            private static Image consumeIconImage;
            private static TextMeshProUGUI consumeAmountText;
            private static bool priceTextConfigured;
            private static readonly string[] ArmorTagCandidates = { "Armor", "armor", "Helmat", "Helmet", "FaceMask" };
            private enum MaintenanceCategory { None, Weapon, Armor }
            public static void Apply(Harmony harmony)
            {
                if (harmony == null) return;
                Type repairView = typeof(ItemRepairView);
                harmony.Patch(AccessTools.Method(repairView, "Awake"),
                    prefix: new HarmonyMethod(typeof(WorkshopRepairSystem), nameof(ItemRepairViewAwakePrefix)));
                harmony.Patch(AccessTools.Method(repairView, "Repair"),
                    prefix: new HarmonyMethod(typeof(WorkshopRepairSystem), nameof(RepairPrefix)),
                    postfix: new HarmonyMethod(typeof(WorkshopRepairSystem), nameof(RepairPostfix)));
                harmony.Patch(AccessTools.Method(repairView, "RepairItems"),
                    prefix: new HarmonyMethod(typeof(WorkshopRepairSystem), nameof(RepairItemsPrefix)));
                MethodInfo refreshInfo = AccessTools.Method(repairView, "RefreshSelectedItemInfo");
                if (refreshInfo != null)
                {
                    harmony.Patch(refreshInfo,
                        postfix: new HarmonyMethod(typeof(WorkshopRepairSystem), nameof(RefreshSelectedItemInfoPostfix)));
                }
                Type repairAllPanelType = typeof(ItemRepair_RepairAllPanel);
                Type refreshHelper = AccessTools.Inner(repairAllPanelType, "<>c");
                MethodInfo filterMethod = refreshHelper != null ? AccessTools.Method(refreshHelper, "<Refresh>b__17_0") : null;
                if (filterMethod != null)
                {
                    harmony.Patch(filterMethod,
                        prefix: new HarmonyMethod(typeof(WorkshopRepairSystem), nameof(RepairAllFilterPrefix)));
                }
                refreshSelectedItemInfoMethod = refreshInfo;
            }
            public static void ClearCache()
            {
                CostCache.Clear();
                priceTextConfigured = false;
            }
            private static void EnsureToggleGraphics()
            {
                if (toggleCheckmarkSprite != null && toggleBackgroundSprite != null) return;
                Sprite[] sprites = Resources.FindObjectsOfTypeAll<Sprite>();
                if (sprites == null) return;
                if (toggleCheckmarkSprite == null)
                {
                    toggleCheckmarkSprite = sprites.FirstOrDefault(s => s != null && s.name == "Yes");
                }
                if (toggleBackgroundSprite == null)
                {
                    toggleBackgroundSprite = sprites.FirstOrDefault(s => s != null && s.name == "Rect16");
                }
            }
            private static void ItemRepairViewAwakePrefix(ItemRepairView __instance)
            {
                if (__instance == null) return;
                Transform root = __instance.transform?.Find("Content/VertLayout/Operation");
                if (root == null) return;
                Transform existingRow = root.Find(ToggleRowName);
                if (existingRow == null)
                {
                    EnsureToggleGraphics();
                    existingRow = CreateWorkshopRow(__instance, root);
                }
                else
                {
                    RebindWorkshopRow(existingRow);
                }
                RefreshWorkshopToggleState();
                ApplyRepairButtonTheme(__instance);
                ConfigurePriceText(__instance);
                bool maintenanceActive = Enabled;
                SetMaintenanceButtonVisibility(__instance, maintenanceActive);
                SetVanillaRepairTextVisibility(__instance, !maintenanceActive);
                ToggleRepairAllPanel(__instance, maintenanceActive);
                if (!maintenanceActive)
                {
                    ResetMaintenanceDisplay(__instance, Localize("\u542f\u7528\u88c5\u5907\u7ef4\u4fdd", "Enable equipment maintenance"));
                }
            }
            private static Transform CreateWorkshopRow(ItemRepairView view, Transform parent)
            {
                GameObject rowObj = new GameObject(ToggleRowName, typeof(RectTransform));
                rowObj.transform.SetParent(parent, false);
                HorizontalLayoutGroup layout = rowObj.AddComponent<HorizontalLayoutGroup>();
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.spacing = 10f;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
                workshopToggle = CreateWorkshopToggle(rowObj.transform);
                workshopToggle.onValueChanged.AddListener(isOn => OnToggleChanged(view, isOn));
                consumeStatusText = CreateStatusLabel(rowObj.transform);
                consumeIconImage = CreateMaterialIcon(rowObj.transform);
                consumeAmountText = CreateAmountLabel(rowObj.transform);
                consumeIconImage.gameObject.SetActive(false);
                consumeAmountText.gameObject.SetActive(false);
                return rowObj.transform;
            }
            private static void RebindWorkshopRow(Transform row)
            {
                if (row == null) return;
                workshopToggle = row.GetComponentInChildren<Toggle>(true);
                Transform label = row.Find("Label");
                if (label != null)
                {
                    consumeStatusText = label.GetComponent<TextMeshProUGUI>();
                }
                Transform icon = row.Find("MaterialIcon");
                if (icon != null)
                {
                    consumeIconImage = icon.GetComponent<Image>();
                }
                Transform amount = row.Find("AmountLabel");
                if (amount != null)
                {
                    consumeAmountText = amount.GetComponent<TextMeshProUGUI>();
                }
            }
            private static void ApplyRepairButtonTheme(ItemRepairView view)
            {
                if (view == null) return;
                try
                {
                    Button button = Traverse.Create(view).Field("repairButton").GetValue<Button>();
                    if (button == null) return;
                    Image background = button.GetComponent<Image>();
                    if (background != null)
                    {
                        background.color = WorkshopButtonColor;
                    }
                    ColorBlock colors = button.colors;
                    colors.normalColor = WorkshopButtonColor;
                    colors.highlightedColor = WorkshopButtonColor * 1.05f;
                    colors.pressedColor = WorkshopButtonColor * 0.85f;
                    colors.selectedColor = WorkshopButtonColor;
                    button.colors = colors;
                }
                catch
                {
                }
            }
            private static void ConfigurePriceText(ItemRepairView view)
            {
                if (priceTextConfigured || view == null) return;
                try
                {
                    TextMeshProUGUI priceText = Traverse.Create(view).Field("repairPriceText").GetValue<TextMeshProUGUI>();
                    if (priceText == null) return;
                    RectTransform rect = priceText.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    priceText.alignment = TextAlignmentOptions.Center;
                    priceText.enableWordWrapping = true;
                    priceTextConfigured = true;
                }
                catch
                {
                }
            }
            private static void ToggleRepairAllPanel(ItemRepairView view, bool maintenanceActive)
            {
                if (view == null) return;
                try
                {
                    ItemRepair_RepairAllPanel panel = Traverse.Create(view).Field("repairAllPanel").GetValue<ItemRepair_RepairAllPanel>();
                    if (panel != null && panel.gameObject != null)
                    {
                        panel.gameObject.SetActive(!maintenanceActive);
                    }
                }
                catch
                {
                }
            }
            private static void SetMaintenanceButtonVisibility(ItemRepairView view, bool show)
            {
                if (view == null) return;
                try
                {
                    FadeGroup buttonGroup = Traverse.Create(view).Field("repairButtonFadeGroup").GetValue<FadeGroup>();
                    FadeGroup placeholderGroup = Traverse.Create(view).Field("placeHolderFadeGroup").GetValue<FadeGroup>();
                    UpdateButtonLabel(view, show);
                    if (buttonGroup != null)
                    {
                        buttonGroup.gameObject.SetActive(true);
                        if (show)
                        {
                            buttonGroup.Show();
                        }
                        else
                        {
                            buttonGroup.Hide();
                        }
                    }
                    if (placeholderGroup != null)
                    {
                        placeholderGroup.gameObject.SetActive(!show);
                    }
                }
                catch
                {
                }
            }
            private static void SetVanillaRepairTextVisibility(ItemRepairView view, bool visible)
            {
                if (view == null) return;
                try
                {
                    TextMeshProUGUI vanillaText = Traverse.Create(view).Field("durabilityText").GetValue<TextMeshProUGUI>();
                    if (vanillaText != null)
                    {
                        vanillaText.gameObject.SetActive(visible);
                    }
                }
                catch
                {
                }
            }
            private static void DisableMaintenanceButton(ItemRepairView view)
            {
                if (view == null) return;
                try
                {
                    Button button = Traverse.Create(view).Field("repairButton").GetValue<Button>();
                    if (button != null)
                    {
                        button.interactable = false;
                    }
                }
                catch
                {
                }
            }
            private static void UpdateButtonLabel(ItemRepairView view, bool maintenanceActive)
            {
                if (view == null) return;
                try
                {
                    Button button = Traverse.Create(view).Field("repairButton").GetValue<Button>();
                    TextMeshProUGUI priceText = Traverse.Create(view).Field("repairPriceText").GetValue<TextMeshProUGUI>();
                    if (button == null) return;
                    TextMeshProUGUI[] labels = button.GetComponentsInChildren<TextMeshProUGUI>(true);
                    if (labels == null) return;
                    string title = maintenanceActive ? Localize("\u88c5\u5907\u7ef4\u4fdd", "Maintenance") : Localize("\u7ef4\u4fee", "Repair");
                    for (int i = 0; i < labels.Length; i++)
                    {
                        TextMeshProUGUI label = labels[i];
                        if (label == null || (priceText != null && label == priceText)) continue;
                        label.text = title;
                        break;
                    }
                }
                catch
                {
                }
            }
            private static Toggle CreateWorkshopToggle(Transform parent)
            {
                GameObject toggleObj = new GameObject("Toggle", typeof(RectTransform), typeof(Toggle), typeof(LayoutElement));
                toggleObj.transform.SetParent(parent, false);
                LayoutElement layout = toggleObj.GetComponent<LayoutElement>();
                layout.preferredWidth = 45f;
                layout.preferredHeight = 45f;
                layout.flexibleWidth = 0f;
                layout.flexibleHeight = 0f;
                Toggle toggle = toggleObj.GetComponent<Toggle>();
                GameObject background = new GameObject("Background", typeof(RectTransform), typeof(Image));
                background.transform.SetParent(toggleObj.transform, false);
                RectTransform bgRect = background.GetComponent<RectTransform>();
                bgRect.sizeDelta = new Vector2(45f, 45f);
                Image bgImage = background.GetComponent<Image>();
                if (toggleBackgroundSprite != null)
                {
                    bgImage.sprite = toggleBackgroundSprite;
                }
                bgImage.color = Color.black;
                toggle.targetGraphic = bgImage;
                GameObject checkmark = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
                checkmark.transform.SetParent(toggleObj.transform, false);
                RectTransform ckRect = checkmark.GetComponent<RectTransform>();
                ckRect.sizeDelta = new Vector2(45f, 45f);
                Image ckImage = checkmark.GetComponent<Image>();
                if (toggleCheckmarkSprite != null)
                {
                    ckImage.sprite = toggleCheckmarkSprite;
                }
                ckImage.color = new Color(0.35f, 0.86f, 0.35f, 1f);
                toggle.graphic = ckImage;
                return toggle;
            }
            private static TextMeshProUGUI CreateStatusLabel(Transform parent)
            {
                GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObj.transform.SetParent(parent, false);
                TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
                label.enableAutoSizing = true;
                label.fontSizeMin = 26f;
                label.fontSizeMax = 40f;
                label.color = Color.white;
                label.text = Localize("\u542f\u7528\u88c5\u5907\u7ef4\u4fdd", "Enable equipment maintenance");
                return label;
            }
            private static Image CreateMaterialIcon(Transform parent)
            {
                GameObject iconObj = new GameObject("MaterialIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                iconObj.transform.SetParent(parent, false);
                LayoutElement layout = iconObj.GetComponent<LayoutElement>();
                layout.preferredWidth = 45f;
                layout.preferredHeight = 45f;
                layout.flexibleWidth = 0f;
                layout.flexibleHeight = 0f;
                iconObj.SetActive(false);
                return iconObj.GetComponent<Image>();
            }
            private static TextMeshProUGUI CreateAmountLabel(Transform parent)
            {
                GameObject amountObj = new GameObject("AmountLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                amountObj.transform.SetParent(parent, false);
                TextMeshProUGUI text = amountObj.GetComponent<TextMeshProUGUI>();
                text.enableAutoSizing = true;
                text.fontSizeMin = 25f;
                text.fontSizeMax = 38f;
                text.color = Color.white;
                amountObj.SetActive(false);
                return text;
            }
            private static void RefreshWorkshopToggleState()
            {
                if (workshopToggle == null) return;
                workshopToggle.SetIsOnWithoutNotify(Enabled);
            }
            private static void OnToggleChanged(ItemRepairView view, bool isOn)
            {
                if (instance?.modConfig == null) return;
                if (instance.modConfig.enableWorkshopRepair == isOn)
                {
                    RefreshAfterToggle(view);
                    return;
                }
                instance.modConfig.enableWorkshopRepair = isOn;
                ClearCache();
                RefreshAfterToggle(view);
            }
            private static void RefreshAfterToggle(ItemRepairView view)
            {
                RefreshWorkshopToggleState();
                InvokeRefreshSelectedItemInfo(view);
                RefreshRepairAllPanel(view);
                bool maintenanceActive = Enabled;
                SetMaintenanceButtonVisibility(view, maintenanceActive);
                SetVanillaRepairTextVisibility(view, !maintenanceActive);
                ToggleRepairAllPanel(view, maintenanceActive);
            }
            private static void RefreshRepairAllPanel(ItemRepairView view)
            {
                if (view == null) return;
                try
                {
                    ItemRepair_RepairAllPanel panel = Traverse.Create(view).Field("repairAllPanel").GetValue<ItemRepair_RepairAllPanel>();
                    if (panel != null)
                    {
                        Traverse.Create(panel).Method("Refresh", Array.Empty<object>())?.GetValue();
                    }
                }
                catch
                {
                }
            }
            private static bool RepairAllFilterPrefix(Item e, ref bool __result)
            {
                if (!Enabled) return true;
                __result = e != null && e.Durability < e.MaxDurability;
                return false;
            }
            private static void SetConsumeStatus(string message)
            {
                if (consumeStatusText == null) return;
                consumeStatusText.text = message ?? string.Empty;
            }
            private static void ApplyConsumptionUi(ItemRepairView view, Item item, Cost cost, int coinCost, float restoreAmount, MaintenanceCategory category)
            {
                ItemRepairView targetView = view ?? ItemRepairView.Instance;
                TextMeshProUGUI priceText = targetView != null ? Traverse.Create(targetView).Field("repairPriceText").GetValue<TextMeshProUGUI>() : null;
                if (priceText != null)
                {
                    int percent = Mathf.RoundToInt(MaintenanceRestoreFraction * 100f);
                    string header = category == MaintenanceCategory.Armor
                        ? Localize("\u6d88\u8017 \u62a4\u7532\u7ef4\u4fdd\u6750\u6599 x1", "Consume Armor Maintenance Kit x1")
                        : Localize("\u6d88\u8017 \u6b66\u5668\u7ef4\u4fdd\u5de5\u5177\u5305 x1", "Consume Weapon Repair Kit x1");
                    string effect = restoreAmount > 0f
                        ? string.Format(Localize("\u6062\u590d\u6700\u5927\u8010\u4e45\u4e0a\u9650 {0}% (\u7ea6 +{1:0.0})", "Restore {0}% cap (~+{1:0.0})"), percent, restoreAmount)
                        : Localize("\u65e0\u9700\u7ef4\u4fdd", "No maintenance needed");
                    string coins = string.Format(Localize("{0} \u91d1\u5e01", "{0} Coins"), Mathf.Max(0, coinCost));
                    priceText.text = string.Concat(header, "\n", effect, "\n", coins);
                }
                bool hasItems = cost.items != null && cost.items.Length > 0 && cost.items[0].amount > 0;
                if (!hasItems)
                {
                    SetConsumeStatus(Localize("\u65e0\u9700\u989d\u5916\u6750\u6599", "No additional materials required"));
                    HideConsumeIcon();
                    HideAmountText();
                    return;
                }
                var entry = cost.items[0];
                string materialName = instance?.GetItemDisplayName(entry.id) ?? ("ID " + entry.id);
                SetConsumeStatus(string.Format(Localize("\u9700\u8981 {0}", "Requires {0}"), materialName));
                ShowConsumeIcon(entry.id);
                ShowAmountText("x " + entry.amount);
            }
            private static void ResetMaintenanceDisplay(ItemRepairView view, string message = null)
            {
                if (view == null) return;
                try
                {
                    FadeGroup placeholderGroup = Traverse.Create(view).Field("placeHolderFadeGroup").GetValue<FadeGroup>();
                    if (placeholderGroup != null)
                    {
                        placeholderGroup.gameObject.SetActive(true);
                        placeholderGroup.Show();
                    }
                    TextMeshProUGUI priceText = Traverse.Create(view).Field("repairPriceText").GetValue<TextMeshProUGUI>();
                    if (priceText != null)
                    {
                        priceText.text = message ?? Localize("\u8bf7\u9009\u62e9\u9700\u7ef4\u4fdd\u7684\u88c5\u5907", "Select equipment for maintenance");
                    }
                }
                catch
                {
                }
                HideConsumeIcon();
                HideAmountText();
                DisableMaintenanceButton(view);
            }
            private static int GetWorkshopPrice(Item item)
            {
                if (item == null) return 0;
                return MaintenanceCoinCost;
            }
            private static void ApplyRestoration(Item item)
            {
                if (item == null) return;
                if (RequiresWeaponMaterial(item))
                {
                    RestoreDurabilityCap(item, Localize("\u6b66\u5668\u7ef4\u4fdd +{0:0.0}", "Weapon cap +{0:0.0}"));
                }
                else if (RequiresArmorMaterial(item))
                {
                    RestoreDurabilityCap(item, Localize("\u62a4\u7532\u7ef4\u4fdd +{0:0.0}", "Armor cap +{0:0.0}"));
                }
            }
            private static float GetLostCapacity(Item item)
            {
                if (item == null) return 0f;
                return Mathf.Max(0f, item.MaxDurability - item.MaxDurabilityWithLoss);
            }
            private static bool IsAtRepairableCap(Item item)
            {
                if (item == null) return false;
                float repairable = item.MaxDurabilityWithLoss;
                if (repairable <= 0f) return false;
                return item.Durability >= repairable - 0.01f;
            }
            private static bool ShouldPerformWeaponMaintenance(Item item)
            {
                if (!Enabled || item == null) return false;
                if (!RequiresWeaponMaterial(item)) return false;
                if (GetLostCapacity(item) <= 0.01f) return false;
                return IsAtRepairableCap(item);
            }
            private static bool ShouldPerformArmorMaintenance(Item item)
            {
                if (!Enabled || item == null) return false;
                if (!RequiresArmorMaterial(item)) return false;
                if (GetLostCapacity(item) <= 0.01f) return false;
                return IsAtRepairableCap(item);
            }
            private static bool ShouldPerformMaintenance(Item item)
            {
                switch (GetMaintenanceCategory(item))
                {
                    case MaintenanceCategory.Weapon:
                        return ShouldPerformWeaponMaintenance(item);
                    case MaintenanceCategory.Armor:
                        return ShouldPerformArmorMaintenance(item);
                    default:
                        return false;
                }
            }
            private static void RestoreDurabilityCap(Item item, string bubbleFormat)
            {
                if (item == null) return;
                float maxDurability = item.MaxDurability;
                if (maxDurability <= 0f) return;
                float repairable = item.MaxDurabilityWithLoss;
                float lostCapacity = Mathf.Max(0f, maxDurability - repairable);
                if (lostCapacity <= 0.01f) return;
                float restoreAmount = lostCapacity * MaintenanceRestoreFraction;
                float newCap = Mathf.Min(maxDurability, repairable + restoreAmount);
                float newLossFraction = Mathf.Clamp01((maxDurability - newCap) / maxDurability);
                item.DurabilityLoss = newLossFraction;
                item.Durability = Mathf.Min(item.Durability, newCap);
                if (!string.IsNullOrEmpty(bubbleFormat))
                {
                    instance?.ShowPlayerBubble(string.Format(bubbleFormat, restoreAmount), 3f);
                }
            }
            private static void ShowConsumeIcon(int itemId)
            {
                if (consumeIconImage == null) return;
                object spawned = instance?.InstantiateItemByTypeId(itemId);
                Item item = spawned as Item;
                if (item != null && item.Icon != null)
                {
                    consumeIconImage.sprite = item.Icon;
                    consumeIconImage.gameObject.SetActive(true);
                }
                else
                {
                    consumeIconImage.gameObject.SetActive(false);
                }
                if (spawned != null)
                {
                    instance?.DestroyItemObject(spawned);
                }
            }
            private static void HideConsumeIcon()
            {
                if (consumeIconImage == null) return;
                consumeIconImage.gameObject.SetActive(false);
            }
            private static void ShowAmountText(string text)
            {
                if (consumeAmountText == null) return;
                consumeAmountText.text = text ?? string.Empty;
                consumeAmountText.gameObject.SetActive(true);
            }
            private static void HideAmountText()
            {
                if (consumeAmountText == null) return;
                consumeAmountText.gameObject.SetActive(false);
            }
            private static string Localize(string zh, string en)
            {
                return instance?.T(zh, en) ?? zh;
            }
            private static bool Enabled => instance != null && instance.modConfig != null && instance.modConfig.enableWorkshopRepair;
            private static bool RepairPrefix(Item item, ref bool prepaied)
            {
                if (!Enabled || item == null || prepaied) return true;
                MaintenanceCategory category = GetMaintenanceCategory(item);
                if (category == MaintenanceCategory.None) return true;
                if (GetLostCapacity(item) <= 0.01f) return true;
                if (!IsAtRepairableCap(item))
                {
                    string msg = string.Format(Localize("\u8bf7\u5148\u5c06{0}\u4fee\u590d\u81f3\u5f53\u524d\u4e0a\u9650\uff0c\u518d\u6267\u884c\u88c5\u5907\u7ef4\u4fdd", "Repair the {0} to its current cap before running maintenance."), GetCategoryDisplayName(category));
                    instance?.ShowNotification(msg);
                    return false;
                }
                Cost materials = GetCost(item);
                int coinCost = GetWorkshopPrice(item);
                if (coinCost <= 0 || !TrySpendWorkshopCost(coinCost, materials))
                {
                    instance?.ShowNotification(Localize("\u6750\u6599\u4e0d\u8db3\u6216\u91d1\u5e01\u4e0d\u8db3\uff0c\u65e0\u6cd5\u7ef4\u4fee", "Not enough materials or coins to repair"));
                    return false;
                }
                prepaied = true;
                return true;
            }
            private static bool RepairItemsPrefix(List<Item> itemsToRepair)
            {
                if (!Enabled) return true;
                if (itemsToRepair == null || itemsToRepair.Count == 0) return false;
                List<Item> eligible = itemsToRepair.Where(ShouldPerformMaintenance).ToList();
                if (eligible.Count == 0)
                {
                    instance?.ShowNotification(Localize("\u5f53\u524d\u6ca1\u6709\u7b26\u5408\u88c5\u5907\u7ef4\u4fdd\u6761\u4ef6\u7684\u88c5\u5907", "No equipment is eligible for maintenance right now."));
                    return false;
                }
                Cost total = BuildAggregateCost(eligible);
                if (!EconomyManager.Pay(total, true, true))
                {
                    instance?.ShowNotification(Localize("\u6750\u6599\u6216\u8d44\u91d1\u4e0d\u8db3\uff0c\u6279\u91cf\u7ef4\u4fdd\u5931\u8d25", "Not enough materials or funds to run maintenance on selected equipment"));
                    return false;
                }
                if (repairMethod == null)
                {
                    repairMethod = AccessTools.Method(typeof(ItemRepairView), "Repair");
                }
                if (repairMethod == null) return true;
                foreach (Item item in eligible)
                {
                    repairMethod.Invoke(ItemRepairView.Instance, new object[] { item, true });
                }
                return false;
            }
            private static void RefreshSelectedItemInfoPostfix(ItemRepairView __instance, ref TextMeshProUGUI ___willLoseDurabilityText)
            {
                if (___willLoseDurabilityText == null) return;
                ToggleRepairAllPanel(__instance, Enabled);
                SetVanillaRepairTextVisibility(__instance, !Enabled);
                if (!Enabled)
                {
                    SetMaintenanceButtonVisibility(__instance, false);
                    SetConsumeStatus(Localize("\u542f\u7528\u88c5\u5907\u7ef4\u4fdd", "Enable equipment maintenance"));
                    ResetMaintenanceDisplay(__instance, Localize("\u542f\u7528\u88c5\u5907\u7ef4\u4fdd", "Enable equipment maintenance"));
                    return;
                }
                Item selectedItem = ItemUIUtilities.SelectedItem;
                if (selectedItem == null)
                {
                    SetConsumeStatus(Localize("\u9009\u62e9\u9700\u8981\u7ef4\u4fee\u7684\u7269\u54c1", "Select an item to repair"));
                    ___willLoseDurabilityText.text = string.Empty;
                    SetMaintenanceButtonVisibility(__instance, false);
                    ResetMaintenanceDisplay(__instance);
                    return;
                }
                MaintenanceCategory category = GetMaintenanceCategory(selectedItem);
                if (category == MaintenanceCategory.None)
                {
                    string msg = Localize("\u4ec5\u652f\u6301\u6b66\u5668\u6216\u62a4\u7532\u7ef4\u4fdd", "Only weapons or armors can be maintained");
                    SetConsumeStatus(msg);
                    ResetMaintenanceDisplay(__instance, msg);
                    return;
                }
                float originalMax = selectedItem.MaxDurability;
                float repairableMax = selectedItem.MaxDurabilityWithLoss;
                float lostCapacity = Mathf.Max(0f, originalMax - repairableMax);
                float restoreAmount = lostCapacity * MaintenanceRestoreFraction;
                if (restoreAmount > 0f)
                {
                    ___willLoseDurabilityText.text = string.Format(Localize("\u6062\u590d\u8010\u4e45\u4e0a\u9650 +{0:0.0}", "Restore cap +{0:0.0}"), restoreAmount);
                }
                else
                {
                    ___willLoseDurabilityText.text = string.Empty;
                }
                Cost cost = GetCost(selectedItem);
                int price = GetWorkshopPrice(selectedItem);
                bool canRestore = price > 0 && (category == MaintenanceCategory.Weapon ? ShouldPerformWeaponMaintenance(selectedItem) : ShouldPerformArmorMaintenance(selectedItem));
                Button button = Traverse.Create(__instance).Field("repairButton").GetValue<Button>();
                GameObject noNeedIndicator = Traverse.Create(__instance).Field("noNeedToRepairIndicator").GetValue<GameObject>();
                if (button != null)
                {
                    button.interactable = canRestore;
                }
                if (noNeedIndicator != null)
                {
                    noNeedIndicator.SetActive(!canRestore);
                }
                SetMaintenanceButtonVisibility(__instance, true);
                if (lostCapacity <= 0.01f)
                {
                    string msg = string.Format(Localize("{0}\u65e0\u9700\u7ef4\u4fdd", "{0} has no loss to restore"), GetCategoryDisplayName(category));
                    SetConsumeStatus(msg);
                    ResetMaintenanceDisplay(__instance, msg);
                    return;
                }
                if (!IsAtRepairableCap(selectedItem))
                {
                    string msg = string.Format(Localize("\u8bf7\u5148\u4f7f\u7528\u666e\u901a\u7ef4\u4fee\u5c06{0}\u56de\u590d\u81f3\u5f53\u524d\u4e0a\u9650", "Repair the {0} to its current cap first."), GetCategoryDisplayName(category));
                    SetConsumeStatus(msg);
                    ResetMaintenanceDisplay(__instance, msg);
                    return;
                }
                ApplyConsumptionUi(__instance, selectedItem, cost, price, restoreAmount, category);
            }
            private static Cost BuildAggregateCost(List<Item> items)
            {
                Dictionary<int, long> requirements = new Dictionary<int, long>();
                foreach (Item item in items)
                {
                    Cost cost = GetCost(item);
                    if (IsZero(cost)) continue;
                    var entry = cost.items[0];
                    if (requirements.TryGetValue(entry.id, out long amount))
                    {
                        requirements[entry.id] = amount + entry.amount;
                    }
                    else
                    {
                        requirements[entry.id] = entry.amount;
                    }
                }
                ValueTuple<int, long>[] entries = requirements.Select(kv => new ValueTuple<int, long>(kv.Key, kv.Value)).ToArray();
                long currency = 0;
                foreach (Item item in items)
                {
                    currency += GetWorkshopPrice(item);
                }
                return new Cost(currency, entries);
            }
            private static Cost GetCost(Item item)
            {
                if (item == null) return new Cost(0L);
                if (CostCache.TryGetValue(item.TypeID, out Cost cached))
                {
                    return cached;
                }
                Cost result;
                if (RequiresWeaponMaterial(item))
                {
                    result = BuildWeaponCost(item);
                }
                else if (RequiresArmorMaterial(item))
                {
                    result = BuildArmorCost(item);
                }
                else
                {
                    result = new Cost(0L);
                }
                CostCache[item.TypeID] = result;
                return result;
            }
            private static bool RequiresWeaponMaterial(Item item)
            {
                return HasTag(item, "Weapon");
            }
            private static bool RequiresArmorMaterial(Item item)
            {
                if (item?.Tags == null) return false;
                foreach (string keyword in ArmorTagCandidates)
                {
                    if (HasTag(item, keyword))
                    {
                        return true;
                    }
                }
                return false;
            }
            private static MaintenanceCategory GetMaintenanceCategory(Item item)
            {
                if (RequiresWeaponMaterial(item)) return MaintenanceCategory.Weapon;
                if (RequiresArmorMaterial(item)) return MaintenanceCategory.Armor;
                return MaintenanceCategory.None;
            }
            private static string GetCategoryDisplayName(MaintenanceCategory category)
            {
                switch (category)
                {
                    case MaintenanceCategory.Armor:
                        return instance?.T("\u62a4\u7532", "Armor") ?? "\u62a4\u7532";
                    case MaintenanceCategory.Weapon:
                        return instance?.T("\u6b66\u5668", "Weapon") ?? "\u6b66\u5668";
                    default:
                        return instance?.T("\u88c5\u5907", "Equipment") ?? "\u88c5\u5907";
                }
            }
            private static Cost BuildWeaponCost(Item item)
            {
                return new Cost(new[] { new ValueTuple<int, long>(WeaponMaterialId, 1L) });
            }
            private static Cost BuildArmorCost(Item item)
            {
                return new Cost(new[] { new ValueTuple<int, long>(ArmorMaterialId, 1L) });
            }
            private static bool TrySpendWorkshopCost(int coins, Cost materials)
            {
                if (coins <= 0 && IsZero(materials)) return true;
                ValueTuple<int, long>[] entries = CloneEntries(materials.items);
                try
                {
                    Cost payment;
                    if (coins > 0 && entries.Length > 0)
                    {
                        payment = new Cost(coins, entries);
                    }
                    else if (coins > 0)
                    {
                        payment = new Cost(coins);
                    }
                    else
                    {
                        payment = entries.Length > 0 ? new Cost(entries) : new Cost(0L);
                    }
                    return EconomyManager.Pay(payment, true, true);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ZHENGYI] TrySpendWorkshopCost failed: " + ex);
                    return false;
                }
            }
            internal static void InvokeRefreshSelectedItemInfo(ItemRepairView view = null)
            {
                ItemRepairView target = view ?? ItemRepairView.Instance;
                if (target == null)
                {
                    return;
                }
                try
                {
                    if (refreshSelectedItemInfoMethod == null)
                    {
                        refreshSelectedItemInfoMethod = AccessTools.Method(typeof(ItemRepairView), "RefreshSelectedItemInfo");
                    }
                    refreshSelectedItemInfoMethod?.Invoke(target, null);
                }
                catch
                {
                }
            }
            private static void RepairPostfix(Item item)
            {
                if (!Enabled || item == null) return;
                ApplyRestoration(item);
            }
            private static bool HasTag(Item item, string tag)
            {
                if (item?.Tags == null || string.IsNullOrEmpty(tag)) return false;
                foreach (object entry in item.Tags)
                {
                    string tagName;
                    if (entry is string s)
                    {
                        tagName = s;
                    }
                    else if (entry == null)
                    {
                        tagName = null;
                    }
                    else
                    {
                        tagName = entry.ToString();
                    }
                    if (string.IsNullOrEmpty(tagName)) continue;
                    if (string.Equals(tagName, tag, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                return false;
            }
            private static bool IsZero(Cost cost)
            {
                if (cost.money > 0) return false;
                if (cost.items == null || cost.items.Length == 0) return true;
                for (int i = 0; i < cost.items.Length; i++)
                {
                    if (cost.items[i].amount > 0)
                    {
                        return false;
                    }
                }
                return true;
            }
            private static ValueTuple<int, long>[] CloneEntries(Cost.ItemEntry[] source)
            {
                if (source == null || source.Length == 0) return Array.Empty<ValueTuple<int, long>>();
                var clone = new ValueTuple<int, long>[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    clone[i] = new ValueTuple<int, long>(source[i].id, source[i].amount);
                }
                return clone;
            }
            private static string Loc(string zh, string en)
            {
                if (instance == null) return zh;
                return instance.T(zh, en);
            }
        }
    }
    internal sealed class NightRampartEnvironmentController
    {
        private readonly ModBehaviour owner;
        private bool isNightModeEnabled;
        private bool isFogInitialized;
        private float fogDensity = 1f;
        private Color fogColor = Color.black;
        private float ambientIntensity = 0.35f;
        private float originalTimeScale = 60f;
        private const float NightTimeScale = 6f;
        private float lastTimeCheck;
        private const float TimeCheckInterval = 10f;
        private bool timeSynced;
        private string currentLabScene = string.Empty;
        private bool isInLabScene;
        private float lastLabCheckTime;
        private const float LabCheckInterval = 2f;
        private float lastEnvironmentCheck;
        private const float EnvironmentCheckInterval = 5f;
        public NightRampartEnvironmentController(ModBehaviour owner)
        {
            this.owner = owner;
        }
        public void SetNightModeEnabled(bool enabled)
        {
            if (enabled == isNightModeEnabled) return;
            isNightModeEnabled = enabled;
            if (enabled)
            {
                isFogInitialized = false;
                timeSynced = false;
                ApplyNightEnvironment();
                EnsureNightTime();
                SetTimeScale();
            }
            else
            {
                ResetEnvironment();
            }
        }
        public void OnSceneLoaded(Scene scene, LoadSceneMode mode, bool shouldEnable)
        {
            string sceneName = scene != null ? scene.name ?? string.Empty : string.Empty;
            bool wasLab = isInLabScene;
            isInLabScene = IsLabScene(sceneName);
            currentLabScene = sceneName;
            SetNightModeEnabled(shouldEnable);
            if (!isNightModeEnabled) return;
            if (isInLabScene != wasLab || !isFogInitialized)
            {
                owner.StartCoroutine(isInLabScene ? DelayedLabSceneInitialization(sceneName) : DelayedSceneInitialization(sceneName));
            }
        }
        public void Update()
        {
            if (!isNightModeEnabled) return;
            float now = Time.time;
            if (now - lastTimeCheck > TimeCheckInterval)
            {
                lastTimeCheck = now;
                SetTimeScale();
            }
            EnsureNightTime();
            if (isInLabScene && now - lastLabCheckTime > LabCheckInterval)
            {
                lastLabCheckTime = now;
                HandleLabSceneEnvironment();
            }
            if (now - lastEnvironmentCheck > EnvironmentCheckInterval)
            {
                lastEnvironmentCheck = now;
                CheckAndFixEnvironment();
            }
        }
        public void Dispose()
        {
            ResetEnvironment();
            timeSynced = false;
        }
        private IEnumerator DelayedLabSceneInitialization(string sceneName)
        {
            yield return new WaitForSeconds(2f);
            if (!isNightModeEnabled || !isInLabScene || !string.Equals(currentLabScene, sceneName, StringComparison.Ordinal))
            {
                yield break;
            }
            ApplyNightEnvironment();
            timeSynced = false;
            EnsureNightTime();
            SetTimeScale();
            isFogInitialized = true;
        }
        private IEnumerator DelayedSceneInitialization(string sceneName)
        {
            yield return new WaitForSeconds(1f);
            if (!isNightModeEnabled || isInLabScene || !string.Equals(currentLabScene, sceneName, StringComparison.Ordinal))
            {
                yield break;
            }
            ApplyNightEnvironment();
            timeSynced = false;
            EnsureNightTime();
            SetTimeScale();
            isFogInitialized = true;
        }
        private bool IsLabScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            if (sceneName == "Level_JLab_1" || sceneName == "Level_JLab_2") return true;
            string lower = sceneName.ToLowerInvariant();
            return lower.Contains("jlab") || lower.Contains("lab");
        }
        private void ApplyNightEnvironment()
        {
            if (!isNightModeEnabled) return;
            SetNightEnvironment();
            if (isInLabScene)
            {
                owner.StartCoroutine(RetryLabEnvironmentSetup());
            }
            timeSynced = false;
        }
        private IEnumerator RetryLabEnvironmentSetup()
        {
            int retry = 0;
            const int MaxRetries = 3;
            while (retry < MaxRetries && isNightModeEnabled && isInLabScene)
            {
                yield return new WaitForSeconds(1f);
                if (!RenderSettings.fog || RenderSettings.ambientIntensity > 0.1f)
                {
                    SetNightEnvironment();
                    retry++;
                }
                else
                {
                    break;
                }
            }
        }
        private void HandleLabSceneEnvironment()
        {
            if (!isNightModeEnabled || !isInLabScene) return;
            string active = SceneManager.GetActiveScene().name;
            if (!string.Equals(active, currentLabScene, StringComparison.Ordinal))
            {
                currentLabScene = active;
                isInLabScene = IsLabScene(active);
                isFogInitialized = false;
                owner.StartCoroutine(DelayedLabSceneInitialization(active));
                return;
            }
            if (!isFogInitialized)
            {
                ApplyNightEnvironment();
                isFogInitialized = true;
            }
        }
        private void CheckAndFixEnvironment()
        {
            if (!isNightModeEnabled) return;
            if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.Exponential)
            {
                SetNightEnvironment();
            }
            if (RenderSettings.ambientIntensity > 0.1f)
            {
                RenderSettings.ambientIntensity = ambientIntensity;
            }
        }
        private void SetNightEnvironment()
        {
            try
            {
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.reflectionIntensity = 0.3f;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogDensity = fogDensity;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = 0f;
                RenderSettings.fogEndDistance = 50f;
                isFogInitialized = true;
                timeSynced = false;
            }
            catch (Exception ex)
            {
                Debug.LogError("[NightRampart] Failed to set night environment: " + ex.Message);
            }
        }
        private void ResetEnvironment()
        {
            try
            {
                RenderSettings.fog = false;
                RenderSettings.ambientIntensity = 1f;
                isFogInitialized = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[NightRampart] Reset environment failed: " + ex.Message);
            }
            RestoreTimeScale();
            timeSynced = false;
        }
        private void SetFixedNightTime()
        {
            try
            {
                if (GameClock.Instance != null)
                {
                    GameClock.Instance.StepTimeTil(new TimeSpan(0, 0, 0));
                    timeSynced = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[NightRampart] Failed to set clock time: " + ex.Message);
            }
        }
        private void EnsureNightTime()
        {
            if (!isNightModeEnabled || timeSynced) return;
            try
            {
                if (GameClock.Instance == null) return;
                GameClock.Instance.StepTimeTil(new TimeSpan(0, 0, 0));
                timeSynced = true;
            }
            catch
            {
            }
        }
        private void SetTimeScale()
        {
            try
            {
                if (GameClock.Instance == null) return;
                Type type = GameClock.Instance.GetType();
                FieldInfo field = type.GetField("clockTimeScale", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null || field.FieldType != typeof(float))
                {
                    string[] alternatives = { "timeScale", "gameTimeScale", "timeMultiplier", "clockSpeed" };
                    for (int i = 0; i < alternatives.Length && field == null; i++)
                    {
                        FieldInfo candidate = type.GetField(alternatives[i], BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (candidate != null && candidate.FieldType == typeof(float))
                        {
                            field = candidate;
                        }
                    }
                }
                if (field == null) return;
                if (Math.Abs(originalTimeScale - 60f) < 0.001f)
                {
                    originalTimeScale = (float)field.GetValue(GameClock.Instance);
                }
                field.SetValue(GameClock.Instance, NightTimeScale);
            }
            catch (Exception ex)
            {
                Debug.LogError("[NightRampart] Failed to set time scale: " + ex.Message);
            }
        }
        private void RestoreTimeScale()
        {
            try
            {
                if (GameClock.Instance == null || Math.Abs(originalTimeScale - 60f) < 0.001f) return;
                Type type = GameClock.Instance.GetType();
                FieldInfo field = type.GetField("clockTimeScale", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null || field.FieldType != typeof(float))
                {
                    string[] alternatives = { "timeScale", "gameTimeScale", "timeMultiplier", "clockSpeed" };
                    for (int i = 0; i < alternatives.Length && field == null; i++)
                    {
                        FieldInfo candidate = type.GetField(alternatives[i], BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (candidate != null && candidate.FieldType == typeof(float))
                        {
                            field = candidate;
                        }
                    }
                }
                if (field != null)
                {
                    field.SetValue(GameClock.Instance, originalTimeScale);
                }
                originalTimeScale = 60f;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[NightRampart] Failed to restore time scale: " + ex.Message);
            }
        }
    }
    internal class ThrowableChargeTracker : MonoBehaviour
    {
        public static ThrowableChargeTracker Instance { get; private set; }
        public bool IsTracking => isTracking;
        private float currentAimStartTime;
        private float lastAimStartTime = -999f;
        private bool isTracking;
        private float maxFuseTime = 3f;
        private float readyTime;
        private bool autoThrowScheduled;
        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                GameObject overlayHost = new GameObject("FuseCountdownOverlay");
                overlayHost.AddComponent<FuseCountdownOverlay>();
            }
            else
            {
                Destroy(gameObject);
            }
        }
        private void Update()
        {
            if (!isTracking) return;
            if (!IsSkillStillRunning())
            {
                CancelTracking();
                return;
            }
            float elapsed = Time.time - currentAimStartTime;
            if (elapsed < readyTime)
            {
                FuseCountdownOverlay.Instance?.Hide();
                return;
            }
            float remaining = maxFuseTime - (elapsed - readyTime);
            remaining = Mathf.Max(0f, remaining);
            bool showUi = ModBehaviour.FuseRuntime?.ShowCountdown == true;
            if (showUi)
            {
                FuseCountdownOverlay.Instance?.Show(remaining, maxFuseTime);
            }
            else
            {
                FuseCountdownOverlay.Instance?.Hide();
            }
            if (remaining <= 0f && !autoThrowScheduled)
            {
                autoThrowScheduled = true;
                ForceReleaseThrowable();
            }
        }
        public void BeginTracking(float fuseSeconds, float chargeTime)
        {
            if (Time.time - lastAimStartTime < 0.05f)
            {
                return;
            }
            currentAimStartTime = Time.time;
            lastAimStartTime = Time.time;
            maxFuseTime = Mathf.Max(0.05f, fuseSeconds);
            readyTime = Mathf.Max(0f, chargeTime);
            isTracking = true;
            autoThrowScheduled = false;
        }
        public float GetCurrentChargeDuration()
        {
            if (!isTracking) return 0f;
            float elapsed = Time.time - currentAimStartTime;
            return Mathf.Max(0f, elapsed - readyTime);
        }
        public void FinishTracking()
        {
            if (!isTracking) return;
            isTracking = false;
            autoThrowScheduled = false;
            FuseCountdownOverlay.Instance?.Hide();
        }
        public void CancelTracking()
        {
            if (!isTracking) return;
            isTracking = false;
            autoThrowScheduled = false;
            FuseCountdownOverlay.Instance?.Hide();
        }
        private bool IsSkillStillRunning()
        {
            try
            {
                CharacterMainControl control = CharacterMainControl.Main;
                if (control?.skillAction == null) return false;
                if (!control.skillAction.Running) return false;
                return control.skillAction.CurrentRunningSkill is Skill_Grenade;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI][ThrowableFuse] Skill state check failed: " + ex.Message);
                return false;
            }
        }
        private void ForceReleaseThrowable()
        {
            try
            {
                InputManager manager = FindObjectOfType<InputManager>();
                manager?.ReleaseItemSkill();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ZHENGYI][ThrowableFuse] Force release failed: " + ex.Message);
            }
        }
        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
    internal class FuseCountdownOverlay : MonoBehaviour
    {
        public static FuseCountdownOverlay Instance { get; private set; }
        private GameObject canvasRoot;
        private Text timerText;
        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                CreateUi();
            }
            else
            {
                Destroy(gameObject);
            }
        }
        private void CreateUi()
        {
            canvasRoot = new GameObject("CookFuseCanvas");
            canvasRoot.transform.SetParent(transform);
            Canvas canvas = canvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasRoot.AddComponent<GraphicRaycaster>();
            GameObject textHost = new GameObject("FuseTimerText");
            textHost.transform.SetParent(canvasRoot.transform, false);
            RectTransform rect = textHost.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -120f);
            rect.sizeDelta = new Vector2(320f, 120f);
            timerText = textHost.AddComponent<Text>();
            timerText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            timerText.fontSize = 43;
            timerText.alignment = TextAnchor.MiddleCenter;
            timerText.color = Color.yellow;
            timerText.fontStyle = FontStyle.Bold;
            Outline outline = textHost.AddComponent<Outline>();
            outline.effectDistance = new Vector2(3f, -3f);
            outline.effectColor = Color.black;
            Shadow shadow = textHost.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(2f, -2f);
            shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            canvasRoot.SetActive(false);
        }
        public void Show(float remaining, float max)
        {
            if (canvasRoot == null || timerText == null) return;
            string display = ConvertTimeToChinese(remaining);
            if (string.IsNullOrEmpty(display))
            {
                canvasRoot.SetActive(false);
                return;
            }
            canvasRoot.SetActive(true);
            timerText.text = display;
            float ratio = max > 0f ? remaining / max : 0f;
            if (ratio <= 0.2f)
            {
                timerText.color = Color.red;
            }
            else if (ratio <= 0.5f)
            {
                timerText.color = new Color(1f, 0.55f, 0f);
            }
            else
            {
                timerText.color = Color.yellow;
            }
        }
        public void Hide()
        {
            if (canvasRoot != null)
            {
                canvasRoot.SetActive(false);
            }
        }
        private string ConvertTimeToChinese(float remaining)
        {
            int whole = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            switch (whole)
            {
                case int n when n >= 4:
                    return string.Empty;
                case 3:
                    return "Èþ";
                case 2:
                    return "·¡";
                case 1:
                    return "Ò¼";
                case 0:
                    return "Áã";
                default:
                    return whole.ToString();
            }
        }
        private void OnDestroy()
        {
            if (canvasRoot != null)
            {
                Destroy(canvasRoot);
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
    internal class ThrowableFuseBehaviour : MonoBehaviour
    {
        public float CurrentTimer { get; private set; }
        public float MaxTimer { get; set; }
        public bool HasBeenThrown { get; private set; }
        private bool hasExploded;
        private bool initialized;
        private Grenade grenade;
        private FieldInfo delayTimerField;
        private FieldInfo explodedField;
        private static MethodInfo explodeMethod;
        private float minFuse;
        private void Awake()
        {
            grenade = GetComponent<Grenade>();
            delayTimerField = typeof(Grenade).GetField("delayTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            explodedField = typeof(Grenade).GetField("exploded", BindingFlags.Instance | BindingFlags.NonPublic);
            if (explodeMethod == null)
            {
                explodeMethod = typeof(Grenade).GetMethod("Explode", BindingFlags.Instance | BindingFlags.NonPublic);
            }
        }
        public void Initialize(float chargedDuration, float minimalFuse)
        {
            if (initialized) return;
            initialized = true;
            minFuse = Mathf.Max(0.01f, minimalFuse);
            CurrentTimer = Mathf.Max(minFuse, MaxTimer - chargedDuration);
            if (grenade != null)
            {
                grenade.delayTime = CurrentTimer;
                grenade.delayFromCollide = false;
            }
        }
        private void Update()
        {
            if (!initialized || hasExploded) return;
            CurrentTimer -= Time.deltaTime;
            SyncDelayTimer();
            if (CurrentTimer <= 0f)
            {
                CurrentTimer = 0f;
                ForceExplode();
            }
        }
        private void SyncDelayTimer()
        {
            if (grenade == null || delayTimerField == null) return;
            float elapsed = grenade.delayTime - CurrentTimer;
            delayTimerField.SetValue(grenade, elapsed);
        }
        public void OnThrown()
        {
            HasBeenThrown = true;
        }
        private void ForceExplode()
        {
            if (hasExploded || grenade == null) return;
            hasExploded = true;
            explodedField?.SetValue(grenade, true);
            explodeMethod?.Invoke(grenade, null);
        }
        private void OnDestroy()
        {
            if (HasBeenThrown && !hasExploded)
            {
                ForceExplode();
            }
        }
    }
}

