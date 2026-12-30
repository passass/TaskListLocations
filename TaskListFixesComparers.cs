using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.Quests;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace TaskListLocations;

class TaskListFixesComparers : ModulePatch
{
    static Plugin PluginInstance;
    static Type QuestLocationComparer;
    static Type Settings;
    static Type QuestSortEntry;
    static FieldInfo questField;
    static PropertyInfo isCurrentLocationProperty;

    public static void InitTypes(Plugin plugin)
    {
        PluginInstance = plugin;

        if (ClassUtils.IsPluginLoaded("xyz.drakia.tasklistfixes", out var info))
        {
            var targetAssembly = info.Instance.GetType().Assembly;

            QuestLocationComparer = targetAssembly.GetType("DrakiaXYZ.TaskListFixes.Comparers.QuestLocationComparer");
            Settings = targetAssembly.GetType("DrakiaXYZ.TaskListFixes.Settings");
            QuestSortEntry = targetAssembly.GetType("DrakiaXYZ.TaskListFixes.QuestSortEntry");

            if (QuestSortEntry != null)
            {
                questField = AccessTools.Field(QuestSortEntry, "quest");
                isCurrentLocationProperty = AccessTools.Property(QuestSortEntry, "IsCurrentLocation");
            }
        }
    }

    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(QuestLocationComparer, "Compare", new[] { QuestSortEntry, QuestSortEntry });
    }

    private static Quest GetQuest(object entry)
    {
        if (entry == null || questField == null) return null;
        return questField.GetValue(entry) as Quest;
    }

    private static bool GetIsCurrentLocation(object entry)
    {
        if (entry == null || isCurrentLocationProperty == null) return false;
        return (bool)isCurrentLocationProperty.GetValue(entry);
    }

    private static bool GetBoolSetting(string name, bool defaultValue)
    {
        if (Settings == null) return defaultValue;
        try
        {
            return (bool)ClassUtils.GetValueByPath(Settings, name + ".Value");
        }
        catch
        {
            return defaultValue;
        }
    }

    [PatchPrefix]
    public static bool PatchPrefix(ref int __result, object[] __args)
    {
        try
        {
            __result = sortCompare(__args[0], __args[1]);
            return false;
        }
        catch (Exception e)
        {
            PluginInstance?.Log?.LogError(e);
            return true;
        }
    }

    public static int sortCompare(object entry1, object entry2)
    {
        if (entry1 == entry2) return 0;
        if (entry1 == null) return -1;
        if (entry2 == null) return 1;

        bool isCurrent1 = GetIsCurrentLocation(entry1);
        bool isCurrent2 = GetIsCurrentLocation(entry2);
        if (isCurrent1 != isCurrent2)
        {
            return isCurrent1 ? -1 : 1;
        }

        Quest quest1 = GetQuest(entry1);
        Quest quest2 = GetQuest(entry2);
        if (quest1 == null && quest2 == null) return 0;
        if (quest1 == null) return -1;
        if (quest2 == null) return 1;
        if (quest1.Pointer == quest2.Pointer) return 0;

        QuestLocation location1 = QuestLocation.FromQuestClass(quest1);
        QuestLocation location2 = QuestLocation.FromQuestClass(quest2);

        return SortByOtherCriteria(quest1, quest2, location1, location2);
    }

    private static int SortByOtherCriteria(
        Quest quest1,
        Quest quest2,
        QuestLocation location1,
        QuestLocation location2)
    {
        int priority1 = location1.GetLocationPriority();
        int priority2 = location2.GetLocationPriority();

        if (priority1 != priority2)
            return priority1.CompareTo(priority2);

        if (location1 == null && location2 == null)
        {
            return SortByTraderNameTime(quest1, quest2);
        }

        if (location1 == null || location2 == null)
        {
            return location1 == null ? 1 : -1;
        }

        if (location1.Type == location2.Type)
        {
            if (location1.Locations != null && location2.Locations != null &&
                location1.Locations.Count > 0 && location2.Locations.Count > 0)
            {
                string locName1 = (location1.Locations[0] + " Name").Localized();
                string locName2 = (location2.Locations[0] + " Name").Localized();
                int locCompare = string.CompareOrdinal(locName1, locName2);
                if (locCompare != 0)
                    return locCompare;
            }

            return SortByTraderNameTime(quest1, quest2);
        }

        return string.CompareOrdinal(
            location1.GetLocalized(),
            location2.GetLocalized()
        );
    }

    private static int SortByTraderNameTime(Quest quest1, Quest quest2)
    {
        string traderId1 = quest1.Template.TraderId;
        string traderId2 = quest2.Template.TraderId;

        bool isGroupLocByTrader = GetBoolSetting("GroupLocByTrader", true);
        bool isSubSortByName = GetBoolSetting("SubSortByName", true);

        if (isGroupLocByTrader && traderId1 != traderId2)
        {
            string traderName1 = (traderId1 + " Nickname").Localized();
            string traderName2 = (traderId2 + " Nickname").Localized();
            return string.CompareOrdinal(traderName1, traderName2);
        }

        if (isSubSortByName)
        {
            string questName1 = (quest1.Template.Id + " name").Localized();
            string questName2 = (quest2.Template.Id + " name").Localized();

            if (questName1 != questName2)
            {
                return string.CompareOrdinal(questName1, questName2);
            }
        }

        return quest1.StartTime.CompareTo(quest2.StartTime);
    }

    
}