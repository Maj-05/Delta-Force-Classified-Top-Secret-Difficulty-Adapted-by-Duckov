using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem.Stats;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace MapLevel
{
    /// <summary>
    /// 地图难度系统 - 机密/绝密难度
    /// </summary>
    public enum MapDifficulty
    {
        Normal,     // 普通
        Confidential, // 机密
        TopSecret,   // 绝密
        FinalNight  // 终夜
    }

    /// <summary>
    /// 战备等级枚举 - 扩展至16以支持总和计算
    /// </summary>
    public enum ArmorLevel
    {
        None = 0,
        Level1 = 1,
        Level2 = 2,
        Level3 = 3,
        Level4 = 4,
        Level5 = 5,
        Level6 = 6,
        Level7 = 7,
        Level8 = 8,
        Level9 = 9,
        Level10 = 10,
        Level11 = 11,
        Level12 = 12,
        Level13 = 13,
        Level14 = 14,
        Level15 = 15,
        Level16 = 16,

    }

    /// <summary>
    /// 战备限制配置
    /// </summary>
    [System.Serializable]
    public class ArmorRestrictionConfig
    {
        public bool enableArmorRestrictions = true; // 启用战备限制
        public bool showRestrictionNotifications = true; // 显示限制通知

        [Header("战备限制")]
        public int normalMaxTotalArmor = 5;  // 普通难度最高战备

        // 机密难度限制为6-11
        public int confidentialMinTotalArmor = 6;  // 机密难度最低战备
        public int confidentialMaxTotalArmor = 11; // 机密难度最高战备

        // 绝密难度限制为9-12
        public int topSecretMinTotalArmor = 9;     // 绝密难度最低战备
        public int topSecretMaxTotalArmor = 12; // 绝密难度最高战备

        [Header("终夜难度战备限制")]
        // 终夜难度限制为9-12，与绝密相同
        public int finalNightMinTotalArmor = 9;    // 终夜难度最低战备
        public int finalNightMaxTotalArmor = 12; // 终夜难度最高战备

        [Header("玻璃大炮模式")]
        public int glassCannonMaxTotalArmor = 6; // 玻璃大炮模式最高战备
    }




    /// <summary>
    /// 物资爆率配置
    /// </summary>
    [System.Serializable]
    public class LootConfig
    {
        public float dropRate = 1f;
        public float qualityRate = 1f;
    }

    /// <summary>
    /// AI参数配置
    /// </summary>
    [System.Serializable]
    public class AIConfig
    {
        public float detectionRange = 15f;    // 触发交战范围 - 必须小于索敌范围
        public float detectionAngle = 60f;    // 敌人视野角度
        public float combatRange = 20f;       // 敌人索敌范围 - 必须大于交战距离
    }

    /// <summary>
    /// 难度预设配置
    /// </summary>
    [System.Serializable]
    public class DifficultyPreset
    {
        public float lootMultiplier;
        public float qualityMultiplier;
        public float detectionRange;    // 触发交战范围
        public float combatRange;       // 敌人索敌范围
        public float detectionAngle;    // 敌人视野角度

        // 实际应用的倍率（暗改）
        public float actualLootMultiplier;
        public float actualQualityMultiplier;
    }

    /// <summary>
    /// 自定义难度预设配置 - 修改：移除子弹质量调整
    /// </summary>
    [System.Serializable]
    public class CustomDifficultyPreset
    {
        public string presetName = "自定义预设";
        public float lootMultiplier = 1.0f;
        public float qualityMultiplier = 1.0f;
        public float detectionRange = 15f;
        public float combatRange = 20f;
        public float detectionAngle = 60f;

        // 修改：移除子弹质量调整相关字段
        // 不允许修改子弹质量
    }

    /// <summary>
    /// 隐藏分作用配置
    /// </summary>
    [System.Serializable]
    public class HiddenScoreEffectConfig
    {
        [Header("隐藏分作用方向")]
        public bool highScoreHigherLoot = true;      // 隐藏分越高爆率越高 (true)，还是越低爆率越高 (false)
        public bool highScoreHigherDifficulty = true; // 隐藏分越高难度越高 (true)，还是越低难度越高 (false)
        [Header("AI视野调整方向")]
        public bool visionIncreaseWithScore = true;   // 视野随分数增加 (true)，还是随分数减少 (false)

        [Header("爆率调整强度")]
        public float lootAdjustStrength = 1.0f;       // 爆率调整的强度系数 - 改为最大值
        public float minLootMultiplier = 0.1f;        // 最低爆率倍率
        public float maxLootMultiplier = 10.0f;        // 最高爆率倍率

        [Header("难度调整强度")]
        public float difficultyAdjustStrength = 1.0f; // 难度调整的强度系数 - 改为最大值
        public float minDifficultyMultiplier = 0.5f;  // 最低难度倍率
        public float maxDifficultyMultiplier = 2.0f;  // 最高难度倍率

        [Header("视野调整强度")]
        public float minVisionMultiplier = 0.5f;      // 最低视野倍率
        public float maxVisionMultiplier = 3.0f;      // 最高视野倍率

        // 新增：敌人属性调整强度
        [Header("敌人属性调整强度")]
        public float enemyStatAdjustStrength = 0.5f;  // 敌人属性调整的强度系数
        public float minEnemyStatMultiplier = 0.7f;   // 最低敌人属性倍率
        public float maxEnemyStatMultiplier = 1.5f;   // 最高敌人属性倍率

    }

    /// <summary>
    /// 玻璃大炮配置
    /// </summary>
    [System.Serializable]
    public class GlassCannonConfig
    {
        public bool enabled = false; // 修改：默认关闭玻璃大炮
        // 玻璃大炮模式只修改防弹衣限制，不修改其他数据
    }

    /// <summary>
    /// 顶级子弹配置
    /// </summary>
    [System.Serializable]
    public class TopBulletConfig
    {
        public bool enabled = false; // 默认关闭所有敌人顶级子弹
    }

    /// <summary>
    /// 敌人属性配置
    /// </summary>
    [System.Serializable]
    public class EnemyStatConfig
    {
        [Header("普通难度敌人属性")]
        public float normalHealthMultiplier = 1.0f;
        public float normalDamageMultiplier = 1.0f;
        public float normalSpeedMultiplier = 1.0f;

        [Header("机密难度敌人属性")]
        public float confidentialHealthMultiplier = 2f;
        public float confidentialDamageMultiplier = 1.5f;
        public float confidentialSpeedMultiplier = 1.1f;

        [Header("绝密难度敌人属性")]
        public float topSecretHealthMultiplier = 2.5f;
        public float topSecretDamageMultiplier = 2f;
        public float topSecretSpeedMultiplier = 1.2f;

        [Header("终夜难度敌人属性")]
        public float finalNightHealthMultiplier = 0.5f;    // 血量0.5倍
        public float finalNightDamageMultiplier = 2.5f;    // 攻击2.5倍
        public float finalNightSpeedMultiplier = 2.0f;     // 移速2.0倍

        [Header("全局设置")]
        public bool enableEnemyStatModification = true;
        public bool applyToExistingEnemies = true;
        public bool enableHiddenScoreEffect = false; // 隐藏分对敌人属性的影响
    }

    /// <summary>
    /// 难度分数规则类 - 支持序列化
    /// </summary>
    [System.Serializable]
    public class DifficultyScoreRule
    {
        public float killScore = 1f;
        public float extractSuccessScore = 50f;
        public float extractFailScore = -100f;
    }

    /// <summary>
    /// 随机掉落配置
    /// </summary>
    [System.Serializable]
    public class RandomLootConfig
    {
        public bool enableRandomLoot = true; // 启用随机掉落系统
        public float globalDropRate = 1.0f; // 全局掉落率乘数
        public bool verboseLogging = false; // 详细日志模式

        // 难度特定的掉落倍率
        public float normalDropMultiplier = 1.0f;   // 普通难度
        public float confidentialDropMultiplier = 1.5f; // 机密难度
        public float topSecretDropMultiplier = 2.0f; // 绝密难度
        public float finalNightDropMultiplier = 2.0f; // 终夜难度
    }

    /// <summary>
    /// MOD配置 - 修复序列化问题
    /// </summary>
    [System.Serializable]
    public class ModConfig
    {
        public LootConfig lootConfig = new LootConfig();
        public AIConfig aiConfig = new AIConfig();
        public MapDifficulty currentDifficulty = MapDifficulty.Normal;
        public bool isDifficultyLocked = false;
        public MapDifficulty lockedDifficulty = MapDifficulty.Normal;
        public bool useEnglish = false;
        public bool enableHiddenScore = true;
        public HiddenScoreEffectConfig hiddenScoreConfig = new HiddenScoreEffectConfig();
        public ArmorRestrictionConfig armorConfig = new ArmorRestrictionConfig();
        public GlassCannonConfig glassCannonConfig = new GlassCannonConfig();
        public TopBulletConfig topBulletConfig = new TopBulletConfig(); // 新增：顶级子弹配置
        public string modVersion = "6.0";
        public bool showUpdateNotice = true;
        public string lastShownVersion = "";// 新增：版本信息配置
        public bool showDifficultyOverlay = true;
        public float topSecretEnemySpawnMultiplier = 1.2f;
        public float finalNightEnemySpawnMultiplier = 1.2f;
        public bool enableBossSpawnInTopSecret = true;
        public bool enableBossSpawnInFinalNight = true;


        // 新增：敌人属性配置
        public EnemyStatConfig enemyStatConfig = new EnemyStatConfig();

        // 新增：关闭难度选择窗口的选项
        public bool disableDifficultySelection = false;

        // 新增：自定义难度预设
        public List<CustomDifficultyPreset> customPresets = new List<CustomDifficultyPreset>();
        public int selectedCustomPresetIndex = 0;

        // 新增：永夜模式配置
        public bool enableNightMode = false;

        // 新增：撤离点限制配置（绝密难度下自动启用）
        public bool enableExtractionLimit = true;

        // 新增：随机掉落配置
        public RandomLootConfig randomLootConfig = new RandomLootConfig();


        // 添加默认构造函数确保正确初始化
        public ModConfig()
        {
            lootConfig = new LootConfig();
            aiConfig = new AIConfig();
            hiddenScoreConfig = new HiddenScoreEffectConfig();
            armorConfig = new ArmorRestrictionConfig();
            glassCannonConfig = new GlassCannonConfig();
            topBulletConfig = new TopBulletConfig();
            enemyStatConfig = new EnemyStatConfig();
            disableDifficultySelection = false; // 默认启用难度选择

            // 初始化三个默认自定义预设，分别对应三个难度
            customPresets.Add(new CustomDifficultyPreset
            {
                presetName = "普通难度预设",
                lootMultiplier = 1.0f,
                qualityMultiplier = 1.0f,
                detectionRange = 15f,
                combatRange = 20f,
                detectionAngle = 60f
            });
            customPresets.Add(new CustomDifficultyPreset
            {
                presetName = "机密难度预设",
                lootMultiplier = 1.8f,
                qualityMultiplier = 1.8f,
                detectionRange = 25f,
                combatRange = 30f,
                detectionAngle = 90f
            });
            customPresets.Add(new CustomDifficultyPreset
            {
                presetName = "绝密难度预设",
                lootMultiplier = 2.5f,
                qualityMultiplier = 3f,
                detectionRange = 30f,
                combatRange = 40f,
                detectionAngle = 120f
            });

            // 新增：终夜难度预设
            customPresets.Add(new CustomDifficultyPreset
            {
                presetName = "终夜难度预设",
                lootMultiplier = 3.2f,        // 高物资倍率
                qualityMultiplier = 1.7f,     // 中等质量倍率
                detectionRange = 50f,         // 超大检测范围
                combatRange = 50f,            // 超大战斗范围
                detectionAngle = 360f         // 全向视野
            });

            // 新增：永夜模式和撤离点限制默认配置
            enableNightMode = false;
            enableExtractionLimit = false;

            modVersion = "6.0";
            showUpdateNotice = true;  // 默认显示更新公告
            lastShownVersion = "";    // 默认没有显示过任何版本
        }
    }

    /// <summary>
    /// 菜单动画系统
    /// </summary>
    public class MenuAnimationSystem
    {
        private ModBehaviour mod;
        private float simpleMenuAlpha = 0f;
        private float animationSpeed = 0.5f;
        private bool isAnimating = false;
        private AnimationState currentAnimation = AnimationState.None;

        public enum AnimationState
        {
            None,
            FadeIn,
            FadeOut
        }

        public MenuAnimationSystem(ModBehaviour modBehaviour)
        {
            mod = modBehaviour;
        }

        /// <summary>
        /// 开始淡入动画
        /// </summary>
        public void StartFadeIn()
        {
            if (isAnimating && currentAnimation == AnimationState.FadeIn) return;

            currentAnimation = AnimationState.FadeIn;
            isAnimating = true;
            simpleMenuAlpha = 0f;

            if (mod != null && mod.isActiveAndEnabled)
            {
                mod.StopAllCoroutines();
                mod.StartCoroutine(FadeInAnimation());
            }
        }

        /// <summary>
        /// 开始淡出动画
        /// </summary>
        public void StartFadeOut()
        {
            if (isAnimating && currentAnimation == AnimationState.FadeOut) return;

            currentAnimation = AnimationState.FadeOut;
            isAnimating = true;
            simpleMenuAlpha = 1f;

            if (mod != null && mod.isActiveAndEnabled)
            {
                mod.StopAllCoroutines();
                mod.StartCoroutine(FadeOutAnimation());
            }
        }

        /// <summary>
        /// 立即完成动画
        /// </summary>
        public void CompleteAnimationImmediately()
        {
            isAnimating = false;
            if (currentAnimation == AnimationState.FadeIn)
            {
                simpleMenuAlpha = 1f;
            }
            else if (currentAnimation == AnimationState.FadeOut)
            {
                simpleMenuAlpha = 0f;
            }
            currentAnimation = AnimationState.None;
        }

        /// <summary>
        /// 淡入动画协程
        /// </summary>
        private IEnumerator FadeInAnimation()
        {
            float startTime = Time.time;

            while (simpleMenuAlpha < 1f)
            {
                float elapsed = (Time.time - startTime) * animationSpeed;
                simpleMenuAlpha = Mathf.Clamp01(elapsed);

                // 添加缓动效果
                simpleMenuAlpha = EaseOutCubic(simpleMenuAlpha);

                yield return null;
            }

            simpleMenuAlpha = 1f;
            isAnimating = false;
            currentAnimation = AnimationState.None;
        }

        /// <summary>
        /// 淡出动画协程
        /// </summary>
        private IEnumerator FadeOutAnimation()
        {
            float startTime = Time.time;

            while (simpleMenuAlpha > 0f)
            {
                float elapsed = (Time.time - startTime) * animationSpeed;
                simpleMenuAlpha = Mathf.Clamp01(1f - elapsed);

                // 添加缓动效果
                simpleMenuAlpha = EaseInCubic(simpleMenuAlpha);

                yield return null;
            }

            simpleMenuAlpha = 0f;
            isAnimating = false;
            currentAnimation = AnimationState.None;
        }

        /// <summary>
        /// 缓出三次方函数
        /// </summary>
        private float EaseOutCubic(float x)
        {
            return 1f - Mathf.Pow(1f - x, 3f);
        }

        /// <summary>
        /// 缓入三次方函数
        /// </summary>
        private float EaseInCubic(float x)
        {
            return x * x * x;
        }

        public float GetCurrentAlpha()
        {
            return simpleMenuAlpha;
        }

        public bool IsAnimating()
        {
            return isAnimating;
        }

        public AnimationState GetCurrentAnimation()
        {
            return currentAnimation;
        }
    }

    /// <summary>
    /// 修复的战备检测系统 - 基于装备槽跟踪的实现
    /// </summary>
    public class FixedArmorDetectionSystem : MonoBehaviour
    {
        private ModBehaviour mod;
        private ArmorLevel cachedTotalArmor = ArmorLevel.None;

        // 装备槽跟踪
        private Dictionary<object, ArmorSlotInfo> trackedArmorSlots = new Dictionary<object, ArmorSlotInfo>(new ReferenceEqualityComparer());
        private Component cachedPlayerEquipmentController;
        private float nextArmorScanTime = 0f;
        private const float armorScanInterval = 2f;

        // 扩展的装备槽成员名称
        private static readonly string[] ArmorSlotMemberNames = {
        "armorSlot", "ArmorSlot", "bodyArmorSlot", "BodyArmorSlot",
        "vestSlot", "VestSlot", "armor", "Armor", "bodyArmor", "BodyArmor",
        "chestSlot", "ChestSlot", "torsoSlot", "TorsoSlot",
        "equippedArmor", "EquippedArmor", "currentArmor", "CurrentArmor",
        "armorItem", "ArmorItem", "bodySlot", "BodySlot"
    };

        private static readonly string[] HelmetSlotMemberNames = {
        "helmatSlot", "HelmatSlot", "helmetSlot", "HelmetSlot",
        "headSlot", "HeadSlot", "helmet", "Helmet",
        "headArmorSlot", "HeadArmorSlot", "headGearSlot", "HeadGearSlot",
        "equippedHelmet", "EquippedHelmet", "currentHelmet", "CurrentHelmet",
        "helmetItem", "HelmetItem"
    };

        // 扩展的物品标签关键词
        private static readonly string[] ArmorTagKeywords = {
        "armor", "bodyarmor", "vest", "plate", "护甲", "防弹", "防弹衣", "装甲", "背心", "弹挂",
        "chest", "torso", "body", "carrier", "rig", "carrier", "protection"
    };

        private static readonly string[] HelmetTagKeywords = {
        "helmet", "helmat", "head", "visor", "头盔", "面罩", "护目", "护脸", "头带", "帽子",
        "headgear", "headarmor", "mask", "headprotection"
    };

        // 扩展的物品名称关键词
        private static readonly string[] ArmorNameKeywords = {
        "armor", "vest", "plate", "carrier", "护甲", "防弹", "装甲", "背心",
        "chest", "torso", "body", "rig", "protection", "protective"
    };

        private static readonly string[] HelmetNameKeywords = {
        "helmet", "helmat", "head", "visor", "面罩", "头盔", "护目", "护脸",
        "headgear", "mask", "cap", "hat", "protection", "protective"
    };

        private class ArmorSlotInfo
        {
            public ArmorPiece Piece;
            public object Slot;
            public string SlotName;
            public object LastContent;
            public int LastContentTypeId;
            public ArmorLevel CachedLevel = ArmorLevel.None;
        }

        private enum ArmorPiece
        {
            None = 0,
            Helmet = 1,
            Body = 2
        }

        private class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        public void Initialize(ModBehaviour modBehaviour)
        {
            mod = modBehaviour;
        }

        /// <summary>
        /// 获取玩家当前战备等级
        /// </summary>
        public ArmorLevel GetPlayerTotalArmorLevel()
        {
            if (Time.unscaledTime >= nextArmorScanTime)
            {
                UpdateArmorScan();
                nextArmorScanTime = Time.unscaledTime + armorScanInterval;
            }
            return cachedTotalArmor;
        }

        /// <summary>
        /// 强制刷新护甲等级
        /// </summary>
        public void ForceRefresh()
        {
            trackedArmorSlots.Clear();
            cachedPlayerEquipmentController = null;
            UpdateArmorScan();
        }

        /// <summary>
        /// 更新护甲扫描
        /// </summary>
        private void UpdateArmorScan()
        {
            try
            {
                if (!EnsureTrackedArmorSlots())
                {
                    cachedTotalArmor = ArmorLevel.None;
                    return;
                }

                bool stateChanged = false;
                int bodyArmorLevel = 0;
                int helmetLevel = 0;

                foreach (var info in trackedArmorSlots.Values)
                {
                    object content = GetSlotContent(info.Slot);
                    int typeId = ResolveItemTypeId(content);

                    if (!ReferenceEquals(content, info.LastContent) || typeId != info.LastContentTypeId)
                    {
                        info.LastContent = content;
                        info.LastContentTypeId = typeId;

                        ArmorLevel level = EvaluateArmorItem(content, info.Piece);
                        info.CachedLevel = level;

                        if (info.Piece == ArmorPiece.Body)
                        {
                            bodyArmorLevel = (int)level;
                        }
                        else if (info.Piece == ArmorPiece.Helmet)
                        {
                            helmetLevel = (int)level;
                        }

                        stateChanged = true;
                    }
                    else
                    {
                        // 使用缓存的等级
                        if (info.Piece == ArmorPiece.Body)
                        {
                            bodyArmorLevel = (int)info.CachedLevel;
                        }
                        else if (info.Piece == ArmorPiece.Helmet)
                        {
                            helmetLevel = (int)info.CachedLevel;
                        }
                    }
                }

                // 计算战备
                int totalLevel = bodyArmorLevel + helmetLevel;
                ArmorLevel newArmorLevel = (ArmorLevel)Mathf.Clamp(totalLevel, 0, 12);

                if (stateChanged || newArmorLevel != cachedTotalArmor)
                {
                    cachedTotalArmor = newArmorLevel;
                    if (stateChanged)
                    {
                        Debug.Log($"[FixedArmorDetection] 护甲状态更新: 身体{bodyArmorLevel}级 + 头盔{helmetLevel}级 = 总和{(int)cachedTotalArmor}级");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 护甲扫描失败: {e.Message}");
                cachedTotalArmor = ArmorLevel.None;
            }
        }

        /// <summary>
        /// 确保跟踪的装备槽
        /// </summary>
        private bool EnsureTrackedArmorSlots(bool forceRefresh = false)
        {
            Component equipment = GetPlayerEquipmentController(forceRefresh);
            if (equipment == null)
            {
                if (trackedArmorSlots.Count > 0)
                {
                    trackedArmorSlots.Clear();
                }
                return false;
            }

            bool foundNewSlots = false;

            // 查找身体护甲槽
            foreach (string memberName in ArmorSlotMemberNames)
            {
                object slot = GetMemberValue(equipment, memberName);
                if (slot != null && !trackedArmorSlots.ContainsKey(slot))
                {
                    trackedArmorSlots[slot] = new ArmorSlotInfo
                    {
                        Piece = ArmorPiece.Body,
                        Slot = slot,
                        SlotName = memberName
                    };
                    foundNewSlots = true;
                    Debug.Log($"[FixedArmorDetection] 找到身体护甲槽: {memberName}");
                }
            }

            // 查找头盔槽
            foreach (string memberName in HelmetSlotMemberNames)
            {
                object slot = GetMemberValue(equipment, memberName);
                if (slot != null && !trackedArmorSlots.ContainsKey(slot))
                {
                    trackedArmorSlots[slot] = new ArmorSlotInfo
                    {
                        Piece = ArmorPiece.Helmet,
                        Slot = slot,
                        SlotName = memberName
                    };
                    foundNewSlots = true;
                    Debug.Log($"[FixedArmorDetection] 找到头盔槽: {memberName}");
                }
            }

            // 如果没找到特定名称的槽，尝试通过遍历字段和属性查找
            if (!foundNewSlots)
            {
                foundNewSlots = FindSlotsByReflection(equipment);
            }

            if (foundNewSlots)
            {
                Debug.Log($"[FixedArmorDetection] 找到 {trackedArmorSlots.Count} 个装备槽");
            }

            return trackedArmorSlots.Count > 0;
        }

        /// <summary>
        /// 通过反射查找装备槽
        /// </summary>
        private bool FindSlotsByReflection(Component equipment)
        {
            bool found = false;
            Type equipmentType = equipment.GetType();

            // 查找所有字段
            FieldInfo[] fields = equipmentType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (FieldInfo field in fields)
            {
                try
                {
                    object value = field.GetValue(equipment);
                    if (value == null) continue;

                    string fieldName = field.Name.ToLower();
                    bool isArmorSlot = fieldName.Contains("armor") && !fieldName.Contains("helmet");
                    bool isHelmetSlot = fieldName.Contains("helmet") || (fieldName.Contains("head") && fieldName.Contains("armor"));

                    if (isArmorSlot || isHelmetSlot)
                    {
                        ArmorPiece piece = isArmorSlot ? ArmorPiece.Body : ArmorPiece.Helmet;
                        if (!trackedArmorSlots.ContainsKey(value))
                        {
                            trackedArmorSlots[value] = new ArmorSlotInfo
                            {
                                Piece = piece,
                                Slot = value,
                                SlotName = field.Name
                            };
                            found = true;
                            Debug.Log($"[FixedArmorDetection] 通过反射找到装备槽: {field.Name} ({piece})");
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[FixedArmorDetection] 反射访问字段失败 {field.Name}: {e.Message}");
                }
            }

            // 查找所有属性
            PropertyInfo[] properties = equipmentType.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (PropertyInfo property in properties)
            {
                try
                {
                    if (!property.CanRead) continue;

                    object value = property.GetValue(equipment);
                    if (value == null) continue;

                    string propertyName = property.Name.ToLower();
                    bool isArmorSlot = propertyName.Contains("armor") && !propertyName.Contains("helmet");
                    bool isHelmetSlot = propertyName.Contains("helmet") || (propertyName.Contains("head") && propertyName.Contains("armor"));

                    if (isArmorSlot || isHelmetSlot)
                    {
                        ArmorPiece piece = isArmorSlot ? ArmorPiece.Body : ArmorPiece.Helmet;
                        if (!trackedArmorSlots.ContainsKey(value))
                        {
                            trackedArmorSlots[value] = new ArmorSlotInfo
                            {
                                Piece = piece,
                                Slot = value,
                                SlotName = property.Name
                            };
                            found = true;
                            Debug.Log($"[FixedArmorDetection] 通过反射找到装备槽: {property.Name} ({piece})");
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[FixedArmorDetection] 反射访问属性失败 {property.Name}: {e.Message}");
                }
            }

            return found;
        }

        /// <summary>
        /// 获取玩家装备控制器
        /// </summary>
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

            // 方法1: 直接通过玩家组件查找
            Component[] components = player.GetComponentsInChildren<Component>(true);
            foreach (Component component in components)
            {
                if (component == null) continue;

                string typeName = component.GetType().Name;
                if (typeName.IndexOf("Equipment", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("Inventory", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("Gear", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cachedPlayerEquipmentController = component;
                    Debug.Log($"[FixedArmorDetection] 找到装备控制器: {typeName}");
                    return component;
                }
            }

            // 方法2: 尝试查找 CharacterEquipmentController
            Type equipmentType = Type.GetType("CharacterEquipmentController, Assembly-CSharp");
            if (equipmentType != null)
            {
                Component equipmentComponent = player.GetComponent(equipmentType);
                if (equipmentComponent != null)
                {
                    cachedPlayerEquipmentController = equipmentComponent;
                    Debug.Log("[FixedArmorDetection] 找到 CharacterEquipmentController");
                    return equipmentComponent;
                }
            }

            // 方法3: 回退到玩家对象本身
            cachedPlayerEquipmentController = player;
            Debug.Log("[FixedArmorDetection] 使用玩家对象作为装备控制器");

            return cachedPlayerEquipmentController;
        }

        /// <summary>
        /// 获取玩家角色
        /// </summary>
        private CharacterMainControl GetPlayerCharacter()
        {
            try
            {
                // 方法1: 通过LevelManager
                LevelManager manager = LevelManager.Instance;
                if (manager != null && manager.MainCharacter != null)
                {
                    return manager.MainCharacter;
                }

                // 方法2: 通过CharacterMainControl.Main
                CharacterMainControl mainChar = CharacterMainControl.Main;
                if (mainChar != null)
                {
                    return mainChar;
                }

                // 方法3: 查找所有CharacterMainControl
                CharacterMainControl[] characters = GameObject.FindObjectsOfType<CharacterMainControl>();
                foreach (CharacterMainControl character in characters)
                {
                    if (character == null) continue;

                    try
                    {
                        if (character.Team == Teams.player || character.CompareTag("Player"))
                        {
                            return character;
                        }
                    }
                    catch
                    {
                        // 忽略异常
                    }
                }

                // 方法4: 通过名称查找
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    CharacterMainControl character = playerObj.GetComponent<CharacterMainControl>();
                    if (character != null)
                    {
                        return character;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 获取玩家角色失败: {e.Message}");
            }

            return null;
        }

        /// <summary>
        /// 优化的护甲物品评估方法
        /// </summary>
        private ArmorLevel EvaluateArmorItem(object item, ArmorPiece piece)
        {
            if (item == null) return ArmorLevel.None;

            try
            {
                // 方法1: 通过完整元数据检测（优先级最高）
                ArmorLevel levelFromMeta = GetArmorLevelFromCompleteMetadata(item, piece);
                if (levelFromMeta != ArmorLevel.None)
                {
                    Debug.Log($"[FixedArmorDetection] 通过元数据检测到{piece}等级: {levelFromMeta}");
                    return levelFromMeta;
                }

                // 方法2: 通过物品组件检测
                ArmorLevel levelFromComponent = GetArmorLevelFromComponent(item, piece);
                if (levelFromComponent != ArmorLevel.None)
                {
                    Debug.Log($"[FixedArmorDetection] 通过组件检测到{piece}等级: {levelFromComponent}");
                    return levelFromComponent;
                }

                // 方法3: 通过名称检测 (最终回退方法)
                ArmorLevel levelFromName = GetArmorLevelFromEnhancedName(item, piece);
                if (levelFromName != ArmorLevel.None)
                {
                    Debug.Log($"[FixedArmorDetection] 通过名称检测到{piece}等级: {levelFromName}");
                }

                return levelFromName;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 评估护甲物品失败: {e.Message}");
                return ArmorLevel.None;
            }
        }

        /// <summary>
        /// 从完整元数据获取护甲等级 - 增强版本
        /// </summary>
        private ArmorLevel GetArmorLevelFromCompleteMetadata(object item, ArmorPiece piece)
        {
            try
            {
                // 获取物品元数据
                object metaData = GetMemberValue(item, "itemMetaData") ?? GetMemberValue(item, "ItemMetaData") ??
                                GetMemberValue(item, "metaData") ?? GetMemberValue(item, "MetaData") ??
                                GetMemberValue(item, "data") ?? GetMemberValue(item, "Data");

                // 如果没有元数据，尝试直接从物品获取
                if (metaData == null)
                {
                    return (ArmorLevel)GetArmorLevelDirectFromItem(item, piece);
                }

                // 增强的类型检测
                bool isCorrectType = IsCorrectArmorType(metaData, item, piece);
                if (!isCorrectType) return ArmorLevel.None;

                // 尝试多种等级获取方式
                int armorLevel = 0;

                // 方式1: 从armorLevel字段获取
                object armorLevelObj = GetMemberValue(metaData, "armorLevel") ?? GetMemberValue(metaData, "ArmorLevel") ??
                                     GetMemberValue(metaData, "level") ?? GetMemberValue(metaData, "Level") ??
                                     GetMemberValue(metaData, "protectionLevel") ?? GetMemberValue(metaData, "ProtectionLevel");

                if (armorLevelObj != null && TryConvertToInt(armorLevelObj, out int armorLvl))
                {
                    armorLevel = armorLvl;
                }

                // 方式2: 从protection字段获取
                if (armorLevel <= 0)
                {
                    object protectionObj = GetMemberValue(metaData, "protection") ?? GetMemberValue(metaData, "Protection") ??
                                          GetMemberValue(metaData, "armorProtection") ?? GetMemberValue(metaData, "ArmorProtection");
                    if (protectionObj != null && TryConvertToInt(protectionObj, out int protection))
                    {
                        armorLevel = ProtectionToArmorLevel(protection, piece);
                    }
                }

                // 方式3: 从durability字段推断
                if (armorLevel <= 0)
                {
                    object durabilityObj = GetMemberValue(metaData, "durability") ?? GetMemberValue(metaData, "Durability") ??
                                          GetMemberValue(metaData, "maxDurability") ?? GetMemberValue(metaData, "MaxDurability");
                    if (durabilityObj != null && TryConvertToInt(durabilityObj, out int durability))
                    {
                        armorLevel = DurabilityToArmorLevel(durability, piece);
                    }
                }

                // 方式4: 从quality字段获取
                if (armorLevel <= 0)
                {
                    object qualityObj = GetMemberValue(metaData, "quality") ?? GetMemberValue(metaData, "Quality");
                    if (qualityObj != null && TryConvertToInt(qualityObj, out int quality))
                    {
                        armorLevel = quality;
                    }
                }

                // 方式5: 从物品本身获取
                if (armorLevel <= 0)
                {
                    armorLevel = GetArmorLevelDirectFromItem(item, piece);
                }

                // 方式6: 从名称解析（作为元数据检测的一部分）
                if (armorLevel <= 0)
                {
                    string itemName = GetItemDisplayName(metaData) ?? GetItemName(item);
                    armorLevel = ParseArmorLevelFromEnhancedName(itemName);
                }

                return armorLevel > 0 ? (ArmorLevel)Mathf.Clamp(armorLevel, 1, 8) : ArmorLevel.Level1;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 从完整元数据获取护甲等级失败: {e.Message}");
                return ArmorLevel.None;
            }
        }

        /// <summary>
        /// 直接从物品获取护甲等级
        /// </summary>
        private int GetArmorLevelDirectFromItem(object item, ArmorPiece piece)
        {
            try
            {
                // 尝试从物品本身的各种字段获取等级
                string[] levelFields = { "armorLevel", "ArmorLevel", "level", "Level", "protection", "Protection", "quality", "Quality" };

                foreach (string fieldName in levelFields)
                {
                    object levelObj = GetMemberValue(item, fieldName);
                    if (levelObj != null && TryConvertToInt(levelObj, out int level))
                    {
                        return level;
                    }
                }

                return 0;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 直接从物品获取护甲等级失败: {e.Message}");
                return 0;
            }
        }

        /// <summary>
        /// 增强的类型检测
        /// </summary>
        private bool IsCorrectArmorType(object metaData, object item, ArmorPiece piece)
        {
            // 检查标签
            List<string> allTags = GetItemTags(metaData);
            string itemName = GetItemDisplayName(metaData) ?? GetItemName(item);

            bool isHelmet = false;
            bool isArmor = false;

            // 基于标签的类型检测
            foreach (string tag in allTags)
            {
                string lowerTag = tag.ToLower();

                if (!isHelmet && HelmetTagKeywords.Any(keyword => lowerTag.Contains(keyword)))
                {
                    isHelmet = true;
                }
                if (!isArmor && ArmorTagKeywords.Any(keyword => lowerTag.Contains(keyword)))
                {
                    isArmor = true;
                }
            }

            // 基于名称的类型检测
            string lowerName = itemName.ToLower();
            if (!isHelmet && HelmetNameKeywords.Any(keyword => lowerName.Contains(keyword)))
            {
                isHelmet = true;
            }
            if (!isArmor && ArmorNameKeywords.Any(keyword => lowerName.Contains(keyword)))
            {
                isArmor = true;
            }

            // 根据装备槽类型返回结果
            if (piece == ArmorPiece.Helmet)
            {
                return isHelmet;
            }
            else if (piece == ArmorPiece.Body)
            {
                return isArmor;
            }

            return false;
        }

        /// <summary>
        /// 从组件获取护甲等级
        /// </summary>
        private ArmorLevel GetArmorLevelFromComponent(object item, ArmorPiece piece)
        {
            try
            {
                // 尝试获取ArmorComponent
                object armorComponent = GetMemberValue(item, "armorComponent") ??
                                       GetMemberValue(item, "ArmorComponent") ??
                                       GetMemberValue(item, "component") ??
                                       GetMemberValue(item, "Component");

                if (armorComponent != null)
                {
                    // 从护甲组件获取等级
                    object levelObj = GetMemberValue(armorComponent, "armorLevel") ??
                                     GetMemberValue(armorComponent, "ArmorLevel") ??
                                     GetMemberValue(armorComponent, "level") ??
                                     GetMemberValue(armorComponent, "Level") ??
                                     GetMemberValue(armorComponent, "protection") ??
                                     GetMemberValue(armorComponent, "Protection");

                    if (levelObj != null && TryConvertToInt(levelObj, out int level))
                    {
                        return (ArmorLevel)Mathf.Clamp(level, 1, 8);
                    }

                    // 从防护值推断
                    object protectionObj = GetMemberValue(armorComponent, "protection") ??
                                          GetMemberValue(armorComponent, "Protection") ??
                                          GetMemberValue(armorComponent, "armorValue") ??
                                          GetMemberValue(armorComponent, "ArmorValue");

                    if (protectionObj != null && TryConvertToInt(protectionObj, out int protection))
                    {
                        int inferredLevel = ProtectionToArmorLevel(protection, piece);
                        if (inferredLevel > 0) return (ArmorLevel)Mathf.Clamp(inferredLevel, 1, 8);
                    }
                }

                return ArmorLevel.None;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 从组件获取护甲等级失败: {e.Message}");
                return ArmorLevel.None;
            }
        }

        /// <summary>
        /// 增强的名称解析方法
        /// </summary>
        private ArmorLevel GetArmorLevelFromEnhancedName(object item, ArmorPiece piece)
        {
            try
            {
                string itemName = GetItemName(item);
                if (string.IsNullOrEmpty(itemName)) return ArmorLevel.None;

                // 检查物品类型
                string lowerName = itemName.ToLower();
                bool isCorrectType = false;

                if (piece == ArmorPiece.Body)
                {
                    isCorrectType = ArmorNameKeywords.Any(keyword => lowerName.Contains(keyword));
                }
                else if (piece == ArmorPiece.Helmet)
                {
                    isCorrectType = HelmetNameKeywords.Any(keyword => lowerName.Contains(keyword));
                }

                if (!isCorrectType) return ArmorLevel.None;

                // 解析护甲等级
                int level = ParseArmorLevelFromEnhancedName(itemName);
                return level > 0 ? (ArmorLevel)Mathf.Clamp(level, 1, 8) : ArmorLevel.Level1;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 从增强名称获取护甲等级失败: {e.Message}");
                return ArmorLevel.None;
            }
        }

        /// <summary>
        /// 增强的护甲等级名称解析
        /// </summary>
        private int ParseArmorLevelFromEnhancedName(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            string lowerName = name.ToLower();

            // 扩展的关键词映射
            var levelKeywords = new Dictionary<int, string[]>
        {
            { 6, new[] { "6", "vi", "lv6", "level6", "class6", "tier6", "六级", "6级", "armor6", "6级甲", "class vi" } },
            { 5, new[] { "5", "v", "lv5", "level5", "class5", "tier5", "五级", "5级", "armor5", "5级甲", "class v" } },
            { 4, new[] { "4", "iv", "lv4", "level4", "class4", "tier4", "四级", "4级", "armor4", "4级甲", "class iv" } },
            { 3, new[] { "3", "iii", "lv3", "level3", "class3", "tier3", "三级", "3级", "armor3", "3级甲", "class iii" } },
            { 2, new[] { "2", "ii", "lv2", "level2", "class2", "tier2", "二级", "2级", "armor2", "2级甲", "class ii" } },
            { 1, new[] { "1", "i", "lv1", "level1", "class1", "tier1", "一级", "1级", "armor1", "1级甲", "class i" } }
        };

            // 按等级从高到低检测
            for (int level = 6; level >= 1; level--)
            {
                if (levelKeywords[level].Any(keyword => lowerName.Contains(keyword)))
                {
                    return level;
                }
            }

            return 0;
        }

        /// <summary>
        /// 从防护值推断护甲等级
        /// </summary>
        private int ProtectionToArmorLevel(int protection, ArmorPiece piece)
        {
            // 根据游戏内护甲防护值的典型范围进行推断
            if (piece == ArmorPiece.Body)
            {
                if (protection >= 50) return 6;
                if (protection >= 40) return 5;
                if (protection >= 30) return 4;
                if (protection >= 20) return 3;
                if (protection >= 10) return 2;
                if (protection >= 5) return 1;
            }
            else if (piece == ArmorPiece.Helmet)
            {
                if (protection >= 40) return 6;
                if (protection >= 30) return 5;
                if (protection >= 25) return 4;
                if (protection >= 20) return 3;
                if (protection >= 15) return 2;
                if (protection >= 10) return 1;
            }

            return 0;
        }

        /// <summary>
        /// 从耐久度推断护甲等级
        /// </summary>
        private int DurabilityToArmorLevel(int durability, ArmorPiece piece)
        {
            // 根据游戏内护甲耐久度的典型范围进行推断
            if (piece == ArmorPiece.Body)
            {
                if (durability >= 80) return 6;
                if (durability >= 65) return 5;
                if (durability >= 50) return 4;
                if (durability >= 35) return 3;
                if (durability >= 20) return 2;
                if (durability >= 10) return 1;
            }
            else if (piece == ArmorPiece.Helmet)
            {
                if (durability >= 50) return 6;
                if (durability >= 40) return 5;
                if (durability >= 30) return 4;
                if (durability >= 20) return 3;
                if (durability >= 15) return 2;
                if (durability >= 10) return 1;
            }

            return 0;
        }

        /// <summary>
        /// 获取物品的所有标签
        /// </summary>
        private List<string> GetItemTags(object metaData)
        {
            List<string> tags = new List<string>();

            try
            {
                object tagsObj = GetMemberValue(metaData, "tags") ?? GetMemberValue(metaData, "Tags");
                if (tagsObj is IEnumerable tagsEnumerable)
                {
                    foreach (object tag in tagsEnumerable)
                    {
                        string tagName = GetTagName(tag);
                        if (!string.IsNullOrEmpty(tagName))
                        {
                            tags.Add(tagName);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FixedArmorDetection] 获取物品标签失败: {e.Message}");
            }

            return tags;
        }

        #region 辅助方法

        private object GetSlotContent(object slot)
        {
            if (slot == null) return null;

            // 尝试多种可能的内容字段
            string[] contentFields = { "Content", "content", "Item", "item", "EquippedItem", "equippedItem", "CurrentItem", "currentItem" };

            foreach (string fieldName in contentFields)
            {
                object content = GetMemberValue(slot, fieldName);
                if (content != null) return content;
            }

            return null;
        }

        private object GetMemberValue(object target, string memberName)
        {
            if (target == null || string.IsNullOrEmpty(memberName)) return null;

            Type type = target.GetType();

            // 尝试字段
            FieldInfo field = type.GetField(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                try { return field.GetValue(target); } catch { }
            }

            // 尝试属性
            PropertyInfo property = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanRead)
            {
                try { return property.GetValue(target, null); } catch { }
            }

            return null;
        }

        private string GetItemName(object item)
        {
            if (item == null) return null;

            // 尝试多个可能的名称字段
            string[] nameFields = { "itemName", "ItemName", "name", "Name", "displayName", "DisplayName", "title", "Title" };
            foreach (string fieldName in nameFields)
            {
                object nameObj = GetMemberValue(item, fieldName);
                if (nameObj is string name && !string.IsNullOrEmpty(name))
                {
                    return name;
                }
            }

            // 如果是Unity对象，使用name属性
            if (item is UnityEngine.Object unityObj)
            {
                return unityObj.name;
            }

            return null;
        }

        private string GetItemDisplayName(object metaData)
        {
            if (metaData == null) return null;

            object displayName = GetMemberValue(metaData, "DisplayName") ?? GetMemberValue(metaData, "displayName") ??
                               GetMemberValue(metaData, "Name") ?? GetMemberValue(metaData, "name");
            return displayName as string;
        }

        private string GetTagName(object tagObj)
        {
            if (tagObj == null) return null;

            if (tagObj is UnityEngine.Object unityObj)
            {
                return unityObj.name;
            }
            return tagObj.ToString();
        }

        private bool MatchesKeyword(string text, string[] keywords)
        {
            if (string.IsNullOrEmpty(text) || keywords == null) return false;

            string lowerText = text.ToLower();
            foreach (string keyword in keywords)
            {
                if (!string.IsNullOrEmpty(keyword) && lowerText.Contains(keyword.ToLower()))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryConvertToInt(object value, out int result)
        {
            result = 0;
            if (value == null) return false;

            try
            {
                if (value is int i) { result = i; return true; }
                if (value is long l) { result = (int)l; return true; }
                if (value is float f) { result = Mathf.RoundToInt(f); return true; }
                if (value is double d) { result = (int)Math.Round(d); return true; }
                if (value is string s) { return int.TryParse(s, out result); }

                result = Convert.ToInt32(value);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private int ResolveItemTypeId(object item)
        {
            if (item == null) return 0;

            // 尝试获取类型ID
            string[] idFields = { "typeID", "TypeID", "typeId", "TypeId", "id", "Id", "itemId", "ItemId" };
            foreach (string fieldName in idFields)
            {
                if (TryGetIntMember(item, fieldName, out int typeId))
                {
                    return typeId;
                }
            }

            return 0;
        }

        private bool TryGetIntMember(object target, string memberName, out int value)
        {
            value = 0;
            object raw = GetMemberValue(target, memberName);
            return TryConvertToInt(raw, out value);
        }

        #endregion
    }


    /// <summary>
    /// 敌人属性修改器  - 修复版本
    /// </summary>
    public static class EnemyStatModifier
    {
        // 用于跟踪已经修改过的敌人，避免重复修改
        private static Dictionary<CharacterMainControl, (float hpMult, float dmgMult, float spdMult)> modifiedEnemies = new Dictionary<CharacterMainControl, (float, float, float)>();

        /// <summary>
        /// 应用敌人属性倍率 - 修复版本
        /// </summary>
        public static void ApplyEnemyMultipliers(CharacterMainControl cmc, float hpMult, float dmgMult, float spdMult = 1f)
        {
            if (!cmc)
            {
                return;
            }

            // 先清理已销毁的敌人记录
            CleanupDestroyedEnemies();

            // 检查是否已经用相同的倍率修改过这个敌人
            if (modifiedEnemies.ContainsKey(cmc))
            {
                var previousMultipliers = modifiedEnemies[cmc];
                // 如果倍率相同，跳过重复修改
                if (Mathf.Approximately(previousMultipliers.hpMult, hpMult) &&
                    Mathf.Approximately(previousMultipliers.dmgMult, dmgMult) &&
                    Mathf.Approximately(previousMultipliers.spdMult, spdMult))
                {
                    return;
                }
            }

            Health health = cmc.Health;
            if (!health)
            {
                return;
            }

            try
            {
                FieldInfo field = typeof(Health).GetField("item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object item = ((field != null) ? field.GetValue(health) : null);
                if (item == null)
                {
                    Debug.LogWarning("[EnemyStatModifier] " + cmc.name + " has no valid item, skip multiplier application.");
                    return;
                }

                MethodInfo getStat = item.GetType().GetMethod("GetStat", new Type[] { typeof(string) });
                if (getStat == null)
                {
                    Debug.LogError("[EnemyStatModifier] Cannot find GetStat(string) method");
                    return;
                }

                // 先移除之前的修改器（如果存在）
                if (modifiedEnemies.ContainsKey(cmc))
                {
                    RemoveModifiersFromStats(cmc, item, getStat);
                }

                // 应用新的修改器
                AddModifierToStat("MaxHealth", hpMult, cmc, item, getStat);
                AddModifierToStat("WalkSpeed", spdMult, cmc, item, getStat);
                AddModifierToStat("RunSpeed", spdMult, cmc, item, getStat);
                AddModifierToStat("GunDamageMultiplier", dmgMult, cmc, item, getStat);
                AddModifierToStat("MeleeDamageMultiplier", dmgMult, cmc, item, getStat);

                // 更新当前生命值到新的最大值
                health.SetHealth(health.MaxHealth);

                // 记录修改信息
                modifiedEnemies[cmc] = (hpMult, dmgMult, spdMult);

                Debug.Log($"[EnemyStatModifier] Applied multipliers to {cmc.name}: HP={hpMult:F1}x, DMG={dmgMult:F1}x, SPD={spdMult:F1}x");
            }
            catch (Exception arg)
            {
                Debug.LogError(string.Format("[EnemyStatModifier] ApplyEnemyMultipliers error: {0}", arg));
            }
        }

        /// <summary>
        /// 移除之前的属性修改器
        /// </summary>
        private static void RemoveModifiersFromStats(CharacterMainControl cmc, object item, MethodInfo getStat)
        {
            try
            {
                string[] statNames = { "MaxHealth", "WalkSpeed", "RunSpeed", "GunDamageMultiplier", "MeleeDamageMultiplier" };

                foreach (string statName in statNames)
                {
                    object statObj = getStat.Invoke(item, new object[] { statName });
                    if (statObj != null)
                    {
                        MethodInfo clearModifiersMethod = statObj.GetType().GetMethod("ClearModifiers", new Type[] { typeof(UnityEngine.Object) });
                        if (clearModifiersMethod != null)
                        {
                            clearModifiersMethod.Invoke(statObj, new object[] { cmc });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[EnemyStatModifier] Failed to remove modifiers: {ex.Message}");
            }
        }

        /// <summary>
        /// 为属性添加修改器
        /// </summary>
        private static void AddModifierToStat(string key, float mult, CharacterMainControl cmc, object item, MethodInfo getStat)
        {
            try
            {
                object statObj = getStat.Invoke(item, new object[] { key });
                if (statObj != null)
                {
                    MethodInfo addModifierMethod = statObj.GetType().GetMethod("AddModifier", new Type[] { typeof(Modifier) });
                    if (addModifierMethod != null)
                    {
                        float modifierValue = mult - 1f;
                        if (!Mathf.Approximately(modifierValue, 0f))
                        {
                            addModifierMethod.Invoke(statObj, new object[]
                            {
                            new Modifier(ModifierType.PercentageMultiply, modifierValue, cmc)
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[EnemyStatModifier] Failed to add modifier to {key}: {ex.Message}");
            }
        }

        /// <summary>
        /// 清理已销毁敌人的记录
        /// </summary>
        public static void CleanupDestroyedEnemies()
        {
            var keysToRemove = new List<CharacterMainControl>();
            foreach (var kvp in modifiedEnemies)
            {
                // 如果键（CharacterMainControl）为null，或者已经被销毁，则标记为需要移除
                if (kvp.Key == null)
                {
                    keysToRemove.Add(kvp.Key);
                }
            }

            foreach (var key in keysToRemove)
            {
                modifiedEnemies.Remove(key);
            }
        }
    }

    /// <summary>
    /// 永夜系统 - 使所有地图都为黑夜 - 修复版本
    /// </summary>
    public class NightModeSystem
    {
        private ModBehaviour mod;
        private bool isNightModeEnabled = false;
        private bool isFogInitialized = false;

        // 永夜配置
        private float fogDensity = 0.4f;
        private Color fogColor = new Color(0.10f, 0.11f, 0.12f);
        private float ambientIntensity = 0.5f;

        // 时间控制相关变量
        private float originalTimeScale = 60f; // 保存原始时间流速
        private float nightTimeScale = 6f; // 修改：游戏内10秒=现实1秒，即时间流速为6 (60/10=6)
        private float lastTimeCheck = 0f;
        private float timeCheckInterval = 10f; // 每10秒检查一次时间流速

        // 实验室地图处理
        private string currentLabScene = "";
        private bool isInLabScene = false;
        private float lastLabCheckTime = 0f;
        private float labCheckInterval = 2f; // 实验室地图每2秒检查一次

        // 环境重置检测
        private float lastEnvironmentCheck = 0f;
        private float environmentCheckInterval = 5f;

        // 新增：基地场景检测方法，与ModBehaviour中的方法保持一致
        private bool IsBaseScene(string sceneName)
        {
            return sceneName == "Base_SceneV2" ||
                   sceneName == "Level_HiddenWarehouse__CellarUnderGround" ||
                   sceneName.Contains("Base") ||
                   sceneName.Contains("base") ||
                   sceneName.Contains("Home") ||
                   sceneName.Contains("home");
        }

        public NightModeSystem(ModBehaviour modBehaviour)
        {
            mod = modBehaviour;
        }

        /// <summary>
        /// 设置永夜模式启用状态 - 修复版本
        /// </summary>
        public void SetNightModeEnabled(bool enabled)
        {
            // 通过mod实例访问ModBehaviour的公共属性
            if (mod == null) return;

            // 获取ModBehaviour的当前难度和配置
            var modBehaviour = mod as ModBehaviour;
            if (modBehaviour == null) return;

            // 新增：检查当前场景是否为基地，如果是基地则不应用永夜效果
            string currentScene = SceneManager.GetActiveScene().name;
            if (IsBaseScene(currentScene))
            {
                Debug.Log($"[永夜模式] 当前场景为基地 {currentScene}，不应用永夜效果");
                // 如果是基地，确保环境重置为正常状态
                ResetEnvironment();
                isNightModeEnabled = false;
                return;
            }

            // 新增：如果关闭永夜模式且当前是终夜难度，自动切换到普通难度
            if (!enabled && isNightModeEnabled)
            {
                // 通过公共方法获取当前难度
                MapDifficulty currentDiff = GetCurrentDifficulty(modBehaviour);
                if (currentDiff == MapDifficulty.FinalNight)
                {
                    // 设置新难度
                    SetCurrentDifficulty(modBehaviour, MapDifficulty.Normal);
                    ApplyModSettings(modBehaviour);

                    // 显示通知
                    string message = GetLanguageText(modBehaviour,
                        "永夜模式已关闭，终夜难度自动切换为普通难度",
                        "Night mode disabled, Final Night automatically switched to Normal");
                    ShowModNotification(modBehaviour, message);
                }
            }

            isNightModeEnabled = enabled;
            if (enabled)
            {
                ApplyNightEnvironment();
                // 强制重置初始化状态，确保重新应用
                isFogInitialized = false;
            }
            else
            {
                ResetEnvironment();
            }
        }

        // 辅助方法：获取当前难度
        private MapDifficulty GetCurrentDifficulty(ModBehaviour modBehaviour)
        {
            // 方法1：通过反射获取
            try
            {
                var field = typeof(ModBehaviour).GetField("currentDifficulty",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    return (MapDifficulty)field.GetValue(modBehaviour);
                }
            }
            catch { }

            // 方法2：回退到默认值
            return MapDifficulty.Normal;
        }

        // 辅助方法：设置当前难度
        private void SetCurrentDifficulty(ModBehaviour modBehaviour, MapDifficulty difficulty)
        {
            try
            {
                var field = typeof(ModBehaviour).GetField("currentDifficulty",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(modBehaviour, difficulty);
                }
            }
            catch { }
        }

        // 辅助方法：应用MOD设置
        private void ApplyModSettings(ModBehaviour modBehaviour)
        {
            try
            {
                var method = typeof(ModBehaviour).GetMethod("ApplyDifficultySettings",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                method?.Invoke(modBehaviour, null);

                var saveMethod = typeof(ModBehaviour).GetMethod("SaveAllConfigs",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                saveMethod?.Invoke(modBehaviour, null);
            }
            catch { }
        }

        // 辅助方法：获取语言文本
        private string GetLanguageText(ModBehaviour modBehaviour, string chinese, string english)
        {
            try
            {
                var field = typeof(ModBehaviour).GetField("useEnglish",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null && (bool)field.GetValue(modBehaviour))
                {
                    return english;
                }
            }
            catch { }
            return chinese;
        }

        // 辅助方法：显示通知
        private void ShowModNotification(ModBehaviour modBehaviour, string message)
        {
            try
            {
                var method = typeof(ModBehaviour).GetMethod("ShowNotification",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
                    null, new Type[] { typeof(string) }, null);
                method?.Invoke(modBehaviour, new object[] { message });
            }
            catch { }
        }



        public bool IsNightModeEnabled()
        {
            return isNightModeEnabled;
        }

        public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (isNightModeEnabled)
            {
                string sceneName = scene.name;

                // 检测实验室地图
                bool wasInLab = isInLabScene;
                isInLabScene = IsLabScene(sceneName);

                if (isInLabScene)
                {
                    currentLabScene = sceneName;
                    Debug.Log($"[永夜模式] 进入实验室地图: {sceneName}");

                    // 实验室地图需要特殊处理
                    mod.StartCoroutine(DelayedLabSceneInitialization(sceneName));
                }
                else
                {
                    // 普通地图处理
                    mod.StartCoroutine(DelayedSceneInitialization(sceneName));
                }

                // 重置环境初始化状态，确保重新应用
                isFogInitialized = false;
            }
            else
            {
                ResetEnvironment();
            }
        }

        // 延迟的实验室场景初始化
        private IEnumerator DelayedLabSceneInitialization(string sceneName)
        {
            // 实验室地图需要更长的等待时间
            yield return new WaitForSeconds(2f);

            if (isNightModeEnabled && isInLabScene)
            {
                ApplyNightEnvironment();
                SetFixedNightTime(); // 只在场景加载时设置一次固定时间
                SetTimeScale(); // 设置时间流速
                isFogInitialized = true;

                Debug.Log($"[永夜模式] 实验室地图永夜效果已应用: {sceneName}");
            }
        }

        // 延迟的普通场景初始化
        private IEnumerator DelayedSceneInitialization(string sceneName)
        {
            yield return new WaitForSeconds(1f);

            if (isNightModeEnabled && !isInLabScene)
            {
                ApplyNightEnvironment();
                SetFixedNightTime(); // 只在场景加载时设置一次固定时间
                SetTimeScale(); // 设置时间流速
                isFogInitialized = true;

                Debug.Log($"[永夜模式] 普通地图永夜效果已应用: {sceneName}");
            }
        }

        // 检测是否为实验室地图
        private bool IsLabScene(string sceneName)
        {
            return sceneName == "Level_JLab_1" || sceneName == "Level_JLab_2" ||
                   sceneName.ToLower().Contains("jlab") || sceneName.ToLower().Contains("lab");
        }

        // 增强的更新方法，用于持续控制时间和检测环境重置
        public void Update()
        {
            if (!isNightModeEnabled) return;

            float currentTime = Time.time;

            // 定期检查并设置时间流速（但不重置时间）
            if (currentTime - lastTimeCheck > timeCheckInterval)
            {
                lastTimeCheck = currentTime;
                SetTimeScale(); // 只设置时间流速，不重置时间
            }

            // 实验室地图特殊处理：更频繁的检查
            if (isInLabScene && currentTime - lastLabCheckTime > labCheckInterval)
            {
                lastLabCheckTime = currentTime;
                HandleLabSceneEnvironment();
            }

            // 环境重置检测（不包括时间重置）
            if (currentTime - lastEnvironmentCheck > environmentCheckInterval)
            {
                lastEnvironmentCheck = currentTime;
                CheckAndFixEnvironment();
            }
        }

        // 实验室地图环境处理
        private void HandleLabSceneEnvironment()
        {
            if (!isNightModeEnabled || !isInLabScene) return;

            // 检查当前场景是否仍然是实验室
            string currentScene = SceneManager.GetActiveScene().name;
            if (currentScene != currentLabScene)
            {
                // 实验室地图切换
                currentLabScene = currentScene;
                isFogInitialized = false;
                mod.StartCoroutine(DelayedLabSceneInitialization(currentScene));
                return;
            }

            // 强制重新应用实验室环境（但不重置时间）
            if (!isFogInitialized)
            {
                ApplyNightEnvironment();
                // 注意：这里不调用 SetFixedNightTime()，避免重置时间
                isFogInitialized = true;
            }
        }

        // 检查和修复环境设置（不包含时间重置）
        private void CheckAndFixEnvironment()
        {
            if (!isNightModeEnabled) return;

            // 检查雾效是否被重置
            if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.Exponential)
            {
                Debug.Log("[永夜模式] 检测到雾效被重置，重新应用...");
                SetNightEnvironment();
            }

            // 检查环境光是否被重置
            if (RenderSettings.ambientIntensity > 0.1f)
            {
                Debug.Log("[永夜模式] 检测到环境光被重置，重新应用...");
                RenderSettings.ambientIntensity = ambientIntensity;
            }
        }

        private void ApplyNightEnvironment()
        {
            if (!IsGameMapScene(SceneManager.GetActiveScene().name)) return;

            // 直接应用，不等待协程
            SetNightEnvironment();

            // 对于实验室地图，可能需要多次尝试
            if (isInLabScene)
            {
                mod.StartCoroutine(RetryLabEnvironmentSetup());
            }
        }

        // 实验室环境设置重试机制
        private IEnumerator RetryLabEnvironmentSetup()
        {
            int retryCount = 0;
            int maxRetries = 3;

            while (retryCount < maxRetries && isNightModeEnabled && isInLabScene)
            {
                yield return new WaitForSeconds(1f);

                // 检查并重新应用环境设置
                if (!RenderSettings.fog || RenderSettings.ambientIntensity > 0.1f)
                {
                    SetNightEnvironment();
                    retryCount++;
                    Debug.Log($"[永夜模式] 实验室环境设置重试 {retryCount}/{maxRetries}");
                }
                else
                {
                    break; // 环境设置成功，退出重试
                }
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

                Debug.Log("[永夜模式] 环境设置已应用");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[永夜模式] 设置环境失败: {ex.Message}");
            }
        }

        private void SetFixedNightTime()
        {
            try
            {
                if (GameClock.Instance != null)
                {
                    System.TimeSpan time = new System.TimeSpan(0, 0, 0); // 0:00 黑夜
                    GameClock.Instance.StepTimeTil(time);
                    Debug.Log("[永夜模式] 时间已设置为0:00");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[永夜模式] 设置固定时间失败: " + ex.Message);
            }
        }

        /// <summary>
        /// 设置时间流速为游戏内10秒=现实1秒
        /// 即时间流速为6 (60/10=6)
        /// 注意：这个方法现在只设置时间流速，不重置时间
        /// </summary>
        private void SetTimeScale()
        {
            try
            {
                if (GameClock.Instance != null)
                {
                    var gameClockType = GameClock.Instance.GetType();

                    // 查找clockTimeScale字段
                    var timeScaleField = gameClockType.GetField("clockTimeScale",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Public);

                    if (timeScaleField != null && timeScaleField.FieldType == typeof(float))
                    {
                        // 如果是第一次设置，保存原始流速
                        if (originalTimeScale == 60f)
                        {
                            originalTimeScale = (float)timeScaleField.GetValue(GameClock.Instance);
                            Debug.Log($"[永夜模式] 保存原始时间流速: {originalTimeScale}");
                        }

                        // 设置新的时间流速：6 = 60/10，即现实1秒=游戏内10秒
                        timeScaleField.SetValue(GameClock.Instance, nightTimeScale);

                        // 记录调试信息
                        if (Time.frameCount % 300 == 0) // 每300帧记录一次，避免日志过多
                        {
                            Debug.Log($"[永夜模式] 时间流速设置为: {nightTimeScale} (现实1秒=游戏内10秒)");
                        }
                    }
                    else
                    {
                        // 如果找不到clockTimeScale字段，尝试其他可能的字段名
                        var alternativeFields = new[] { "timeScale", "gameTimeScale", "timeMultiplier", "clockSpeed" };
                        foreach (var fieldName in alternativeFields)
                        {
                            var field = gameClockType.GetField(fieldName,
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                                System.Reflection.BindingFlags.Public);

                            if (field != null && field.FieldType == typeof(float))
                            {
                                if (originalTimeScale == 60f)
                                {
                                    originalTimeScale = (float)field.GetValue(GameClock.Instance);
                                    Debug.Log($"[永夜模式] 通过字段 '{fieldName}' 保存原始时间流速: {originalTimeScale}");
                                }

                                field.SetValue(GameClock.Instance, nightTimeScale);

                                if (Time.frameCount % 300 == 0)
                                {
                                    Debug.Log($"[永夜模式] 通过字段 '{fieldName}' 设置时间流速为: {nightTimeScale}");
                                }
                                break;
                            }
                        }
                    }

                    // 注意：移除了 SetFixedNightTime() 调用，不再重置时间
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[永夜模式] 设置时间流速失败: " + ex.Message);
            }
        }

        private void ResetEnvironment()
        {
            try
            {
                RenderSettings.fog = false;
                RenderSettings.ambientIntensity = 1f;
                isFogInitialized = false;

                // 恢复原始时间流速
                RestoreTimeScale();

                Debug.Log($"[永夜模式] 环境设置已重置");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[永夜模式] 重置环境失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 恢复原始时间流速
        /// </summary>
        private void RestoreTimeScale()
        {
            try
            {
                if (GameClock.Instance != null && originalTimeScale != 60f)
                {
                    var gameClockType = GameClock.Instance.GetType();

                    var timeScaleField = gameClockType.GetField("clockTimeScale",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Public);

                    if (timeScaleField != null && timeScaleField.FieldType == typeof(float))
                    {
                        timeScaleField.SetValue(GameClock.Instance, originalTimeScale);
                        Debug.Log($"[永夜模式] 恢复时间流速为: {originalTimeScale}");
                    }
                    else
                    {
                        // 尝试其他可能的字段名
                        var alternativeFields = new[] { "timeScale", "gameTimeScale", "timeMultiplier", "clockSpeed" };
                        foreach (var fieldName in alternativeFields)
                        {
                            var field = gameClockType.GetField(fieldName,
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                                System.Reflection.BindingFlags.Public);

                            if (field != null && field.FieldType == typeof(float))
                            {
                                field.SetValue(GameClock.Instance, originalTimeScale);
                                Debug.Log($"[永夜模式] 通过字段 '{fieldName}' 恢复时间流速");
                                break;
                            }
                        }
                    }

                    originalTimeScale = 60f; // 重置
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[永夜模式] 恢复时间流速失败: {ex.Message}");
            }
        }

        private bool IsGameMapScene(string sceneName)
        {
            string text = sceneName.ToLower();
            string[] excludedScenes = {
        "menu", "lobby", "base", "home", "loading",
        "prologue", "tutorial", "intro"
    };

            // 明确识别实验室地图
            if (IsLabScene(sceneName))
            {
                return true;
            }

            foreach (string excluded in excludedScenes)
            {
                if (text.Contains(excluded))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// 撤离点限制系统 - 根据不同地图应用不同限制
    /// </summary>
    public class ExtractionPointSystem
    {
        private ModBehaviour mod;
        private bool isExtractionLimited = false;

        // 撤离点系统字段
        private List<GameObject> allExtractionPoints = new List<GameObject>();
        private List<GameObject> activeExtractionPoints = new List<GameObject>(); // 改为列表支持多个撤离点
        private bool hasInitialized = false;

        // 地图特定的撤离点限制配置
        private Dictionary<string, int> mapExtractionLimits = new Dictionary<string, int>
    {
        {"Level_Farm_01", 3},        // 农场镇：6个撤离点限制为3个（折半）
        {"Level_JLab_1", 1},         // 实验室：限制为1个撤离点
        {"Level_JLab_2", 1},         // 新增：实验室下层也限制为1个撤离点
        {"Level_HiddenWarehouse", 0}, // 仓库区：0表示不做限制
        {"Level_GroundZero_1", 0},   // 零号区：0表示不做限制
        {"Level_StormZone_1", 1}     // 风暴区：默认限制为1个
    };

        public ExtractionPointSystem(ModBehaviour modBehaviour)
        {
            mod = modBehaviour;
        }

        public void SetExtractionLimited(bool limited)
        {
            isExtractionLimited = limited;
            if (!limited)
            {
                ResetExtractionSystem();
            }
        }

        public bool IsExtractionLimited()
        {
            return isExtractionLimited;
        }

        public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!isExtractionLimited) return;

            string sceneName = scene.name;
            if (!mapExtractionLimits.ContainsKey(sceneName) || mapExtractionLimits[sceneName] == 0)
            {
                // 该地图不做限制或不在配置中
                return;
            }

            hasInitialized = false;
            allExtractionPoints.Clear();
            activeExtractionPoints.Clear();

            if (IsGameMap(sceneName))
            {
                mod.StartCoroutine(ProcessGameMap(sceneName));
            }
        }

        public void Update()
        {
            if (!isExtractionLimited) return;
            if (!hasInitialized) return;
        }

        private IEnumerator ProcessGameMap(string sceneName)
        {
            yield return new WaitForSeconds(3f);

            FindAllExtractionPoints();
            int limit = mapExtractionLimits[sceneName];

            if (allExtractionPoints.Count > limit && limit > 0) // 只有在有多个撤离点且需要限制时才选择
            {
                SelectActiveExtractionPoints(limit);
                SetupActiveExtractionPoints();
                ShowExtractionInfo(sceneName, limit);
                hasInitialized = true;
            }
            else if (allExtractionPoints.Count <= limit || limit == 0)
            {
                // 撤离点数量不超过限制或不限制，全部可用
                activeExtractionPoints = new List<GameObject>(allExtractionPoints);
                ShowNoLimitInfo(sceneName);
                hasInitialized = true;
            }
        }

        private void FindAllExtractionPoints()
        {
            allExtractionPoints.Clear();

            // 更精确的撤离点查找
            GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();

            foreach (GameObject obj in allObjects)
            {
                if (obj == null || !obj.activeInHierarchy) continue;

                // 检查是否有碰撞体
                Collider collider = obj.GetComponent<Collider>();
                if (collider == null) continue;

                string name = obj.name.ToLower();

                // 更精确的撤离点识别
                bool isExtractionPoint =
                    (name.Contains("exit") && !name.Contains("fire")) ||
                    (name.Contains("extract") && !name.Contains("text")) ||
                    (name.Contains("evac") && !name.Contains("deevac")) ||
                    name.Contains("exfil") ||
                    name.Contains("撤离");

                // 检查位置是否合理（不在空中或地下）
                if (isExtractionPoint && IsValidExtractionPosition(obj.transform.position))
                {
                    allExtractionPoints.Add(obj);
                }
            }
        }

        private bool IsValidExtractionPosition(Vector3 position)
        {
            // 简单的合理性检查
            return position.y > -10f && position.y < 1000f;
        }

        private void SelectActiveExtractionPoints(int limit)
        {
            if (allExtractionPoints.Count == 0) return;

            // 创建一个临时列表用于选择
            List<GameObject> availablePoints = new List<GameObject>(allExtractionPoints);
            activeExtractionPoints.Clear();

            // 优先选择名称中包含特定关键词的撤离点
            GameObject mainPoint = availablePoints.Find(p =>
                p.name.ToLower().Contains("main") ||
                p.name.ToLower().Contains("primary"));

            if (mainPoint != null)
            {
                activeExtractionPoints.Add(mainPoint);
                availablePoints.Remove(mainPoint);
            }

            // 随机选择剩余的点直到达到限制数量
            while (activeExtractionPoints.Count < limit && availablePoints.Count > 0)
            {
                int index = UnityEngine.Random.Range(0, availablePoints.Count);
                activeExtractionPoints.Add(availablePoints[index]);
                availablePoints.RemoveAt(index);
            }
        }

        private void SetupActiveExtractionPoints()
        {
            foreach (var point in activeExtractionPoints)
            {
                if (point == null) continue;

                // 为活跃撤离点添加标记组件
                ExtractionPointMarker marker = point.AddComponent<ExtractionPointMarker>();
                marker.Initialize(this);
            }
        }

        private void ShowExtractionInfo(string sceneName, int limit)
        {
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null)
                {
                    string sceneDisplayName = GetSceneDisplayName(sceneName);
                    string message = mod.UseEnglish ?
                        $"Top Secret: {limit} extraction points available in {sceneDisplayName}" :
                        $"绝密难度：{sceneDisplayName}中 {limit} 个撤离点可用";

                    main.PopText(message, 6f);
                    Debug.Log($"[撤离点系统] 地图 {sceneName} 已选择 {activeExtractionPoints.Count} 个撤离点，总撤离点数量: {allExtractionPoints.Count}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[撤离点提示] 显示信息失败: " + ex.Message);
            }
        }

        private void ShowNoLimitInfo(string sceneName)
        {
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null)
                {
                    string sceneDisplayName = GetSceneDisplayName(sceneName);
                    string message = mod.UseEnglish ?
                        $"Top Secret: All extraction points available in {sceneDisplayName}" :
                        $"绝密难度：{sceneDisplayName}中所有撤离点可用";

                    main.PopText(message, 4f);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[撤离点提示] 显示信息失败: " + ex.Message);
            }
        }

        private string GetSceneDisplayName(string sceneName)
        {
            // 场景名称映射
            Dictionary<string, string> sceneNameMap = new Dictionary<string, string>
        {
            {"Level_Farm_01", "农场镇"},
            {"Level_HiddenWarehouse", "仓库区"},
            {"Level_GroundZero_1", "零号区"},
            {"Level_JLab_1", "J-lab实验室上层"},
            {"Level_JLab_2", "J-lab实验室下层"}, // 新增实验室下层映射
            {"Level_StormZone_1", "风暴区"}
        };

            if (mod.UseEnglish)
            {
                // 英文名称映射
                Dictionary<string, string> englishNameMap = new Dictionary<string, string>
            {
                {"Level_Farm_01", "Farm Town"},
                {"Level_HiddenWarehouse", "Warehouse Area"},
                {"Level_GroundZero_1", "Ground Zero"},
                {"Level_JLab_1", "J-Lab Upper"},
                {"Level_JLab_2", "J-Lab Lower"}, // 新增实验室下层英文映射
                {"Level_StormZone_1", "Storm Zone"}
            };
                return englishNameMap.ContainsKey(sceneName) ? englishNameMap[sceneName] : sceneName;
            }
            else
            {
                return sceneNameMap.ContainsKey(sceneName) ? sceneNameMap[sceneName] : sceneName;
            }
        }

        private void ResetExtractionSystem()
        {
            // 移除所有标记组件
            foreach (GameObject point in allExtractionPoints)
            {
                if (point != null)
                {
                    ExtractionPointMarker marker = point.GetComponent<ExtractionPointMarker>();
                    if (marker != null)
                    {
                        UnityEngine.Object.Destroy(marker);
                    }
                }
            }

            allExtractionPoints.Clear();
            activeExtractionPoints.Clear();
            hasInitialized = false;
        }

        private bool IsGameMap(string sceneName)
        {
            return !sceneName.Contains("Menu") && !sceneName.Contains("Lobby") &&
                   !sceneName.Contains("Base") && !sceneName.Contains("Loading");
        }

        // 撤离点标记组件
        public class ExtractionPointMarker : MonoBehaviour
        {
            private ExtractionPointSystem system;
            private bool playerInRange = false;

            public void Initialize(ExtractionPointSystem extractionSystem)
            {
                system = extractionSystem;
            }

            private void OnTriggerEnter(Collider other)
            {
                if (IsPlayerObject(other.gameObject))
                {
                    playerInRange = true;
                    ShowActiveExtractionMessage();
                }
            }

            private void OnTriggerExit(Collider other)
            {
                if (IsPlayerObject(other.gameObject))
                {
                    playerInRange = false;
                }
            }

            private void ShowActiveExtractionMessage()
            {
                try
                {
                    CharacterMainControl main = CharacterMainControl.Main;
                    if (main != null)
                    {
                        string message = system.mod.UseEnglish ?
                            "Active Extraction Point (Top Secret)" :
                            "可撤离点（绝密难度）";
                        main.PopText(message, 3f);
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("[撤离点标记] 显示消息失败: " + ex.Message);
                }
            }

            private bool IsPlayerObject(GameObject obj)
            {
                if (obj == null) return false;
                if (obj.CompareTag("Player")) return true;

                string name = obj.name.ToLower();
                if (name.Contains("player") || name.Contains("character")) return true;

                Transform parent = obj.transform.parent;
                while (parent != null)
                {
                    if (parent.CompareTag("Player")) return true;
                    parent = parent.parent;
                }

                return false;
            }
        }
    }

    /// <summary>
    /// 隐藏分系统 - 修改版本，支持自定义三个难度规则
    /// </summary>
    [System.Serializable]
    public class HiddenScoreSystem
    {
        public float playerScore = 3000f;  // 修改：默认分数改为2000
        public float minScore = 0f;     // 修改：最低分数改为1000
        public float maxScore = 10000f;     // 修改：最高分数改为4000

        // 修改：支持自定义三个难度的分数变化规则
        public Dictionary<MapDifficulty, DifficultyScoreRule> difficultyScoreRules = new Dictionary<MapDifficulty, DifficultyScoreRule>
        {
            {
                MapDifficulty.Normal,
                new DifficultyScoreRule { killScore = 1f, extractSuccessScore = 50f, extractFailScore = -200f }
            },
            {
                MapDifficulty.Confidential,
                new DifficultyScoreRule { killScore = 2f, extractSuccessScore = 100f, extractFailScore = -400f }
            },
            {
                MapDifficulty.TopSecret,
                new DifficultyScoreRule { killScore = 4f, extractSuccessScore = 200f, extractFailScore = -600f }


            },
            {
                MapDifficulty.FinalNight,
                new DifficultyScoreRule { killScore = 4f, extractSuccessScore = 200f, extractFailScore = -600f }
             }
        };

        [System.NonSerialized]
        public int currentKills = 0;
        [System.NonSerialized]
        public bool hasExtracted = false;
        [System.NonSerialized]
        public float scoreAtRoundStart = 3000f;  // 修改：默认分数改为2000

        [System.NonSerialized]
        public HiddenScoreEffectConfig config;

        public void OnKill(MapDifficulty difficulty)
        {
            if (difficultyScoreRules.ContainsKey(difficulty))
            {
                var rule = difficultyScoreRules[difficulty];
                playerScore = Mathf.Min(playerScore + rule.killScore, maxScore);
                currentKills++;
                Debug.Log($"[HiddenScore] 玩家击杀，获得{rule.killScore}分，当前分数: {playerScore}");
            }
        }

        public void OnExtractSuccess(MapDifficulty difficulty)
        {
            if (!hasExtracted && difficultyScoreRules.ContainsKey(difficulty))
            {
                var rule = difficultyScoreRules[difficulty];
                playerScore = Mathf.Min(playerScore + rule.extractSuccessScore, maxScore);
                hasExtracted = true;
                Debug.Log($"[HiddenScore] 撤离成功，获得{rule.extractSuccessScore}分，分数增加至: {playerScore}");
                StartNewRound();
            }
        }

        public void OnExtractFail(MapDifficulty difficulty)
        {
            if (difficultyScoreRules.ContainsKey(difficulty))
            {
                var rule = difficultyScoreRules[difficulty];
                playerScore = Mathf.Max(playerScore + rule.extractFailScore, minScore);
                Debug.Log($"[HiddenScore] 撤离失败，扣除{Math.Abs(rule.extractFailScore)}分，分数减少至: {playerScore}");
                StartNewRound();
            }
        }

        public void StartNewRound()
        {
            scoreAtRoundStart = playerScore;
            currentKills = 0;
            hasExtracted = false;
            Debug.Log($"[HiddenScore] 新回合开始，基础分数: {scoreAtRoundStart}");
        }

        public float GetAIDifficultyMultiplier()
        {
            if (config == null) return 1.0f;

            float normalizedScore = (playerScore - minScore) / (maxScore - minScore);

            if (config.highScoreHigherDifficulty)
            {
                return Mathf.Lerp(config.minDifficultyMultiplier,
                                config.maxDifficultyMultiplier,
                                normalizedScore);
            }
            else
            {
                return Mathf.Lerp(config.maxDifficultyMultiplier,
                                config.minDifficultyMultiplier,
                                normalizedScore);
            }
        }

        public float GetDetectionAngleMultiplier()
        {
            if (config == null) return 1.0f;

            float normalizedScore = (playerScore - minScore) / (maxScore - minScore);

            if (config.visionIncreaseWithScore)
            {
                return Mathf.Lerp(config.minVisionMultiplier,
                                config.maxVisionMultiplier,
                                normalizedScore);
            }
            else
            {
                return Mathf.Lerp(config.maxVisionMultiplier,
                                config.minVisionMultiplier,
                                normalizedScore);
            }
        }

        public (float lootMultiplier, float qualityMultiplier) GetLootMultipliers(float baseLoot, float baseQuality, MapDifficulty difficulty)
        {
            if (config == null) return (baseLoot, baseQuality);

            float scoreAdjustment = 0f;
            float normalizedScore = (playerScore - 2000f) / 2000f;  // 修改：基于2000分的基准

            if (config.highScoreHigherLoot)
            {
                scoreAdjustment = normalizedScore * config.lootAdjustStrength;
            }
            else
            {
                scoreAdjustment = -normalizedScore * config.lootAdjustStrength;
            }

            float minLoot = difficulty == MapDifficulty.Confidential ? 1.0f :
                           difficulty == MapDifficulty.TopSecret ? 1.0f : 0.1f;
            float minQuality = difficulty == MapDifficulty.Confidential ? 1.0f :
                              difficulty == MapDifficulty.TopSecret ? 1.3f : 0.1f;

            minLoot = Mathf.Max(minLoot, config.minLootMultiplier);
            minQuality = Mathf.Max(minQuality, config.minLootMultiplier);

            float finalLoot = Mathf.Clamp(baseLoot + scoreAdjustment, minLoot, config.maxLootMultiplier);
            float finalQuality = Mathf.Clamp(baseQuality + scoreAdjustment, minQuality, config.maxLootMultiplier);

            return (finalLoot, finalQuality);
        }

        // 新增：获取敌人属性倍率 - 修改：由相加改为相乘
        public (float healthMultiplier, float damageMultiplier, float speedMultiplier) GetEnemyStatMultipliers(float baseHealth, float baseDamage, float baseSpeed)
        {
            if (config == null) return (baseHealth, baseDamage, baseSpeed);

            float normalizedScore = (playerScore - minScore) / (maxScore - minScore);
            float statMultiplier = 1.0f;

            float adjustedStrength = config.enemyStatAdjustStrength * 0.5f; // 降低50%的调整强度

            if (config.highScoreHigherDifficulty)
            {
                statMultiplier = Mathf.Lerp(1.0f, 1.0f + adjustedStrength, normalizedScore);
            }
            else
            {
                statMultiplier = Mathf.Lerp(1.0f + adjustedStrength, 1.0f, normalizedScore);
            }

            // 应用相乘调整
            float finalHealth = baseHealth;
            float finalDamage = baseDamage;
            float finalSpeed = baseSpeed;

            // 限制在最小和最大倍率范围内
            finalHealth = Mathf.Clamp(finalHealth, config.minEnemyStatMultiplier, config.maxEnemyStatMultiplier);
            finalDamage = Mathf.Clamp(finalDamage, config.minEnemyStatMultiplier, config.maxEnemyStatMultiplier);
            finalSpeed = Mathf.Clamp(finalSpeed, config.minEnemyStatMultiplier, config.maxEnemyStatMultiplier);

            return (finalHealth, finalDamage, finalSpeed);
        }
    }

    /// <summary>
    /// Harmony补丁 - 敌人子弹质量调整
    /// </summary>
    [HarmonyPatch(typeof(CharacterRandomPreset))]
    internal static class EnemyBulletQualityPatch
    {
        /// <summary>
        /// 补丁目标：CharacterRandomPreset.AddBullet方法
        /// </summary>
        [HarmonyPatch("AddBullet")]
        [HarmonyPrefix]
        static void Prefix(CharacterRandomPreset __instance, ref RandomContainer<int> ___bulletQualityDistribution)
        {
            try
            {
                // 获取MOD实例
                var modInstance = ModBehaviour.Instance;
                if (modInstance == null || !modInstance.IsModEnabled()) return;

                // 根据难度调整子弹质量
                modInstance.EnhancedAdjustBulletQualityByDifficulty(ref ___bulletQualityDistribution, __instance);
            }
            catch (System.Exception)
            {
                // 静默处理错误，避免频繁报错影响性能
            }
        }
    }

    /// <summary>
    /// 主MOD类 - 修复配置保存问题
    /// </summary>
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        #region Harmony集成
        private Harmony harmony;
        private static ModBehaviour instance;

        public static ModBehaviour Instance
        {
            get { return instance; }
            private set { instance = value; }
        }

        /// <summary>
        /// 公共方法：检查是否为基地场景
        /// </summary>
        public bool IsBaseScenePublic(string sceneName)
        {
            return IsBaseScene(sceneName);
        }

        /// <summary>
        /// 检查MOD是否启用（公共访问方法）
        /// </summary>
        public bool IsModEnabled()
        {
            return isModEnabled;
        }

        /// <summary>
        /// 获取语言设置（公共访问方法）
        /// </summary>
        public bool UseEnglish
        {
            get { return useEnglish; }
        }

        /// <summary>
        /// 增强的子弹质量调整系统 - 修复版本
        /// </summary>
        public void EnhancedAdjustBulletQualityByDifficulty(ref RandomContainer<int> bulletQualityDistribution, CharacterRandomPreset preset)
        {
            if (bulletQualityDistribution?.entries == null || bulletQualityDistribution.entries.Count == 0)
                return;

            var entries = bulletQualityDistribution.entries;
            int highestQuality = GetHighestQualityValue(entries);
            int lowestQuality = GetLowestQualityValue(entries);

            // 获取敌人名称和类型
            string enemyName = GetEnemyName(preset);
            string enemyType = GetEnemyType(enemyName);

            // 修复：首先检查顶级子弹选项，这个应该具有最高优先级
            if ((currentDifficulty == MapDifficulty.TopSecret || currentDifficulty == MapDifficulty.FinalNight) && modConfig.topBulletConfig.enabled)
            {
                // 所有敌人使用顶级子弹
                AdjustForAllTopBullets(entries, highestQuality);
                Debug.Log($"[MapLevel] 顶级子弹模式生效 - 敌人: {enemyName} 类型: {enemyType}");
                return;
            }

            // 修改：移除自定义预设的子弹质量调整，不允许修改子弹质量

            // 修复：最后根据难度进行标准调整
            switch (currentDifficulty)
            {
                case MapDifficulty.Confidential:
                    AdjustForConfidentialDifficulty(entries, lowestQuality, highestQuality, enemyName, enemyType);
                    Debug.Log($"[MapLevel] 机密难度子弹调整生效 - 敌人: {enemyName} 类型: {enemyType}");
                    break;

                case MapDifficulty.TopSecret:
                case MapDifficulty.FinalNight:
                    AdjustForTopSecretDifficulty(entries, lowestQuality, highestQuality, enemyName, enemyType);
                    Debug.Log($"[MapLevel] {(currentDifficulty == MapDifficulty.TopSecret ? "绝密" : "终夜")}难度子弹调整生效 - 敌人: {enemyName} 类型: {enemyType}");
                    break;

                case MapDifficulty.Normal:
                default:
                    // 普通难度：不调整
                    break;
            }
        }

        /// <summary>
        /// 所有敌人使用顶级子弹的调整方法
        /// </summary>
        private void AdjustForAllTopBullets(List<RandomContainer<int>.Entry> entries, int highestQuality)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                // 将所有子弹质量设置为最高
                entry.value = highestQuality;
                entries[i] = entry;
            }
        }

        /// <summary>
        /// 获取敌人名称
        /// </summary>
        private string GetEnemyName(CharacterRandomPreset preset)
        {
            if (preset == null) return "未知敌人";

            try
            {
                // 尝试从预设名称获取
                string presetName = preset.name ?? "";
                return presetName;
            }
            catch
            {
                return "未知敌人";
            }
        }

        /// <summary>
        /// 统一的数值格式化方法 - 新增修复方法
        /// </summary>
        private string FormatValue(float value, string chineseFormat = "F0", string englishFormat = "F1")
        {
            if (useEnglish)
            {
                return value.ToString(englishFormat);
            }
            else
            {
                return value.ToString(chineseFormat);
            }
        }

        /// <summary>
        /// 统一的倍率显示格式化 - 新增修复方法
        /// </summary>
        private string FormatMultiplier(float value)
        {
            if (useEnglish)
            {
                return value.ToString("F1") + "x"; // 英文使用1位小数
            }
            else
            {
                return value.ToString("F1") + "x"; // 中文也使用1位小数保持一致性
            }
        }

        /// <summary>
        /// 获取敌人类型 - 精确分类
        /// </summary>
        private string GetEnemyType(string enemyName)
        {
            if (string.IsNullOrEmpty(enemyName)) return "普通敌人";

            string lowerName = enemyName.ToLower();

            // BOSS单位检测
            string[] bossKeywords = {
                "boss_sniper", "劳登", "sniper",
                "speedy", "急速团长",
                "short", "矮鸭", "eagle",
                "boss_shot", "喷子",
                "server", "矿长", "guardian",
                "xing", "大兴兴",
                "vida", "维达",
                "baleader", "ba队长",
                "senor", "高级工程师", "engineer",
                "boss_3shot", "三枪哥",
                "prison_boss", "典狱长"
            };

            // 保镖单位检测
            string[] bodyguardKeywords = {
                "xings", "小小兴",
                "speedychild", "急速团成员",
                "baleader_child", "普通ba",
                "3shot_child", "三枪弟"
            };

            // 拾荒者检测
            if (lowerName.Contains("cname_scav") || lowerName.Contains("scav") || lowerName.Contains("拾荒者"))
            {
                return "Scav";
            }
            // 雇佣兵检测
            else if (lowerName.Contains("cname_usec") || lowerName.Contains("usec") || lowerName.Contains("雇佣兵"))
            {
                return "Usec";
            }
            // 游荡者检测
            else if (lowerName.Contains("cname_raider") || lowerName.Contains("raider") || lowerName.Contains("游荡者"))
            {
                return "Raider";
            }
            else if (bossKeywords.Any(keyword => lowerName.Contains(keyword)))
            {
                return "BOSS";
            }
            else if (bodyguardKeywords.Any(keyword => lowerName.Contains(keyword)))
            {
                return "保镖";
            }

            return "普通敌人";
        }

        /// <summary>
        /// 获取最高质量值
        /// </summary>
        private int GetHighestQualityValue(List<RandomContainer<int>.Entry> entries)
        {
            if (entries == null || entries.Count == 0) return 0;

            // 假设最后一个条目有最高质量值
            return entries[entries.Count - 1].value;
        }

        /// <summary>
        /// 获取最低质量值
        /// </summary>
        private int GetLowestQualityValue(List<RandomContainer<int>.Entry> entries)
        {
            if (entries == null || entries.Count == 0) return 0;

            // 假设第一个条目有最低质量值
            return entries[0].value;
        }

        /// <summary>
        /// 机密难度调整 - 根据敌人类型精细化调整
        /// </summary>
        private void AdjustForConfidentialDifficulty(List<RandomContainer<int>.Entry> entries, int lowestQuality, int highestQuality, string enemyName, string enemyType)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                int originalValue = entry.value;
                float positionInRange = (float)(originalValue - lowestQuality) / (highestQuality - lowestQuality);

                int newValue = originalValue;

                // 根据敌人类型应用不同的调整策略
                switch (enemyType)
                {
                    case "Scav": // 拾荒者 - 大部分使用普通弹药，极小概率高级子弹
                        if (positionInRange < 0.8f) // 80%概率使用低质量子弹
                        {
                            // 保持原样或轻微降低
                            newValue = Mathf.Max(originalValue - 1, lowestQuality);
                        }
                        else if (positionInRange < 0.95f) // 15%概率使用中等质量
                        {
                            // 轻微提升
                            newValue = originalValue + 1;
                        }
                        else // 5%概率使用较高质量
                        {
                            // 中等提升
                            newValue = originalValue + 2;
                        }
                        break;

                    case "Usec": // 雇佣兵 - 机密难度降低高级子弹刷新率
                    case "Raider": // 游荡者
                        if (positionInRange < 0.5f) // 50%低质量
                        {
                            newValue = originalValue;
                        }
                        else if (positionInRange < 0.8f) // 30%中等质量
                        {
                            newValue = originalValue + 1;
                        }
                        else if (positionInRange < 0.95f) // 15%较高质量
                        {
                            newValue = originalValue + 2;
                        }
                        else // 5%高质量
                        {
                            newValue = originalValue + 2;
                        }
                        break;

                    case "BOSS": // BOSS - 使用最高级子弹
                        newValue = highestQuality;
                        break;

                    case "保镖": // 保镖 - 使用较高级子弹
                        if (positionInRange < 0.5f)
                        {
                            newValue = originalValue + 2;
                        }
                        else
                        {
                            newValue = originalValue + 3;
                        }
                        break;

                    default: // 普通敌人
                        if (positionInRange < 0.6f)
                        {
                            newValue = originalValue;
                        }
                        else if (positionInRange < 0.9f)
                        {
                            newValue = originalValue + 1;
                        }
                        else
                        {
                            newValue = originalValue + 2;
                        }
                        break;
                }

                // 确保值在有效范围内
                newValue = Mathf.Clamp(newValue, lowestQuality, highestQuality);
                entry.value = newValue;
                entries[i] = entry;
            }
        }

        /// <summary>
        /// 绝密难度调整 - 根据敌人类型精细化调整
        /// </summary>
        private void AdjustForTopSecretDifficulty(List<RandomContainer<int>.Entry> entries, int lowestQuality, int highestQuality, string enemyName, string enemyType)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                int originalValue = entry.value;
                float positionInRange = (float)(originalValue - lowestQuality) / (highestQuality - lowestQuality);

                int newValue = originalValue;

                // 根据敌人类型应用不同的调整策略
                switch (enemyType)
                {
                    case "Scav": // 拾荒者 - 比机密好一点，但比雇佣兵和游荡者明显低
                        if (positionInRange < 0.7f) // 70%概率使用低质量子弹
                        {
                            newValue = originalValue;
                        }
                        else if (positionInRange < 0.9f) // 20%概率使用中等质量
                        {
                            newValue = originalValue + 1;
                        }
                        else // 10%概率使用较高质量
                        {
                            newValue = originalValue + 2;
                        }
                        break;

                    case "Usec": // 雇佣兵 - 绝密难度使用最顶级子弹
                    case "Raider": // 游荡者
                        if (positionInRange < 0.2f) // 20%较高质量
                        {
                            newValue = originalValue + 2;
                        }
                        else if (positionInRange < 0.5f) // 30%高质量
                        {
                            newValue = originalValue + 3;
                        }
                        else // 50%最顶级质量
                        {
                            newValue = highestQuality;
                        }
                        break;

                    case "BOSS": // BOSS - 使用最高级子弹
                        newValue = highestQuality;
                        break;

                    case "保镖": // 保镖 - 使用高级子弹
                        if (positionInRange < 0.3f)
                        {
                            newValue = originalValue + 2;
                        }
                        else if (positionInRange < 0.7f)
                        {
                            newValue = originalValue + 3;
                        }
                        else
                        {
                            newValue = highestQuality;
                        }
                        break;

                    default: // 普通敌人
                        if (positionInRange < 0.5f)
                        {
                            newValue = originalValue + 1;
                        }
                        else if (positionInRange < 0.8f)
                        {
                            newValue = originalValue + 2;
                        }
                        else
                        {
                            newValue = originalValue + 3;
                        }
                        break;
                }

                // 确保值在有效范围内
                newValue = Mathf.Clamp(newValue, lowestQuality, highestQuality);
                entry.value = newValue;
                entries[i] = entry;
            }
        }

        /// <summary>
        /// 初始化Harmony
        /// </summary>
        private void InitializeHarmony()
        {
            try
            {
                harmony = new Harmony("com.duckov.maplvl.bulletquality");
                harmony.PatchAll();
                Debug.Log("[MapLevel] Harmony补丁已加载");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[MapLevel] Harmony初始化失败: {e.Message}");
            }
        }

        /// <summary>
        /// 清理Harmony补丁
        /// </summary>
        private void CleanupHarmony()
        {
            try
            {
                harmony?.UnpatchAll();
                harmony = null;
                Debug.Log("[MapLevel] Harmony补丁已清理");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[MapLevel] Harmony清理失败: {e.Message}");
            }
        }
        #endregion

        #region 基础设置
        // 修复：将字段改为private，通过公共方法访问
        private bool isModEnabled = true;
        private bool showMenu = false;
        private bool showSimpleMenu = false;
        private string modDirectory;

        // 新增：菜单动画系统
        private MenuAnimationSystem menuAnimationSystem;

        private string currentSceneName = "";
        private bool isInBaseScene = false;
        private bool isDifficultyLocked = false;
        private MapDifficulty lockedDifficulty = MapDifficulty.Normal;

        private KeyCode menuToggleKey = KeyCode.F2;
        private string menuToggleKeyString = "F2";

        private int selectedTab = 0;
        private Vector2 scrollPosition = Vector2.zero;

        private bool useEnglish = false;

        private GUIStyle greenWindowStyle;
        private GUIStyle largeButtonStyle;
        private GUIStyle largeLabelStyle;
        private bool guiStylesInitialized = false;

        // 新增现代化UI样式
        private GUIStyle modernWindowStyle;
        private GUIStyle titleStyle;
        private GUIStyle tabButtonStyle;
        private GUIStyle tabButtonSelectedStyle;
        private GUIStyle contentStyle;
        private GUIStyle statusEnabledStyle;
        private GUIStyle statusDisabledStyle;
        private GUIStyle cardStyle;
        private GUIStyle sliderStyle;
        private GUIStyle toggleStyle;
        private GUIStyle smallButtonStyle;
        private GUIStyle headerLabelStyle;
        private GUIStyle largeStatusStyle;
        private GUIStyle overlayTextStyle;
        private GUIStyle overlayPanelStyle;

        private HiddenScoreSystem hiddenScore = new HiddenScoreSystem();
        private bool enableHiddenScore = true;

        private CharacterMainControl lastPlayerCharacter = null;
        private bool wasPlayerAlive = true;
        private int lastEnemyCount = 0;
        private float lastHealthCheckTime = 0f;

        // 新增：用于跟踪是否已经处理过撤离成功
        private bool hasProcessedExtractSuccess = false;
        // 新增：延迟检查协程引用
        private Coroutine delayedExtractCheckCoroutine = null;

        // 新增：简单菜单触发间隔控制
        private float lastSimpleMenuCloseTime = 0f;
        private const float SIMPLE_MENU_COOLDOWN = 5f; // 5秒冷却时间

        // 场景名称映射表
        private Dictionary<string, string> sceneNameMap = new Dictionary<string, string>
        {
            {"Base_SceneV2", "基地"},
              {"Level_HiddenWarehouse__CellarUnderGround", "地下基地"}, // 添加新的基地场景
            {"Level_Farm_01", "农场镇"},
            {"Level_HiddenWarehouse", "仓库区"},
            {"Level_GroundZero_1", "零号区"},
            {"Level_JLab_1", "J-lab实验室上层"},
            {"Level_JLab_2", "J-lab实验室下层"}, // 新增实验室下层映射
            {"Level_StormZone_1", "风暴区"}
        };

        // 新增：敌人对象缓存
        private List<CharacterMainControl> cachedEnemies = new List<CharacterMainControl>();
        private float lastEnemyCacheTime = 0f;
        private float enemyCacheInterval = 8f; // 缓存8秒
        #endregion

        #region 难度系统
        public MapDifficulty currentDifficulty = MapDifficulty.Normal;
        private Dictionary<MapDifficulty, DifficultyPreset> difficultyPresets = new Dictionary<MapDifficulty, DifficultyPreset>();
        #endregion

        #region 物资爆率系统
        private LootConfig lootConfig = new LootConfig();
        private FieldInfo countField;
        private FieldInfo qualityField;
        private int recordingLevelConfigID = -1;
        #endregion

        #region 传送台检测优化
        private float lastTeleportCheckTime = 0f;
        private float teleportCheckInterval = 1f; // 每1秒检查一次
        #endregion

        #region AI参数系统
        private AIConfig aiConfig = new AIConfig();
        #endregion

        #region 传送台检测系统
        private bool isTeleportUIOpen = false;
        private GameObject lastTeleportUI = null;
        private bool teleportDetectionEnabled = true;
        #endregion

        #region 配置管理 - 修复文件配置系统
        private ModConfig modConfig = new ModConfig();
        private string configFilePath;
        private string settingsFilePath;
        private bool configLoaded = false;

        // 配置监控时间戳
        private DateTime lastConfigModTime = DateTime.MinValue;
        private DateTime lastSettingsModTime = DateTime.MinValue;
        #endregion

        #region 新增系统
        // 新增：永夜系统和撤离点系统
        private NightModeSystem nightModeSystem;
        private ExtractionPointSystem extractionSystem;


        // 修复的护甲检测系统
        private FixedArmorDetectionSystem fixedArmorDetectionSystem;
        #endregion

        #region 敌人属性修改系统
        private float lastEnemyStatApplyTime = 0f;
        private float enemyStatApplyInterval = 10; // 每10检查一次
        #endregion

        #region 更新公告系统
        private bool showUpdateNotice = false;
        private string currentModVersion = "6.0";
        private Vector2 updateNoticeScroll = Vector2.zero;
        private bool updateNoticeInitialized = false;
        #endregion

        #region 增强的敌人识别系统
        /// <summary>
        /// 增强的敌人识别方法 - 精确识别敌对单位
        /// </summary>
        private bool IsHostileEnemy(CharacterMainControl character)
        {
            if (character == null) return false;

            // 方法1：直接检查是否是玩家控制的主角
            if (IsPlayerCharacter(character)) return false;

            // 方法2：通过LevelManager检查
            if (IsMainPlayer(character)) return false;

            return true;
        }

        /// <summary>
        /// 检查是否是玩家控制的主角
        /// </summary>
        private bool IsPlayerCharacter(CharacterMainControl character)
        {
            try
            {
                // 方法1：通过LevelManager检查
                var mainCharacter = LevelManager.Instance?.MainCharacter;
                if (mainCharacter != null && character == mainCharacter)
                {
                    return true;
                }

                // 方法2：检查是否是玩家对象
                if (character.CompareTag("Player"))
                {
                    return true;
                }

                // 方法3：检查名称包含玩家相关关键词
                string charName = character.name.ToLower();
                string[] playerKeywords = { "player", "maincharacter", "主角", "玩家" };
                if (playerKeywords.Any(keyword => charName.Contains(keyword)))
                {
                    return true;
                }

                // 方法4：检查是否有玩家特有的组件
                var components = character.GetComponents<MonoBehaviour>();
                var playerSpecificComponents = components.Where(c =>
                    c != null && c.GetType().Name.ToLower().Contains("player"));
                if (playerSpecificComponents.Any())
                {
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查玩家角色失败: {e.Message}");
            }

            return false;
        }

        /// <summary>
        /// 检查是否是主角
        /// </summary>
        private bool IsMainPlayer(CharacterMainControl character)
        {
            try
            {
                var mainChar = CharacterMainControl.Main;
                if (mainChar != null)
                {
                    // 通过实例ID比较
                    if (character.GetInstanceID() == mainChar.GetInstanceID())
                        return true;

                    // 通过游戏对象比较
                    if (character.gameObject == mainChar.gameObject)
                        return true;
                }

                // 检查LevelManager中的主角
                var levelManagerMain = LevelManager.Instance?.MainCharacter;
                if (levelManagerMain != null && character == levelManagerMain)
                    return true;

            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查主角失败: {e.Message}");
            }

            return false;
        }

        #endregion

        void Awake()
        {
            // 设置静态实例
            Instance = this;

            // 初始化Harmony
            InitializeHarmony();

            // 修复配置路径 - 使用MOD文件夹
            string assemblyLocation = Assembly.GetExecutingAssembly().Location;
            modDirectory = Path.GetDirectoryName(assemblyLocation);
            configFilePath = Path.Combine(modDirectory, "MapLevel_Config.cfg");
            settingsFilePath = Path.Combine(modDirectory, "MapLevel_Settings.cfg");

            Debug.Log($"[MapLevel] MOD初始化 - 配置路径: {configFilePath}");
            Debug.Log($"[MapLevel] MOD初始化 - 设置路径: {settingsFilePath}");

            InitializeDifficultyPresets();
            LoadAllConfigs();

            // 新增：初始化Boss生成和敌人数倍设置
            ApplyBossAndEnemySpawnSettings();

            // 新增：初始化菜单动画系统
            menuAnimationSystem = new MenuAnimationSystem(this);

            // 新增：初始化更新公告
            InitializeUpdateNotice();

            // 修复：确保玻璃大炮默认关闭
            if (!configLoaded)
            {
                modConfig.glassCannonConfig.enabled = false;
                modConfig.topBulletConfig.enabled = false; // 默认关闭顶级子弹
            }

            hiddenScore.config = modConfig.hiddenScoreConfig;
            SceneManager.sceneLoaded += OnSceneLoaded;

            // 新增：初始化新系统
            nightModeSystem = new NightModeSystem(this);
            extractionSystem = new ExtractionPointSystem(this);
            fixedArmorDetectionSystem = gameObject.AddComponent<FixedArmorDetectionSystem>();
            fixedArmorDetectionSystem.Initialize(this);

            // 应用配置
            nightModeSystem.SetNightModeEnabled(modConfig.enableNightMode);
            extractionSystem.SetExtractionLimited(modConfig.enableExtractionLimit && currentDifficulty == MapDifficulty.TopSecret);

            // 优化：降低协程执行频率
            StartCoroutine(AIConfigMonitorRoutine());
            StartCoroutine(HiddenScoreMonitorRoutine());
            StartCoroutine(PlayerStatusMonitorRoutine());
            StartCoroutine(EnemyStatMonitorRoutine()); // 新增：敌人属性修改监控

            InitializeGUIStyles();
            Debug.Log("[MapLevel] 初始化完成");
        }

        #region 配置管理 - 修复文件配置系统实现
        /// <summary>
        /// 加载所有配置 - 文件配置系统版本
        /// </summary>
        private void LoadAllConfigs()
        {
            LoadConfig();
            LoadSettings();
            configLoaded = true;
        }

        /// <summary>
        /// 加载主配置文件 - 修复版本
        /// </summary>
        private void LoadConfig()
        {
            try
            {
                if (File.Exists(configFilePath))
                {
                    Debug.Log($"[MapLevel] 加载主配置文件: {configFilePath}");
                    string[] configLines = File.ReadAllLines(configFilePath);

                    string currentSection = "";
                    bool inLootSection = false;
                    bool inAISection = false;
                    bool inHiddenScoreSection = false;
                    bool inArmorSection = false;
                    bool inGlassCannonSection = false;
                    bool inTopBulletSection = false;
                    bool inEnemyStatSection = false;
                    bool inCustomPresetsSection = false;
                    bool inNightModeSection = false;
                    bool inExtractionSection = false;
                    int currentPresetIndex = -1;

                    foreach (string line in configLines)
                    {
                        string trimmedLine = line.Trim();
                        if (string.IsNullOrEmpty(trimmedLine) || trimmedLine.StartsWith("#"))
                            continue;

                        if (trimmedLine.StartsWith("[") && trimmedLine.EndsWith("]"))
                        {
                            currentSection = trimmedLine.ToLower();
                            inLootSection = currentSection == "[lootconfig]";
                            inAISection = currentSection == "[aiconfig]";
                            inHiddenScoreSection = currentSection == "[hiddenscoreconfig]";
                            inArmorSection = currentSection == "[armorconfig]";
                            inGlassCannonSection = currentSection == "[glasscannonconfig]";
                            inTopBulletSection = currentSection == "[topbulletconfig]";
                            inEnemyStatSection = currentSection == "[enemystatconfig]";
                            inNightModeSection = currentSection == "[nightmode]";
                            inExtractionSection = currentSection == "[extractionlimit]";
                            inCustomPresetsSection = currentSection.StartsWith("[custompreset");

                            if (inCustomPresetsSection)
                            {
                                // 解析预设索引
                                string indexStr = currentSection.Replace("[custompreset", "").Replace("]", "");
                                if (int.TryParse(indexStr, out int index))
                                {
                                    currentPresetIndex = index;
                                    // 确保预设列表足够大
                                    while (modConfig.customPresets.Count <= currentPresetIndex)
                                    {
                                        modConfig.customPresets.Add(new CustomDifficultyPreset());
                                    }
                                }
                            }
                            continue;
                        }

                        string[] parts = line.Split('=');
                        if (parts.Length == 2)
                        {
                            string key = parts[0].Trim();
                            string value = parts[1].Trim();




                            if (inCustomPresetsSection && currentPresetIndex >= 0 && currentPresetIndex < modConfig.customPresets.Count)
                            {
                                var preset = modConfig.customPresets[currentPresetIndex];
                                switch (key)
                                {
                                    case "PresetName":
                                        preset.presetName = value;
                                        break;
                                    case "LootMultiplier":
                                        if (float.TryParse(value, out float lootMult)) preset.lootMultiplier = lootMult;
                                        break;
                                    case "QualityMultiplier":
                                        if (float.TryParse(value, out float qualityMult)) preset.qualityMultiplier = qualityMult;
                                        break;
                                    case "DetectionRange":
                                        if (float.TryParse(value, out float detection)) preset.detectionRange = detection;
                                        break;
                                    case "CombatRange":
                                        if (float.TryParse(value, out float combat)) preset.combatRange = combat;
                                        break;
                                    case "DetectionAngle":
                                        if (float.TryParse(value, out float angle)) preset.detectionAngle = angle;
                                        break;
                                    case "ShowUpdateNotice":
                                        if (bool.TryParse(value, out bool showNotice)) modConfig.showUpdateNotice = showNotice;
                                        break;
                                    case "LastShownVersion":
                                        modConfig.lastShownVersion = value;
                                        break;

                                }
                            }
                            else if (inLootSection)
                            {
                                switch (key)
                                {
                                    case "DropRate":
                                        if (float.TryParse(value, out float dropRate)) lootConfig.dropRate = dropRate;
                                        break;
                                    case "QualityRate":
                                        if (float.TryParse(value, out float qualityRate)) lootConfig.qualityRate = qualityRate;
                                        break;
                                }
                            }
                            else if (inAISection)
                            {
                                switch (key)
                                {
                                    case "DetectionRange":
                                        if (float.TryParse(value, out float detection)) aiConfig.detectionRange = detection;
                                        break;
                                    case "DetectionAngle":
                                        if (float.TryParse(value, out float angle)) aiConfig.detectionAngle = angle;
                                        break;
                                    case "CombatRange":
                                        if (float.TryParse(value, out float combat)) aiConfig.combatRange = combat;
                                        break;
                                }
                            }
                            else if (inHiddenScoreSection)
                            {
                                var config = modConfig.hiddenScoreConfig;
                                switch (key)
                                {
                                    case "HighScoreHigherLoot":
                                        if (bool.TryParse(value, out bool lootDir)) config.highScoreHigherLoot = lootDir;
                                        break;
                                    case "HighScoreHigherDifficulty":
                                        if (bool.TryParse(value, out bool diffDir)) config.highScoreHigherDifficulty = diffDir;
                                        break;
                                    case "VisionIncreaseWithScore":
                                        if (bool.TryParse(value, out bool visionDir)) config.visionIncreaseWithScore = visionDir;
                                        break;
                                    case "LootAdjustStrength":
                                        if (float.TryParse(value, out float lootStrength)) config.lootAdjustStrength = lootStrength;
                                        break;
                                    case "MinLootMultiplier":
                                        if (float.TryParse(value, out float minLoot)) config.minLootMultiplier = minLoot;
                                        break;
                                    case "MaxLootMultiplier":
                                        if (float.TryParse(value, out float maxLoot)) config.maxLootMultiplier = maxLoot;
                                        break;
                                    case "DifficultyAdjustStrength":
                                        if (float.TryParse(value, out float diffStrength)) config.difficultyAdjustStrength = diffStrength;
                                        break;
                                    case "MinDifficultyMultiplier":
                                        if (float.TryParse(value, out float minDiff)) config.minDifficultyMultiplier = minDiff;
                                        break;
                                    case "MaxDifficultyMultiplier":
                                        if (float.TryParse(value, out float maxDiff)) config.maxDifficultyMultiplier = maxDiff;
                                        break;
                                    case "MinVisionMultiplier":
                                        if (float.TryParse(value, out float minVision)) config.minVisionMultiplier = minVision;
                                        break;
                                    case "MaxVisionMultiplier":
                                        if (float.TryParse(value, out float maxVision)) config.maxVisionMultiplier = maxVision;
                                        break;
                                    // 新增：敌人属性调整强度
                                    case "EnemyStatAdjustStrength":
                                        if (float.TryParse(value, out float enemyStatStrength)) config.enemyStatAdjustStrength = enemyStatStrength;
                                        break;
                                    case "MinEnemyStatMultiplier":
                                        if (float.TryParse(value, out float minEnemyStat)) config.minEnemyStatMultiplier = minEnemyStat;
                                        break;
                                    case "MaxEnemyStatMultiplier":
                                        if (float.TryParse(value, out float maxEnemyStat)) config.maxEnemyStatMultiplier = maxEnemyStat;
                                        break;

                                }
                            }
                            else if (inArmorSection)
                            {
                                var config = modConfig.armorConfig;
                                switch (key)
                                {
                                    case "EnableArmorRestrictions":
                                        if (bool.TryParse(value, out bool enableArmor)) config.enableArmorRestrictions = enableArmor;
                                        break;
                                    case "ShowRestrictionNotifications":
                                        if (bool.TryParse(value, out bool showNotify)) config.showRestrictionNotifications = showNotify;
                                        break;
                                    // 更新为战备配置
                                    case "NormalMaxTotalArmor":
                                        if (int.TryParse(value, out int normalMax)) config.normalMaxTotalArmor = normalMax;
                                        break;
                                    case "ConfidentialMinTotalArmor":
                                        if (int.TryParse(value, out int confMin)) config.confidentialMinTotalArmor = confMin;
                                        break;
                                    case "TopSecretMinTotalArmor":
                                        if (int.TryParse(value, out int topMin)) config.topSecretMinTotalArmor = topMin;
                                        break;
                                    case "GlassCannonMaxTotalArmor":
                                        if (int.TryParse(value, out int glassMax)) config.glassCannonMaxTotalArmor = glassMax;
                                        break;
                                    case "FinalNightMinTotalArmor":
                                        if (int.TryParse(value, out int finalNightMin)) modConfig.armorConfig.finalNightMinTotalArmor = finalNightMin;
                                        break;
                                    case "ConfidentialMaxTotalArmor":
                                        if (int.TryParse(value, out int confMax)) config.confidentialMaxTotalArmor = confMax;
                                        break;
                                    case "TopSecretMaxTotalArmor":
                                        if (int.TryParse(value, out int topMax)) config.topSecretMaxTotalArmor = topMax;
                                        break;
                                    case "FinalNightMaxTotalArmor":
                                        if (int.TryParse(value, out int finalNightMax)) modConfig.armorConfig.finalNightMaxTotalArmor = finalNightMax;
                                        break;

                                }
                            }
                            else if (inGlassCannonSection)
                            {
                                var config = modConfig.glassCannonConfig;
                                switch (key)
                                {
                                    case "Enabled":
                                        if (bool.TryParse(value, out bool enabled)) config.enabled = enabled;
                                        break;
                                }
                            }
                            else if (inTopBulletSection)
                            {
                                var config = modConfig.topBulletConfig;
                                switch (key)
                                {
                                    case "Enabled":
                                        if (bool.TryParse(value, out bool enabled)) config.enabled = enabled;
                                        break;
                                }
                            }
                            else if (inEnemyStatSection)
                            {
                                var config = modConfig.enemyStatConfig;
                                switch (key)
                                {
                                    case "EnableEnemyStatModification":
                                        if (bool.TryParse(value, out bool enableStat)) config.enableEnemyStatModification = enableStat;
                                        break;
                                    case "ApplyToExistingEnemies":
                                        if (bool.TryParse(value, out bool applyExisting)) config.applyToExistingEnemies = applyExisting;
                                        break;
                                    case "EnableHiddenScoreEffect":
                                        if (bool.TryParse(value, out bool enableHiddenScoreEffect)) config.enableHiddenScoreEffect = enableHiddenScoreEffect;
                                        break;
                                    case "NormalHealthMultiplier":
                                        if (float.TryParse(value, out float normalHp)) config.normalHealthMultiplier = normalHp;
                                        break;
                                    case "NormalDamageMultiplier":
                                        if (float.TryParse(value, out float normalDmg)) config.normalDamageMultiplier = normalDmg;
                                        break;
                                    case "NormalSpeedMultiplier":
                                        if (float.TryParse(value, out float normalSpd)) config.normalSpeedMultiplier = normalSpd;
                                        break;
                                    case "ConfidentialHealthMultiplier":
                                        if (float.TryParse(value, out float confHp)) config.confidentialHealthMultiplier = confHp;
                                        break;
                                    case "ConfidentialDamageMultiplier":
                                        if (float.TryParse(value, out float confDmg)) config.confidentialDamageMultiplier = confDmg;
                                        break;
                                    case "ConfidentialSpeedMultiplier":
                                        if (float.TryParse(value, out float confSpd)) config.confidentialSpeedMultiplier = confSpd;
                                        break;
                                    case "TopSecretHealthMultiplier":
                                        if (float.TryParse(value, out float topHp)) config.topSecretHealthMultiplier = topHp;
                                        break;
                                    case "TopSecretDamageMultiplier":
                                        if (float.TryParse(value, out float topDmg)) config.topSecretDamageMultiplier = topDmg;
                                        break;
                                    case "TopSecretSpeedMultiplier":
                                        if (float.TryParse(value, out float topSpd)) config.topSecretSpeedMultiplier = topSpd;
                                        break;
                                    case "FinalNightHealthMultiplier":
                                        if (float.TryParse(value, out float finalNightHp)) config.finalNightHealthMultiplier = finalNightHp;
                                        break;
                                    case "FinalNightDamageMultiplier":
                                        if (float.TryParse(value, out float finalNightDmg)) config.finalNightDamageMultiplier = finalNightDmg;
                                        break;
                                    case "FinalNightSpeedMultiplier":
                                        if (float.TryParse(value, out float finalNightSpd)) config.finalNightSpeedMultiplier = finalNightSpd;
                                        break;
                                }
                            }
                            else if (inNightModeSection)
                            {
                                switch (key)
                                {
                                    case "Enabled":
                                        if (bool.TryParse(value, out bool enabled)) modConfig.enableNightMode = enabled;
                                        break;
                                }
                            }
                            else if (inExtractionSection)
                            {
                                switch (key)
                                {
                                    case "Enabled":
                                        if (bool.TryParse(value, out bool enabled)) modConfig.enableExtractionLimit = enabled;
                                        break;
                                }
                            }
                            else
                            {
                                // 全局设置
                                switch (key)
                                {
                                    case "CurrentDifficulty":
                                        if (Enum.TryParse<MapDifficulty>(value, out MapDifficulty difficulty)) currentDifficulty = difficulty;
                                        break;
                                    case "IsDifficultyLocked":
                                        if (bool.TryParse(value, out bool locked)) isDifficultyLocked = locked;
                                        break;
                                    case "LockedDifficulty":
                                        if (Enum.TryParse<MapDifficulty>(value, out MapDifficulty lockedDiff)) lockedDifficulty = lockedDiff;
                                        break;
                                    case "UseEnglish":
                                        if (bool.TryParse(value, out bool english)) useEnglish = english;
                                        break;
                                    case "EnableHiddenScore":
                                        if (bool.TryParse(value, out bool enableScore)) enableHiddenScore = enableScore;
                                        break;
                                    case "DisableDifficultySelection":
                                        if (bool.TryParse(value, out bool disableSelection)) modConfig.disableDifficultySelection = disableSelection;
                                        break;
                                    case "SelectedCustomPresetIndex":
                                        if (int.TryParse(value, out int presetIndex)) modConfig.selectedCustomPresetIndex = presetIndex;
                                        break;
                                    // 新增：隐藏分范围设置
                                    case "HiddenScoreMin":
                                        if (float.TryParse(value, out float minScore)) hiddenScore.minScore = minScore;
                                        break;
                                    case "HiddenScoreMax":
                                        if (float.TryParse(value, out float maxScore)) hiddenScore.maxScore = maxScore;
                                        break;
                                    case "TopSecretEnemySpawnMultiplier":
                                        if (float.TryParse(value, out float topSecretMultiplier)) modConfig.topSecretEnemySpawnMultiplier = topSecretMultiplier;
                                        break;
                                    case "FinalNightEnemySpawnMultiplier":
                                        if (float.TryParse(value, out float finalNightMultiplier)) modConfig.finalNightEnemySpawnMultiplier = finalNightMultiplier;
                                        break;
                                    case "EnableBossSpawnInTopSecret":
                                        if (bool.TryParse(value, out bool bossTopSecret)) modConfig.enableBossSpawnInTopSecret = bossTopSecret;
                                        break;
                                    case "EnableBossSpawnInFinalNight":
                                        if (bool.TryParse(value, out bool bossFinalNight)) modConfig.enableBossSpawnInFinalNight = bossFinalNight;
                                        break;
                                }
                            }
                        }
                    }
                    lastConfigModTime = File.GetLastWriteTime(configFilePath);
                    Debug.Log($"[MapLevel] 主配置文件加载完成 - ShowUpdateNotice: {modConfig.showUpdateNotice}, LastShownVersion: {modConfig.lastShownVersion}");
                }
                else
                {
                    SaveConfig();
                    lastConfigModTime = File.GetLastWriteTime(configFilePath);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 加载主配置文件失败: {e.Message}");
                CreateDefaultConfig();
            }
        }

        /// <summary>
        /// 难度叠加层显示系统
        /// </summary>
        private void DrawDifficultyOverlay()
        {
            // 检查是否应该显示难度叠加层
            if (!isModEnabled || !modConfig.showDifficultyOverlay) return;

            string overlayDifficultyLabel = GetOverlayDifficultyLabel(currentDifficulty);
            Color textColor = Color.white;

            // 根据难度设置不同颜色
            switch (currentDifficulty)
            {
                case MapDifficulty.Confidential:
                    textColor = new Color(0.95f, 0.82f, 0.18f); // 金黄色
                    break;
                case MapDifficulty.TopSecret:
                    textColor = new Color(0.9f, 0.23f, 0.23f); // 红色
                    break;
                case MapDifficulty.FinalNight:
                    textColor = new Color(0.2f, 0.5f, 1.0f); // 蓝色 - 终夜难度
                    break;
            }

            // 初始化叠加层样式（如果未初始化）
            InitializeOverlayStyles(textColor);

            // 计算UI位置和大小
            float paddingHorizontal = 18f;
            float paddingVertical = 12f;
            float minWidth = 280f; // 增加最小宽度以适应更大的字体
            float maxWidth = Mathf.Clamp((float)Screen.width * 0.3f, 280f, 420f); // 增加最大宽度

            GUIContent content = new GUIContent(overlayDifficultyLabel);
            float textWidth = Mathf.Clamp(Mathf.Max(overlayTextStyle.CalcSize(content).x, minWidth), minWidth, maxWidth);
            float textHeight = overlayTextStyle.CalcHeight(content, textWidth);

            float panelWidth = textWidth + paddingHorizontal * 2f;
            float panelHeight = textHeight + paddingVertical * 2f;

            // 在右上角绘制面板
            Rect panelRect = new Rect((float)Screen.width - panelWidth - 20f, 20f, panelWidth, panelHeight);
            GUI.Box(panelRect, GUIContent.none, overlayPanelStyle);
            GUI.Label(new Rect(panelRect.x + paddingHorizontal, panelRect.y + paddingVertical, textWidth, textHeight),
                      overlayDifficultyLabel, overlayTextStyle);
        }

        /// <summary>
        /// 检查是否应该显示难度叠加层 - 新增方法
        /// </summary>
        private bool ShouldShowDifficultyOverlay()
        {
            // 如果不在游戏运行状态，不显示
            if (!Application.isPlaying) return false;

            string sceneName = currentSceneName;

            // 在基地和战斗地图中显示
            if (isInBaseScene) return true;
            if (IsGameMapScene(sceneName)) return true;

            // 在以下场景中不显示：
            // - 加载界面 (包含"Loading")
            // - 主菜单 (包含"Menu", "MainMenu")
            // - 其他非游戏场景
            string lowerSceneName = sceneName.ToLower();
            if (lowerSceneName.Contains("loading") ||
                lowerSceneName.Contains("menu") ||
                lowerSceneName.Contains("mainmenu") ||
                lowerSceneName.Contains("intro") ||
                lowerSceneName.Contains("tutorial") ||
                lowerSceneName.Contains("prologue"))
            {
                return false;
            }

            // 默认情况下，如果不是明确排除的场景，就在战斗地图中显示
            return IsGameMapScene(sceneName);
        }

        /// <summary>
        /// 检查是否为游戏地图场景
        /// </summary>
        private bool IsGameMapScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;

            string text = sceneName.ToLower();
            string[] excludedScenes = {
        "menu", "lobby", "base", "home", "loading",
        "prologue", "tutorial", "intro", "mainmenu"
    };

            // 明确识别实验室地图
            if (IsLabScene(sceneName))
            {
                return true;
            }

            foreach (string excluded in excludedScenes)
            {
                if (text.Contains(excluded))
                {
                    return false;
                }
            }

            // 如果是已知的战斗地图，返回true
            string[] knownCombatScenes = {
        "level_farm_01", "level_hiddenwarehouse", "level_groundzero_1",
        "level_jlab_1", "level_jlab_2", "level_stormzone_1"
    };

            foreach (string combatScene in knownCombatScenes)
            {
                if (text.Contains(combatScene))
                {
                    return true;
                }
            }

            // 默认情况下，如果包含"level"且不在排除列表中，认为是战斗地图
            return text.Contains("level");
        }

        /// <summary>
        /// 获取叠加层显示的难度标签
        /// </summary>
        private string GetOverlayDifficultyLabel(MapDifficulty difficulty)
        {
            if (useEnglish)
            {
                switch (difficulty)
                {
                    case MapDifficulty.Confidential:
                        return "CONFIDENTIAL";
                    case MapDifficulty.TopSecret:
                        return "TOP SECRET";
                    case MapDifficulty.FinalNight:
                        return "FINAL NIGHT"; // 终夜难度英文显示
                    default:
                        return "NORMAL";
                }
            }
            else
            {
                switch (difficulty)
                {
                    case MapDifficulty.Confidential:
                        return "//机密//";
                    case MapDifficulty.TopSecret:
                        return "///绝密///";
                    case MapDifficulty.FinalNight:
                        return "///终夜///"; // 终夜难度中文显示
                    default:
                        return "/普通/";
                }
            }
        }

        /// <summary>
        /// 初始化叠加层样式
        /// </summary>
        private void InitializeOverlayStyles(Color textColor)
        {
            if (overlayTextStyle == null)
            {
                overlayTextStyle = new GUIStyle(GUI.skin.label);
                overlayTextStyle.normal.textColor = textColor;
                overlayTextStyle.fontSize = 36; // 增大字体大小到36
                overlayTextStyle.fontStyle = FontStyle.Bold;
                overlayTextStyle.alignment = TextAnchor.MiddleCenter;
                overlayTextStyle.wordWrap = true;
            }
            else
            {
                overlayTextStyle.normal.textColor = textColor;
            }

            if (overlayPanelStyle == null)
            {
                overlayPanelStyle = new GUIStyle(GUI.skin.box);
                // 创建完全透明背景
                Texture2D bgTexture = new Texture2D(1, 1);
                bgTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f)); // alpha值设为0，完全透明
                bgTexture.Apply();
                overlayPanelStyle.normal.background = bgTexture;
                overlayPanelStyle.border = new RectOffset(0, 0, 0, 0); // 移除边框
                overlayPanelStyle.padding = new RectOffset(0, 0, 0, 0); // 移除内边距
            }
        }


        /// <summary>
        /// 加载设置文件 - 修复版本
        /// </summary>
        private void LoadSettings()
        {
            try
            {
                if (File.Exists(settingsFilePath))
                {
                    string[] settingsLines = File.ReadAllLines(settingsFilePath);

                    // 初始化默认规则
                    var normalRule = new DifficultyScoreRule();
                    var confRule = new DifficultyScoreRule();
                    var topRule = new DifficultyScoreRule();

                    foreach (string line in settingsLines)
                    {
                        if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

                        string[] parts = line.Split('=');
                        if (parts.Length == 2)
                        {
                            string key = parts[0].Trim();
                            string value = parts[1].Trim();

                            switch (key)
                            {
                                case "MenuToggleKey":
                                    if (Enum.TryParse<KeyCode>(value, true, out KeyCode newKey))
                                    {
                                        menuToggleKey = newKey;
                                        menuToggleKeyString = value;
                                    }
                                    break;
                                case "PlayerScore":
                                    if (float.TryParse(value, out float score)) hiddenScore.playerScore = score;
                                    break;
                                // 加载隐藏分自定义设置
                                case "KillScoreNormal":
                                    if (float.TryParse(value, out float killNormal)) normalRule.killScore = killNormal;
                                    break;
                                case "ExtractSuccessScoreNormal":
                                    if (float.TryParse(value, out float successNormal)) normalRule.extractSuccessScore = successNormal;
                                    break;
                                case "ExtractFailScoreNormal":
                                    if (float.TryParse(value, out float failNormal)) normalRule.extractFailScore = failNormal;
                                    break;
                                case "KillScoreConfidential":
                                    if (float.TryParse(value, out float killConf)) confRule.killScore = killConf;
                                    break;
                                case "ExtractSuccessScoreConfidential":
                                    if (float.TryParse(value, out float successConf)) confRule.extractSuccessScore = successConf;
                                    break;
                                case "ExtractFailScoreConfidential":
                                    if (float.TryParse(value, out float failConf)) confRule.extractFailScore = failConf;
                                    break;
                                case "KillScoreTopSecret":
                                    if (float.TryParse(value, out float killTop)) topRule.killScore = killTop;
                                    break;
                                case "ExtractSuccessScoreTopSecret":
                                    if (float.TryParse(value, out float successTop)) topRule.extractSuccessScore = successTop;
                                    break;
                                case "ExtractFailScoreTopSecret":
                                    if (float.TryParse(value, out float failTop)) topRule.extractFailScore = failTop;
                                    break;
                            }
                        }
                    }

                    // 应用加载的规则
                    hiddenScore.difficultyScoreRules[MapDifficulty.Normal] = normalRule;
                    hiddenScore.difficultyScoreRules[MapDifficulty.Confidential] = confRule;
                    hiddenScore.difficultyScoreRules[MapDifficulty.TopSecret] = topRule;

                    lastSettingsModTime = File.GetLastWriteTime(settingsFilePath);
                    Debug.Log($"[MapLevel] 设置文件加载完成: {settingsFilePath}");
                }
                else
                {
                    SaveSettings();
                    lastSettingsModTime = File.GetLastWriteTime(settingsFilePath);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 加载设置文件失败: {e.Message}");
            }
        }

        /// <summary>
        /// 保存主配置文件 - 修复版本
        /// </summary>
        private void SaveConfig()
        {
            try
            {
                List<string> configLines = new List<string>();
                configLines.Add("# MapLevel MOD 主配置文件");
                configLines.Add("# 地图难度系统 - 机密/绝密难度");
                configLines.Add("# 支持动态加载：修改后保存文件，MOD会自动重新加载");
                configLines.Add("");

                // 新增：版本信息 - 确保这部分在文件开头
                configLines.Add("# 版本信息");
                configLines.Add($"ModVersion={modConfig.modVersion}");
                configLines.Add($"ShowUpdateNotice={modConfig.showUpdateNotice}");
                configLines.Add($"LastShownVersion={modConfig.lastShownVersion}");
                configLines.Add("");

                // 全局设置
                configLines.Add("# 全局设置");
                configLines.Add($"CurrentDifficulty={currentDifficulty}");
                configLines.Add($"IsDifficultyLocked={isDifficultyLocked}");
                configLines.Add($"LockedDifficulty={lockedDifficulty}");
                configLines.Add($"UseEnglish={useEnglish}");
                configLines.Add($"EnableHiddenScore={enableHiddenScore}");
                configLines.Add($"DisableDifficultySelection={modConfig.disableDifficultySelection}");
                configLines.Add($"SelectedCustomPresetIndex={modConfig.selectedCustomPresetIndex}");
                configLines.Add($"TopSecretEnemySpawnMultiplier={modConfig.topSecretEnemySpawnMultiplier:F1}");
                configLines.Add($"FinalNightEnemySpawnMultiplier={modConfig.finalNightEnemySpawnMultiplier:F1}");
                configLines.Add($"EnableBossSpawnInTopSecret={modConfig.enableBossSpawnInTopSecret}");
                configLines.Add($"EnableBossSpawnInFinalNight={modConfig.enableBossSpawnInFinalNight}");
                configLines.Add("");

                // 物资爆率配置
                configLines.Add("[LootConfig]");
                configLines.Add("# 物资爆率配置");
                configLines.Add($"DropRate={lootConfig.dropRate:F2}");
                configLines.Add($"QualityRate={lootConfig.qualityRate:F2}");
                configLines.Add("");

                // AI参数配置
                configLines.Add("[AIConfig]");
                configLines.Add("# AI参数配置");
                configLines.Add($"DetectionRange={aiConfig.detectionRange:F1}");
                configLines.Add($"DetectionAngle={aiConfig.detectionAngle:F1}");
                configLines.Add($"CombatRange={aiConfig.combatRange:F1}");
                configLines.Add("");

                // 隐藏分配置 - 新增隐藏分范围设置和敌人属性调整
                configLines.Add("[HiddenScoreConfig]");
                configLines.Add("# 隐藏分作用配置");
                var hsc = modConfig.hiddenScoreConfig;
                configLines.Add($"HighScoreHigherLoot={hsc.highScoreHigherLoot}");
                configLines.Add($"HighScoreHigherDifficulty={hsc.highScoreHigherDifficulty}");
                configLines.Add($"VisionIncreaseWithScore={hsc.visionIncreaseWithScore}");
                configLines.Add($"LootAdjustStrength={hsc.lootAdjustStrength:F2}");
                configLines.Add($"MinLootMultiplier={hsc.minLootMultiplier:F2}");
                configLines.Add($"MaxLootMultiplier={hsc.maxLootMultiplier:F2}");
                configLines.Add($"DifficultyAdjustStrength={hsc.difficultyAdjustStrength:F2}");
                configLines.Add($"MinDifficultyMultiplier={hsc.minDifficultyMultiplier:F2}");
                configLines.Add($"MaxDifficultyMultiplier={hsc.maxDifficultyMultiplier:F2}");
                configLines.Add($"MinVisionMultiplier={hsc.minVisionMultiplier:F2}");
                configLines.Add($"MaxVisionMultiplier={hsc.maxVisionMultiplier:F2}");

                // 新增：敌人属性调整配置
                configLines.Add($"EnemyStatAdjustStrength={hsc.enemyStatAdjustStrength:F2}");
                configLines.Add($"MinEnemyStatMultiplier={hsc.minEnemyStatMultiplier:F2}");
                configLines.Add($"MaxEnemyStatMultiplier={hsc.maxEnemyStatMultiplier:F2}");

                // 新增：隐藏分范围设置
                configLines.Add($"HiddenScoreMin={hiddenScore.minScore:F0}");
                configLines.Add($"HiddenScoreMax={hiddenScore.maxScore:F0}");
                configLines.Add("");

                // 战备限制配置 - 更新为战备配置
                configLines.Add("[ArmorConfig]");
                configLines.Add("# 战备限制配置 - 战备系统");
                var arc = modConfig.armorConfig;
                configLines.Add($"EnableArmorRestrictions={arc.enableArmorRestrictions}");
                configLines.Add($"ShowRestrictionNotifications={arc.showRestrictionNotifications}");
                configLines.Add($"NormalMaxTotalArmor={arc.normalMaxTotalArmor}");
                configLines.Add($"ConfidentialMinTotalArmor={arc.confidentialMinTotalArmor}");
                configLines.Add($"TopSecretMinTotalArmor={arc.topSecretMinTotalArmor}");
                configLines.Add($"FinalNightMinTotalArmor={modConfig.armorConfig.finalNightMinTotalArmor}");
                configLines.Add($"GlassCannonMaxTotalArmor={arc.glassCannonMaxTotalArmor}");
                configLines.Add("");
                configLines.Add($"ConfidentialMaxTotalArmor={arc.confidentialMaxTotalArmor}");
                configLines.Add($"TopSecretMaxTotalArmor={arc.topSecretMaxTotalArmor}");
                configLines.Add($"FinalNightMaxTotalArmor={arc.finalNightMaxTotalArmor}");

                // 玻璃大炮配置
                configLines.Add("[GlassCannonConfig]");
                configLines.Add("# 玻璃大炮配置");
                var gcc = modConfig.glassCannonConfig;
                configLines.Add($"Enabled={gcc.enabled}");

                // 顶级子弹配置
                configLines.Add("[TopBulletConfig]");
                configLines.Add("# 顶级子弹配置 - 绝密难度下所有敌人使用顶级子弹");
                var tbc = modConfig.topBulletConfig;
                configLines.Add($"Enabled={tbc.enabled}");

                // 新增：敌人属性配置
                configLines.Add("[EnemyStatConfig]");
                configLines.Add("# 敌人属性配置");
                var esc = modConfig.enemyStatConfig;
                configLines.Add($"EnableEnemyStatModification={esc.enableEnemyStatModification}");
                configLines.Add($"ApplyToExistingEnemies={esc.applyToExistingEnemies}");
                configLines.Add($"EnableHiddenScoreEffect={esc.enableHiddenScoreEffect}");
                configLines.Add($"NormalHealthMultiplier={esc.normalHealthMultiplier:F2}");
                configLines.Add($"NormalDamageMultiplier={esc.normalDamageMultiplier:F2}");
                configLines.Add($"NormalSpeedMultiplier={esc.normalSpeedMultiplier:F2}");
                configLines.Add($"ConfidentialHealthMultiplier={esc.confidentialHealthMultiplier:F2}");
                configLines.Add($"ConfidentialDamageMultiplier={esc.confidentialDamageMultiplier:F2}");
                configLines.Add($"ConfidentialSpeedMultiplier={esc.confidentialSpeedMultiplier:F2}");
                configLines.Add($"TopSecretHealthMultiplier={esc.topSecretHealthMultiplier:F2}");
                configLines.Add($"TopSecretDamageMultiplier={esc.topSecretDamageMultiplier:F2}");
                configLines.Add($"TopSecretSpeedMultiplier={esc.topSecretSpeedMultiplier:F2}");
                configLines.Add($"FinalNightHealthMultiplier={esc.finalNightHealthMultiplier:F2}");
                configLines.Add($"FinalNightDamageMultiplier={esc.finalNightDamageMultiplier:F2}");
                configLines.Add($"FinalNightSpeedMultiplier={esc.finalNightSpeedMultiplier:F2}");
                configLines.Add("");

                // 新增：永夜模式配置
                configLines.Add("[NightMode]");
                configLines.Add("# 永夜模式配置");
                configLines.Add($"Enabled={modConfig.enableNightMode}");

                // 新增：撤离点限制配置
                configLines.Add("[ExtractionLimit]");
                configLines.Add("# 撤离点限制配置");
                configLines.Add($"Enabled={modConfig.enableExtractionLimit}");

                // 自定义预设配置
                for (int i = 0; i < modConfig.customPresets.Count; i++)
                {
                    var preset = modConfig.customPresets[i];
                    configLines.Add($"[CustomPreset{i}]");
                    configLines.Add($"# 自定义预设 {i + 1}");
                    configLines.Add($"PresetName={preset.presetName}");
                    configLines.Add($"LootMultiplier={preset.lootMultiplier:F2}");
                    configLines.Add($"QualityMultiplier={preset.qualityMultiplier:F2}");
                    configLines.Add($"DetectionRange={preset.detectionRange:F1}");
                    configLines.Add($"CombatRange={preset.combatRange:F1}");
                    configLines.Add($"DetectionAngle={preset.detectionAngle:F1}");
                    // 修改：移除子弹质量相关字段的保存
                    configLines.Add("");
                }

                File.WriteAllLines(configFilePath, configLines);
                Debug.Log($"[MapLevel] 主配置已保存到: {configFilePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 保存主配置失败: {e.Message}");
            }
        }

        /// <summary>
        /// 保存设置文件 - 修复版本
        /// </summary>
        private void SaveSettings()
        {
            try
            {
                List<string> settingsLines = new List<string>();
                settingsLines.Add("# MapLevel MOD 设置文件");
                settingsLines.Add("# 按键和隐藏分设置");
                settingsLines.Add("# 修改后保存文件，MOD会自动重新加载设置");
                settingsLines.Add("");

                settingsLines.Add($"MenuToggleKey={menuToggleKeyString}");
                settingsLines.Add($"PlayerScore={hiddenScore.playerScore:F0}");

                // 保存隐藏分自定义设置 - 修复版本
                var normalRule = hiddenScore.difficultyScoreRules[MapDifficulty.Normal];
                var confRule = hiddenScore.difficultyScoreRules[MapDifficulty.Confidential];
                var topRule = hiddenScore.difficultyScoreRules[MapDifficulty.TopSecret];

                settingsLines.Add($"KillScoreNormal={normalRule.killScore:F1}");
                settingsLines.Add($"ExtractSuccessScoreNormal={normalRule.extractSuccessScore:F0}");
                settingsLines.Add($"ExtractFailScoreNormal={normalRule.extractFailScore:F0}");

                settingsLines.Add($"KillScoreConfidential={confRule.killScore:F1}");
                settingsLines.Add($"ExtractSuccessScoreConfidential={confRule.extractSuccessScore:F0}");
                settingsLines.Add($"ExtractFailScoreConfidential={confRule.extractFailScore:F0}");

                settingsLines.Add($"KillScoreTopSecret={topRule.killScore:F1}");
                settingsLines.Add($"ExtractSuccessScoreTopSecret={topRule.extractSuccessScore:F0}");
                settingsLines.Add($"ExtractFailScoreTopSecret={topRule.extractFailScore:F0}");

                File.WriteAllLines(settingsFilePath, settingsLines);
                Debug.Log($"[MapLevel] 设置已保存到: {settingsFilePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 保存设置失败: {e.Message}");
            }
        }

        /// <summary>
        /// 保存所有配置
        /// </summary>
        private void SaveAllConfigs()
        {
            SaveConfig();
            SaveSettings();
            configLoaded = true;
        }

        /// <summary>
        /// 创建默认配置
        /// </summary>
        private void CreateDefaultConfig()
        {
            modConfig = new ModConfig();
            ApplyLoadedConfig(modConfig);
        }

        /// <summary>
        /// 应用加载的配置到当前实例
        /// </summary>
        private void ApplyLoadedConfig(ModConfig loadedConfig)
        {
            // 注意：在文件配置系统中，我们直接使用字段值，不需要这个方法
            // 但保留它以保持兼容性
        }
        #endregion

        #region 传送台检测系统实现 - 添加动画触发
        private void CheckTeleportUI()
        {
            if (!isInBaseScene || !teleportDetectionEnabled) return;

            GameObject teleportUI = FindTeleportUI();

            if (teleportUI != null && teleportUI != lastTeleportUI)
            {
                isTeleportUIOpen = true;
                lastTeleportUI = teleportUI;

                // 新增：检查是否禁用难度选择，并检查触发间隔
                if (!modConfig.disableDifficultySelection && !showSimpleMenu)
                {
                    // 检查是否在冷却时间内
                    if (Time.time - lastSimpleMenuCloseTime >= SIMPLE_MENU_COOLDOWN)
                    {
                        // 使用动画打开菜单
                        showSimpleMenu = true;
                        menuAnimationSystem.StartFadeIn();
                    }
                    else
                    {
                        float remainingTime = SIMPLE_MENU_COOLDOWN - (Time.time - lastSimpleMenuCloseTime);
                        Debug.Log($"[MapLevel] 简单菜单触发冷却中，剩余时间: {remainingTime:F1}秒");
                    }
                }
                else if (modConfig.disableDifficultySelection)
                {
                    // 可以选择在这里显示一个通知，告诉玩家直接使用当前难度
                    ShowNotification($"难度选择已禁用，使用当前难度");
                }
            }
            else if (teleportUI == null && isTeleportUIOpen)
            {
                isTeleportUIOpen = false;
                lastTeleportUI = null;

                // 如果简单菜单正在显示，使用动画关闭
                if (showSimpleMenu)
                {
                    StartMenuCloseAnimation();
                }
            }
        }

        /// <summary>
        /// 启动菜单关闭动画
        /// </summary>
        private void StartMenuCloseAnimation()
        {
            menuAnimationSystem.StartFadeOut();
            // 注意：我们不在动画开始时立即设置 showSimpleMenu = false
            // 而是在动画完成后在协程中设置
            StartCoroutine(CloseMenuAfterAnimation());
        }

        /// <summary>
        /// 动画完成后关闭菜单
        /// </summary>
        private IEnumerator CloseMenuAfterAnimation()
        {
            // 等待动画完成
            while (menuAnimationSystem.IsAnimating())
            {
                yield return null;
            }

            showSimpleMenu = false;
            lastSimpleMenuCloseTime = Time.time;
        }

        private GameObject FindTeleportUI()
        {
            try
            {
                return GameObject.Find("DestinationSelectionView");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 查找传送台UI时出错: {e.Message}");
            }
            return null;
        }
        #endregion

        /// <summary>
        /// 获取玩家当前战备等级（使用修复的检测系统）
        /// </summary>
        private ArmorLevel GetPlayerArmorLevel()
        {
            try
            {
                if (fixedArmorDetectionSystem != null)
                {
                    return fixedArmorDetectionSystem.GetPlayerTotalArmorLevel();
                }
                return ArmorLevel.None;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 获取战备失败: {e.Message}");
                return ArmorLevel.None;
            }
        }

        /// <summary>
        /// 检查是否允许选择某个难度
        /// </summary>
        private bool IsDifficultyAllowed(MapDifficulty difficulty, ArmorLevel armorLevel)
        {
            if (!modConfig.armorConfig.enableArmorRestrictions)
                return true;

            int totalArmor = (int)armorLevel;

            // 终夜难度使用特殊的战备限制，并且必须启用永夜模式
            if (difficulty == MapDifficulty.FinalNight)
            {
                return totalArmor >= modConfig.armorConfig.finalNightMinTotalArmor &&
                       totalArmor <= modConfig.armorConfig.finalNightMaxTotalArmor &&
                       modConfig.enableNightMode;
            }

            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return totalArmor >= 0 && totalArmor <= modConfig.armorConfig.glassCannonMaxTotalArmor;
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal:
                    return totalArmor <= modConfig.armorConfig.normalMaxTotalArmor;
                case MapDifficulty.Confidential:
                    return totalArmor >= modConfig.armorConfig.confidentialMinTotalArmor &&
                           totalArmor <= modConfig.armorConfig.confidentialMaxTotalArmor;
                case MapDifficulty.TopSecret:
                    return totalArmor >= modConfig.armorConfig.topSecretMinTotalArmor &&
                           totalArmor <= modConfig.armorConfig.topSecretMaxTotalArmor;
                default:
                    return true;
            }
        }


        /// <summary>
        /// 获取战备限制提示信息
        /// </summary>
        private string GetArmorRestrictionMessage(MapDifficulty difficulty, ArmorLevel currentArmor)
        {
            int totalArmor = (int)currentArmor;

            // 终夜难度特殊提示
            if (difficulty == MapDifficulty.FinalNight)
            {
                if (!modConfig.enableNightMode)
                {
                    return useEnglish ?
                        "Final Night difficulty requires Night Mode to be enabled" :
                        "终夜难度需要启用永夜模式";
                }
                if (totalArmor < modConfig.armorConfig.finalNightMinTotalArmor)
                {
                    return useEnglish ?
                        $"Requires Level {modConfig.armorConfig.finalNightMinTotalArmor}-{modConfig.armorConfig.finalNightMaxTotalArmor} total armor for Final Night difficulty (Current: {totalArmor})" :
                        $"需要{modConfig.armorConfig.finalNightMinTotalArmor}-{modConfig.armorConfig.finalNightMaxTotalArmor}级战备才能选择终夜难度 (当前: {totalArmor})";
                }
                if (totalArmor > modConfig.armorConfig.finalNightMaxTotalArmor)
                {
                    return useEnglish ?
                        $"Requires Level {modConfig.armorConfig.finalNightMinTotalArmor}-{modConfig.armorConfig.finalNightMaxTotalArmor} total armor for Final Night difficulty (Current: {totalArmor})" :
                        $"需要{modConfig.armorConfig.finalNightMinTotalArmor}-{modConfig.armorConfig.finalNightMaxTotalArmor}级战备才能选择终夜难度 (当前: {totalArmor})";
                }
            }

            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return useEnglish ?
                    $"Glass Cannon: Allows 0-{modConfig.armorConfig.glassCannonMaxTotalArmor} total armor levels (Current: {totalArmor})" :
                    $"玻璃大炮模式：允许0-{modConfig.armorConfig.glassCannonMaxTotalArmor}级战备 (当前: {totalArmor})";
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal:
                    if (totalArmor > modConfig.armorConfig.normalMaxTotalArmor)
                    {
                        return useEnglish ?
                            $"Normal difficulty allows up to Level {modConfig.armorConfig.normalMaxTotalArmor} total armor (Current: {totalArmor})" :
                            $"普通难度最多允许{modConfig.armorConfig.normalMaxTotalArmor}级战备 (当前: {totalArmor})";
                    }
                    break;
                case MapDifficulty.Confidential:
                    if (totalArmor < modConfig.armorConfig.confidentialMinTotalArmor)
                    {
                        return useEnglish ?
                            $"Requires Level {modConfig.armorConfig.confidentialMinTotalArmor}-{modConfig.armorConfig.confidentialMaxTotalArmor} total armor for Confidential difficulty (Current: {totalArmor})" :
                            $"需要{modConfig.armorConfig.confidentialMinTotalArmor}-{modConfig.armorConfig.confidentialMaxTotalArmor}级战备才能选择机密难度 (当前: {totalArmor})";
                    }
                    if (totalArmor > modConfig.armorConfig.confidentialMaxTotalArmor)
                    {
                        return useEnglish ?
                            $"Requires Level {modConfig.armorConfig.confidentialMinTotalArmor}-{modConfig.armorConfig.confidentialMaxTotalArmor} total armor for Confidential difficulty (Current: {totalArmor})" :
                            $"需要{modConfig.armorConfig.confidentialMinTotalArmor}-{modConfig.armorConfig.confidentialMaxTotalArmor}级战备才能选择机密难度 (当前: {totalArmor})";
                    }
                    break;
                case MapDifficulty.TopSecret:
                    if (totalArmor < modConfig.armorConfig.topSecretMinTotalArmor)
                    {
                        return useEnglish ?
                            $"Requires Level {modConfig.armorConfig.topSecretMinTotalArmor}-{modConfig.armorConfig.topSecretMaxTotalArmor} total armor for Top Secret difficulty (Current: {totalArmor})" :
                            $"需要{modConfig.armorConfig.topSecretMinTotalArmor}-{modConfig.armorConfig.topSecretMaxTotalArmor}级战备才能选择绝密难度 (当前: {totalArmor})";
                    }
                    if (totalArmor > modConfig.armorConfig.topSecretMaxTotalArmor)
                    {
                        return useEnglish ?
                            $"Requires Level {modConfig.armorConfig.topSecretMinTotalArmor}-{modConfig.armorConfig.topSecretMaxTotalArmor} total armor for Top Secret difficulty (Current: {totalArmor})" :
                            $"需要{modConfig.armorConfig.topSecretMinTotalArmor}-{modConfig.armorConfig.topSecretMaxTotalArmor}级战备才能选择绝密难度 (当前: {totalArmor})";
                    }
                    break;
            }

            return string.Empty;
        }

        /// <summary>
        /// 显示战备限制通知
        /// </summary>
        private void ShowArmorRestrictionNotification(MapDifficulty attemptedDifficulty)
        {
            if (!modConfig.armorConfig.showRestrictionNotifications) return;

            var currentArmor = GetPlayerArmorLevel();
            var message = GetArmorRestrictionMessage(attemptedDifficulty, currentArmor);

            if (!string.IsNullOrEmpty(message))
            {
                ShowNotification(message);
            }
        }

        /// <summary>
        /// 设置难度（带战备检查和自动保存）
        /// </summary>
        private bool SetDifficultyWithArmorCheck(MapDifficulty newDifficulty)
        {
            var currentArmor = GetPlayerArmorLevel();

            if (!IsDifficultyAllowed(newDifficulty, currentArmor))
            {
                ShowArmorRestrictionNotification(newDifficulty);
                return false;
            }

            currentDifficulty = newDifficulty;
            ApplyDifficultySettings();
            SaveAllConfigs();

            // 新增：应用Boss生成和敌人数倍设置
            ApplyBossAndEnemySpawnSettings();

            string message = useEnglish ?
                $"Difficulty set to: {newDifficulty} (Total Armor: {(int)currentArmor})" :
                $"难度已设置为: {GetChineseDifficultyName(newDifficulty)} (战备:{(int)currentArmor}级)";

            // 新增：如果是绝密难度，添加Boss生成提示
            if (newDifficulty == MapDifficulty.TopSecret)
            {
                message += useEnglish ? " - Boss Spawn & 2x Enemies Enabled" : " - Boss强制生成 & 多倍敌人";
            }

            ShowNotification(message);
            return true;
        }

        /// <summary>
        /// 获取难度对应的最低战备要求
        /// </summary>
        private int GetMinimumArmorRequirement(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return 0;
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal: return 0;
                case MapDifficulty.Confidential: return modConfig.armorConfig.confidentialMinTotalArmor;
                case MapDifficulty.TopSecret: return modConfig.armorConfig.topSecretMinTotalArmor;
                case MapDifficulty.FinalNight: return modConfig.armorConfig.finalNightMinTotalArmor;
                default: return 0;
            }
        }

        /// <summary>
        /// 获取难度对应的最高战备限制
        /// </summary>
        private int GetMaximumArmorRequirement(MapDifficulty difficulty)
        {
            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return modConfig.armorConfig.glassCannonMaxTotalArmor;
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal: return modConfig.armorConfig.normalMaxTotalArmor;
                case MapDifficulty.Confidential: return modConfig.armorConfig.confidentialMaxTotalArmor;
                case MapDifficulty.TopSecret: return modConfig.armorConfig.topSecretMaxTotalArmor;
                case MapDifficulty.FinalNight: return modConfig.armorConfig.finalNightMaxTotalArmor;
                default: return 12; // 默认最高12级
            }
        }

        /// <summary>
        /// 获取难度的中文名称
        /// </summary>
        private string GetChineseDifficultyName(MapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case MapDifficulty.Normal: return "普通";
                case MapDifficulty.Confidential: return "机密";
                case MapDifficulty.TopSecret: return "绝密";
                default: return difficulty.ToString();
            }
        }

        /// <summary>
        /// 获取场景的中文名称
        /// </summary>
        private string GetChineseSceneName(string sceneName)
        {
            if (sceneNameMap.ContainsKey(sceneName))
                return sceneNameMap[sceneName];
            return sceneName;
        }


        #region 难度系统实现
        private void InitializeDifficultyPresets()
        {
            difficultyPresets[MapDifficulty.Normal] = new DifficultyPreset
            {
                lootMultiplier = 1.0f,
                qualityMultiplier = 1.0f,
                actualLootMultiplier = 1.0f,
                actualQualityMultiplier = 1.0f,
                detectionRange = 15f,
                combatRange = 20f,
                detectionAngle = 60f
            };

            difficultyPresets[MapDifficulty.Confidential] = new DifficultyPreset
            {
                lootMultiplier = 1.8f,
                qualityMultiplier = 1.8f,
                actualLootMultiplier = 1.8f,
                actualQualityMultiplier = 1.8f,
                detectionRange = 25f,
                combatRange = 30f,
                detectionAngle = 90f
            };

            difficultyPresets[MapDifficulty.TopSecret] = new DifficultyPreset
            {
                lootMultiplier = 2.5f,
                qualityMultiplier = 3f,
                actualLootMultiplier = 2.5f,
                actualQualityMultiplier = 3f,
                detectionRange = 30f,
                combatRange = 40f,
                detectionAngle = 120f
            };
            difficultyPresets[MapDifficulty.FinalNight] = new DifficultyPreset
            {
                lootMultiplier = 3.2f,
                qualityMultiplier = 1.7f, // 质量1.2倍
                actualLootMultiplier = 3.2f,
                actualQualityMultiplier = 1.7f,
                detectionRange = 50f,
                combatRange = 50f,
                detectionAngle = 360f
            };

        }

        /// <summary>
        /// 应用Boss生成和敌人数倍设置
        /// </summary>
        private void ApplyBossAndEnemySpawnSettings()
        {
            try
            {
                switch (currentDifficulty)
                {
                    case MapDifficulty.TopSecret:
                        // 绝密难度：强制开启BOSS生成，使用配置的敌人数倍
                        LevelManager.forceBossSpawn = modConfig.enableBossSpawnInTopSecret;
                        LevelManager.enemySpawnCountFactor = modConfig.topSecretEnemySpawnMultiplier;
                        Debug.Log($"[MapLevel] 绝密难度: Boss强制生成{(modConfig.enableBossSpawnInTopSecret ? "已启用" : "已禁用")}，敌人生成数量: {LevelManager.enemySpawnCountFactor}倍");
                        break;

                    case MapDifficulty.FinalNight:
                        // 终夜难度：强制开启BOSS生成，使用配置的敌人数倍
                        LevelManager.forceBossSpawn = modConfig.enableBossSpawnInFinalNight;
                        LevelManager.enemySpawnCountFactor = modConfig.finalNightEnemySpawnMultiplier;
                        Debug.Log($"[MapLevel] 终夜难度: Boss强制生成{(modConfig.enableBossSpawnInFinalNight ? "已启用" : "已禁用")}，敌人生成数量: {LevelManager.enemySpawnCountFactor}倍");
                        break;

                    default:
                        // 其他难度恢复默认设置
                        LevelManager.forceBossSpawn = false;
                        LevelManager.enemySpawnCountFactor = 1f;
                        Debug.Log("[MapLevel] Boss生成和敌人数倍已恢复默认");
                        break;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[MapLevel] 设置Boss和敌人生成失败: {e.Message}");
            }
        }


        /// <summary>
        /// 初始化更新公告系统
        /// </summary>
        private void InitializeUpdateNotice()
        {
            try
            {
                // 检查是否需要显示更新公告
                bool shouldShowNotice = modConfig.showUpdateNotice && modConfig.lastShownVersion != currentModVersion;

                Debug.Log($"[MapLevel] 更新公告检查: ShowUpdateNotice={modConfig.showUpdateNotice}, LastShownVersion={modConfig.lastShownVersion}, CurrentVersion={currentModVersion}, ShouldShow={shouldShowNotice}");

                if (shouldShowNotice)
                {
                    showUpdateNotice = true;
                    // 注意：这里我们不立即更新 lastShownVersion，让用户在关闭窗口时决定
                    Debug.Log($"[MapLevel] 显示更新公告 v{currentModVersion}");
                }
                else
                {
                    showUpdateNotice = false;
                }

                updateNoticeInitialized = true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 初始化更新公告失败: {e.Message}");
            }
        }

        /// <summary>
        /// 绘制更新公告窗口 - 增大字体版本（已添加不再弹出选项）
        /// </summary>
        private void DrawUpdateNoticeWindow()
        {
            if (!showUpdateNotice) return;

            // 增大窗口尺寸以适应更大的字体
            float windowWidth = 900f; // 增大宽度
            float windowHeight = 700f; // 增大高度以容纳更大的字体
            float xPos = (Screen.width - windowWidth) / 2;
            float yPos = Screen.height * 0.1f; // 稍微上移

            // 创建更新公告窗口样式
            var noticeWindowStyle = new GUIStyle(modernWindowStyle);
            noticeWindowStyle.normal.background = CreateTexture(2, 2, new Color(0.1f, 0.3f, 0.5f, 0.95f));

            GUILayout.BeginArea(new Rect(xPos, yPos, windowWidth, windowHeight), noticeWindowStyle);

            // 创建大字体样式
            var largeTitleStyle = new GUIStyle(titleStyle);
            largeTitleStyle.fontSize = 28; // 增大标题字体

            var largeHeaderStyle = new GUIStyle(headerLabelStyle);
            largeHeaderStyle.fontSize = 22; // 增大头部字体

            var largeContentStyle = new GUIStyle(largeStatusStyle);
            largeContentStyle.fontSize = 18; // 增大内容字体

            var largeToggleStyle = new GUIStyle(toggleStyle);
            largeToggleStyle.fontSize = 18; // 增大复选框字体

            // 标题栏
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("🎉 鸭角洲行动MOD更新公告", "🎉 Duckov MOD Update Notice"), largeTitleStyle);
            GUILayout.FlexibleSpace();

            // 关闭按钮 - 使用更大的关闭按钮
            if (GUILayout.Button("×", smallButtonStyle, GUILayout.Width(50), GUILayout.Height(50)))
            {
                showUpdateNotice = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(15);

            // 版本信息
            GUILayout.BeginHorizontal();
            GUILayout.Label(T($"当前版本: v{currentModVersion}", $"Current Version: v{currentModVersion}"), largeHeaderStyle);
            GUILayout.FlexibleSpace();

            // 检查更新状态
            GUILayout.Label(T("✅ 请确认是否为最新版本", "✅ Latest Version"), largeContentStyle);
            GUILayout.EndHorizontal();

            GUILayout.Space(20);

            // 更新内容区域
            updateNoticeScroll = GUILayout.BeginScrollView(updateNoticeScroll, contentStyle, GUILayout.ExpandHeight(true));

            // 版本6.0更新内容
            GUILayout.Label(T("版本 6.0 更新内容", "Version 6.0 Update Content"), largeHeaderStyle);
            GUILayout.Space(15);

            // 新增功能
            GUILayout.Label(T("✨ 近期版本更新内容", "✨ New Features"), largeContentStyle);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("• 优化右上角难度显示，可自行开关", "• Enemy Stat Modification - Customize enemy HP, damage, speed per difficulty"), largeContentStyle);
            GUILayout.Label(T("• 优化了基地帧数，提高了自定义上限", "• Update Notice System - Shows version info on game start"), largeContentStyle);
            GUILayout.Label(T("• 永夜现在将不会使基地熄灯", "• ESC Key Support - Open menu with ESC in base"), largeContentStyle);
            GUILayout.Label(T("• 支持绝密 终夜难度敌人数量调整", "• Lower Lab Support - Full support for J-Lab Lower level"), largeContentStyle);
            GUILayout.EndVertical();

            GUILayout.Space(15);

            // 功能优化
            GUILayout.Label(T("⚡ 近期版本功能优化", "⚡ Optimizations"), largeContentStyle);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("• 全难度平衡性和爆率调整", "• Armor Detection System Refactor - More accurate armor level detection"), largeContentStyle);
            GUILayout.Label(T("• 简单菜单完全重置，适应新的终夜难度！", "• Night Mode Enhancement - Better lab map compatibility"), largeContentStyle);
            GUILayout.Label(T("• 终夜模式平衡性调整 ", "• Extraction System Improvement - Multi-map extraction limits"), largeContentStyle);
            GUILayout.Label(T("• UI界面优化 - 更大的字体和更好的布局", "• UI Optimization - Larger fonts and better layout"), largeContentStyle);
            GUILayout.EndVertical();

            GUILayout.Space(15);

            // 问题修复
            GUILayout.Label(T("🐛 问题修复", "🐛 Bug Fixes"), largeContentStyle);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("• 修复了取消永夜依旧能游玩终夜的bug", "• Fixed enemy stat duplicate application issue"), largeContentStyle);
            GUILayout.Label(T("• 修复了绝密难度死亡后重置为普通难度敌人依旧为高级子弹的bug", "• Fixed extraction success detection delay"), largeContentStyle);
            GUILayout.Label(T("• 修复了四骑士护甲无法检测的bug", "• Fixed config save/load issues"), largeContentStyle);
            GUILayout.Label(T("• 请输入文本（", "• Fixed armor detection on certain equipment"), largeContentStyle);
            GUILayout.EndVertical();

            GUILayout.Space(15);

            // 使用提示
            GUILayout.Label(T("💡 使用提示", "💡 Usage Tips"), largeContentStyle);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(T("• 在基地中按 F2 打开MOD设置菜单", "• Press F2 or ESC in base to open MOD settings"), largeContentStyle);
            GUILayout.Label(T("• 使用传送台时会自动弹出难度选择菜单", "• Difficulty selection automatically pops up when using teleporter"), largeContentStyle);
            GUILayout.Label(T("• 敌人属性修改在战斗地图中实时生效", "• Enemy stat modifications apply in real-time in combat maps"), largeContentStyle);
            GUILayout.Label(T("• 永夜模式提供额外0.3爆率和质量加成", "• Night Mode provides +0.3 loot and quality bonus"), largeContentStyle);
            GUILayout.EndVertical();

            GUILayout.EndScrollView();

            GUILayout.Space(20);

            // 新增："下次不再弹出"选项 - 使用大字体
            GUILayout.BeginHorizontal();
            bool oldShowUpdateNotice = modConfig.showUpdateNotice;

            // 修复：这里使用正常的勾选框，文字根据选择显示
            if (useEnglish)
            {
                modConfig.showUpdateNotice = !GUILayout.Toggle(!modConfig.showUpdateNotice,
                    "  Don't show update notices in the future",
                    largeToggleStyle, GUILayout.Height(30));
            }
            else
            {
                modConfig.showUpdateNotice = !GUILayout.Toggle(!modConfig.showUpdateNotice,
                    "  下次不再弹出更新公告",
                    largeToggleStyle, GUILayout.Height(30));
            }

            // 如果设置发生变化，立即保存
            if (oldShowUpdateNotice != modConfig.showUpdateNotice)
            {
                SaveAllConfigs();
                Debug.Log($"[MapLevel] 更新公告显示设置已更新: {modConfig.showUpdateNotice}");
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(15);

            // 底部按钮 - 使用更大的按钮
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            // 确定按钮 - 增大尺寸
            if (GUILayout.Button(T("确定", "OK"), tabButtonStyle, GUILayout.Width(150), GUILayout.Height(50)))
            {
                // 只有在显示公告时才更新 lastShownVersion
                if (showUpdateNotice)
                {
                    modConfig.lastShownVersion = currentModVersion;
                    SaveAllConfigs();
                    Debug.Log($"[MapLevel] 更新公告已确认，LastShownVersion 更新为: {currentModVersion}");
                }
                showUpdateNotice = false;
            }

            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        /// <summary>
        /// 应用难度设置 - 修改：集成自定义预设
        /// </summary>
        private void ApplyDifficultySettings()
        {
            if (difficultyPresets.ContainsKey(currentDifficulty))
            {
                var preset = difficultyPresets[currentDifficulty];

                // 修改：根据当前难度应用对应的自定义预设
                CustomDifficultyPreset customPreset = null;
                switch (currentDifficulty)
                {
                    case MapDifficulty.Normal:
                        if (modConfig.customPresets.Count > 0)
                            customPreset = modConfig.customPresets[0];
                        break;
                    case MapDifficulty.Confidential:
                        if (modConfig.customPresets.Count > 1)
                            customPreset = modConfig.customPresets[1];
                        break;
                    case MapDifficulty.TopSecret:
                        if (modConfig.customPresets.Count > 2)
                            customPreset = modConfig.customPresets[2];
                        break;
                }

                // 如果找到对应的自定义预设，则使用自定义预设的值
                if (customPreset != null)
                {
                    preset.lootMultiplier = customPreset.lootMultiplier;
                    preset.qualityMultiplier = customPreset.qualityMultiplier;
                    preset.actualLootMultiplier = customPreset.lootMultiplier;
                    preset.actualQualityMultiplier = customPreset.qualityMultiplier;
                    preset.detectionRange = customPreset.detectionRange;
                    preset.combatRange = customPreset.combatRange;
                    preset.detectionAngle = customPreset.detectionAngle;
                }

                lootConfig.dropRate = preset.actualLootMultiplier;
                lootConfig.qualityRate = preset.actualQualityMultiplier;
                aiConfig.detectionRange = preset.detectionRange;
                aiConfig.combatRange = preset.combatRange;
                aiConfig.detectionAngle = preset.detectionAngle;

                ApplyLootSettings();
                ApplyAISettings();

                // 新增：应用敌人属性修改
                if (modConfig.enemyStatConfig.enableEnemyStatModification && !isInBaseScene)
                {
                    ApplyEnemyStatModification();
                }
            }
        }

        /// <summary>
        /// 应用自定义预设设置
        /// </summary>
        private void ApplyCustomPresetSettings(CustomDifficultyPreset preset)
        {
            lootConfig.dropRate = preset.lootMultiplier;
            lootConfig.qualityRate = preset.qualityMultiplier;
            aiConfig.detectionRange = preset.detectionRange;
            aiConfig.combatRange = preset.combatRange;
            aiConfig.detectionAngle = preset.detectionAngle;

            ApplyLootSettings();
            ApplyAISettings();
        }

        private bool CanAdjustSettings()
        {
            return isInBaseScene && !isDifficultyLocked;
        }

        private void LockAllSettings()
        {
            if (!isInBaseScene && !isDifficultyLocked)
            {
                isDifficultyLocked = true;
                lockedDifficulty = currentDifficulty;
                SaveAllConfigs(); // 保存锁定状态
                ShowNotification($"所有设置已锁定: {GetChineseDifficultyName(lockedDifficulty)}");
            }
        }

        private void UnlockAllSettings()
        {
            if (isInBaseScene)
            {
                isDifficultyLocked = false;
                SaveAllConfigs(); // 保存解锁状态
            }
        }
        #endregion




        #region 物资爆率系统实现
        private void ApplyLootSettings()
        {
            try
            {
                if (LevelConfig.Instance != null)
                {
                    if (countField == null)
                        countField = typeof(LevelConfig).GetField("lootboxItemCountMultiplier", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (qualityField == null)
                        qualityField = typeof(LevelConfig).GetField("lootBoxHighQualityChanceMultiplier", BindingFlags.Instance | BindingFlags.NonPublic);

                    if (countField != null && qualityField != null)
                    {
                        float baseLootRate = lootConfig.dropRate;
                        float baseQualityRate = lootConfig.qualityRate;

                        // 新增：永夜模式奖励 - 额外获得0.3的物质爆率和质量
                        if (modConfig.enableNightMode)
                        {
                            baseLootRate += 0.3f;
                            baseQualityRate += 0.3f;
                        }

                        if (enableHiddenScore)
                        {
                            var multipliers = hiddenScore.GetLootMultipliers(baseLootRate, baseQualityRate, currentDifficulty);
                            baseLootRate = multipliers.lootMultiplier;
                            baseQualityRate = multipliers.qualityMultiplier;
                        }

                        // 直接使用覆盖模式
                        countField.SetValue(LevelConfig.Instance, baseLootRate);
                        qualityField.SetValue(LevelConfig.Instance, baseQualityRate);

                        recordingLevelConfigID = LevelConfig.Instance.GetInstanceID();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 应用物资设置失败: {e.Message}");
            }
        }
        #endregion

        #region AI参数系统实现
        private void ApplyAISettings()
        {
            try
            {
                var enemies = GetCachedEnemies();
                foreach (var enemy in enemies)
                {
                    ApplyEnemyAIParameters(enemy);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 应用AI设置失败: {e.Message}");
            }
        }

        private bool ApplyEnemyAIParameters(CharacterMainControl enemy)
        {
            try
            {
                var enemyType = enemy.GetType();

                float baseDetectionRange = aiConfig.detectionRange;
                float baseCombatRange = aiConfig.combatRange;
                float baseDetectionAngle = aiConfig.detectionAngle;

                float difficultyMultiplier = 1.0f;
                float angleMultiplier = 1.0f;

                if (enableHiddenScore)
                {
                    difficultyMultiplier = hiddenScore.GetAIDifficultyMultiplier();
                    angleMultiplier = hiddenScore.GetDetectionAngleMultiplier();
                }

                float adjustedDetectionRange = baseDetectionRange * difficultyMultiplier;
                float adjustedCombatRange = baseCombatRange * difficultyMultiplier;
                float adjustedDetectionAngle = Mathf.Min(baseDetectionAngle * angleMultiplier, 360f);

                var detectionRangeField = enemyType.GetField("detectionRange", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (detectionRangeField != null && detectionRangeField.FieldType == typeof(float))
                {
                    detectionRangeField.SetValue(enemy, adjustedDetectionRange);
                }

                var detectionAngleField = enemyType.GetField("detectionAngle", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (detectionAngleField != null && detectionAngleField.FieldType == typeof(float))
                {
                    detectionAngleField.SetValue(enemy, adjustedDetectionAngle);
                }

                var combatRangeField = enemyType.GetField("combatRange", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (combatRangeField != null && combatRangeField.FieldType == typeof(float))
                {
                    combatRangeField.SetValue(enemy, adjustedCombatRange);
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 获取缓存的敌人列表
        /// </summary>
        private List<CharacterMainControl> GetCachedEnemies()
        {
            // 如果缓存过期或为空，重新获取敌人列表
            if (Time.time - lastEnemyCacheTime > enemyCacheInterval || cachedEnemies.Count == 0)
            {
                cachedEnemies = FindObjectsOfType<CharacterMainControl>()
                    .Where(e => e != null && IsHostileEnemy(e) && IsCharacterAlive(e))
                    .ToList();
                lastEnemyCacheTime = Time.time;
            }
            return cachedEnemies;
        }

        private void UpdateEnemyAIParameters()
        {
            try
            {
                var enemies = GetCachedEnemies();
                foreach (var enemy in enemies)
                {
                    ApplyEnemyAIParameters(enemy);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 更新敌人AI参数失败: {e.Message}");
            }
        }
        #endregion

        #region 敌人属性修改系统实现
        /// <summary>
        /// 应用敌人属性修改 - 修复版本
        /// </summary>
        private void ApplyEnemyStatModification()
        {
            if (!modConfig.enemyStatConfig.enableEnemyStatModification) return;

            try
            {
                // 清理已销毁的敌人记录
                EnemyStatModifier.CleanupDestroyedEnemies();

                var enemies = GetCachedEnemies();
                int modifiedCount = 0;

                foreach (var enemy in enemies)
                {
                    if (enemy == null) continue;

                    // 获取当前难度的倍率
                    var multipliers = GetCurrentDifficultyMultipliers();

                    // 应用属性修改
                    EnemyStatModifier.ApplyEnemyMultipliers(enemy, multipliers.health, multipliers.damage, multipliers.speed);
                    modifiedCount++;
                }


                if (modifiedCount > 0)
                {
                    Debug.Log($"[MapLevel] 已修改 {modifiedCount} 个敌人的属性");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 应用敌人属性修改失败: {e.Message}");
            }
        }

        /// <summary>
        /// 敌人属性修改监控协程 - 修复版本
        /// </summary>
        private IEnumerator EnemyStatMonitorRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(10f);

                if (modConfig.enemyStatConfig.enableEnemyStatModification &&
                    modConfig.enemyStatConfig.applyToExistingEnemies &&
                    !isInBaseScene)
                {
                    ApplyEnemyStatModification();
                }
            }
        }

        /// <summary>
        /// 获取指定难度的敌人属性倍率
        /// </summary>
        private (float health, float damage, float speed) GetDifficultyMultipliers(MapDifficulty difficulty)
        {
            var config = modConfig.enemyStatConfig;

            switch (difficulty)
            {
                case MapDifficulty.Confidential:
                    return (config.confidentialHealthMultiplier, config.confidentialDamageMultiplier, config.confidentialSpeedMultiplier);
                case MapDifficulty.TopSecret:
                    return (config.topSecretHealthMultiplier, config.topSecretDamageMultiplier, config.topSecretSpeedMultiplier);
                case MapDifficulty.FinalNight:
                    return (config.finalNightHealthMultiplier, config.finalNightDamageMultiplier, config.finalNightSpeedMultiplier);
                case MapDifficulty.Normal:
                default:
                    return (config.normalHealthMultiplier, config.normalDamageMultiplier, config.normalSpeedMultiplier);
            }
        }

        /// <summary>
        /// 获取当前难度的敌人属性倍率
        /// </summary>
        private (float health, float damage, float speed) GetCurrentDifficultyMultipliers()
        {
            return GetDifficultyMultipliers(currentDifficulty);
        }

        /// <summary>
        /// 延迟应用敌人属性
        /// </summary>
        private IEnumerator DelayedEnemyStatApplication()
        {
            yield return new WaitForSeconds(2f); // 等待2秒让敌人生成
            ApplyEnemyStatModification();
        }
        #endregion

        #region 隐藏分系统 - 修复撤离成功检测
        private IEnumerator HiddenScoreMonitorRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(15f); // 从5秒改为15秒

                if (enableHiddenScore && !isInBaseScene)
                {
                    UpdateEnemyAIParameters();
                }
            }
        }

        public void OnPlayerDeath()
        {
            if (enableHiddenScore)
            {
                hiddenScore.OnExtractFail(currentDifficulty);  // 修改：传入当前难度
                SaveAllConfigs(); // 保存分数变化
            }
        }

        public void OnPlayerKill()
        {
            if (enableHiddenScore)
            {
                hiddenScore.OnKill(currentDifficulty);  // 修改：传入当前难度
                SaveAllConfigs(); // 保存分数变化
            }
        }

        /// <summary>
        /// 延迟检查撤离成功 - 修复版本
        /// </summary>
        private void CheckExtractSuccessWithDelay()
        {
            if (enableHiddenScore && !hasProcessedExtractSuccess)
            {
                // 如果已经有延迟检查在运行，先停止它
                if (delayedExtractCheckCoroutine != null)
                {
                    StopCoroutine(delayedExtractCheckCoroutine);
                }
                delayedExtractCheckCoroutine = StartCoroutine(DelayedExtractSuccessCheck());
            }
        }

        /// <summary>
        /// 延迟检查协程 - 等待玩家完全加载
        /// </summary>
        private IEnumerator DelayedExtractSuccessCheck()
        {
            // 等待8秒，确保玩家完全加载
            float waitTime = 8f;
            float elapsed = 0f;

            while (elapsed < waitTime)
            {
                // 检查玩家是否已经完全加载
                if (IsPlayerFullyLoaded())
                {
                    break;
                }

                elapsed += 1f;
                yield return new WaitForSeconds(1f);
            }

            // 最终检查
            if (IsPlayerReturnedToBase() && !hasProcessedExtractSuccess)
            {
                hiddenScore.OnExtractSuccess(currentDifficulty);  // 修改：传入当前难度
                hasProcessedExtractSuccess = true;
                SaveAllConfigs(); // 保存分数变化
            }

            delayedExtractCheckCoroutine = null;
        }

        /// <summary>
        /// 检查玩家是否完全加载
        /// </summary>
        private bool IsPlayerFullyLoaded()
        {
            try
            {
                var player = GetPlayerCharacter();
                if (player == null)
                {
                    return false;
                }

                // 检查玩家是否激活
                if (!player.gameObject.activeInHierarchy)
                {
                    return false;
                }

                // 检查玩家组件是否就绪
                var components = player.GetComponents<Component>();
                if (components == null || components.Length == 0)
                {
                    return false;
                }

                // 检查玩家是否有合理的生命值（表示完全加载）
                var healthField = player.GetType().GetField("health", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (healthField != null)
                {
                    float health = (float)healthField.GetValue(player);
                    if (health <= 0f)
                    {
                        return false;
                    }
                }

                // 检查玩家位置（如果在异常位置，可能还在加载）
                if (player.transform.position == Vector3.zero)
                {
                    return false;
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[HiddenScore] 检查玩家加载状态失败: {e.Message}");
                return false;
            }
        }

        private bool IsPlayerReturnedToBase()
        {
            try
            {
                var player = GetPlayerCharacter();
                if (player != null)
                {
                    bool isInBase = isInBaseScene && player.gameObject.activeInHierarchy;
                    return isInBase;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[HiddenScore] 检测撤离状态失败: {e.Message}");
            }
            return false;
        }
        #endregion

        #region 玩家状态监控
        private IEnumerator PlayerStatusMonitorRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(2f); // 从1秒改为2秒

                if (isInBaseScene) continue;

                CheckPlayerStatus();
                CheckEnemyCount();
            }
        }

        private void CheckPlayerStatus()
        {
            try
            {
                var player = GetPlayerCharacter();
                if (player == null)
                {
                    if (wasPlayerAlive && lastPlayerCharacter != null)
                    {
                        OnPlayerDeath();
                        wasPlayerAlive = false;
                    }
                    return;
                }

                bool isPlayerAlive = IsPlayerAlive(player);

                if (wasPlayerAlive && !isPlayerAlive)
                {
                    OnPlayerDeath();
                }
                else if (!wasPlayerAlive && isPlayerAlive)
                {
                    wasPlayerAlive = true;
                }

                wasPlayerAlive = isPlayerAlive;
                lastPlayerCharacter = player;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查玩家状态失败: {e.Message}");
            }
        }

        private void CheckEnemyCount()
        {
            try
            {
                var enemies = GetCachedEnemies();
                int currentEnemyCount = enemies.Count;

                if (currentEnemyCount < lastEnemyCount && lastEnemyCount > 0)
                {
                    int kills = lastEnemyCount - currentEnemyCount;
                    for (int i = 0; i < kills; i++)
                    {
                        OnPlayerKill();
                    }
                }

                lastEnemyCount = currentEnemyCount;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查敌人数量失败: {e.Message}");
            }
        }

        private bool IsPlayerAlive(CharacterMainControl player)
        {
            try
            {
                var healthField = player.GetType().GetField("health", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (healthField != null && healthField.FieldType == typeof(float))
                {
                    float health = (float)healthField.GetValue(player);
                    if (health <= 0f) return false;
                }

                var isAliveMethod = player.GetType().GetMethod("IsAlive", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (isAliveMethod != null && isAliveMethod.ReturnType == typeof(bool))
                {
                    return (bool)isAliveMethod.Invoke(player, null);
                }

                var isDeadField = player.GetType().GetField("isDead", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (isDeadField != null && isDeadField.FieldType == typeof(bool))
                {
                    bool isDead = (bool)isDeadField.GetValue(player);
                    return !isDead;
                }

                if (!player.gameObject.activeInHierarchy) return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查玩家存活状态失败: {e.Message}");
            }
            return true;
        }

        private bool IsCharacterAlive(CharacterMainControl character)
        {
            try
            {
                var healthField = character.GetType().GetField("health", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (healthField != null && healthField.FieldType == typeof(float))
                {
                    float health = (float)healthField.GetValue(character);
                    if (health <= 0f) return false;
                }

                var isAliveMethod = character.GetType().GetMethod("IsAlive", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (isAliveMethod != null && isAliveMethod.ReturnType == typeof(bool))
                {
                    return (bool)isAliveMethod.Invoke(character, null);
                }

                if (!character.gameObject.activeInHierarchy) return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查角色存活状态失败: {e.Message}");
            }
            return true;
        }
        #endregion

        #region 工具方法
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string previousScene = currentSceneName;
            currentSceneName = scene.name;
            isInBaseScene = IsBaseScene(currentSceneName);

            Debug.Log($"[MapLevel] 场景切换: {previousScene} -> {currentSceneName}");

            // 基于加载场景名称判断玩家状态
            ProcessSceneTransition(previousScene, currentSceneName);

            // 修复：重置撤离成功处理状态
            hasProcessedExtractSuccess = false;

            // 修复：使用延迟检查撤离成功
            if (isInBaseScene && !string.IsNullOrEmpty(previousScene) && !IsBaseScene(previousScene))
            {
                CheckExtractSuccessWithDelay(); // 使用延迟检查
            }

            // 新增：应用Boss生成和敌人数倍设置
            ApplyBossAndEnemySpawnSettings();

            // 新增：调用新系统的场景加载处理
            nightModeSystem.OnSceneLoaded(scene, mode);
            extractionSystem.OnSceneLoaded(scene, mode);

            // 新增：实验室地图特殊处理
            if (IsLabScene(currentSceneName))
            {
                Debug.Log($"[MapLevel] 进入实验室地图: {currentSceneName}");
                // 确保永夜模式在实验室地图中正确应用
                if (modConfig.enableNightMode)
                {
                    StartCoroutine(DelayedLabSceneCheck());
                }
            }

            if (isInBaseScene)
            {
                UnlockAllSettings();
                teleportDetectionEnabled = true;

                // 注意：这里不再立即调用 hiddenScore.StartNewRound()
                // 我们会在延迟检查撤离成功后自动开始新回合

                // 在基地中检查当前难度是否与战备匹配
                var currentArmor = GetPlayerArmorLevel();
                if (!IsDifficultyAllowed(currentDifficulty, currentArmor) && modConfig.armorConfig.enableArmorRestrictions)
                {
                    // 如果不匹配，自动降级到合适的难度
                    MapDifficulty suitableDifficulty = MapDifficulty.Normal;
                    if (IsDifficultyAllowed(MapDifficulty.TopSecret, currentArmor))
                        suitableDifficulty = MapDifficulty.TopSecret;
                    else if (IsDifficultyAllowed(MapDifficulty.Confidential, currentArmor))
                        suitableDifficulty = MapDifficulty.Confidential;

                    if (suitableDifficulty != currentDifficulty)
                    {
                        currentDifficulty = suitableDifficulty;
                        ApplyDifficultySettings();
                        SaveAllConfigs(); // 保存难度变更
                        ShowNotification($"战备等级不符合要求，难度已自动调整为: {GetChineseDifficultyName(suitableDifficulty)}");
                    }
                }

                ShowNotification("鸭角洲行动: 在基地中，按F2打开设置菜单！");
            }
            else
            {
                LockAllSettings();
                ApplyAllSettings();
                showMenu = false;
                showSimpleMenu = false;
                teleportDetectionEnabled = false;
                ShowNotification($"鸭角洲行动: 进入战斗地图，所有设置已锁定为 {GetChineseDifficultyName(lockedDifficulty)}");

                wasPlayerAlive = true;
                lastEnemyCount = 0;
                lastPlayerCharacter = null;

                // 清空敌人缓存
                cachedEnemies.Clear();
                lastEnemyCacheTime = 0f;

                // 新增：在新场景加载时应用敌人属性修改
                if (modConfig.enemyStatConfig.enableEnemyStatModification)
                {
                    // 延迟应用，确保敌人已经生成
                    StartCoroutine(DelayedEnemyStatApplication());
                }
            }
        }

        // 新增：检测是否为实验室地图
        private bool IsLabScene(string sceneName)
        {
            return sceneName == "Level_JLab_1" || sceneName == "Level_JLab_2";
        }

        // 新增：延迟检查实验室场景
        private IEnumerator DelayedLabSceneCheck()
        {
            yield return new WaitForSeconds(2f);

            // 强制重新应用永夜效果
            if (modConfig.enableNightMode)
            {
                nightModeSystem.SetNightModeEnabled(true);
                Debug.Log($"[MapLevel] 实验室地图永夜效果重新应用: {currentSceneName}");
            }
        }

        private bool IsBaseScene(string sceneName)
        {
            return sceneName == "Base_SceneV2" ||
                 sceneName == "Level_HiddenWarehouse_CellarUnderGround" ||
                   sceneName.Contains("Base") ||
                   sceneName.Contains("base") ||
                   sceneName.Contains("Home") ||
                   sceneName.Contains("home");
        }

        private void ApplyAllSettings()
        {
            ApplyLootSettings();
            ApplyAISettings();
        }

        private CharacterMainControl GetPlayerCharacter()
        {
            return LevelManager.Instance?.MainCharacter;
        }

        private void ShowNotification(string message)
        {
            try
            {
                LevelManager.Instance?.MainCharacter?.PopText(message);
            }
            catch
            {
                Debug.Log($"[MapLevel] 通知: {message}");
            }
        }

        private string T(string chinese, string english)
        {
            return useEnglish ? english : chinese;
        }

        private void InitializeGUIStyles()
        {
            if (guiStylesInitialized) return;

            try
            {
                greenWindowStyle = new GUIStyle(GUI.skin.box);
                greenWindowStyle.normal.background = CreateTexture(2, 2, new Color(0.1f, 0.4f, 0.1f, 1f));
                greenWindowStyle.border = new RectOffset(12, 12, 12, 12);
                greenWindowStyle.padding = new RectOffset(20, 20, 20, 20);

                largeButtonStyle = new GUIStyle(GUI.skin.button);
                largeButtonStyle.normal.background = CreateTexture(2, 2, new Color(0.2f, 0.6f, 0.2f, 1f));
                largeButtonStyle.hover.background = CreateTexture(2, 2, new Color(0.3f, 0.7f, 0.3f, 1f));
                largeButtonStyle.active.background = CreateTexture(2, 2, new Color(0.1f, 0.5f, 0.1f, 1f));
                largeButtonStyle.normal.textColor = Color.white;
                largeButtonStyle.hover.textColor = Color.white;
                largeButtonStyle.active.textColor = Color.white;
                largeButtonStyle.fontSize = 60;
                largeButtonStyle.fontStyle = FontStyle.Bold;
                largeButtonStyle.border = new RectOffset(10, 10, 10, 10);
                largeButtonStyle.padding = new RectOffset(40, 40, 25, 25);
                largeButtonStyle.alignment = TextAnchor.MiddleCenter;

                largeLabelStyle = new GUIStyle(GUI.skin.label);
                largeLabelStyle.normal.textColor = Color.white;
                largeLabelStyle.fontSize = 70;
                largeLabelStyle.fontStyle = FontStyle.Bold;
                largeLabelStyle.alignment = TextAnchor.MiddleCenter;
                InitializeOverlayStyles(Color.white);

                // 初始化现代化UI样式
                InitializeModernGUIStyles();

                guiStylesInitialized = true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] GUI样式初始化失败: {e.Message}");
            }
        }

        /// <summary>
        /// 初始化现代化UI样式 - 修改版本：放大字体，使用淡黑色背景
        /// </summary>
        private void InitializeModernGUIStyles()
        {
            try
            {
                // 主窗口样式 - 淡黑色（灰色）不透明背景
                modernWindowStyle = new GUIStyle(GUI.skin.window);
                modernWindowStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.3f, 1f)); // 淡黑色不透明
                modernWindowStyle.border = new RectOffset(12, 12, 12, 12);
                modernWindowStyle.padding = new RectOffset(20, 20, 20, 20); // 增大内边距

                // 标题样式 - 放大字体
                titleStyle = new GUIStyle(GUI.skin.label);
                titleStyle.normal.textColor = new Color(0.2f, 0.8f, 1f, 1f); // 科技蓝
                titleStyle.fontSize = 24; // 增大字体到24
                titleStyle.fontStyle = FontStyle.Bold;
                titleStyle.alignment = TextAnchor.MiddleCenter;

                // 选项卡按钮样式 - 放大字体
                tabButtonStyle = new GUIStyle(GUI.skin.button);
                tabButtonStyle.normal.background = CreateTexture(2, 2, new Color(0.2f, 0.3f, 0.4f, 0.8f));
                tabButtonStyle.hover.background = CreateTexture(2, 2, new Color(0.3f, 0.5f, 0.7f, 0.9f));
                tabButtonStyle.active.background = CreateTexture(2, 2, new Color(0.1f, 0.4f, 0.6f, 1f));
                tabButtonStyle.normal.textColor = Color.white;
                tabButtonStyle.fontSize = 14; // 减小字体到14
                tabButtonStyle.padding = new RectOffset(12, 12, 8, 8); // 调整内边距

                // 选中的选项卡样式
                tabButtonSelectedStyle = new GUIStyle(tabButtonStyle);
                tabButtonSelectedStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.6f, 0.9f, 1f));

                // 内容区域样式
                contentStyle = new GUIStyle(GUI.skin.box);
                contentStyle.normal.background = CreateTexture(2, 2, new Color(0.2f, 0.2f, 0.25f, 0.9f)); // 稍微深一点的灰色
                contentStyle.border = new RectOffset(8, 8, 8, 8);
                contentStyle.padding = new RectOffset(15, 15, 15, 15); // 增大内边距

                // 卡片样式
                cardStyle = new GUIStyle(GUI.skin.box);
                cardStyle.normal.background = CreateTexture(2, 2, new Color(0.25f, 0.25f, 0.3f, 0.95f));
                cardStyle.border = new RectOffset(6, 6, 6, 6);
                cardStyle.padding = new RectOffset(12, 12, 12, 12); // 增大内边距
                cardStyle.margin = new RectOffset(5, 5, 5, 5);

                // 滑块样式
                sliderStyle = new GUIStyle(GUI.skin.horizontalSlider);
                sliderStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.4f, 1f));

                // 开关样式 - 放大字体
                toggleStyle = new GUIStyle(GUI.skin.toggle);
                toggleStyle.normal.textColor = Color.white;
                toggleStyle.fontSize = 16; // 增大字体到16

                // 状态指示器样式 - 放大字体
                statusEnabledStyle = new GUIStyle(GUI.skin.label);
                statusEnabledStyle.normal.textColor = new Color(0.2f, 0.8f, 0.2f, 1f); // 绿色
                statusEnabledStyle.fontStyle = FontStyle.Bold;
                statusEnabledStyle.fontSize = 16; // 增大字体到16

                statusDisabledStyle = new GUIStyle(GUI.skin.label);
                statusDisabledStyle.normal.textColor = new Color(0.8f, 0.2f, 0.2f, 1f); // 红色
                statusDisabledStyle.fontStyle = FontStyle.Bold;
                statusDisabledStyle.fontSize = 16; // 增大字体到16

                // 小按钮样式 - 放大字体
                smallButtonStyle = new GUIStyle(GUI.skin.button);
                smallButtonStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.5f, 0.7f, 0.8f));
                smallButtonStyle.hover.background = CreateTexture(2, 2, new Color(0.4f, 0.6f, 0.8f, 0.9f));
                smallButtonStyle.active.background = CreateTexture(2, 2, new Color(0.2f, 0.4f, 0.6f, 1f));
                smallButtonStyle.normal.textColor = Color.white;
                smallButtonStyle.fontSize = 14; // 稍微减小字体到14，让文本更适应按钮
                smallButtonStyle.padding = new RectOffset(10, 10, 8, 8); // 调整内边距
                smallButtonStyle.margin = new RectOffset(2, 2, 2, 2); // 添加外边距避免按钮粘连

                // 大状态文字样式 - 放大字体
                largeStatusStyle = new GUIStyle(GUI.skin.label);
                largeStatusStyle.normal.textColor = Color.white;
                largeStatusStyle.fontSize = 18; // 增大字体到18
                largeStatusStyle.fontStyle = FontStyle.Bold;

                // 标题标签样式 - 放大字体
                headerLabelStyle = new GUIStyle(GUI.skin.label);
                headerLabelStyle.normal.textColor = Color.white;
                headerLabelStyle.fontSize = 20; // 增大字体到20
                headerLabelStyle.fontStyle = FontStyle.Bold;

                Debug.Log("[MapLevel] 现代化GUI样式已初始化（放大字体版本）");
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 现代GUI样式初始化失败: {e.Message}");
            }
        }

        private Texture2D CreateTexture(int width, int height, Color color)
        {
            try
            {
                Texture2D texture = new Texture2D(width, height);
                Color[] pixels = new Color[width * height];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = color;
                }
                texture.SetPixels(pixels);
                texture.Apply();
                return texture;
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 创建纹理失败: {e.Message}");
                return new Texture2D(1, 1);
            }
        }
        #endregion

        #region 配置监控
        private IEnumerator AIConfigMonitorRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(30f); // 从10秒改为30秒
                if (!isInBaseScene)
                {
                    UpdateEnemyAIParameters();
                }
            }
        }
        #endregion

        #region UI系统 - 修复英文切换的现代化DrawFullMenu
        void Update()
        {
            if (Input.GetKeyDown(menuToggleKey))
            {
                showMenu = !showMenu;
                if (showMenu)
                {
                    showSimpleMenu = false;
                    // 关闭简单菜单时使用动画
                    if (menuAnimationSystem.GetCurrentAnimation() == MenuAnimationSystem.AnimationState.FadeIn)
                    {
                        StartMenuCloseAnimation();
                    }
                }
            }

            // 优化的传送台检查 - 每1秒检查一次
            if (isInBaseScene && teleportDetectionEnabled)
            {
                if (Time.time - lastTeleportCheckTime >= teleportCheckInterval)
                {
                    CheckTeleportUI();
                    lastTeleportCheckTime = Time.time;
                }
            }


            // 新增：更新永夜系统（包含实验室地图切换检测）
            nightModeSystem.Update();

            // 更新撤离点系统
            extractionSystem.Update();

            if (modConfig.enemyStatConfig.enableEnemyStatModification &&
                modConfig.enemyStatConfig.applyToExistingEnemies &&
                !isInBaseScene &&
                Time.time - lastEnemyStatApplyTime > 5f)
            {
                ApplyEnemyStatModification();
                lastEnemyStatApplyTime = Time.time;
            }
        }

        void OnGUI()
        {
            if (!guiStylesInitialized)
            {
                InitializeGUIStyles();
            }

            // 新增：绘制更新公告窗口（在其他UI之前绘制，确保在最上层）
            DrawUpdateNoticeWindow();

            // 原有的其他UI绘制
            DrawDifficultyOverlay(); // 新增：绘制难度叠加层

            if (showSimpleMenu)
            {
                DrawSimpleMenu();
            }

            if (showMenu)
            {
                DrawFullMenu();
            }
        }

        /// <summary>
        /// 基于场景转换处理玩家状态和隐藏分
        /// </summary>
        private void ProcessSceneTransition(string previousScene, string currentScene)
        {
            // 从战斗地图进入加载场景
            if (!IsBaseScene(previousScene) && IsLoadingScene(currentScene))
            {
                string loadingSceneName = currentScene.ToLower();

                if (loadingSceneName.Contains("loadingscreen 1") || loadingSceneName.Contains("loadingscreen1"))
                {
                    // 死亡加载场景
                    Debug.Log($"[MapLevel] 检测到玩家死亡，从 {previousScene} 进入死亡加载场景");
                    ProcessPlayerDeath();
                }
                else if (loadingSceneName.Contains("loadingscreen evacuate") || loadingSceneName.Contains("evacuate"))
                {
                    // 成功撤离加载场景
                    Debug.Log($"[MapLevel] 检测到玩家成功撤离，从 {previousScene} 进入撤离加载场景");
                    ProcessSuccessfulExtraction();
                }
                else
                {
                    Debug.Log($"[MapLevel] 未知加载场景: {currentScene}，从战斗地图进入");
                }
            }
            // 从加载场景进入基地（完成状态处理）
            else if (IsLoadingScene(previousScene) && IsBaseScene(currentScene))
            {
                Debug.Log($"[MapLevel] 从加载场景 {previousScene} 进入基地 {currentScene}，状态处理完成");
                // 这里可以添加额外的清理逻辑
            }
        }

        /// <summary>
        /// 判断是否为加载场景
        /// </summary>
        private bool IsLoadingScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;

            string lowerName = sceneName.ToLower();
            return lowerName.Contains("loading") ||
                   lowerName.Contains("loadingscreen") ||
                   lowerName.Contains("evacuate");
        }

        /// <summary>
        /// 处理玩家死亡
        /// </summary>
        private void ProcessPlayerDeath()
        {
            if (!enableHiddenScore) return;

            try
            {
                // 防止重复处理
                if (hiddenScore.hasExtracted)
                {
                    Debug.Log("[MapLevel] 死亡处理已跳过，因为已经处理过撤离状态");
                    return;
                }

                float oldScore = hiddenScore.playerScore;
                hiddenScore.OnExtractFail(currentDifficulty);
                SaveAllConfigs();

                Debug.Log($"[MapLevel] 死亡扣分完成: {oldScore} -> {hiddenScore.playerScore}, 难度: {currentDifficulty}");

                // 显示死亡通知
                ShowDeathNotification(oldScore, hiddenScore.playerScore);
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 处理玩家死亡失败: {e.Message}");
            }
        }

        /// <summary>
        /// 处理成功撤离
        /// </summary>
        private void ProcessSuccessfulExtraction()
        {
            if (!enableHiddenScore) return;

            try
            {
                // 防止重复处理
                if (hiddenScore.hasExtracted)
                {
                    Debug.Log("[MapLevel] 撤离成功处理已跳过，因为已经处理过撤离状态");
                    return;
                }

                float oldScore = hiddenScore.playerScore;
                hiddenScore.OnExtractSuccess(currentDifficulty);
                SaveAllConfigs();

                Debug.Log($"[MapLevel] 撤离成功加分完成: {oldScore} -> {hiddenScore.playerScore}, 难度: {currentDifficulty}");

                // 显示成功通知
                ShowExtractSuccessNotification(oldScore, hiddenScore.playerScore);
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapLevel] 处理成功撤离失败: {e.Message}");
            }
        }

        /// <summary>
        /// 显示死亡通知
        /// </summary>
        private void ShowDeathNotification(float oldScore, float newScore)
        {
            try
            {
                float scoreChange = newScore - oldScore;
                string message = useEnglish ?
                    $"Mission Failed - Score: {oldScore:F0} → {newScore:F0} ({scoreChange:+#;-#;0})" :
                    $"任务失败 - 隐藏分: {oldScore:F0} → {newScore:F0} ({scoreChange:+#;-#;0})";

                ShowNotification(message);

                // 记录详细日志
                Debug.Log($"[MapLevel] {message}, 当前难度: {currentDifficulty}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 显示死亡通知失败: {e.Message}");
            }
        }

        /// <summary>
        /// 显示撤离成功通知
        /// </summary>
        private void ShowExtractSuccessNotification(float oldScore, float newScore)
        {
            try
            {
                float scoreChange = newScore - oldScore;
                string message = useEnglish ?
                    $"Extraction Successful - Score: {oldScore:F0} → {newScore:F0} ({scoreChange:+#;-#;0})" :
                    $"撤离成功 - 隐藏分: {oldScore:F0} → {newScore:F0} ({scoreChange:+#;-#;0})";

                ShowNotification(message);

                // 记录详细日志
                Debug.Log($"[MapLevel] {message}, 当前难度: {currentDifficulty}, 击杀数: {hiddenScore.currentKills}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 显示撤离成功通知失败: {e.Message}");
            }
        }


        /// <summary>
        /// 现代化完整菜单 - 修复英文切换版本
        /// </summary>
        private void DrawFullMenu()
        {
            // 增大窗口尺寸以适应更大的字体
            float windowWidth = 1400f; // 增大宽度
            float windowHeight = 900f; // 增大高度
            float xPos = (Screen.width - windowWidth) / 2;
            float yPos = (Screen.height - windowHeight) / 2;

            // 主窗口
            GUILayout.BeginArea(new Rect(xPos, yPos, windowWidth, windowHeight), modernWindowStyle);

            // 标题栏
            DrawTitleBar();

            // 选项卡导航 - 调整选项卡数量，添加敌人属性选项卡
            DrawTabNavigation();

            // 内容区域
            GUILayout.BeginVertical(contentStyle, GUILayout.ExpandHeight(true));
            scrollPosition = GUILayout.BeginScrollView(scrollPosition);

            // 根据选中的选项卡显示内容
            DrawTabContent();

            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            // 状态栏 - 移除重置按钮
            DrawStatusBar();

            GUILayout.EndArea();
        }

        /// <summary>
        /// 绘制标题栏 - 修复版本
        /// </summary>
        private void DrawTitleBar()
        {
            GUILayout.BeginHorizontal();

            // MOD图标和标题 - 使用T函数
            GUILayout.Label(T("🎮 鸭角洲行动机密 绝密 难度适配", "🎮 Duckov Confidential/Top Secret Difficulty"), titleStyle, GUILayout.Height(35));

            GUILayout.FlexibleSpace();

            // 语言切换按钮 - 增大宽度
            if (GUILayout.Button(useEnglish ? "中/EN" : "EN/中", smallButtonStyle, GUILayout.Width(80), GUILayout.Height(30))) // 从60增加到80
            {
                useEnglish = !useEnglish;
                SaveAllConfigs();
                ShowNotification(useEnglish ? "Interface switched to English" : "界面已切换为中文");
            }

            // MOD开关按钮 - 增大宽度
            string modStatusText = isModEnabled ? T("禁用MOD", "Disable MOD") : T("启用MOD", "Enable MOD");
            if (GUILayout.Button(modStatusText, smallButtonStyle, GUILayout.Width(100), GUILayout.Height(30))) // 从90增加到100
            {
                isModEnabled = !isModEnabled;
                SaveAllConfigs();
                ShowNotification(isModEnabled ? T("Mod 已启用", "Mod Enabled") : T("Mod 已禁用", "Mod Disabled"));
            }

            // 关闭按钮 - 增大宽度
            if (GUILayout.Button(T("关闭", "Close"), smallButtonStyle, GUILayout.Width(80), GUILayout.Height(30))) // 从60增加到80
            {
                showMenu = false;
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(10);
        }

        /// <summary>
        /// 绘制选项卡导航 - 修复版本（添加配置设置选项卡）
        /// </summary>
        private void DrawTabNavigation()
        {
            string[] tabs = useEnglish ?
                new string[] { "🔧 Difficulty", "📦 Loot", "🤖 AI", "⭐ Score", "⚙️ Config", "🛡️ Armor", "📊 Rules", "🎮 Custom", "💀 Enemy Stats" } :
                new string[] { "🔧 难度", "📦 物资", "🤖 AI", "⭐ 隐藏分", "⚙️ 配置", "🛡️ 战备", "📊 规则", "🎮 自定义", "💀 敌人属性" };

            GUILayout.BeginHorizontal();
            for (int i = 0; i < tabs.Length; i++)
            {
                var style = selectedTab == i ? tabButtonSelectedStyle : tabButtonStyle;
                if (GUILayout.Button(tabs[i], style, GUILayout.Height(40), GUILayout.MinWidth(90)))
                {
                    selectedTab = i;
                }
                GUILayout.Space(5);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
        }

        /// <summary>
        /// 绘制选项卡内容
        /// </summary>
        /// <summary>
        /// 绘制选项卡内容
        /// </summary>
        private void DrawTabContent()
        {
            // 修复：使用正确的设置锁定状态来控制UI元素
            bool canAdjust = CanAdjustSettings();
            GUI.enabled = canAdjust;

            switch (selectedTab)
            {
                case 0: DrawDifficultySettings(); break;
                case 1: DrawLootSettings(); break;
                case 2: DrawAISettings(); break;
                case 3: DrawHiddenScoreSettings(); break;
                case 4: DrawHiddenScoreConfigSettings(); break; // 恢复原来的隐藏分配置
                case 5: DrawArmorRestrictionSettings(); break;
                case 6: DrawHiddenScoreRuleSettings(); break;
                case 7: DrawCustomPresetSettings(); break;
                case 8: DrawEnemyStatSettings(); break;
            }

            GUI.enabled = true;
        }


        /// <summary>
        /// 绘制状态栏 - 修复版本（移除重置按钮）
        /// </summary>
        private void DrawStatusBar()
        {
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();

            // 当前状态信息 - 使用T函数
            var statusStyle = isModEnabled ? statusEnabledStyle : statusDisabledStyle;
            GUILayout.Label(isModEnabled ? T("🟢 运行中", "🟢 Running") : T("🔴 已禁用", "🔴 Disabled"), statusStyle);

            GUILayout.FlexibleSpace();

            // 难度和场景信息 - 使用T函数
            string chineseSceneName = GetChineseSceneName(currentSceneName);
            string chineseDifficulty = GetChineseDifficultyName(currentDifficulty);

            string sceneDisplayName = useEnglish ? currentSceneName : chineseSceneName;
            string difficultyDisplayName = useEnglish ? currentDifficulty.ToString() : chineseDifficulty;

            GUILayout.Label($"🎯 {difficultyDisplayName} | 🗺️ {sceneDisplayName}", largeStatusStyle);

            GUILayout.FlexibleSpace();

            // 只保留应用设置按钮，移除重置按钮 - 增大宽度
            if (GUILayout.Button(T("应用设置", "Apply"), smallButtonStyle, GUILayout.Width(100), GUILayout.Height(30))) // 从80增加到100
            {
                ApplyAllSettings();
                SaveAllConfigs();
                ShowNotification(T("设置已应用", "Settings Applied"));
            }

            GUILayout.EndHorizontal();
            // 额外状态信息 - 使用T函数
            GUILayout.Space(5);
            GUILayout.BeginHorizontal();

            // 显示当前战备信息 - 使用T函数
            var currentArmor = GetPlayerArmorLevel();
            GUILayout.Label(T($"🛡️ 战备: {(int)currentArmor}级", $"🛡️ Total Armor: Level {(int)currentArmor}"), largeStatusStyle);

            GUILayout.FlexibleSpace();

            if (enableHiddenScore)
            {
                GUILayout.Label(T($"⭐ 隐藏分: {hiddenScore.playerScore:F0}", $"⭐ Score: {hiddenScore.playerScore:F0}"), largeStatusStyle);
                GUILayout.FlexibleSpace();
            }

            // 显示永夜模式和撤离点限制状态
            GUILayout.Label(modConfig.enableNightMode ?
                T("🌙 永夜: 开启", "🌙 Night: On") :
                T("🌙 永夜: 关闭", "🌙 Night: Off"), largeStatusStyle);
            GUILayout.FlexibleSpace();

            GUILayout.Label(modConfig.enableExtractionLimit ?
                T("🚪 撤离限制: 开启", "🚪 Extract Limit: On") :
                T("🚪 撤离限制: 关闭", "🚪 Extract Limit: Off"), largeStatusStyle);
            GUILayout.FlexibleSpace();

            // 显示敌人属性修改状态
            GUILayout.Label(modConfig.enemyStatConfig.enableEnemyStatModification ?
                T("💀 敌人属性: 开启", "💀 Enemy Stats: On") :
                T("💀 敌人属性: 关闭", "💀 Enemy Stats: Off"), largeStatusStyle);
            GUILayout.FlexibleSpace();

            // 设置锁定状态 - 使用T函数
            if (isDifficultyLocked)
            {
                GUILayout.Label(T("🔒 设置已锁定", "🔒 Settings Locked"), statusDisabledStyle);
            }
            else
            {
                GUILayout.Label(T("🔓 设置可调节", "🔓 Settings Adjustable"), statusEnabledStyle);
            }

            GUILayout.EndHorizontal();
        }
        private void DrawDifficultyCard(MapDifficulty difficulty, string icon, string chineseName, string englishName, Color titleColor, Color backgroundColor)
        {
            var currentArmor = GetPlayerArmorLevel();
            bool isAllowed = IsDifficultyAllowed(difficulty, currentArmor);
            bool isCurrent = currentDifficulty == difficulty;

            // 创建卡片样式
            var cardStyle = new GUIStyle(contentStyle);
            cardStyle.normal.background = CreateTexture(2, 2, backgroundColor * 0.3f);

            GUILayout.BeginVertical(cardStyle);

            GUILayout.BeginHorizontal();

            // 图标和标题 - 使用T函数
            var titleStyle = new GUIStyle(headerLabelStyle);
            titleStyle.normal.textColor = titleColor;
            GUILayout.Label($"{icon} {T(chineseName, englishName)}", titleStyle);

            GUILayout.FlexibleSpace();

            // 状态指示 - 使用T函数
            if (isCurrent)
            {
                GUILayout.Label(T("✅ 当前", "✅ Current"), statusEnabledStyle);
            }

            GUILayout.EndHorizontal();


            // 难度描述 - 使用T函数
            var preset = difficultyPresets[difficulty];

            // 修复：使用对应难度的敌人属性倍率，而不是当前难度
            var multipliers = GetDifficultyMultipliers(difficulty); // 修改这里
            string enemyStatInfo = T($" | 敌人: 血量{FormatMultiplier(multipliers.health)} 伤害{FormatMultiplier(multipliers.damage)} 速度{FormatMultiplier(multipliers.speed)}",
                        $" | Enemy: HP{FormatMultiplier(multipliers.health)} DMG{FormatMultiplier(multipliers.damage)} SPD{FormatMultiplier(multipliers.speed)}");

            // 添加子弹质量信息 - 使用T函数
            string bulletInfo = "";
            switch (difficulty)
            {
                case MapDifficulty.Confidential:
                    bulletInfo = T(" | 子弹: 增强", " | Bullets: Enhanced");
                    break;
                case MapDifficulty.TopSecret:
                    if (modConfig.topBulletConfig.enabled)
                    {
                        bulletInfo = T(" | 子弹: 全部顶级", " | Bullets: All Top Tier");
                    }
                    else
                    {
                        bulletInfo = T(" | 子弹: 大幅增强", " | Bullets: Greatly Enhanced");
                    }
                    break;
                default:
                    bulletInfo = T(" | 子弹: 标准", " | Bullets: Standard");
                    break;
            }

           // 修复后：
GUILayout.Label(T($"📦 物资: {FormatMultiplier(preset.lootMultiplier)} | 质量: {FormatMultiplier(preset.qualityMultiplier)}",
                 $"📦 Loot: {FormatMultiplier(preset.lootMultiplier)} | Quality: {FormatMultiplier(preset.qualityMultiplier)}"));

            GUILayout.Label(T($"🤖 AI: 实战{preset.detectionRange:F0}m | 索敌{preset.combatRange:F0}m | 视野{preset.detectionAngle:F0}°{bulletInfo}{enemyStatInfo}",
                             $"🤖 AI: Combat{preset.detectionRange:F0}m | Search{preset.combatRange:F0}m | Vision{preset.detectionAngle:F0}°{bulletInfo}{enemyStatInfo}"));

            // 战备要求 - 使用T函数
            if (modConfig.armorConfig.enableArmorRestrictions)
            {
                int minArmor = GetMinimumArmorRequirement(difficulty);
                int maxArmor = GetMaximumArmorRequirement(difficulty);

                string armorText = T($"🛡️ 要求: {minArmor}-{maxArmor}级战备",
                                    $"🛡️ Requires: Level {minArmor}-{maxArmor} Total Armor");

                if (!isAllowed)
                {
                    GUILayout.Label($"❌ {armorText}", statusDisabledStyle);
                }
                else
                {
                    GUILayout.Label($"✅ {armorText}", GUI.skin.label);
                }
            }

            // 对于终夜难度，添加Boss生成开关和敌人数倍设置
            if (difficulty == MapDifficulty.FinalNight)
            {
                GUILayout.Space(5);

                // Boss生成开关
                bool oldBossSpawn = modConfig.enableBossSpawnInFinalNight;
                modConfig.enableBossSpawnInFinalNight = GUILayout.Toggle(modConfig.enableBossSpawnInFinalNight,
                    T("👹 强制刷新Boss", "👹 Force Boss Spawn"), toggleStyle);

                if (oldBossSpawn != modConfig.enableBossSpawnInFinalNight)
                {
                    SaveAllConfigs();
                    ShowNotification(modConfig.enableBossSpawnInFinalNight ?
                        T("终夜难度Boss强制生成已启用", "Final Night boss spawn enabled") :
                        T("终夜难度Boss强制生成已禁用", "Final Night boss spawn disabled"));
                }

                // 敌人数倍设置
                GUILayout.BeginHorizontal();
                GUILayout.Label(T("敌人数倍:", "Enemy Multiplier:"), GUILayout.Width(100));
                float oldEnemyMultiplier = modConfig.finalNightEnemySpawnMultiplier;
                modConfig.finalNightEnemySpawnMultiplier = GUILayout.HorizontalSlider(modConfig.finalNightEnemySpawnMultiplier, 1f, 10f, GUILayout.ExpandWidth(true));
                GUILayout.Label($"{modConfig.finalNightEnemySpawnMultiplier:F1}x", GUILayout.Width(40));

                if (Math.Abs(oldEnemyMultiplier - modConfig.finalNightEnemySpawnMultiplier) > 0.05f)
                {
                    SaveAllConfigs();
                }
                GUILayout.EndHorizontal();

                // 显示当前设置状态
                GUILayout.Label(T($"当前设置: Boss生成{(modConfig.enableBossSpawnInFinalNight ? "开启" : "关闭")} | 敌人{modConfig.finalNightEnemySpawnMultiplier:F1}倍",
                                 $"Current: Boss spawn {(modConfig.enableBossSpawnInFinalNight ? "ON" : "OFF")} | {modConfig.finalNightEnemySpawnMultiplier:F1}x enemies"),
                                 GUILayout.Height(25));
            }

            // 对于绝密难度，添加玻璃大炮选项、顶级子弹选项、撤离点限制和永夜模式选项
            if (difficulty == MapDifficulty.TopSecret)
            {
                GUILayout.Space(5);

                // 玻璃大炮模式
                bool oldGlassCannon = modConfig.glassCannonConfig.enabled;
                modConfig.glassCannonConfig.enabled = GUILayout.Toggle(modConfig.glassCannonConfig.enabled,
                    T("💥 玻璃大炮模式 (战备限制: 0-6级)", "💥 Glass Cannon Mode (Armor: 0-6 only)"), toggleStyle);

                if (oldGlassCannon != modConfig.glassCannonConfig.enabled)
                {
                    SaveAllConfigs();
                    ShowNotification(modConfig.glassCannonConfig.enabled ?
                        T("玻璃大炮模式已启用 - 绝密难度只允许0-6级战备", "Glass Cannon mode enabled - Top Secret allows only 0-6 total armor") :
                        T("玻璃大炮模式已禁用", "Glass Cannon mode disabled"));
                }

                // Boss生成开关
                GUILayout.Space(5);
                bool oldBossSpawn = modConfig.enableBossSpawnInTopSecret;
                modConfig.enableBossSpawnInTopSecret = GUILayout.Toggle(modConfig.enableBossSpawnInTopSecret,
                    T("👹 强制刷新Boss", "👹 Force Boss Spawn"), toggleStyle);

                if (oldBossSpawn != modConfig.enableBossSpawnInTopSecret)
                {
                    SaveAllConfigs();
                    ShowNotification(modConfig.enableBossSpawnInTopSecret ?
                        T("绝密难度Boss强制生成已启用", "Top Secret boss spawn enabled") :
                        T("绝密难度Boss强制生成已禁用", "Top Secret boss spawn disabled"));
                }

                // 敌人数倍设置
                GUILayout.BeginHorizontal();
                GUILayout.Label(T("敌人数倍:", "Enemy Multiplier:"), GUILayout.Width(100));
                float oldEnemyMultiplier = modConfig.topSecretEnemySpawnMultiplier;
                modConfig.topSecretEnemySpawnMultiplier = GUILayout.HorizontalSlider(modConfig.topSecretEnemySpawnMultiplier, 1f, 10f, GUILayout.ExpandWidth(true));
                GUILayout.Label($"{modConfig.topSecretEnemySpawnMultiplier:F1}x", GUILayout.Width(40));

                if (Math.Abs(oldEnemyMultiplier - modConfig.topSecretEnemySpawnMultiplier) > 0.05f)
                {
                    SaveAllConfigs();
                }
                GUILayout.EndHorizontal();

                // 显示当前设置状态
                GUILayout.Label(T($"当前设置: Boss生成{(modConfig.enableBossSpawnInTopSecret ? "开启" : "关闭")} | 敌人{modConfig.topSecretEnemySpawnMultiplier:F1}倍",
                                 $"Current: Boss spawn {(modConfig.enableBossSpawnInTopSecret ? "ON" : "OFF")} | {modConfig.topSecretEnemySpawnMultiplier:F1}x enemies"),
                                 GUILayout.Height(25));


                // 顶级子弹选项
                bool oldTopBullet = modConfig.topBulletConfig.enabled;
                modConfig.topBulletConfig.enabled = GUILayout.Toggle(modConfig.topBulletConfig.enabled,
                    T("🔫 所有敌人顶级子弹 (包括绿鸭子)", "🔫 All Enemies Top Bullets (Including Scavs)"), toggleStyle);

                if (oldTopBullet != modConfig.topBulletConfig.enabled)
                {
                    SaveAllConfigs();
                    ShowNotification(modConfig.topBulletConfig.enabled ?
                        T("顶级子弹模式已启用 - 所有敌人使用顶级子弹", "Top Bullet mode enabled - All enemies use top tier bullets") :
                        T("顶级子弹模式已禁用", "Top Bullet mode disabled"));
                }

                // 撤离点限制选项
                bool oldExtractionLimit = modConfig.enableExtractionLimit;
                modConfig.enableExtractionLimit = GUILayout.Toggle(modConfig.enableExtractionLimit,
                    T("🚪 绝密难度限制撤离点数量", "🚪 Limit extraction points in Top Secret"), toggleStyle);

                if (oldExtractionLimit != modConfig.enableExtractionLimit)
                {
                    extractionSystem.SetExtractionLimited(modConfig.enableExtractionLimit && currentDifficulty == MapDifficulty.TopSecret);
                    SaveAllConfigs();
                    ShowNotification(modConfig.enableExtractionLimit ?
                        T("撤离点限制已启用", "Extraction limit enabled") :
                        T("撤离点限制已禁用", "Extraction limit disabled"));
                }

                // 永夜模式选项 - 新增：蓝色背景，勾选启动，默认关闭
                GUILayout.Space(5);

                // 创建蓝色背景的永夜模式卡片
                var nightModeCardStyle = new GUIStyle(contentStyle);
                nightModeCardStyle.normal.background = CreateTexture(2, 2, new Color(0.1f, 0.3f, 0.6f, 0.3f)); // 蓝色背景

                GUILayout.BeginVertical(nightModeCardStyle);

                bool oldNightMode = modConfig.enableNightMode;
                modConfig.enableNightMode = GUILayout.Toggle(modConfig.enableNightMode,
                    T("🌙 永夜模式 (全地图/难度可用) ", "🌙 Night Mode (All maps become night) +0.3 Loot/Quality"), toggleStyle);

                if (oldNightMode != modConfig.enableNightMode)
                {
                    nightModeSystem.SetNightModeEnabled(modConfig.enableNightMode);
                    SaveAllConfigs();
                    ShowNotification(modConfig.enableNightMode ?
                        T("永夜模式已启用", "Night mode enabled") :
                        T("永夜模式已禁用", "Night mode disabled"));
                }

                GUILayout.Label(T("效果：夜战模式，启动！额外获得0.3物质爆率和质量",
                                 "Effect: Fixed time at 22:00, +0.3 Loot/Quality bonus"),
                               GUILayout.Height(45));

                GUILayout.EndVertical();
            }

            // 选择按钮 - 使用T函数
            GUI.enabled = isAllowed && !isCurrent && CanAdjustSettings();
            if (GUILayout.Button(T("选择此难度", "Select Difficulty"), tabButtonStyle))
            {
                SetDifficultyWithArmorCheck(difficulty);
            }
            GUI.enabled = true;

            GUILayout.EndVertical();
        }


        private void DrawDifficultySettings()
        {
            GUILayout.Label(T("🎯 地图难度设置", "🎯 Map Difficulty Settings"), headerLabelStyle);
            GUILayout.Space(10);

            // 当前状态卡片
            GUILayout.BeginVertical(cardStyle);

            var currentArmor = GetPlayerArmorLevel();
            string chineseSceneName = GetChineseSceneName(currentSceneName);
            string chineseDifficulty = GetChineseDifficultyName(currentDifficulty);

            GUILayout.Label(T($"当前难度: {chineseDifficulty}", $"Current Difficulty: {currentDifficulty}"), GUILayout.Height(25));
            GUILayout.Label(T($"当前战备值: {(int)currentArmor}级", $"Current Total Armor: Level {(int)currentArmor}"), GUILayout.Height(25));
            GUILayout.Label(T($"当前场景: {chineseSceneName}", $"Current Scene: {currentSceneName}"), GUILayout.Height(25));

            // 显示当前敌人属性
            var multipliers = GetCurrentDifficultyMultipliers();
            GUILayout.Label(T($"当前敌人属性: 血量{multipliers.health:F1}x | 伤害{multipliers.damage:F1}x | 速度{multipliers.speed:F1}x",
                             $"Current Enemy Stats: HP{multipliers.health:F1}x | DMG{multipliers.damage:F1}x | SPD{multipliers.speed:F1}x"), GUILayout.Height(25));

            // 设置锁定状态提示 - 使用T函数
            if (isDifficultyLocked)
            {
                GUILayout.Label(T("⚠️ 所有设置已锁定 - 只能在基地中调节",
                                 "⚠️ All settings locked - Can only adjust in base"), GUILayout.Height(30));
                string lockedChineseDifficulty = GetChineseDifficultyName(lockedDifficulty);
                GUILayout.Label(T($"当前锁定难度: {lockedChineseDifficulty}",
                                 $"Currently Locked: {lockedDifficulty}"), GUILayout.Height(25));
            }
            else
            {
                GUILayout.Label(T("✓ 所有设置可调节 - 当前在基地中",
                                 "✓ All settings adjustable - Currently in base"), GUILayout.Height(30));
            }

            GUILayout.EndVertical();
            GUILayout.Space(10);

            // 难度选择卡片 - 修复参数传递
            var difficulties = new[]
            {
                new {
                    Difficulty = MapDifficulty.Normal,
                    Icon = "🟢",
                    ChineseName = "普通难度",
                    EnglishName = "Normal Difficulty",
                    TitleColor = Color.green,
                    Color = new Color(0.2f, 0.8f, 0.2f)
                },
                new {
                    Difficulty = MapDifficulty.Confidential,
                    Icon = "🟡",
                    ChineseName = "机密难度",
                    EnglishName = "Confidential Difficulty",
                    TitleColor = Color.yellow,
                    Color = new Color(1.0f, 0.8f, 0.0f)
                },
                new {
                    Difficulty = MapDifficulty.TopSecret,
                    Icon = "🔴",
                    ChineseName = "绝密难度",
                    EnglishName = "Top Secret Difficulty",
                    TitleColor = Color.red,
                    Color = new Color(0.8f, 0.2f, 0.2f)
                },
                 new {
                    Difficulty = MapDifficulty.FinalNight,
                    Icon = "🔵",
                    ChineseName = "终夜难度",
                    EnglishName = "Final Night Difficulty",
                    TitleColor = Color.cyan,
                    Color = new Color(0.2f, 0.4f, 1.0f)
    }
            };

            foreach (var diff in difficulties)
            {
                DrawDifficultyCard(diff.Difficulty, diff.Icon, diff.ChineseName, diff.EnglishName, diff.TitleColor, diff.Color);
                GUILayout.Space(10);
            }

            // 关闭难度选择选项 - 使用T函数
            GUILayout.BeginVertical(cardStyle);
            bool oldDisableSelection = modConfig.disableDifficultySelection;
            modConfig.disableDifficultySelection = GUILayout.Toggle(modConfig.disableDifficultySelection,
                T(" 禁用难度选择窗口（使用当前难度直接传送）",
                  " Disable difficulty selection (use current difficulty directly)"), toggleStyle);

            if (oldDisableSelection != modConfig.disableDifficultySelection)
            {
                SaveAllConfigs();
                ShowNotification(T("难度选择设置已更新", "Difficulty selection settings updated"));
            }

            GUILayout.Label(T("说明: 启用此选项后，使用传送台时将不会弹出难度选择窗口，直接使用当前设置的难度。",
                              "Note: When enabled, using the teleporter will not show difficulty selection, using current difficulty directly."),
                            GUILayout.Height(45));
            GUILayout.EndVertical();
        }

        private void DrawLootSettings()
        {
            GUILayout.Label(T("📦 物资爆率设置", "📦 Loot Settings"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            float oldDropRate = lootConfig.dropRate;
            float oldQualityRate = lootConfig.qualityRate;

            GUILayout.Label(T("物资数量倍率:", "Loot Amount Multiplier:"), GUILayout.Height(25));
            lootConfig.dropRate = GUILayout.HorizontalSlider(lootConfig.dropRate, 0.1f, 10f, GUILayout.Height(25));
            GUILayout.Label($"{lootConfig.dropRate:F2}x", GUILayout.Height(25));

            GUILayout.Space(10);

            GUILayout.Label(T("物资质量倍率:", "Loot Quality Multiplier:"), GUILayout.Height(25));
            lootConfig.qualityRate = GUILayout.HorizontalSlider(lootConfig.qualityRate, 1f, 10f, GUILayout.Height(25));
            GUILayout.Label($"{lootConfig.qualityRate:F2}x", GUILayout.Height(25));

            // 检测值变化并自动保存
            if (oldDropRate != lootConfig.dropRate || oldQualityRate != lootConfig.qualityRate)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("注意: 选择机密或绝密难度时，这些设置会被覆盖",
                             "Note: These settings will be overridden when selecting Confidential or Top Secret difficulty"),
                           GUILayout.Height(45));

            GUILayout.EndVertical();
        }

        private void DrawAISettings()
        {
            GUILayout.Label(T("🤖 AI参数设置", "🤖 AI Settings"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            float oldDetectionRange = aiConfig.detectionRange;
            float oldDetectionAngle = aiConfig.detectionAngle;
            float oldCombatRange = aiConfig.combatRange;

            GUILayout.Label(T("触发交战范围:", "Combat Trigger Range:"), GUILayout.Height(25));
            aiConfig.detectionRange = GUILayout.HorizontalSlider(aiConfig.detectionRange, 5f, 40f, GUILayout.Height(25));
            GUILayout.Label(T($"{aiConfig.detectionRange:F1} 米", $"{aiConfig.detectionRange:F1} m"), GUILayout.Height(25));

            GUILayout.Label(T("敌人视野角度:", "Enemy Vision Angle:"), GUILayout.Height(25));
            aiConfig.detectionAngle = GUILayout.HorizontalSlider(aiConfig.detectionAngle, 30f, 120f, GUILayout.Height(25));
            GUILayout.Label(T($"{aiConfig.detectionAngle:F1}°", $"{aiConfig.detectionAngle:F1}°"), GUILayout.Height(25));

            GUILayout.Label(T("敌人索敌范围:", "Enemy Search Range:"), GUILayout.Height(25));
            aiConfig.combatRange = GUILayout.HorizontalSlider(aiConfig.combatRange, 10f, 50f, GUILayout.Height(25));
            GUILayout.Label(T($"{aiConfig.combatRange:F1} 米", $"{aiConfig.combatRange:F1} m"), GUILayout.Height(25));

            // 检测值变化并自动保存
            if (oldDetectionRange != aiConfig.detectionRange || oldDetectionAngle != aiConfig.detectionAngle || oldCombatRange != aiConfig.combatRange)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("参数说明:", "Parameter Description:"), GUILayout.Height(25));
            GUILayout.Label(T("• 触发交战范围: 敌人往你这边靠并且向你开枪的范围", "• Combat Range: Enemy approaches and shoots at you"), GUILayout.Height(25));
            GUILayout.Label(T("• 敌人视野角度: 就是敌人视野角度.....", "• Vision Angle: Enemy field of view angle"), GUILayout.Height(25));
            GUILayout.Label(T("• 敌人索敌范围: 必须大于交战距离，进入后触发警戒", "• Search Range: Must be larger than combat range, triggers alert when entered"), GUILayout.Height(25));

            GUILayout.EndVertical();
        }

        private void DrawHiddenScoreSettings()
        {
            GUILayout.Label(T("⭐ 隐藏分系统", "⭐ Hidden Score System"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            bool oldEnable = enableHiddenScore;

            enableHiddenScore = GUILayout.Toggle(enableHiddenScore,
                T(" 启用隐藏分系统", " Enable Hidden Score System"), toggleStyle);

            // 检测启用状态变化
            if (oldEnable != enableHiddenScore)
            {
                SaveAllConfigs();
            }

            if (enableHiddenScore)
            {
                GUILayout.Space(10);

                // 当前隐藏分调节滑块 - 恢复
                GUILayout.Label(T("当前隐藏分:", "Current Score:"), GUILayout.Height(25));
                float oldScore = hiddenScore.playerScore;
                hiddenScore.playerScore = GUILayout.HorizontalSlider(hiddenScore.playerScore, hiddenScore.minScore, hiddenScore.maxScore, GUILayout.Height(25));
                GUILayout.Label($"{hiddenScore.playerScore:F0}", GUILayout.Height(25));

                // 检测隐藏分变化
                if (Math.Abs(oldScore - hiddenScore.playerScore) > 0.1f)
                {
                    SaveAllConfigs();
                }

                // 当前效果显示
                GUILayout.BeginVertical(contentStyle);
                GUILayout.Label(T($"当前隐藏分: {hiddenScore.playerScore:F0}", $"Current Score: {hiddenScore.playerScore:F0}"), GUILayout.Height(25));
                GUILayout.Label(T($"AI难度倍率: {hiddenScore.GetAIDifficultyMultiplier():F1}x", $"AI Difficulty Multiplier: {hiddenScore.GetAIDifficultyMultiplier():F1}x"), GUILayout.Height(25));
                GUILayout.Label(T($"视野角度倍率: {hiddenScore.GetDetectionAngleMultiplier():F1}x", $"Vision Angle Multiplier: {hiddenScore.GetDetectionAngleMultiplier():F1}x"), GUILayout.Height(25));

                var preset = difficultyPresets[currentDifficulty];
                var multipliers = hiddenScore.GetLootMultipliers(preset.actualLootMultiplier, preset.actualQualityMultiplier, currentDifficulty);
                string chineseDifficulty = GetChineseDifficultyName(currentDifficulty);
                GUILayout.Label(T($"{chineseDifficulty}爆率调整: 数量{multipliers.lootMultiplier:F1} 质量{multipliers.qualityMultiplier:F1}",
                                $"{currentDifficulty} Loot Adjust: Amount{multipliers.lootMultiplier:F1} Quality{multipliers.qualityMultiplier:F1}"),
                                GUILayout.Height(25));

                // 新增：显示敌人属性调整效果
                if (modConfig.enemyStatConfig.enableHiddenScoreEffect)
                {
                    var enemyMultipliers = hiddenScore.GetEnemyStatMultipliers(1f, 1f, 1f);
                    GUILayout.Label(T($"敌人属性调整: 血量{enemyMultipliers.healthMultiplier:F1}x 伤害{enemyMultipliers.damageMultiplier:F1}x 速度{enemyMultipliers.speedMultiplier:F1}x",
                                    $"Enemy Stat Adjust: HP{enemyMultipliers.healthMultiplier:F1}x DMG{enemyMultipliers.damageMultiplier:F1}x SPD{enemyMultipliers.speedMultiplier:F1}x"),
                                    GUILayout.Height(25));
                }
                GUILayout.EndVertical();

                // 隐藏分变化规则显示
                GUILayout.Space(10);
                GUILayout.Label(T("隐藏分变化规则:", "Score Change Rules:"), GUILayout.Height(25));

                foreach (var diff in new[] { MapDifficulty.Normal, MapDifficulty.Confidential, MapDifficulty.TopSecret })
                {
                    var rule = hiddenScore.difficultyScoreRules[diff];
                    string diffName = GetChineseDifficultyName(diff);
                    GUILayout.Label(T($"• {diffName}: 击杀+{rule.killScore} | 成功+{rule.extractSuccessScore} | 失败{rule.extractFailScore}",
                                    $"• {diff}: Kill+{rule.killScore} | Success+{rule.extractSuccessScore} | Fail{rule.extractFailScore}"),
                                    GUILayout.Height(25));
                }

                // 隐藏分范围设置
                GUILayout.Space(10);
                GUILayout.Label(T("隐藏分范围设置:", "Score Range Settings:"), GUILayout.Height(25));

                float oldMinScore = hiddenScore.minScore;
                float oldMaxScore = hiddenScore.maxScore;

                GUILayout.Label(T("最低隐藏分:", "Minimum Score:"), GUILayout.Height(25));
                hiddenScore.minScore = GUILayout.HorizontalSlider(hiddenScore.minScore, 0f, 3000f, GUILayout.Height(25));
                GUILayout.Label($"{hiddenScore.minScore:F0}", GUILayout.Height(25));

                GUILayout.Label(T("最高隐藏分:", "Maximum Score:"), GUILayout.Height(25));
                hiddenScore.maxScore = GUILayout.HorizontalSlider(hiddenScore.maxScore, 1000f, 10000f, GUILayout.Height(25));
                GUILayout.Label($"{hiddenScore.maxScore:F0}", GUILayout.Height(25));

                // 检测范围变化
                if (Math.Abs(oldMinScore - hiddenScore.minScore) > 0.1f || Math.Abs(oldMaxScore - hiddenScore.maxScore) > 0.1f)
                {
                    // 确保当前分数在范围内
                    hiddenScore.playerScore = Mathf.Clamp(hiddenScore.playerScore, hiddenScore.minScore, hiddenScore.maxScore);
                    SaveAllConfigs();
                }

                // 重置隐藏分按钮
                GUILayout.Space(10);
                if (GUILayout.Button(T("重置隐藏分为默认值", "Reset Score to Default"), smallButtonStyle))
                {
                    hiddenScore.playerScore = 3000f;
                    hiddenScore.minScore = 0f;
                    hiddenScore.maxScore = 10000f;
                    SaveAllConfigs();
                    ShowNotification(T("隐藏分已重置为默认值", "Score reset to default"));
                }
            }

            GUILayout.EndVertical();
        }

        private void DrawHiddenScoreConfigSettings()
        {
            GUILayout.Label(T("🎯 隐藏分作用配置", "🎯 Score Effect Configuration"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            // 新增：右上角难度显示开关
            bool oldShowOverlay = modConfig.showDifficultyOverlay;
            modConfig.showDifficultyOverlay = GUILayout.Toggle(modConfig.showDifficultyOverlay,
                T(" 显示右上角难度叠加层", " Show difficulty overlay in top-right corner"), toggleStyle);

            if (oldShowOverlay != modConfig.showDifficultyOverlay)
            {
                SaveAllConfigs();
                ShowNotification(modConfig.showDifficultyOverlay ?
                    T("难度叠加层已显示", "Difficulty overlay shown") :
                    T("难度叠加层已隐藏", "Difficulty overlay hidden"));
            }

            GUILayout.Space(10);

            var config = modConfig.hiddenScoreConfig;

            GUILayout.Label(T("作用方向配置:", "Effect Direction Configuration:"), GUILayout.Height(25));

            bool oldLootDir = config.highScoreHigherLoot;
            bool oldDiffDir = config.highScoreHigherDifficulty;
            bool oldVisionDir = config.visionIncreaseWithScore;

            config.highScoreHigherLoot = GUILayout.Toggle(config.highScoreHigherLoot,
                T(" 隐藏分越高爆率越高", " Higher score = Higher loot rate"), toggleStyle);

            config.highScoreHigherDifficulty = GUILayout.Toggle(config.highScoreHigherDifficulty,
                T(" 隐藏分越高难度越高", " Higher score = Higher difficulty"), toggleStyle);

            config.visionIncreaseWithScore = GUILayout.Toggle(config.visionIncreaseWithScore,
                T(" AI视野随分数增加", " AI vision increases with score"), toggleStyle);

            // 检测方向设置变化
            if (oldLootDir != config.highScoreHigherLoot || oldDiffDir != config.highScoreHigherDifficulty || oldVisionDir != config.visionIncreaseWithScore)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("调整强度配置:", "Adjustment Strength Configuration:"), GUILayout.Height(25));

            float oldLootStrength = config.lootAdjustStrength;
            float oldDiffStrength = config.difficultyAdjustStrength;
            float oldEnemyStatStrength = config.enemyStatAdjustStrength;

            GUILayout.Label(T("爆率调整强度:", "Loot Adjustment Strength:"), GUILayout.Height(25));
            config.lootAdjustStrength = GUILayout.HorizontalSlider(config.lootAdjustStrength, 0.05f, 0.5f, GUILayout.Height(25));
            GUILayout.Label($"{config.lootAdjustStrength:F2}", GUILayout.Height(25));

            GUILayout.Label(T("难度调整强度:", "Difficulty Adjustment Strength:"), GUILayout.Height(25));
            config.difficultyAdjustStrength = GUILayout.HorizontalSlider(config.difficultyAdjustStrength, 0.1f, 1.0f, GUILayout.Height(25));
            GUILayout.Label($"{config.difficultyAdjustStrength:F2}", GUILayout.Height(25));

            // 新增：敌人属性调整强度
            GUILayout.Label(T("敌人属性调整强度:", "Enemy Stat Adjustment Strength:"), GUILayout.Height(25));
            config.enemyStatAdjustStrength = GUILayout.HorizontalSlider(config.enemyStatAdjustStrength, 0.1f, 1.0f, GUILayout.Height(25));
            GUILayout.Label($"{config.enemyStatAdjustStrength:F2}", GUILayout.Height(25));

            // 检测强度设置变化
            if (oldLootStrength != config.lootAdjustStrength || oldDiffStrength != config.difficultyAdjustStrength || oldEnemyStatStrength != config.enemyStatAdjustStrength)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("倍率范围配置:", "Multiplier Range Configuration:"), GUILayout.Height(25));

            float oldMinLoot = config.minLootMultiplier;
            float oldMaxLoot = config.maxLootMultiplier;
            float oldMinDiff = config.minDifficultyMultiplier;
            float oldMaxDiff = config.maxDifficultyMultiplier;
            float oldMinVision = config.minVisionMultiplier;
            float oldMaxVision = config.maxVisionMultiplier;
            float oldMinEnemyStat = config.minEnemyStatMultiplier;
            float oldMaxEnemyStat = config.maxEnemyStatMultiplier;

            // 爆率倍率范围
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("爆率倍率:", "Loot Multiplier:"), GUILayout.Width(90));
            GUILayout.Label($"{config.minLootMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.Label("→", GUILayout.Width(25));
            GUILayout.Label($"{config.maxLootMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.EndHorizontal();

            config.minLootMultiplier = GUILayout.HorizontalSlider(config.minLootMultiplier, 0.1f, 1.0f, GUILayout.Height(25));
            config.maxLootMultiplier = GUILayout.HorizontalSlider(config.maxLootMultiplier, 1.5f, 10.0f, GUILayout.Height(25));

            // 难度倍率范围
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("难度倍率:", "Difficulty Multiplier:"), GUILayout.Width(90));
            GUILayout.Label($"{config.minDifficultyMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.Label("→", GUILayout.Width(25));
            GUILayout.Label($"{config.maxDifficultyMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.EndHorizontal();

            config.minDifficultyMultiplier = GUILayout.HorizontalSlider(config.minDifficultyMultiplier, 0.3f, 1.0f, GUILayout.Height(25));
            config.maxDifficultyMultiplier = GUILayout.HorizontalSlider(config.maxDifficultyMultiplier, 1.5f, 3.0f, GUILayout.Height(25));

            // 视野倍率范围
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("视野倍率:", "Vision Multiplier:"), GUILayout.Width(90));
            GUILayout.Label($"{config.minVisionMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.Label("→", GUILayout.Width(25));
            GUILayout.Label($"{config.maxVisionMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.EndHorizontal();

            config.minVisionMultiplier = GUILayout.HorizontalSlider(config.minVisionMultiplier, 0.3f, 1.0f, GUILayout.Height(25));
            config.maxVisionMultiplier = GUILayout.HorizontalSlider(config.maxVisionMultiplier, 1.5f, 3.0f, GUILayout.Height(25));

            // 新增：敌人属性倍率范围
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("敌人属性倍率:", "Enemy Stat Multiplier:"), GUILayout.Width(90));
            GUILayout.Label($"{config.minEnemyStatMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.Label("→", GUILayout.Width(25));
            GUILayout.Label($"{config.maxEnemyStatMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.EndHorizontal();

            config.minEnemyStatMultiplier = GUILayout.HorizontalSlider(config.minEnemyStatMultiplier, 0.5f, 1.0f, GUILayout.Height(25));
            config.maxEnemyStatMultiplier = GUILayout.HorizontalSlider(config.maxEnemyStatMultiplier, 1.0f, 2.0f, GUILayout.Height(25));

            // 检测倍率范围变化
            if (oldMinLoot != config.minLootMultiplier || oldMaxLoot != config.maxLootMultiplier ||
                oldMinDiff != config.minDifficultyMultiplier || oldMaxDiff != config.maxDifficultyMultiplier ||
                oldMinVision != config.minVisionMultiplier || oldMaxVision != config.maxVisionMultiplier ||
                oldMinEnemyStat != config.minEnemyStatMultiplier || oldMaxEnemyStat != config.maxEnemyStatMultiplier)
            {
                SaveAllConfigs();
            }

            GUILayout.EndVertical();
        }

        private void DrawArmorRestrictionSettings()
        {
            GUILayout.Label(T("🛡️ 战备限制设置", "🛡️ Armor Restriction Settings"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            var config = modConfig.armorConfig;

            bool oldEnable = config.enableArmorRestrictions;
            bool oldShowNotify = config.showRestrictionNotifications;
            int oldNormalMax = config.normalMaxTotalArmor;
            int oldConfidentialMin = config.confidentialMinTotalArmor;
            int oldTopSecretMin = config.topSecretMinTotalArmor;
            int oldGlassCannonMax = config.glassCannonMaxTotalArmor;

            config.enableArmorRestrictions = GUILayout.Toggle(config.enableArmorRestrictions,
                T(" 启用战备难度限制", " Enable Armor Difficulty Restrictions"), toggleStyle);

            config.showRestrictionNotifications = GUILayout.Toggle(config.showRestrictionNotifications,
                T(" 显示限制通知", " Show Restriction Notifications"), toggleStyle);

            GUILayout.Space(10);

            // 显示当前战备状态
            var currentArmor = GetPlayerArmorLevel();
            GUILayout.Label(T($"当前战备值: {(int)currentArmor}级", $"Current Total Armor Level: {(int)currentArmor}"), GUILayout.Height(25));

            GUILayout.Space(10);
            GUILayout.Label(T("战备限制:", "Total Armor Restrictions:"), GUILayout.Height(25));

            // 普通难度限制
            GUILayout.Label(T("普通难度最高战备:", "Normal Difficulty Max Total Armor:"), GUILayout.Height(25));
            config.normalMaxTotalArmor = (int)GUILayout.HorizontalSlider(config.normalMaxTotalArmor, 0, 12, GUILayout.Width(300));
            GUILayout.Label(config.normalMaxTotalArmor.ToString(), GUILayout.Width(25));

            // 机密难度限制
            GUILayout.Label(T("机密难度最低战备:", "Confidential Difficulty Min Total Armor:"), GUILayout.Height(25));
            config.confidentialMinTotalArmor = (int)GUILayout.HorizontalSlider(config.confidentialMinTotalArmor, 0, 12, GUILayout.Width(300));
            GUILayout.Label(config.confidentialMinTotalArmor.ToString(), GUILayout.Width(25));

            // 绝密难度限制
            GUILayout.Label(T("绝密难度最低战备:", "Top Secret Difficulty Min Total Armor:"), GUILayout.Height(25));
            config.topSecretMinTotalArmor = (int)GUILayout.HorizontalSlider(config.topSecretMinTotalArmor, 0, 12, GUILayout.Width(300));
            GUILayout.Label(config.topSecretMinTotalArmor.ToString(), GUILayout.Width(25));

            // 玻璃大炮模式限制
            GUILayout.Label(T("玻璃大炮模式最高战备:", "Glass Cannon Mode Max Total Armor:"), GUILayout.Height(25));
            config.glassCannonMaxTotalArmor = (int)GUILayout.HorizontalSlider(config.glassCannonMaxTotalArmor, 0, 12, GUILayout.Width(300));
            GUILayout.Label(config.glassCannonMaxTotalArmor.ToString(), GUILayout.Width(25));

            // 检测设置变化
            if (oldEnable != config.enableArmorRestrictions || oldShowNotify != config.showRestrictionNotifications ||
                oldNormalMax != config.normalMaxTotalArmor || oldConfidentialMin != config.confidentialMinTotalArmor ||
                oldTopSecretMin != config.topSecretMinTotalArmor || oldGlassCannonMax != config.glassCannonMaxTotalArmor)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("限制规则:", "Restriction Rules:"), GUILayout.Height(25));
            GUILayout.Label(T($"• 普通: 最高{config.normalMaxTotalArmor}级战备", $"• Normal: Max Level {config.normalMaxTotalArmor} Total Armor"), GUILayout.Height(25));
            GUILayout.Label(T($"• 机密: 最低{config.confidentialMinTotalArmor}级战备", $"• Confidential: Min Level {config.confidentialMinTotalArmor} Total Armor"), GUILayout.Height(25));
            GUILayout.Label(T($"• 绝密: 最低{config.topSecretMinTotalArmor}级战备", $"• Top Secret: Min Level {config.topSecretMinTotalArmor} Total Armor"), GUILayout.Height(25));
            GUILayout.Label(T($"• 玻璃大炮: 最高{config.glassCannonMaxTotalArmor}级战备", $"• Glass Cannon: Max Level {config.glassCannonMaxTotalArmor} Total Armor"), GUILayout.Height(25));

            GUILayout.EndVertical();
        }

        /// <summary>
        /// 绘制隐藏分规则设置 - 新增方法
        /// </summary>
        private void DrawHiddenScoreRuleSettings()
        {
            GUILayout.Label(T("📊 隐藏分规则设置", "📊 Score Rule Settings"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            // 保存原始值用于检测变化
            var normalRule = hiddenScore.difficultyScoreRules[MapDifficulty.Normal];
            var confRule = hiddenScore.difficultyScoreRules[MapDifficulty.Confidential];
            var topRule = hiddenScore.difficultyScoreRules[MapDifficulty.TopSecret];

            float oldNormalKill = normalRule.killScore;
            float oldNormalSuccess = normalRule.extractSuccessScore;
            float oldNormalFail = normalRule.extractFailScore;

            float oldConfKill = confRule.killScore;
            float oldConfSuccess = confRule.extractSuccessScore;
            float oldConfFail = confRule.extractFailScore;

            float oldTopKill = topRule.killScore;
            float oldTopSuccess = topRule.extractSuccessScore;
            float oldTopFail = topRule.extractFailScore;

            // 普通难度规则
            GUILayout.Label(T("普通难度规则:", "Normal Difficulty Rules:"), GUILayout.Height(25));
            normalRule.killScore = DrawFloatField(T("击杀得分:", "Kill Score:"), normalRule.killScore, 0.1f, 10f, 1);
            normalRule.extractSuccessScore = DrawFloatField(T("成功撤离:", "Extract Success:"), normalRule.extractSuccessScore, 10f, 500f, 0);
            normalRule.extractFailScore = DrawFloatField(T("撤离失败:", "Extract Fail:"), normalRule.extractFailScore, -200f, 0f, 0);

            GUILayout.Space(10);

            // 机密难度规则
            GUILayout.Label(T("机密难度规则:", "Confidential Difficulty Rules:"), GUILayout.Height(25));
            confRule.killScore = DrawFloatField(T("击杀得分:", "Kill Score:"), confRule.killScore, 0.1f, 10f, 1);
            confRule.extractSuccessScore = DrawFloatField(T("成功撤离:", "Extract Success:"), confRule.extractSuccessScore, 10f, 500f, 0);
            confRule.extractFailScore = DrawFloatField(T("撤离失败:", "Extract Fail:"), confRule.extractFailScore, -400f, 0f, 0);

            GUILayout.Space(10);

            // 绝密难度规则
            GUILayout.Label(T("绝密难度规则:", "Top Secret Difficulty Rules:"), GUILayout.Height(25));
            topRule.killScore = DrawFloatField(T("击杀得分:", "Kill Score:"), topRule.killScore, 0.1f, 10f, 1);
            topRule.extractSuccessScore = DrawFloatField(T("成功撤离:", "Extract Success:"), topRule.extractSuccessScore, 10f, 500f, 0);
            topRule.extractFailScore = DrawFloatField(T("撤离失败:", "Extract Fail:"), topRule.extractFailScore, -600f, 0f, 0);

            // 检测变化并保存
            bool hasChanged =
                oldNormalKill != normalRule.killScore || oldNormalSuccess != normalRule.extractSuccessScore || oldNormalFail != normalRule.extractFailScore ||
                oldConfKill != confRule.killScore || oldConfSuccess != confRule.extractSuccessScore || oldConfFail != confRule.extractFailScore ||
                oldTopKill != topRule.killScore || oldTopSuccess != topRule.extractSuccessScore || oldTopFail != topRule.extractFailScore;

            if (hasChanged)
            {
                hiddenScore.difficultyScoreRules[MapDifficulty.Normal] = normalRule;
                hiddenScore.difficultyScoreRules[MapDifficulty.Confidential] = confRule;
                hiddenScore.difficultyScoreRules[MapDifficulty.TopSecret] = topRule;
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("当前规则预览:", "Current Rules Preview:"), GUILayout.Height(25));

            foreach (var diff in new[] { MapDifficulty.Normal, MapDifficulty.Confidential, MapDifficulty.TopSecret })
            {
                var rule = hiddenScore.difficultyScoreRules[diff];
                string diffName = GetChineseDifficultyName(diff);
                GUILayout.Label(T($"• {diffName}: 击杀+{rule.killScore:F1} | 成功+{rule.extractSuccessScore:F0} | 失败{rule.extractFailScore:F0}",
                                $"• {diff}: Kill+{rule.killScore:F1} | Success+{rule.extractSuccessScore:F0} | Fail{rule.extractFailScore:F0}"),
                                GUILayout.Height(25));
            }

            GUILayout.EndVertical();
        }

        /// <summary>
        /// 绘制自定义预设设置 - 修改：移除子弹质量设置
        /// </summary>
        private void DrawCustomPresetSettings()
        {
            GUILayout.Label(T("🎮 自定义难度预设", "🎮 Custom Difficulty Presets"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            // 预设选择
            GUILayout.Label(T("选择预设:", "Select Preset:"), GUILayout.Height(25));

            int oldSelectedIndex = modConfig.selectedCustomPresetIndex;
            string[] presetNames = modConfig.customPresets.Select(p => p.presetName).ToArray();
            modConfig.selectedCustomPresetIndex = GUILayout.SelectionGrid(modConfig.selectedCustomPresetIndex, presetNames, 3, GUILayout.Height(35));

            if (oldSelectedIndex != modConfig.selectedCustomPresetIndex)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);

            if (modConfig.selectedCustomPresetIndex >= 0 && modConfig.selectedCustomPresetIndex < modConfig.customPresets.Count)
            {
                var preset = modConfig.customPresets[modConfig.selectedCustomPresetIndex];

                // 预设名称
                GUILayout.Label(T("预设名称:", "Preset Name:"), GUILayout.Height(25));
                string oldName = preset.presetName;
                preset.presetName = GUILayout.TextField(preset.presetName, GUILayout.Height(30));
                if (oldName != preset.presetName)
                {
                    SaveAllConfigs();
                }

                GUILayout.Space(10);

                // 物资设置
                GUILayout.Label(T("📦 物资设置", "📦 Loot Settings"), GUILayout.Height(25));

                float oldLootMult = preset.lootMultiplier;
                float oldQualityMult = preset.qualityMultiplier;

                GUILayout.Label(T("物资数量倍率:", "Loot Amount Multiplier:"), GUILayout.Height(25));
                preset.lootMultiplier = GUILayout.HorizontalSlider(preset.lootMultiplier, 0.1f, 10f, GUILayout.Height(25));
                GUILayout.Label($"{preset.lootMultiplier:F2}x", GUILayout.Height(25));

                GUILayout.Label(T("物资质量倍率:", "Loot Quality Multiplier:"), GUILayout.Height(25));
                preset.qualityMultiplier = GUILayout.HorizontalSlider(preset.qualityMultiplier, 1f, 10f, GUILayout.Height(25));
                GUILayout.Label($"{preset.qualityMultiplier:F2}x", GUILayout.Height(25));

                GUILayout.Space(10);

                // AI设置
                GUILayout.Label(T("🤖 AI设置", "🤖 AI Settings"), GUILayout.Height(25));

                float oldDetectionRange = preset.detectionRange;
                float oldCombatRange = preset.combatRange;
                float oldDetectionAngle = preset.detectionAngle;

                GUILayout.Label(T("触发交战范围:", "Combat Trigger Range:"), GUILayout.Height(25));
                preset.detectionRange = GUILayout.HorizontalSlider(preset.detectionRange, 5f, 40f, GUILayout.Height(25));
                GUILayout.Label(T($"{preset.detectionRange:F1} 米", $"{preset.detectionRange:F1} m"), GUILayout.Height(25));

                GUILayout.Label(T("敌人索敌范围:", "Enemy Search Range:"), GUILayout.Height(25));
                preset.combatRange = GUILayout.HorizontalSlider(preset.combatRange, 10f, 50f, GUILayout.Height(25));
                GUILayout.Label(T($"{preset.combatRange:F1} 米", $"{preset.combatRange:F1} m"), GUILayout.Height(25));

                GUILayout.Label(T("敌人视野角度:", "Enemy Vision Angle:"), GUILayout.Height(25));
                preset.detectionAngle = GUILayout.HorizontalSlider(preset.detectionAngle, 30f, 120f, GUILayout.Height(25));
                GUILayout.Label(T($"{preset.detectionAngle:F1}°", $"{preset.detectionAngle:F1}°"), GUILayout.Height(25));

                // 修改：移除子弹质量设置部分

                // 检测其他设置变化
                if (oldLootMult != preset.lootMultiplier || oldQualityMult != preset.qualityMultiplier ||
                    oldDetectionRange != preset.detectionRange || oldCombatRange != preset.combatRange ||
                    oldDetectionAngle != preset.detectionAngle)
                {
                    SaveAllConfigs();
                }

                GUILayout.Space(10);

                // 应用预设按钮
                if (GUILayout.Button(T("应用此预设", "Apply This Preset to Top Secret"), tabButtonStyle, GUILayout.Height(40)))
                {
                    currentDifficulty = MapDifficulty.TopSecret;
                    ApplyCustomPresetSettings(preset);
                    SaveAllConfigs();
                    ShowNotification(T($"已应用预设 '{preset.presetName}' ", $"Applied preset '{preset.presetName}' to Top Secret"));
                }

                // 预设预览
                GUILayout.Space(10);
                GUILayout.Label(T("预设预览:", "Preset Preview:"), GUILayout.Height(25));
                // 改为：
                GUILayout.Label(T($"• 物资: {FormatMultiplier(preset.lootMultiplier)} 数量 | {FormatMultiplier(preset.qualityMultiplier)} 质量",
                                $"• Loot: {FormatMultiplier(preset.lootMultiplier)} Amount | {FormatMultiplier(preset.qualityMultiplier)} Quality"), GUILayout.Height(25));
                GUILayout.Label(T($"• AI: {preset.detectionRange:F0}m 交战 | {preset.combatRange:F0}m 索敌 | {preset.detectionAngle:F0}° 视野",
                                $"• AI: {preset.detectionRange:F0}m Combat | {preset.combatRange:F0}m Search | {preset.detectionAngle:F0}° Vision"), GUILayout.Height(25));

                // 修改：移除子弹质量预览
            }

            GUILayout.EndVertical();
        }

        /// <summary>
        /// 绘制敌人属性设置选项卡
        /// </summary>
        private void DrawEnemyStatSettings()
        {
            GUILayout.Label(T("💀 敌人属性设置", "💀 Enemy Stat Settings"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            var config = modConfig.enemyStatConfig;

            // 全局开关
            bool oldEnable = config.enableEnemyStatModification;
            bool oldApplyExisting = config.applyToExistingEnemies;
            bool oldEnableHiddenScoreEffect = config.enableHiddenScoreEffect;

            config.enableEnemyStatModification = GUILayout.Toggle(config.enableEnemyStatModification,
                T(" 启用敌人属性修改", " Enable Enemy Stat Modification"), toggleStyle);

            config.applyToExistingEnemies = GUILayout.Toggle(config.applyToExistingEnemies,
                T(" 应用到已存在的敌人", " Apply to existing enemies"), toggleStyle);


            // 检测全局开关变化
            if (oldEnable != config.enableEnemyStatModification || oldApplyExisting != config.applyToExistingEnemies || oldEnableHiddenScoreEffect != config.enableHiddenScoreEffect)
            {
                SaveAllConfigs();
                if (config.enableEnemyStatModification && !isInBaseScene)
                {
                    ApplyEnemyStatModification();
                }
            }

            GUILayout.Space(10);

            // 普通难度设置
            GUILayout.Label(T("🟢 普通难度敌人属性:", "🟢 Normal Difficulty Enemy Stats:"), GUILayout.Height(25));
            config.normalHealthMultiplier = DrawMultiplierSlider(T("生命值倍率:", "Health Multiplier:"), config.normalHealthMultiplier, 0.1f, 50f);
            config.normalDamageMultiplier = DrawMultiplierSlider(T("伤害倍率:", "Damage Multiplier:"), config.normalDamageMultiplier, 0.1f, 50f);
            config.normalSpeedMultiplier = DrawMultiplierSlider(T("速度倍率:", "Speed Multiplier:"), config.normalSpeedMultiplier, 0.1f, 20f);

            GUILayout.Space(10);

            // 机密难度设置
            GUILayout.Label(T("🟡 机密难度敌人属性:", "🟡 Confidential Difficulty Enemy Stats:"), GUILayout.Height(25));
            config.confidentialHealthMultiplier = DrawMultiplierSlider(T("生命值倍率:", "Health Multiplier:"), config.confidentialHealthMultiplier, 0.1f, 50f);
            config.confidentialDamageMultiplier = DrawMultiplierSlider(T("伤害倍率:", "Damage Multiplier:"), config.confidentialDamageMultiplier, 0.1f, 50f);
            config.confidentialSpeedMultiplier = DrawMultiplierSlider(T("速度倍率:", "Speed Multiplier:"), config.confidentialSpeedMultiplier, 0.1f, 20f);

            GUILayout.Space(10);

            // 绝密难度设置
            GUILayout.Label(T("🔴 绝密难度敌人属性:", "🔴 Top Secret Difficulty Enemy Stats:"), GUILayout.Height(25));
            config.topSecretHealthMultiplier = DrawMultiplierSlider(T("生命值倍率:", "Health Multiplier:"), config.topSecretHealthMultiplier, 0.1f, 50f);
            config.topSecretDamageMultiplier = DrawMultiplierSlider(T("伤害倍率:", "Damage Multiplier:"), config.topSecretDamageMultiplier, 0.1f, 50f);
            config.topSecretSpeedMultiplier = DrawMultiplierSlider(T("速度倍率:", "Speed Multiplier:"), config.topSecretSpeedMultiplier, 0.1f, 20f);

            // 新增：终夜难度设置
            GUILayout.Label(T("🔵 终夜难度敌人属性:", "🔵 Final Night Difficulty Enemy Stats:"), GUILayout.Height(25));
            config.finalNightHealthMultiplier = DrawMultiplierSlider(T("生命值倍率:", "Health Multiplier:"), config.finalNightHealthMultiplier, 0.1f, 50f);
            config.finalNightDamageMultiplier = DrawMultiplierSlider(T("伤害倍率:", "Damage Multiplier:"), config.finalNightDamageMultiplier, 0.1f, 50f);
            config.finalNightSpeedMultiplier = DrawMultiplierSlider(T("速度倍率:", "Speed Multiplier:"), config.finalNightSpeedMultiplier, 0.1f, 20f);


            // 当前难度预览
            GUILayout.Space(10);
            GUILayout.Label(T("当前难度敌人属性预览:", "Current Difficulty Enemy Stats Preview:"), GUILayout.Height(25));

            var multipliers = GetCurrentDifficultyMultipliers();
            string chineseDifficulty = GetChineseDifficultyName(currentDifficulty);
            // 修复后：
            GUILayout.Label(T($"• {chineseDifficulty}: 生命值{FormatMultiplier(multipliers.health)} | 伤害{FormatMultiplier(multipliers.damage)} | 速度{FormatMultiplier(multipliers.speed)}",
                             $"• {currentDifficulty}: Health{FormatMultiplier(multipliers.health)} | Damage{FormatMultiplier(multipliers.damage)} | Speed{FormatMultiplier(multipliers.speed)}"),
                             GUILayout.Height(25));

            // 立即应用按钮
            GUILayout.Space(10);
            if (GUILayout.Button(T("拖动滑块会自动保存覆盖原数值", "Apply Enemy Stats Immediately"), tabButtonStyle, GUILayout.Height(40)))
            {
                if (!isInBaseScene)
                {
                    ApplyEnemyStatModification();
                    ShowNotification(T("敌人属性修改已应用", "Enemy stats modification applied"));
                }
                else
                {
                    ShowNotification(T("跟你说了会自动保存，还要点！", "Can only apply enemy stats in combat maps"));
                }
            }

            GUILayout.EndVertical();
        }

        /// <summary>
        /// 绘制倍率滑块
        /// </summary>
        private float DrawMultiplierSlider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(120));
            float newValue = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
            GUILayout.Label($"{newValue:F1}x", GUILayout.Width(40));
            GUILayout.EndHorizontal();

            // 检测值变化
            if (Math.Abs(newValue - value) > 0.01f)
            {
                SaveAllConfigs();
            }

            return newValue;
        }

        /// <summary>
        /// 绘制浮点数字段 - 修复版本
        /// </summary>
        private float DrawFloatField(string label, float value, float min, float max, int decimals = 1)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(120)); // 增大标签宽度

            // 滑动条
            float newValue = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));

            // 显示当前值
            string format = decimals == 0 ? "F0" : "F1";
            GUILayout.Label(newValue.ToString(format), GUILayout.Width(50)); // 增大值显示宽度

            GUILayout.EndHorizontal();
            return newValue;
        }
        #endregion


        #region 简化的菜单 - 添加动画效果
        /// <summary>
        /// 绘制带动画效果的简单菜单
        /// </summary>
        private void DrawSimpleMenu()
        {
            float currentAlpha = menuAnimationSystem.GetCurrentAlpha();

            // 如果完全透明且不在动画中，不绘制
            if (currentAlpha <= 0f && !menuAnimationSystem.IsAnimating() && !showSimpleMenu)
            {
                return;
            }

            // 创建中等大小的标签样式
            GUIStyle mediumLabelStyle = new GUIStyle(GUI.skin.label);
            mediumLabelStyle.normal.textColor = Color.white;
            mediumLabelStyle.fontSize = 35;
            mediumLabelStyle.fontStyle = FontStyle.Bold;
            mediumLabelStyle.alignment = TextAnchor.MiddleCenter;

            // 创建小号按钮样式
            GUIStyle smallButtonStyle = new GUIStyle(largeButtonStyle);
            smallButtonStyle.fontSize = 40;
            smallButtonStyle.padding = new RectOffset(30, 30, 15, 15);

            // 创建小号标签样式
            GUIStyle smallLabelStyle = new GUIStyle(mediumLabelStyle);
            smallLabelStyle.fontSize = 28;

            // 增大窗口尺寸以适应新的布局
            float windowWidth = 1200f;
            float windowHeight = 1050f;
            float xPos = (Screen.width - windowWidth) / 2;
            float yPos = (Screen.height - windowHeight) / 2 - 50;

            // 保存原始颜色
            Color originalColor = GUI.color;

            // 应用透明度到整个菜单
            GUI.color = new Color(1f, 1f, 1f, currentAlpha);

            // 创建半透明背景样式
            GUIStyle transparentWindowStyle = new GUIStyle(greenWindowStyle);
            if (transparentWindowStyle.normal.background != null)
            {
                // 调整背景纹理的透明度
                Texture2D bgTexture = transparentWindowStyle.normal.background;
                Texture2D newBgTexture = CreateTranslucentTexture(bgTexture, currentAlpha * 0.8f);
                transparentWindowStyle.normal.background = newBgTexture;
            }

            GUILayout.BeginArea(new Rect(xPos, yPos, windowWidth, windowHeight), transparentWindowStyle);

            // 标题 - 添加轻微缩放效果
            float titleScale = 1f + (1f - currentAlpha) * 0.1f; // 淡入时稍微放大
            Vector2 originalTitleSize = largeLabelStyle.CalcSize(new GUIContent(T("选择地图难度", "Select Map Difficulty")));
            float scaledTitleWidth = originalTitleSize.x * titleScale;
            float scaledTitleHeight = originalTitleSize.y * titleScale;

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(T("选择地图难度", "Select Map Difficulty"), largeLabelStyle,
                          GUILayout.Width(scaledTitleWidth),
                          GUILayout.Height(scaledTitleHeight));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(40);

            // 获取当前战备等级
            var currentArmor = GetPlayerArmorLevel();

            // 检查每个难度是否允许
            var normalAllowed = IsDifficultyAllowed(MapDifficulty.Normal, currentArmor);
            var confidentialAllowed = IsDifficultyAllowed(MapDifficulty.Confidential, currentArmor);
            var topSecretAllowed = IsDifficultyAllowed(MapDifficulty.TopSecret, currentArmor);
            var finalNightAllowed = IsDifficultyAllowed(MapDifficulty.FinalNight, currentArmor);

            // 开始两列布局
            GUILayout.BeginHorizontal();

            // 左列：普通难度和终夜难度
            GUILayout.BeginVertical(GUILayout.Width(windowWidth * 0.5f));

            // 普通难度按钮 - 带动画效果
            DrawAnimatedButton(T("普通难度", "Normal Difficulty"),
                             MapDifficulty.Normal, normalAllowed,
                             currentArmor, 160, currentAlpha);

            GUILayout.Space(30);

            // 终夜难度按钮 - 带动画效果
            DrawAnimatedButton(T("终夜难度", "Final Night Difficulty"),
                             MapDifficulty.FinalNight, finalNightAllowed,
                             currentArmor, 160, currentAlpha);

            GUILayout.EndVertical();

            // 右列：机密难度和绝密难度
            GUILayout.BeginVertical(GUILayout.Width(windowWidth * 0.5f));

            // 机密难度按钮 - 带动画效果
            DrawAnimatedButton(T("机密难度", "Confidential Difficulty"),
                             MapDifficulty.Confidential, confidentialAllowed,
                             currentArmor, 160, currentAlpha);

            GUILayout.Space(30);

            // 绝密难度按钮 - 带动画效果
            DrawAnimatedButton(T("绝密难度", "Top Secret Difficulty"),
                             MapDifficulty.TopSecret, topSecretAllowed,
                             currentArmor, 160, currentAlpha);

            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            // 永夜模式按钮 - 带动画效果
            GUILayout.Space(20);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            var nightModeStyle = CreateNightModeButtonStyle();
            // 应用透明度到永夜模式按钮
            Color nightModeOriginalColor = GUI.color;
            GUI.color = new Color(GUI.color.r, GUI.color.g, GUI.color.b, currentAlpha);

            if (GUILayout.Button(T("启用永夜（额外0.3爆率）", "Night Mode +0.3 Loot/Quality"),
                               nightModeStyle, GUILayout.Height(120), GUILayout.Width(windowWidth * 0.6f)))
            {
                modConfig.enableNightMode = !modConfig.enableNightMode;
                nightModeSystem.SetNightModeEnabled(modConfig.enableNightMode);
                SaveAllConfigs();
                ShowNotification(modConfig.enableNightMode ?
                    T("永夜模式已启用 - 获得额外0.3物质爆率和质量", "Night mode enabled - +0.3 Loot/Quality bonus") :
                    T("永夜模式已禁用", "Night mode disabled"));
            }

            GUI.color = nightModeOriginalColor;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // 关闭菜单按钮 - 带动画效果
            GUILayout.Space(30);
            Color closeButtonOriginalColor = GUI.color;
            GUI.color = new Color(GUI.color.r, GUI.color.g, GUI.color.b, currentAlpha);

            if (GUILayout.Button(T("关闭菜单", "Close Menu"), largeButtonStyle, GUILayout.Height(110)))
            {
                // 使用动画关闭菜单
                StartMenuCloseAnimation();
            }

            GUI.color = closeButtonOriginalColor;

            // 显示当前战备信息和当前难度 - 带淡入效果
            GUILayout.Space(20);
            string chineseDifficulty = GetChineseDifficultyName(currentDifficulty);

            // 信息文本的透明度稍微延迟，创造分层动画效果
            float infoAlpha = Mathf.Clamp01((currentAlpha - 0.3f) / 0.7f);
            Color infoOriginalColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, infoAlpha);

            GUILayout.Label(T($"当前难度: {chineseDifficulty}", $"Current Difficulty: {currentDifficulty}"),
                          mediumLabelStyle, GUILayout.Height(45));
            GUILayout.Label(T($"当前战备: {(int)currentArmor}级", $"Current Total Armor: Level {(int)currentArmor}"),
                          mediumLabelStyle, GUILayout.Height(45));

            // 显示敌人属性信息
            var multipliers = GetCurrentDifficultyMultipliers();
            // 修复后：
            GUILayout.Label(T($"敌人属性: 血量{FormatMultiplier(multipliers.health)} 伤害{FormatMultiplier(multipliers.damage)} 速度{FormatMultiplier(multipliers.speed)}",
                             $"Enemy Stats: HP{FormatMultiplier(multipliers.health)} DMG{FormatMultiplier(multipliers.damage)} SPD{FormatMultiplier(multipliers.speed)}"),
                             mediumLabelStyle, GUILayout.Height(45));

            // 新增：显示Boss和敌人设置状态（仅在绝密或终夜难度下显示）
            if (currentDifficulty == MapDifficulty.TopSecret || currentDifficulty == MapDifficulty.FinalNight)
            {
                bool bossEnabled = currentDifficulty == MapDifficulty.TopSecret ?
                    modConfig.enableBossSpawnInTopSecret : modConfig.enableBossSpawnInFinalNight;
                float enemyMultiplier = currentDifficulty == MapDifficulty.TopSecret ?
                    modConfig.topSecretEnemySpawnMultiplier : modConfig.finalNightEnemySpawnMultiplier;

                GUILayout.Label(T($"Boss生成: {(bossEnabled ? "开启" : "关闭")} | 敌人: {enemyMultiplier:F1}倍",
                                 $"Boss spawn: {(bossEnabled ? "ON" : "OFF")} | Enemies: {enemyMultiplier:F1}x"),
                                 mediumLabelStyle, GUILayout.Height(45));
            }

            GUI.color = infoOriginalColor;

            GUILayout.EndArea();

            // 恢复原始颜色
            GUI.color = originalColor;
        }

        /// <summary>
        /// 绘制带动画效果的按钮
        /// </summary>
        private void DrawAnimatedButton(string buttonText, MapDifficulty difficulty, bool isAllowed,
                                      ArmorLevel currentArmor, int height, float alpha)
        {
            bool isCurrent = currentDifficulty == difficulty;

            // 创建按钮样式
            var buttonStyle = CreateButtonStyle(isCurrent, isAllowed, difficulty);

            // 保存原始颜色
            Color originalColor = GUI.color;

            // 应用透明度
            GUI.color = new Color(GUI.color.r, GUI.color.g, GUI.color.b, alpha);

            // 添加轻微的缩放动画效果
            float buttonScale = 1f + (1f - alpha) * 0.05f;
            Vector2 originalSize = buttonStyle.CalcSize(new GUIContent(buttonText));
            float scaledWidth = originalSize.x * buttonScale;
            float scaledHeight = height * buttonScale;

            GUI.enabled = isAllowed && alpha > 0.5f; // 半透明时禁用交互

            if (GUILayout.Button(buttonText, buttonStyle, GUILayout.Height(scaledHeight)))
            {
                if (SetDifficultyWithArmorCheck(difficulty))
                {
                    // 使用动画关闭菜单
                    StartMenuCloseAnimation();
                }
            }

            GUI.enabled = true;
            GUI.color = originalColor;
        }

        /// <summary>
        /// 创建半透明纹理
        /// </summary>
        private Texture2D CreateTranslucentTexture(Texture2D originalTexture, float alpha)
        {
            if (originalTexture == null) return null;

            try
            {
                Texture2D newTexture = new Texture2D(originalTexture.width, originalTexture.height);
                Color[] pixels = originalTexture.GetPixels();

                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i].a *= alpha;
                }

                newTexture.SetPixels(pixels);
                newTexture.Apply();
                return newTexture;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MenuAnimation] 创建半透明纹理失败: {e.Message}");
                return originalTexture;
            }
        }

        /// <summary>
        /// 创建按钮样式 - 根据难度类型设置颜色：普通白色、机密黄色、绝密红色、终夜深蓝色
        /// </summary>
        private GUIStyle CreateButtonStyle(bool isCurrentDifficulty, bool isAllowed, MapDifficulty difficulty)
        {
            var style = new GUIStyle(largeButtonStyle);

            if (isCurrentDifficulty)
            {
                // 当前难度：高亮白色
                style.normal.background = CreateTexture(2, 2, new Color(1f, 1f, 1f, 1f));
                style.normal.textColor = Color.black;
                style.hover.background = CreateTexture(2, 2, new Color(0.9f, 0.9f, 0.9f, 1f));
                style.hover.textColor = Color.black;
                style.active.background = CreateTexture(2, 2, new Color(0.8f, 0.8f, 0.8f, 1f));
                style.active.textColor = Color.black;
            }
            else if (isAllowed)
            {
                // 允许的难度：根据难度类型设置颜色
                switch (difficulty)
                {
                    case MapDifficulty.Normal:
                        // 普通难度：白色
                        style.normal.background = CreateTexture(2, 2, new Color(1f, 1f, 1f, 0.8f));
                        style.normal.textColor = Color.black;
                        style.hover.background = CreateTexture(2, 2, new Color(1f, 1f, 1f, 0.9f));
                        style.hover.textColor = Color.black;
                        style.active.background = CreateTexture(2, 2, new Color(0.9f, 0.9f, 0.9f, 1f));
                        style.active.textColor = Color.black;
                        break;
                    case MapDifficulty.Confidential:
                        // 机密难度：黄色
                        style.normal.background = CreateTexture(2, 2, new Color(1f, 1f, 0f, 0.8f));
                        style.normal.textColor = Color.black;
                        style.hover.background = CreateTexture(2, 2, new Color(1f, 1f, 0f, 0.9f));
                        style.hover.textColor = Color.black;
                        style.active.background = CreateTexture(2, 2, new Color(0.9f, 0.9f, 0f, 1f));
                        style.active.textColor = Color.black;
                        break;
                    case MapDifficulty.TopSecret:
                        // 绝密难度：红色
                        style.normal.background = CreateTexture(2, 2, new Color(1f, 0f, 0f, 0.8f));
                        style.normal.textColor = Color.white;
                        style.hover.background = CreateTexture(2, 2, new Color(1f, 0f, 0f, 0.9f));
                        style.hover.textColor = Color.white;
                        style.active.background = CreateTexture(2, 2, new Color(0.9f, 0f, 0f, 1f));
                        style.active.textColor = Color.white;
                        break;
                    case MapDifficulty.FinalNight:
                        // 终夜难度：深蓝色
                        style.normal.background = CreateTexture(2, 2, new Color(0f, 0f, 0.5f, 0.8f)); // 深蓝色
                        style.normal.textColor = Color.white;
                        style.hover.background = CreateTexture(2, 2, new Color(0f, 0f, 0.6f, 0.9f)); // 稍亮的深蓝色
                        style.hover.textColor = Color.white;
                        style.active.background = CreateTexture(2, 2, new Color(0f, 0f, 0.4f, 1f)); // 更深的蓝色
                        style.active.textColor = Color.white;
                        break;
                }
            }
            else
            {
                // 不允许的难度：灰色禁用
                style.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.3f, 0.7f));
                style.normal.textColor = new Color(0.7f, 0.7f, 0.7f, 0.7f);
                style.hover.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.3f, 0.7f));
                style.hover.textColor = new Color(0.7f, 0.7f, 0.7f, 0.7f);
                style.active.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.3f, 0.7f));
                style.active.textColor = new Color(0.7f, 0.7f, 0.7f, 0.7f);
            }

            return style;
        }

        /// <summary>
        /// 创建永夜模式按钮样式 - 使用较小的字号和不同的颜色
        /// </summary>
        private GUIStyle CreateNightModeButtonStyle()
        {
            var style = new GUIStyle(largeButtonStyle);
            style.fontSize = 40;  // 较小的字号
            style.padding = new RectOffset(30, 30, 15, 15); // 调整内边距

            if (modConfig.enableNightMode)
            {
                // 启用状态：深蓝色
                style.normal.background = CreateTexture(2, 2, new Color(0.1f, 0.3f, 0.6f, 1f));
                style.normal.textColor = Color.white;
                style.hover.background = CreateTexture(2, 2, new Color(0.2f, 0.4f, 0.7f, 1f));
                style.hover.textColor = Color.white;
                style.active.background = CreateTexture(2, 2, new Color(0.0f, 0.2f, 0.5f, 1f));
                style.active.textColor = Color.white;
            }
            else
            {
                // 禁用状态：灰色
                style.normal.background = CreateTexture(2, 2, new Color(0.4f, 0.4f, 0.4f, 0.8f));
                style.normal.textColor = new Color(0.8f, 0.8f, 0.8f, 0.8f);
                style.hover.background = CreateTexture(2, 2, new Color(0.5f, 0.5f, 0.5f, 0.9f));
                style.hover.textColor = new Color(0.9f, 0.9f, 0.9f, 0.9f);
                style.active.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.3f, 0.7f));
                style.active.textColor = new Color(0.7f, 0.7f, 0.7f, 0.7f);
            }

            return style;
        }
        #endregion

        void OnDestroy()
        {
            // 清理Harmony补丁
            CleanupHarmony();

            // 确保在销毁时保存配置
            SaveAllConfigs();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Debug.Log("[MapLevel] MOD已卸载，配置已保存");
        }
    }
}