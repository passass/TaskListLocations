using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using EFT;
using EFT.Quests;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace TaskListLocations;

class TaskListFixesComparers : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            QuestLocationComparer
            , "Compare"
        );
    }

    static Plugin PluginInstance;
    static Type QuestLocationComparer;
    static Type Settings;

    public static void InitTypes(Plugin plugin)
    {
        PluginInstance = plugin;
        QuestLocationComparer = ClassUtils.GetInternalType("DrakiaXYZ.TaskListFixes.Comparers.QuestLocationComparer");
        Settings = ClassUtils.GetInternalType("DrakiaXYZ.TaskListFixes.Settings");
    }

    public static bool HandleNullOrEqualQuestCompare(Quest quest1, Quest quest2, out int result)
    {
        if (quest1 == quest2)
        {
            result = 0;
            return true;
        }

        if (quest1 == null)
        {
            result = -1;
            return true;
        }

        if (quest2 == null)
        {
            result = 1;
            return true;
        }

        result = 0;
        return false;
    }
    public static int sortCompare(
        string ___locationId,
        Quest quest1,
        Quest quest2)
    {
        if (HandleNullOrEqualQuestCompare(quest1, quest2, out int is_equal_result))
        {
            return is_equal_result;
        }

        QuestLocation location1 = QuestLocation.FromQuestClass(quest1);
        QuestLocation location2 = QuestLocation.FromQuestClass(quest2);

        bool quest1HasLocation = IsQuestMatchesLocation(quest1, location1, ___locationId);
        bool quest2HasLocation = IsQuestMatchesLocation(quest2, location2, ___locationId);

        if (quest1HasLocation != quest2HasLocation)
        {
            return quest1HasLocation ? 1 : -1;
        }

        return SortByOtherCriteria(quest1, quest2, location1, location2);
    }

    private static bool IsQuestMatchesLocation(
        Quest quest,
        QuestLocation location,
        string locationId)
    {
        if (location == null)
            return false;

        if (quest.Template.LocationId == locationId)
            return true;

        if (location.Type == QuestLocation.QuestType.Locations &&
            location.Locations != null &&
            location.Locations.Contains(locationId))
        {
            return true;
        }

        return false;
    }

    private static int SortByOtherCriteria(
        Quest quest1,
        Quest quest2,
        QuestLocation location1,
        QuestLocation location2)
    {
        if (location1 == null && location2 == null)
        {
            return SortByTraderNameTime(quest1, quest2);
        }

        if (location1 == null && location2 != null)
            return 1;
        if (location1 != null && location2 == null)
            return -1;

        int priority1 = GetLocationPriority(location1);
        int priority2 = GetLocationPriority(location2);

        if (priority1 != priority2)
            return priority1.CompareTo(priority2);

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
        bool isGroupLocByTrader = (bool)ClassUtils.GetValueByPath(Settings, "GroupLocByTrader.Value");
        bool isSubSortByName = (bool)ClassUtils.GetValueByPath(Settings, "SubSortByName.Value");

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

    private static int GetLocationPriority(QuestLocation quest)
    {
        var type = quest.Type;
        switch (type)
        {
            case QuestLocation.QuestType.Locations:
                if (quest.IsManyLocation())
                    return 3;
                return 0;
            case QuestLocation.QuestType.LocationExcluding:
                return 0;
            case QuestLocation.QuestType.Stash:
                return 1;
            case QuestLocation.QuestType.FindInRaid:
                return 2;
            case QuestLocation.QuestType.AnyLocation:
                return 4;
            default:
                return 5;
        }
    }

    [PatchPrefix]
    public static bool PatchPrefix(
        ref int __result
        , ref string ___locationId
        , Quest quest1
        , Quest quest2
    )
    {
        __result = sortCompare(
            ___locationId
            , quest1
            , quest2
        );
        return false;
    }
}
