using Duckov;
using Duckov.Economy;
using Duckov.Modding;
using Duckov.Scenes;
using Duckov.UI;
using Duckov.Utilities;
using FMOD;
using HarmonyLib;
using ItemStatsSystem;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
        TopSecret   // 绝密
    }

    /// <summary>
    /// 防弹衣等级枚举
    /// </summary>
    public enum ArmorLevel
    {
        None = 0,    // 无防弹衣
        Level1 = 1,  // 1级防弹衣
        Level2 = 2,  // 2级防弹衣  
        Level3 = 3,  // 3级防弹衣
        Level4 = 4,  // 4级防弹衣
        Level5 = 5,  // 5级防弹衣
        Level6 = 6   // 6级防弹衣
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
        public bool highScoreHigherLoot = false;      // 隐藏分越高爆率越高 (true)，还是越低爆率越高 (false)
        public bool highScoreHigherDifficulty = true; // 隐藏分越高难度越高 (true)，还是越低难度越高 (false)
        [Header("AI视野调整方向")]
        public bool visionIncreaseWithScore = true;   // 视野随分数增加 (true)，还是随分数减少 (false)

        [Header("爆率调整强度")]
        public float lootAdjustStrength = 0.5f;       // 爆率调整的强度系数 - 改为最大值
        public float minLootMultiplier = 0.1f;        // 最低爆率倍率
        public float maxLootMultiplier = 3.0f;        // 最高爆率倍率

        [Header("难度调整强度")]
        public float difficultyAdjustStrength = 1.0f; // 难度调整的强度系数 - 改为最大值
        public float minDifficultyMultiplier = 0.5f;  // 最低难度倍率
        public float maxDifficultyMultiplier = 2.0f;  // 最高难度倍率

        [Header("视野调整强度")]
        public float minVisionMultiplier = 0.5f;      // 最低视野倍率
        public float maxVisionMultiplier = 2.0f;      // 最高视野倍率
    }

    /// <summary>
    /// 防弹衣限制配置
    /// </summary>
    [System.Serializable]
    public class ArmorRestrictionConfig
    {
        public bool enableArmorRestrictions = true; // 启用防弹衣限制
        public bool showRestrictionNotifications = true; // 显示限制通知

        [Header("自定义防弹衣限制")]
        public int normalMinArmor = 0;  // 普通难度最低防弹衣等级 (0=无甲)
        public int normalMaxArmor = 3;  // 普通难度最高防弹衣等级

        public int confidentialMinArmor = 4;  // 机密难度最低防弹衣等级
        public int confidentialMaxArmor = 5;  // 机密难度最高防弹衣等级

        public int topSecretMinArmor = 5;  // 绝密难度最低防弹衣等级
        public int topSecretMaxArmor = 6;  // 绝密难度最高防弹衣等级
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

        // 新增：关闭难度选择窗口的选项
        public bool disableDifficultySelection = false;

        // 新增：自定义难度预设
        public List<CustomDifficultyPreset> customPresets = new List<CustomDifficultyPreset>();
        public int selectedCustomPresetIndex = 0;

        // 添加默认构造函数确保正确初始化
        public ModConfig()
        {
            lootConfig = new LootConfig();
            aiConfig = new AIConfig();
            hiddenScoreConfig = new HiddenScoreEffectConfig();
            armorConfig = new ArmorRestrictionConfig();
            glassCannonConfig = new GlassCannonConfig();
            topBulletConfig = new TopBulletConfig();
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
                lootMultiplier = 1.4f,
                qualityMultiplier = 1.7f,
                detectionRange = 25f,
                combatRange = 30f,
                detectionAngle = 90f
            });
            customPresets.Add(new CustomDifficultyPreset
            {
                presetName = "绝密难度预设",
                lootMultiplier = 1.8f,
                qualityMultiplier = 1.8f,
                detectionRange = 30f,
                combatRange = 40f,
                detectionAngle = 120f
            });
        }
    }

    /// <summary>
    /// 隐藏分系统 - 修改版本，支持自定义三个难度规则
    /// </summary>
    [System.Serializable]
    public class HiddenScoreSystem
    {
        public float playerScore = 2000f;  // 修改：默认分数改为2000
        public float minScore = 1000f;     // 修改：最低分数改为1000
        public float maxScore = 4000f;     // 修改：最高分数改为4000

        // 修改：支持自定义三个难度的分数变化规则
        public Dictionary<MapDifficulty, DifficultyScoreRule> difficultyScoreRules = new Dictionary<MapDifficulty, DifficultyScoreRule>
        {
            {
                MapDifficulty.Normal,
                new DifficultyScoreRule { killScore = 1f, extractSuccessScore = 50f, extractFailScore = -100f }
            },
            {
                MapDifficulty.Confidential,
                new DifficultyScoreRule { killScore = 2f, extractSuccessScore = 100f, extractFailScore = -200f }
            },
            {
                MapDifficulty.TopSecret,
                new DifficultyScoreRule { killScore = 4f, extractSuccessScore = 200f, extractFailScore = -400f }
            }
        };

        [System.NonSerialized]
        public int currentKills = 0;
        [System.NonSerialized]
        public bool hasExtracted = false;
        [System.NonSerialized]
        public float scoreAtRoundStart = 2000f;  // 修改：默认分数改为2000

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
        /// 检查MOD是否启用（公共访问方法）
        /// </summary>
        public bool IsModEnabled()
        {
            return isModEnabled;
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
            if (currentDifficulty == MapDifficulty.TopSecret && modConfig.topBulletConfig.enabled)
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
                    AdjustForTopSecretDifficulty(entries, lowestQuality, highestQuality, enemyName, enemyType);
                    Debug.Log($"[MapLevel] 绝密难度子弹调整生效 - 敌人: {enemyName} 类型: {enemyType}");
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

        // 场景名称映射表
        private Dictionary<string, string> sceneNameMap = new Dictionary<string, string>
        {
            {"Base_SceneV2", "基地"},
            {"Level_Farm_01", "农场镇"},
            {"Level_HiddenWarehouse", "仓库区"},
            {"Level_GroundZero_1", "零号区"},
            {"Level_JLab_1", "J-lab实验室"},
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

        #region 防弹衣物品ID映射
        /// <summary>
        /// 防弹衣物品ID映射
        /// </summary>
        private Dictionary<int, ArmorLevel> armorIDMapping = new Dictionary<int, ArmorLevel>
        {
            // 1级防弹衣
            {32, ArmorLevel.Level1},
            {307, ArmorLevel.Level1},
            // 2级防弹衣
            {33, ArmorLevel.Level2},
            // 3级防弹衣
            {3, ArmorLevel.Level3},
            {1139, ArmorLevel.Level3}, // 重型
            {1142, ArmorLevel.Level3}, // 作战
            // 4级防弹衣
            {34, ArmorLevel.Level4},
            {1138, ArmorLevel.Level4}, // 重型
            {1140, ArmorLevel.Level4}, // 作战
            // 5级防弹衣
            {35, ArmorLevel.Level5},
            {1137, ArmorLevel.Level5}, // 重型
            {1141, ArmorLevel.Level5}, // 作战
            // 6级防弹衣
            {885, ArmorLevel.Level6}
        };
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

            // 修复：确保玻璃大炮默认关闭
            if (!configLoaded)
            {
                modConfig.glassCannonConfig.enabled = false;
                modConfig.topBulletConfig.enabled = false; // 默认关闭顶级子弹
            }

            hiddenScore.config = modConfig.hiddenScoreConfig;
            SceneManager.sceneLoaded += OnSceneLoaded;

            // 优化：降低协程执行频率
            StartCoroutine(AIConfigMonitorRoutine());
            StartCoroutine(HiddenScoreMonitorRoutine());
            StartCoroutine(PlayerStatusMonitorRoutine());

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
                    bool inCustomPresetsSection = false;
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
                                        // 修改：移除子弹质量相关字段的加载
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
                                    // 新增：隐藏分范围设置
                                    case "HiddenScoreMin":
                                        if (float.TryParse(value, out float minScore)) hiddenScore.minScore = minScore;
                                        break;
                                    case "HiddenScoreMax":
                                        if (float.TryParse(value, out float maxScore)) hiddenScore.maxScore = maxScore;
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
                                    case "NormalMinArmor":
                                        if (int.TryParse(value, out int normalMin)) config.normalMinArmor = normalMin;
                                        break;
                                    case "NormalMaxArmor":
                                        if (int.TryParse(value, out int normalMax)) config.normalMaxArmor = normalMax;
                                        break;
                                    case "ConfidentialMinArmor":
                                        if (int.TryParse(value, out int confMin)) config.confidentialMinArmor = confMin;
                                        break;
                                    case "ConfidentialMaxArmor":
                                        if (int.TryParse(value, out int confMax)) config.confidentialMaxArmor = confMax;
                                        break;
                                    case "TopSecretMinArmor":
                                        if (int.TryParse(value, out int topMin)) config.topSecretMinArmor = topMin;
                                        break;
                                    case "TopSecretMaxArmor":
                                        if (int.TryParse(value, out int topMax)) config.topSecretMaxArmor = topMax;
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
                                }
                            }
                        }
                    }

                    lastConfigModTime = File.GetLastWriteTime(configFilePath);
                    Debug.Log($"[MapLevel] 主配置文件加载完成");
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

                // 全局设置
                configLines.Add("# 全局设置");
                configLines.Add($"CurrentDifficulty={currentDifficulty}");
                configLines.Add($"IsDifficultyLocked={isDifficultyLocked}");
                configLines.Add($"LockedDifficulty={lockedDifficulty}");
                configLines.Add($"UseEnglish={useEnglish}");
                configLines.Add($"EnableHiddenScore={enableHiddenScore}");
                configLines.Add($"DisableDifficultySelection={modConfig.disableDifficultySelection}");
                configLines.Add($"SelectedCustomPresetIndex={modConfig.selectedCustomPresetIndex}");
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

                // 隐藏分配置 - 新增隐藏分范围设置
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

                // 新增：隐藏分范围设置
                configLines.Add($"HiddenScoreMin={hiddenScore.minScore:F0}");
                configLines.Add($"HiddenScoreMax={hiddenScore.maxScore:F0}");
                configLines.Add("");

                // 防弹衣限制配置
                configLines.Add("[ArmorConfig]");
                configLines.Add("# 防弹衣限制配置");
                var arc = modConfig.armorConfig;
                configLines.Add($"EnableArmorRestrictions={arc.enableArmorRestrictions}");
                configLines.Add($"ShowRestrictionNotifications={arc.showRestrictionNotifications}");
                configLines.Add($"NormalMinArmor={arc.normalMinArmor}");
                configLines.Add($"NormalMaxArmor={arc.normalMaxArmor}");
                configLines.Add($"ConfidentialMinArmor={arc.confidentialMinArmor}");
                configLines.Add($"ConfidentialMaxArmor={arc.confidentialMaxArmor}");
                configLines.Add($"TopSecretMinArmor={arc.topSecretMinArmor}");
                configLines.Add($"TopSecretMaxArmor={arc.topSecretMaxArmor}");
                configLines.Add("");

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

        #region 传送台检测系统实现
        private void CheckTeleportUI()
        {
            if (!isInBaseScene || !teleportDetectionEnabled) return;

            GameObject teleportUI = FindTeleportUI();

            if (teleportUI != null && teleportUI != lastTeleportUI)
            {
                isTeleportUIOpen = true;
                lastTeleportUI = teleportUI;

                // 新增：检查是否禁用难度选择
                if (!modConfig.disableDifficultySelection && !showSimpleMenu)
                {
                    showSimpleMenu = true;
                }
                else if (modConfig.disableDifficultySelection)
                {
                    // 可以选择在这里显示一个通知，告诉玩家直接使用当前难度
                    ShowNotification($"难度选择已禁用，使用当前难度");
                }
            }
            else if (teleportUI == null && isTeleportUIOpen)
            {
                {
                    isTeleportUIOpen = false;
                    lastTeleportUI = null;
                }
            }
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

        #region 简化的防弹衣检测系统
        /// <summary>
        /// 获取玩家当前防弹衣等级
        /// </summary>
        private ArmorLevel GetPlayerArmorLevel()
        {
            try
            {
                var player = GetPlayerCharacter();
                if (player == null)
                {
                    return ArmorLevel.None;
                }

                // 通过玩家组件检测
                return CheckPlayerComponents(player);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检测防弹衣等级失败: {e.Message}");
                return ArmorLevel.None;
            }
        }

        /// <summary>
        /// 检查玩家组件中的防弹衣信息
        /// </summary>
        private ArmorLevel CheckPlayerComponents(CharacterMainControl player)
        {
            try
            {
                // 检查玩家身上的所有组件
                var components = player.GetComponents<Component>();
                foreach (var component in components)
                {
                    if (component == null) continue;

                    var componentType = component.GetType();
                    string typeName = componentType.Name.ToLower();

                    // 检查是否是与装备相关的组件
                    if (typeName.Contains("equipment") || typeName.Contains("inventory") ||
                        typeName.Contains("armor") || typeName.Contains("gear"))
                    {
                        // 检查组件字段
                        var fields = componentType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        foreach (var field in fields)
                        {
                            try
                            {
                                var value = field.GetValue(component);
                                if (value != null)
                                {
                                    // 检查字段值是否为防弹衣
                                    var armorLevel = CheckValueForArmor(value, $"{componentType.Name}.{field.Name}");
                                    if (armorLevel != ArmorLevel.None)
                                    {
                                        return armorLevel;
                                    }
                                }
                            }
                            catch { }
                        }

                        // 检查组件属性
                        var properties = componentType.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        foreach (var property in properties)
                        {
                            try
                            {
                                var value = property.GetValue(component);
                                if (value != null)
                                {
                                    // 检查属性值是否为防弹衣
                                    var armorLevel = CheckValueForArmor(value, $"{componentType.Name}.{property.Name}");
                                    if (armorLevel != ArmorLevel.None)
                                    {
                                        return armorLevel;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查玩家组件失败: {e.Message}");
            }

            return ArmorLevel.None;
        }

        /// <summary>
        /// 检查值是否为防弹衣
        /// </summary>
        private ArmorLevel CheckValueForArmor(object value, string context)
        {
            try
            {
                // 如果值本身就是防弹衣物品
                var armorLevel = IdentifyArmorLevel(value);
                if (armorLevel != ArmorLevel.None)
                {
                    return armorLevel;
                }

                // 如果值是列表或数组，检查每个元素
                if (value is IEnumerable enumerable && !(value is string))
                {
                    foreach (var item in enumerable)
                    {
                        if (item != null)
                        {
                            armorLevel = IdentifyArmorLevel(item);
                            if (armorLevel != ArmorLevel.None)
                            {
                                return armorLevel;
                            }
                        }
                    }
                }

                // 检查值的字段
                var valueType = value.GetType();
                var fields = valueType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var field in fields)
                {
                    try
                    {
                        var fieldValue = field.GetValue(value);
                        if (fieldValue != null)
                        {
                            armorLevel = IdentifyArmorLevel(fieldValue);
                            if (armorLevel != ArmorLevel.None)
                            {
                                return armorLevel;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 检查值失败 {context}: {e.Message}");
            }

            return ArmorLevel.None;
        }

        /// <summary>
        /// 识别防弹衣等级
        /// </summary>
        private ArmorLevel IdentifyArmorLevel(object item)
        {
            if (item == null) return ArmorLevel.None;

            try
            {
                // 通过名称识别
                string itemName = GetItemName(item);
                if (!string.IsNullOrEmpty(itemName))
                {
                    var levelFromName = ParseArmorLevelFromName(itemName);
                    if (levelFromName != ArmorLevel.None)
                    {
                        return levelFromName;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapLevel] 识别防弹衣等级失败: {e.Message}");
            }

            return ArmorLevel.None;
        }

        /// <summary>
        /// 获取物品名称
        /// </summary>
        private string GetItemName(object item)
        {
            string[] possibleNameFields = {
                "itemName", "ItemName", "name", "Name", "displayName", "DisplayName",
                "itemNameStr", "ItemNameStr", "nameStr", "NameStr"
            };

            foreach (string fieldName in possibleNameFields)
            {
                try
                {
                    var field = item.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (field != null)
                    {
                        var value = field.GetValue(item);
                        if (value is string name && !string.IsNullOrEmpty(name))
                        {
                            return name;
                        }
                    }

                    var property = item.GetType().GetProperty(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (property != null)
                    {
                        var value = property.GetValue(item);
                        if (value is string name && !string.IsNullOrEmpty(name))
                        {
                            return name;
                        }
                    }
                }
                catch { }
            }

            return null;
        }

        /// <summary>
        /// 从名称解析防弹衣等级
        /// </summary>
        private ArmorLevel ParseArmorLevelFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return ArmorLevel.None;

            string lowerName = name.ToLower();

            // 六级甲检测
            if (lowerName.Contains("armorlv6") || lowerName.Contains("lv6") || lowerName.Contains("6级") ||
                lowerName.Contains("armor6") || lowerName.Contains("level6") || lowerName.Contains("class6") ||
                lowerName.Contains("tier6") || lowerName.Contains("六级") || lowerName.Contains("lv.6") ||
                lowerName.Contains("body armor lv.6") || lowerName.Contains("lv.6 body armor"))
                return ArmorLevel.Level6;

            // 五级甲检测
            if (lowerName.Contains("armorlv5") || lowerName.Contains("lv5") || lowerName.Contains("5级") ||
                lowerName.Contains("armor5") || lowerName.Contains("level5") || lowerName.Contains("class5") ||
                lowerName.Contains("tier5") || lowerName.Contains("五级") || lowerName.Contains("lv.5") ||
                lowerName.Contains("body armor lv.5") || lowerName.Contains("lv.5 body armor"))
                return ArmorLevel.Level5;

            // 四级甲检测
            if (lowerName.Contains("armorlv4") || lowerName.Contains("lv4") || lowerName.Contains("4级") ||
                lowerName.Contains("armor4") || lowerName.Contains("level4") || lowerName.Contains("class4") ||
                lowerName.Contains("tier4") || lowerName.Contains("四级") || lowerName.Contains("lv.4") ||
                lowerName.Contains("body armor lv.4") || lowerName.Contains("lv.4 body armor"))
                return ArmorLevel.Level4;

            // 三级甲检测
            if (lowerName.Contains("armorlv3") || lowerName.Contains("lv3") || lowerName.Contains("3级") ||
                lowerName.Contains("armor3") || lowerName.Contains("level3") || lowerName.Contains("class3") ||
                lowerName.Contains("tier3") || lowerName.Contains("三级") || lowerName.Contains("lv.3") ||
                lowerName.Contains("body armor lv.3") || lowerName.Contains("lv.3 body armor"))
                return ArmorLevel.Level3;

            // 二级甲检测
            if (lowerName.Contains("armorlv2") || lowerName.Contains("lv2") || lowerName.Contains("2级") ||
                lowerName.Contains("armor2") || lowerName.Contains("level2") || lowerName.Contains("class2") ||
                lowerName.Contains("tier2") || lowerName.Contains("二级") || lowerName.Contains("lv.2") ||
                lowerName.Contains("body armor lv.2") || lowerName.Contains("lv.2 body armor"))
                return ArmorLevel.Level2;

            // 一级甲检测
            if (lowerName.Contains("armorlv1") || lowerName.Contains("lv1") || lowerName.Contains("1级") ||
                lowerName.Contains("armor1") || lowerName.Contains("level1") || lowerName.Contains("class1") ||
                lowerName.Contains("tier1") || lowerName.Contains("一级") || lowerName.Contains("lv.1") ||
                lowerName.Contains("body armor lv.1") || lowerName.Contains("lv.1 body armor"))
                return ArmorLevel.Level1;

            return ArmorLevel.None;
        }

        /// <summary>
        /// 检查是否允许选择某个难度
        /// </summary>
        private bool IsDifficultyAllowed(MapDifficulty difficulty, ArmorLevel armorLevel)
        {
            if (!modConfig.armorConfig.enableArmorRestrictions)
                return true;

            int armorLevelInt = (int)armorLevel;

            // 玻璃大炮模式：绝密难度只允许0-3级甲
            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return armorLevelInt >= 0 && armorLevelInt <= 3;
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal:
                    return armorLevelInt >= modConfig.armorConfig.normalMinArmor &&
                           armorLevelInt <= modConfig.armorConfig.normalMaxArmor;

                case MapDifficulty.Confidential:
                    return armorLevelInt >= modConfig.armorConfig.confidentialMinArmor &&
                           armorLevelInt <= modConfig.armorConfig.confidentialMaxArmor;

                case MapDifficulty.TopSecret:
                    return armorLevelInt >= modConfig.armorConfig.topSecretMinArmor &&
                           armorLevelInt <= modConfig.armorConfig.topSecretMaxArmor;

                default:
                    return true;
            }
        }

        /// <summary>
        /// 获取难度对应的最低防弹衣要求
        /// </summary>
        private int GetMinimumArmorRequirement(MapDifficulty difficulty)
        {
            // 玻璃大炮模式：绝密难度最低0级甲
            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return 0;
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal: return modConfig.armorConfig.normalMinArmor;
                case MapDifficulty.Confidential: return modConfig.armorConfig.confidentialMinArmor;
                case MapDifficulty.TopSecret: return modConfig.armorConfig.topSecretMinArmor;
                default: return 0;
            }
        }

        /// <summary>
        /// 获取难度对应的最高防弹衣限制
        /// </summary>
        private int GetMaximumArmorRequirement(MapDifficulty difficulty)
        {
            // 玻璃大炮模式：绝密难度最高3级甲
            if (difficulty == MapDifficulty.TopSecret && modConfig.glassCannonConfig.enabled)
            {
                return 3;
            }

            switch (difficulty)
            {
                case MapDifficulty.Normal: return modConfig.armorConfig.normalMaxArmor;
                case MapDifficulty.Confidential: return modConfig.armorConfig.confidentialMaxArmor;
                case MapDifficulty.TopSecret: return modConfig.armorConfig.topSecretMaxArmor;
                default: return 6;
            }
        }

        /// <summary>
        /// 获取防弹衣限制提示信息 - 修复英文版本
        /// </summary>
        private string GetArmorRestrictionMessage(MapDifficulty difficulty, ArmorLevel currentArmor)
        {
            int minArmor = GetMinimumArmorRequirement(difficulty);
            int maxArmor = GetMaximumArmorRequirement(difficulty);
            int currentArmorInt = (int)currentArmor;

            if (currentArmorInt < minArmor)
            {
                return useEnglish ?
                    $"Requires at least Level {minArmor} armor for {difficulty} difficulty (Current: Level {currentArmorInt})" :
                    $"需要至少{minArmor}级防弹衣才能选择{GetChineseDifficultyName(difficulty)}难度 (当前:{currentArmorInt}级)";
            }
            else if (currentArmorInt > maxArmor)
            {
                return useEnglish ?
                    $"{difficulty} difficulty allows up to Level {maxArmor} armor (Current: Level {currentArmorInt})" :
                    $"{GetChineseDifficultyName(difficulty)}难度最高允许{maxArmor}级防弹衣 (当前:{currentArmorInt}级)";
            }

            return string.Empty;
        }

        /// <summary>
        /// 显示防弹衣限制通知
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
        /// 设置难度（带防弹衣检查和自动保存）- 修复通知消息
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
            SaveAllConfigs(); // 添加自动保存

            string message = useEnglish ?
                $"Difficulty set to: {newDifficulty} (Armor: Level {(int)currentArmor})" :
                $"难度已设置为: {GetChineseDifficultyName(newDifficulty)} (防弹衣:{(int)currentArmor}级)";

            ShowNotification(message);
            return true;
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
        #endregion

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
                lootMultiplier = 1.4f,  // 修改：爆率改为1.4
                qualityMultiplier = 1.7f, // 修改：质量改为1.7
                actualLootMultiplier = 1.4f,  // 修改：实际爆率改为1.4
                actualQualityMultiplier = 1.7f, // 修改：实际质量改为1.7
                detectionRange = 25f,
                combatRange = 30f,
                detectionAngle = 90f
            };

            difficultyPresets[MapDifficulty.TopSecret] = new DifficultyPreset
            {
                lootMultiplier = 1.8f,  // 修改：爆率改为1.8
                qualityMultiplier = 1.8f, // 修改：质量改为2.1
                actualLootMultiplier = 1.8f,  // 修改：实际爆率改为1.8
                actualQualityMultiplier = 1.8f, // 修改：实际质量改为1.8
                detectionRange = 30f,
                combatRange = 40f,
                detectionAngle = 120f
            };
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
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string previousScene = currentSceneName;
            currentSceneName = scene.name;
            isInBaseScene = IsBaseScene(currentSceneName);

            // 修复：重置撤离成功处理状态
            hasProcessedExtractSuccess = false;

            // 修复：使用延迟检查撤离成功
            if (isInBaseScene && !string.IsNullOrEmpty(previousScene) && !IsBaseScene(previousScene))
            {
                CheckExtractSuccessWithDelay(); // 使用延迟检查
            }

            if (isInBaseScene)
            {
                UnlockAllSettings();
                teleportDetectionEnabled = true;

                // 注意：这里不再立即调用 hiddenScore.StartNewRound()
                // 我们会在延迟检查撤离成功后自动开始新回合

                // 在基地中检查当前难度是否与防弹衣匹配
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
                        ShowNotification($"防弹衣等级不符合要求，难度已自动调整为: {GetChineseDifficultyName(suitableDifficulty)}");
                    }
                }

                ShowNotification("鸭角洲行动: 在基地中，可以调节所有设置");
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
            }
        }

        private bool IsBaseScene(string sceneName)
        {
            return sceneName == "Base_SceneV2" ||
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

        private bool IsHostileEnemy(CharacterMainControl character)
        {
            if (character == null) return false;
            if (character.Team == Teams.player) return false;

            string charName = character.name.ToLower();
            string[] friendlyKeywords = { "merchant", "trader", "shop", "friendly", "civilian", "npc", "vendor" };
            return !friendlyKeywords.Any(keyword => charName.Contains(keyword));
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
                greenWindowStyle.normal.background = CreateTexture(2, 2, new Color(0.1f, 0.4f, 0.1f, 0.95f));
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
        /// 初始化现代化UI样式
        /// </summary>
        private void InitializeModernGUIStyles()
        {
            try
            {
                // 主窗口样式 - 深色半透明主题
                modernWindowStyle = new GUIStyle(GUI.skin.window);
                modernWindowStyle.normal.background = CreateTexture(2, 2, new Color(0.1f, 0.1f, 0.15f, 0.95f));
                modernWindowStyle.border = new RectOffset(12, 12, 12, 12);
                modernWindowStyle.padding = new RectOffset(15, 15, 15, 15);

                // 标题样式
                titleStyle = new GUIStyle(GUI.skin.label);
                titleStyle.normal.textColor = new Color(0.2f, 0.8f, 1f, 1f); // 科技蓝
                titleStyle.fontSize = 20; // 增大字体
                titleStyle.fontStyle = FontStyle.Bold;
                titleStyle.alignment = TextAnchor.MiddleCenter;

                // 选项卡按钮样式
                tabButtonStyle = new GUIStyle(GUI.skin.button);
                tabButtonStyle.normal.background = CreateTexture(2, 2, new Color(0.2f, 0.3f, 0.4f, 0.8f));
                tabButtonStyle.hover.background = CreateTexture(2, 2, new Color(0.3f, 0.5f, 0.7f, 0.9f));
                tabButtonStyle.active.background = CreateTexture(2, 2, new Color(0.1f, 0.4f, 0.6f, 1f));
                tabButtonStyle.normal.textColor = Color.white;
                tabButtonStyle.fontSize = 14; // 增大字体
                tabButtonStyle.padding = new RectOffset(12, 12, 10, 10); // 增大内边距

                // 选中的选项卡样式
                tabButtonSelectedStyle = new GUIStyle(tabButtonStyle);
                tabButtonSelectedStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.6f, 0.9f, 1f));

                // 内容区域样式
                contentStyle = new GUIStyle(GUI.skin.box);
                contentStyle.normal.background = CreateTexture(2, 2, new Color(0.15f, 0.15f, 0.2f, 0.8f));
                contentStyle.border = new RectOffset(8, 8, 8, 8);
                contentStyle.padding = new RectOffset(12, 12, 12, 12); // 增大内边距

                // 卡片样式
                cardStyle = new GUIStyle(GUI.skin.box);
                cardStyle.normal.background = CreateTexture(2, 2, new Color(0.2f, 0.25f, 0.3f, 0.9f));
                cardStyle.border = new RectOffset(6, 6, 6, 6);
                cardStyle.padding = new RectOffset(10, 10, 10, 10); // 增大内边距
                cardStyle.margin = new RectOffset(5, 5, 5, 5);

                // 滑块样式
                sliderStyle = new GUIStyle(GUI.skin.horizontalSlider);
                sliderStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.3f, 0.4f, 1f));

                // 开关样式
                toggleStyle = new GUIStyle(GUI.skin.toggle);
                toggleStyle.normal.textColor = Color.white;
                toggleStyle.fontSize = 14; // 增大字体

                // 状态指示器样式
                statusEnabledStyle = new GUIStyle(GUI.skin.label);
                statusEnabledStyle.normal.textColor = new Color(0.2f, 0.8f, 0.2f, 1f); // 绿色
                statusEnabledStyle.fontStyle = FontStyle.Bold;
                statusEnabledStyle.fontSize = 14; // 增大字体

                statusDisabledStyle = new GUIStyle(GUI.skin.label);
                statusDisabledStyle.normal.textColor = new Color(0.8f, 0.2f, 0.2f, 1f); // 红色
                statusDisabledStyle.fontStyle = FontStyle.Bold;
                statusDisabledStyle.fontSize = 14; // 增大字体

                // 小按钮样式
                smallButtonStyle = new GUIStyle(GUI.skin.button);
                smallButtonStyle.normal.background = CreateTexture(2, 2, new Color(0.3f, 0.5f, 0.7f, 0.8f));
                smallButtonStyle.hover.background = CreateTexture(2, 2, new Color(0.4f, 0.6f, 0.8f, 0.9f));
                smallButtonStyle.active.background = CreateTexture(2, 2, new Color(0.2f, 0.4f, 0.6f, 1f));
                smallButtonStyle.normal.textColor = Color.white;
                smallButtonStyle.fontSize = 13; // 增大字体
                smallButtonStyle.padding = new RectOffset(10, 10, 8, 8); // 增大内边距

                // 大状态文字样式
                largeStatusStyle = new GUIStyle(GUI.skin.label);
                largeStatusStyle.normal.textColor = Color.white;
                largeStatusStyle.fontSize = 16; // 增大字体
                largeStatusStyle.fontStyle = FontStyle.Bold;

                // 标题标签样式
                headerLabelStyle = new GUIStyle(GUI.skin.label);
                headerLabelStyle.normal.textColor = Color.white;
                headerLabelStyle.fontSize = 18; // 增大字体
                headerLabelStyle.fontStyle = FontStyle.Bold;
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
                }
            }

            if (isInBaseScene && teleportDetectionEnabled)
            {
                CheckTeleportUI();
            }
        }

        void OnGUI()
        {
            if (!guiStylesInitialized)
            {
                InitializeGUIStyles();
            }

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
        /// 现代化完整菜单 - 修复英文切换版本
        /// </summary>
        private void DrawFullMenu()
        {
            // 增大窗口尺寸
            float windowWidth = 1100f; // 增大宽度
            float windowHeight = 780f; // 增大高度
            float xPos = (Screen.width - windowWidth) / 2;
            float yPos = (Screen.height - windowHeight) / 2;

            // 主窗口
            GUILayout.BeginArea(new Rect(xPos, yPos, windowWidth, windowHeight), modernWindowStyle);

            // 标题栏
            DrawTitleBar();

            // 选项卡导航 - 调整选项卡数量，添加自定义预设选项卡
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

            // 语言切换按钮
            if (GUILayout.Button(useEnglish ? "中/EN" : "EN/中", smallButtonStyle, GUILayout.Width(60), GUILayout.Height(30)))
            {
                useEnglish = !useEnglish;
                SaveAllConfigs();
                ShowNotification(useEnglish ? "Interface switched to English" : "界面已切换为中文");
            }

            // MOD开关按钮 - 使用T函数
            string modStatusText = isModEnabled ? T("禁用MOD", "Disable MOD") : T("启用MOD", "Enable MOD");
            if (GUILayout.Button(modStatusText, smallButtonStyle, GUILayout.Width(90), GUILayout.Height(30)))
            {
                isModEnabled = !isModEnabled;
                SaveAllConfigs();
                ShowNotification(isModEnabled ? T("Mod 已启用", "Mod Enabled") : T("Mod 已禁用", "Mod Disabled"));
            }

            // 关闭按钮 - 使用T函数
            if (GUILayout.Button(T("关闭", "Close"), smallButtonStyle, GUILayout.Width(60), GUILayout.Height(30)))
            {
                showMenu = false;
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(10);
        }

        /// <summary>
        /// 绘制选项卡导航 - 修复版本（添加自定义预设选项卡）
        /// </summary>
        private void DrawTabNavigation()
        {
            string[] tabs = useEnglish ?
                new string[] { "🔧 Difficulty", "📦 Loot", "🤖 AI", "⭐ Score", "🎯 Config", "🛡️ Armor", "📊 Rules", "🎮 Custom" } : // 新增 Custom 选项卡
                new string[] { "🔧 难度", "📦 物资", "🤖 AI", "⭐ 隐藏分", "🎯 配置", "🛡️ 防弹衣", "📊 规则", "🎮 自定义" }; // 新增 自定义 选项卡

            GUILayout.BeginHorizontal();
            for (int i = 0; i < tabs.Length; i++)
            {
                var style = selectedTab == i ? tabButtonSelectedStyle : tabButtonStyle;
                if (GUILayout.Button(tabs[i], style, GUILayout.Height(40), GUILayout.MinWidth(90))) // 增大高度和最小宽度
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
                case 4: DrawHiddenScoreConfigSettings(); break;
                case 5: DrawArmorRestrictionSettings(); break;
                case 6: DrawHiddenScoreRuleSettings(); break; // 规则设置选项卡
                case 7: DrawCustomPresetSettings(); break; // 新增自定义预设选项卡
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

            // 只保留应用设置按钮，移除重置按钮
            if (GUILayout.Button(T("应用设置", "Apply"), smallButtonStyle, GUILayout.Width(80), GUILayout.Height(30)))
            {
                ApplyAllSettings();
                SaveAllConfigs();
                ShowNotification(T("设置已应用", "Settings Applied"));
            }

            GUILayout.EndHorizontal();

            // 额外状态信息 - 使用T函数
            GUILayout.Space(5);
            GUILayout.BeginHorizontal();

            // 显示当前防弹衣信息 - 使用T函数
            var currentArmor = GetPlayerArmorLevel();
            GUILayout.Label(T($"🛡️ 防弹衣: {(int)currentArmor}级", $"🛡️ Armor: Level {(int)currentArmor}"), largeStatusStyle);

            GUILayout.FlexibleSpace();

            if (enableHiddenScore)
            {
                GUILayout.Label(T($"⭐ 隐藏分: {hiddenScore.playerScore:F0}", $"⭐ Score: {hiddenScore.playerScore:F0}"), largeStatusStyle);
                GUILayout.FlexibleSpace();
            }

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

        /// <summary>
        /// 绘制难度卡片 - 修复版本，为绝密难度添加顶级子弹选项
        /// </summary>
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

            GUILayout.Label(T($"📦 物资: {preset.lootMultiplier:F1}x | 质量: {preset.qualityMultiplier:F1}x",
                             $"📦 Loot: {preset.lootMultiplier:F1}x | Quality: {preset.qualityMultiplier:F1}x"));

            GUILayout.Label(T($"🤖 AI: 实战{preset.detectionRange:F0}m | 索敌{preset.combatRange:F0}m | 视野{preset.detectionAngle:F0}°{bulletInfo}",
                             $"🤖 AI: Combat{preset.detectionRange:F0}m | Search{preset.combatRange:F0}m | Vision{preset.detectionAngle:F0}°{bulletInfo}"));

            // 防弹衣要求 - 使用T函数
            if (modConfig.armorConfig.enableArmorRestrictions)
            {
                int minArmor = GetMinimumArmorRequirement(difficulty);
                int maxArmor = GetMaximumArmorRequirement(difficulty);

                string armorText = T($"🛡️ 要求: {minArmor}-{maxArmor}级防弹衣",
                                    $"🛡️ Requires: Level {minArmor}-{maxArmor} Armor");

                if (!isAllowed)
                {
                    GUILayout.Label($"❌ {armorText}", statusDisabledStyle);
                }
                else
                {
                    GUILayout.Label($"✅ {armorText}", GUI.skin.label);
                }
            }

            // 对于绝密难度，添加玻璃大炮选项和顶级子弹选项
            if (difficulty == MapDifficulty.TopSecret)
            {
                GUILayout.Space(5);

                // 玻璃大炮模式
                bool oldGlassCannon = modConfig.glassCannonConfig.enabled;
                modConfig.glassCannonConfig.enabled = GUILayout.Toggle(modConfig.glassCannonConfig.enabled,
                    T("💥 玻璃大炮模式 (防弹衣限制: 0-3级)", "💥 Glass Cannon Mode (Armor: 0-3 only)"), toggleStyle);

                if (oldGlassCannon != modConfig.glassCannonConfig.enabled)
                {
                    SaveAllConfigs();
                    ShowNotification(modConfig.glassCannonConfig.enabled ?
                        T("玻璃大炮模式已启用 - 绝密难度只允许0-3级甲", "Glass Cannon mode enabled - Top Secret allows only 0-3 armor") :
                        T("玻璃大炮模式已禁用", "Glass Cannon mode disabled"));
                }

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
            GUILayout.Label(T($"当前防弹衣: {(int)currentArmor}级", $"Current Armor: Level {(int)currentArmor}"), GUILayout.Height(25));
            GUILayout.Label(T($"当前场景: {chineseSceneName}", $"Current Scene: {currentSceneName}"), GUILayout.Height(25));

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
            lootConfig.dropRate = GUILayout.HorizontalSlider(lootConfig.dropRate, 0.1f, 5f, GUILayout.Height(25));
            GUILayout.Label($"{lootConfig.dropRate:F2}x", GUILayout.Height(25));

            GUILayout.Space(10);

            GUILayout.Label(T("物资质量倍率:", "Loot Quality Multiplier:"), GUILayout.Height(25));
            lootConfig.qualityRate = GUILayout.HorizontalSlider(lootConfig.qualityRate, 1f, 5f, GUILayout.Height(25));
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
                    hiddenScore.playerScore = 2000f;
                    hiddenScore.minScore = 1000f;
                    hiddenScore.maxScore = 4000f;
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

            GUILayout.Label(T("爆率调整强度:", "Loot Adjustment Strength:"), GUILayout.Height(25));
            config.lootAdjustStrength = GUILayout.HorizontalSlider(config.lootAdjustStrength, 0.05f, 0.5f, GUILayout.Height(25));
            GUILayout.Label($"{config.lootAdjustStrength:F2}", GUILayout.Height(25));

            GUILayout.Label(T("难度调整强度:", "Difficulty Adjustment Strength:"), GUILayout.Height(25));
            config.difficultyAdjustStrength = GUILayout.HorizontalSlider(config.difficultyAdjustStrength, 0.1f, 1.0f, GUILayout.Height(25));
            GUILayout.Label($"{config.difficultyAdjustStrength:F2}", GUILayout.Height(25));

            // 检测强度设置变化
            if (oldLootStrength != config.lootAdjustStrength || oldDiffStrength != config.difficultyAdjustStrength)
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

            // 爆率倍率范围
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("爆率倍率:", "Loot Multiplier:"), GUILayout.Width(90));
            GUILayout.Label($"{config.minLootMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.Label("→", GUILayout.Width(25));
            GUILayout.Label($"{config.maxLootMultiplier:F1}x", GUILayout.Width(50));
            GUILayout.EndHorizontal();

            config.minLootMultiplier = GUILayout.HorizontalSlider(config.minLootMultiplier, 0.1f, 1.0f, GUILayout.Height(25));
            config.maxLootMultiplier = GUILayout.HorizontalSlider(config.maxLootMultiplier, 1.5f, 5.0f, GUILayout.Height(25));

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

            // 检测倍率范围变化
            if (oldMinLoot != config.minLootMultiplier || oldMaxLoot != config.maxLootMultiplier ||
                oldMinDiff != config.minDifficultyMultiplier || oldMaxDiff != config.maxDifficultyMultiplier ||
                oldMinVision != config.minVisionMultiplier || oldMaxVision != config.maxVisionMultiplier)
            {
                SaveAllConfigs();
            }

            GUILayout.EndVertical();
        }

        private void DrawArmorRestrictionSettings()
        {
            GUILayout.Label(T("🛡️ 防弹衣限制设置", "🛡️ Armor Restriction Settings"), headerLabelStyle);
            GUILayout.Space(10);

            GUILayout.BeginVertical(cardStyle);

            var config = modConfig.armorConfig;

            bool oldEnable = config.enableArmorRestrictions;
            bool oldShowNotify = config.showRestrictionNotifications;
            int oldNormalMin = config.normalMinArmor;
            int oldNormalMax = config.normalMaxArmor;
            int oldConfidentialMin = config.confidentialMinArmor;
            int oldConfidentialMax = config.confidentialMaxArmor;
            int oldTopSecretMin = config.topSecretMinArmor;
            int oldTopSecretMax = config.topSecretMaxArmor;

            config.enableArmorRestrictions = GUILayout.Toggle(config.enableArmorRestrictions,
                T(" 启用防弹衣难度限制", " Enable Armor Difficulty Restrictions"), toggleStyle);

            config.showRestrictionNotifications = GUILayout.Toggle(config.showRestrictionNotifications,
                T(" 显示限制通知", " Show Restriction Notifications"), toggleStyle);

            GUILayout.Space(10);

            // 显示当前防弹衣状态
            var currentArmor = GetPlayerArmorLevel();
            GUILayout.Label(T($"当前防弹衣等级: {(int)currentArmor}级", $"Current Armor Level: {(int)currentArmor}"), GUILayout.Height(25));

            GUILayout.Space(10);
            GUILayout.Label(T("自定义防弹衣限制:", "Custom Armor Restrictions:"), GUILayout.Height(25));

            // 普通难度限制
            GUILayout.Label(T("普通难度防弹衣限制:", "Normal Difficulty Armor:"), GUILayout.Height(25));
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("最低:", "Min:"), GUILayout.Width(45));
            config.normalMinArmor = (int)GUILayout.HorizontalSlider(config.normalMinArmor, 0, 6, GUILayout.Width(180));
            GUILayout.Label(config.normalMinArmor.ToString(), GUILayout.Width(25));

            GUILayout.Label(T("最高:", "Max:"), GUILayout.Width(45));
            config.normalMaxArmor = (int)GUILayout.HorizontalSlider(config.normalMaxArmor, 0, 6, GUILayout.Width(180));
            GUILayout.Label(config.normalMaxArmor.ToString(), GUILayout.Width(25));
            GUILayout.EndHorizontal();

            // 机密难度限制
            GUILayout.Label(T("机密难度防弹衣限制:", "Confidential Difficulty Armor:"), GUILayout.Height(25));
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("最低:", "Min:"), GUILayout.Width(45));
            config.confidentialMinArmor = (int)GUILayout.HorizontalSlider(config.confidentialMinArmor, 0, 6, GUILayout.Width(180));
            GUILayout.Label(config.confidentialMinArmor.ToString(), GUILayout.Width(25));

            GUILayout.Label(T("最高:", "Max:"), GUILayout.Width(45));
            config.confidentialMaxArmor = (int)GUILayout.HorizontalSlider(config.confidentialMaxArmor, 0, 6, GUILayout.Width(180));
            GUILayout.Label(config.confidentialMaxArmor.ToString(), GUILayout.Width(25));
            GUILayout.EndHorizontal();

            // 绝密难度限制
            GUILayout.Label(T("绝密难度防弹衣限制:", "Top Secret Difficulty Armor:"), GUILayout.Height(25));
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("最低:", "Min:"), GUILayout.Width(45));
            config.topSecretMinArmor = (int)GUILayout.HorizontalSlider(config.topSecretMinArmor, 0, 6, GUILayout.Width(180));
            GUILayout.Label(config.topSecretMinArmor.ToString(), GUILayout.Width(25));

            GUILayout.Label(T("最高:", "Max:"), GUILayout.Width(45));
            config.topSecretMaxArmor = (int)GUILayout.HorizontalSlider(config.topSecretMaxArmor, 0, 6, GUILayout.Width(180));
            GUILayout.Label(config.topSecretMaxArmor.ToString(), GUILayout.Width(25));
            GUILayout.EndHorizontal();

            // 检测设置变化
            if (oldEnable != config.enableArmorRestrictions || oldShowNotify != config.showRestrictionNotifications ||
                oldNormalMin != config.normalMinArmor || oldNormalMax != config.normalMaxArmor ||
                oldConfidentialMin != config.confidentialMinArmor || oldConfidentialMax != config.confidentialMaxArmor ||
                oldTopSecretMin != config.topSecretMinArmor || oldTopSecretMax != config.topSecretMaxArmor)
            {
                SaveAllConfigs();
            }

            GUILayout.Space(10);
            GUILayout.Label(T("限制规则:", "Restriction Rules:"), GUILayout.Height(25));
            GUILayout.Label(T($"• 普通: {config.normalMinArmor}-{config.normalMaxArmor}级防弹衣", $"• Normal: Level {config.normalMinArmor}-{config.normalMaxArmor} Armor"), GUILayout.Height(25));
            GUILayout.Label(T($"• 机密: {config.confidentialMinArmor}-{config.confidentialMaxArmor}级防弹衣", $"• Confidential: Level {config.confidentialMinArmor}-{config.confidentialMaxArmor} Armor"), GUILayout.Height(25));
            GUILayout.Label(T($"• 绝密: {config.topSecretMinArmor}-{config.topSecretMaxArmor}级防弹衣", $"• Top Secret: Level {config.topSecretMinArmor}-{config.topSecretMaxArmor} Armor"), GUILayout.Height(25));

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
            normalRule.extractFailScore = DrawFloatField(T("撤离失败:", "Extract Fail:"), normalRule.extractFailScore, -500f, 0f, 0);

            GUILayout.Space(10);

            // 机密难度规则
            GUILayout.Label(T("机密难度规则:", "Confidential Difficulty Rules:"), GUILayout.Height(25));
            confRule.killScore = DrawFloatField(T("击杀得分:", "Kill Score:"), confRule.killScore, 0.1f, 10f, 1);
            confRule.extractSuccessScore = DrawFloatField(T("成功撤离:", "Extract Success:"), confRule.extractSuccessScore, 10f, 500f, 0);
            confRule.extractFailScore = DrawFloatField(T("撤离失败:", "Extract Fail:"), confRule.extractFailScore, -500f, 0f, 0);

            GUILayout.Space(10);

            // 绝密难度规则
            GUILayout.Label(T("绝密难度规则:", "Top Secret Difficulty Rules:"), GUILayout.Height(25));
            topRule.killScore = DrawFloatField(T("击杀得分:", "Kill Score:"), topRule.killScore, 0.1f, 10f, 1);
            topRule.extractSuccessScore = DrawFloatField(T("成功撤离:", "Extract Success:"), topRule.extractSuccessScore, 10f, 500f, 0);
            topRule.extractFailScore = DrawFloatField(T("撤离失败:", "Extract Fail:"), topRule.extractFailScore, -500f, 0f, 0);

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
                preset.lootMultiplier = GUILayout.HorizontalSlider(preset.lootMultiplier, 0.1f, 5f, GUILayout.Height(25));
                GUILayout.Label($"{preset.lootMultiplier:F2}x", GUILayout.Height(25));

                GUILayout.Label(T("物资质量倍率:", "Loot Quality Multiplier:"), GUILayout.Height(25));
                preset.qualityMultiplier = GUILayout.HorizontalSlider(preset.qualityMultiplier, 1f, 5f, GUILayout.Height(25));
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
                GUILayout.Label(T($"• 物资: {preset.lootMultiplier:F1}x 数量 | {preset.qualityMultiplier:F1}x 质量",
                                $"• Loot: {preset.lootMultiplier:F1}x Amount | {preset.qualityMultiplier:F1}x Quality"), GUILayout.Height(25));
                GUILayout.Label(T($"• AI: {preset.detectionRange:F0}m 交战 | {preset.combatRange:F0}m 索敌 | {preset.detectionAngle:F0}° 视野",
                                $"• AI: {preset.detectionRange:F0}m Combat | {preset.combatRange:F0}m Search | {preset.detectionAngle:F0}° Vision"), GUILayout.Height(25));

                // 修改：移除子弹质量预览
            }

            GUILayout.EndVertical();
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

        #region 简化的菜单 - 修复显示问题
        private void DrawSimpleMenu()
        {
            // 创建中等大小的标签样式
            GUIStyle mediumLabelStyle = new GUIStyle(GUI.skin.label);
            mediumLabelStyle.normal.textColor = Color.white;
            mediumLabelStyle.fontSize = 35;  // 原来largeLabelStyle是70，这里用一半
            mediumLabelStyle.fontStyle = FontStyle.Bold;
            mediumLabelStyle.alignment = TextAnchor.MiddleCenter;


            // 增大窗口尺寸
            float windowWidth = 800f; // 增大宽度
            float windowHeight = 950f; // 增大高度
            float xPos = (Screen.width - windowWidth) / 2;
            float yPos = (Screen.height - windowHeight) / 2 - 50;

            GUILayout.BeginArea(new Rect(xPos, yPos, windowWidth, windowHeight), greenWindowStyle);

            GUILayout.Label(T("选择地图难度", "Select Map Difficulty"), largeLabelStyle, GUILayout.Height(120)); // 增大标题高度
            GUILayout.Space(40);

            GUILayout.BeginVertical();

            // 获取当前防弹衣等级
            var currentArmor = GetPlayerArmorLevel();

            // 检查每个难度是否允许
            var normalAllowed = IsDifficultyAllowed(MapDifficulty.Normal, currentArmor);
            var confidentialAllowed = IsDifficultyAllowed(MapDifficulty.Confidential, currentArmor);
            var topSecretAllowed = IsDifficultyAllowed(MapDifficulty.TopSecret, currentArmor);

            // 普通难度按钮 - 只有允许的难度才高亮，其他都灰色禁用
            var normalStyle = CreateButtonStyle(currentDifficulty == MapDifficulty.Normal, normalAllowed);
            GUI.enabled = normalAllowed;
            if (GUILayout.Button(T("普通难度", "Normal Difficulty"), normalStyle, GUILayout.Height(160))) // 增大按钮高度
            {
                if (SetDifficultyWithArmorCheck(MapDifficulty.Normal))
                {
                    showSimpleMenu = false;
                }
            }
            GUI.enabled = true;

            GUILayout.Space(30);

            // 机密难度按钮 - 只有允许的难度才高亮，其他都灰色禁用
            var confidentialStyle = CreateButtonStyle(currentDifficulty == MapDifficulty.Confidential, confidentialAllowed);
            GUI.enabled = confidentialAllowed;
            if (GUILayout.Button(T("机密难度", "Confidential Difficulty"), confidentialStyle, GUILayout.Height(160))) // 增大按钮高度
            {
                if (SetDifficultyWithArmorCheck(MapDifficulty.Confidential))
                {
                    showSimpleMenu = false;
                }
            }
            GUI.enabled = true;

            GUILayout.Space(30);

            // 绝密难度按钮 - 只有允许的难度才高亮，其他都灰色禁用
            var topSecretStyle = CreateButtonStyle(currentDifficulty == MapDifficulty.TopSecret, topSecretAllowed);
            GUI.enabled = topSecretAllowed;
            if (GUILayout.Button(T("绝密难度", "Top Secret Difficulty"), topSecretStyle, GUILayout.Height(160))) // 增大按钮高度
            {
                if (SetDifficultyWithArmorCheck(MapDifficulty.TopSecret))
                {
                    showSimpleMenu = false;
                }
            }
            GUI.enabled = true;

            // 关闭菜单按钮
            GUILayout.Space(30);
            if (GUILayout.Button(T("关闭菜单", "Close Menu"), largeButtonStyle, GUILayout.Height(110))) // 增大按钮高度
            {
                showSimpleMenu = false;
            }


            // 显示当前防弹衣信息和当前难度
            GUILayout.Space(20);
            string chineseDifficulty = GetChineseDifficultyName(currentDifficulty);
            GUILayout.Label(T($"当前难度: {chineseDifficulty}", $"Current Difficulty: {currentDifficulty}"), mediumLabelStyle, GUILayout.Height(45));
            GUILayout.Label(T($"当前防弹衣: {(int)currentArmor}级", $"Current Armor: Level {(int)currentArmor}"), mediumLabelStyle, GUILayout.Height(45));

            // 显示防弹衣限制信息
            GUILayout.Space(10);
            string restrictionInfo = T($"防弹衣限制: 普通({modConfig.armorConfig.normalMinArmor}-{modConfig.armorConfig.normalMaxArmor}级) 机密({modConfig.armorConfig.confidentialMinArmor}-{modConfig.armorConfig.confidentialMaxArmor}级) 绝密({modConfig.armorConfig.topSecretMinArmor}-{modConfig.armorConfig.topSecretMaxArmor}级)",
                                      $"Armor Restrictions: Normal(Lv{modConfig.armorConfig.normalMinArmor}-{modConfig.armorConfig.normalMaxArmor}) Confidential(Lv{modConfig.armorConfig.confidentialMinArmor}-{modConfig.armorConfig.confidentialMaxArmor}) Top Secret(Lv{modConfig.armorConfig.topSecretMinArmor}-{modConfig.armorConfig.topSecretMaxArmor})");
            GUILayout.Label(restrictionInfo, largeLabelStyle, GUILayout.Height(65)); // 增大标签高度

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        /// <summary>
        /// 创建按钮样式 - 当前难度高亮，允许的难度正常，不允许的难度灰色禁用
        /// </summary>
        private GUIStyle CreateButtonStyle(bool isCurrentDifficulty, bool isAllowed)
        {
            var style = new GUIStyle(largeButtonStyle);

            if (isCurrentDifficulty)
            {
                // 当前难度：白色高亮
                style.normal.background = CreateTexture(2, 2, new Color(1f, 1f, 1f, 1f));
                style.normal.textColor = Color.black;
                style.hover.background = CreateTexture(2, 2, new Color(0.9f, 0.9f, 0.9f, 1f));
                style.hover.textColor = Color.black;
                style.active.background = CreateTexture(2, 2, new Color(0.8f, 0.8f, 0.8f, 1f));
                style.active.textColor = Color.black;
            }
            else if (isAllowed)
            {
                // 允许的难度：正常绿色
                style.normal.background = CreateTexture(2, 2, new Color(0.2f, 0.6f, 0.2f, 1f));
                style.normal.textColor = Color.white;
                style.hover.background = CreateTexture(2, 2, new Color(0.3f, 0.7f, 0.3f, 1f));
                style.hover.textColor = Color.white;
                style.active.background = CreateTexture(2, 2, new Color(0.1f, 0.5f, 0.1f, 1f));
                style.active.textColor = Color.white;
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