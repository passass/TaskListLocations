using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace TaskListLocations;

internal static class QuestSortOptions
{
    public static bool GroupLocByTrader = false;
    public static bool SubSortByName = true;
}

internal static class QuestLocationSort
{
    static readonly Dictionary<string, string> TraderCache = new();
    static readonly Dictionary<string, string> QuestCache = new();

    public static int Compare(Quest q1, Quest q2)
    {
        if (q1 == null && q2 == null) return 0;
        if (q1 == null) return -1;
        if (q2 == null) return 1;
        if (q1.Pointer == q2.Pointer) return 0;

        var l1 = QuestLocation.FromQuestClass(q1);
        var l2 = QuestLocation.FromQuestClass(q2);

        if (l1 is null && l2 is null) return 0;
        if (l1 is null) return -1;
        if (l2 is null) return 1;

        int p1 = l1.GetLocationPriority();
        int p2 = l2.GetLocationPriority();
        if (p1 != p2) return p1.CompareTo(p2);

        int c = string.CompareOrdinal(Text(l1), Text(l2));
        if (c != 0) return c;

        if (QuestSortOptions.GroupLocByTrader)
        {
            c = string.CompareOrdinal(TraderName(q1), TraderName(q2));
            if (c != 0) return c;
        }

        if (QuestSortOptions.SubSortByName)
        {
            c = string.CompareOrdinal(QuestName(q1), QuestName(q2));
            if (c != 0) return c;
        }

        return q1.StartTime.CompareTo(q2.StartTime);
    }

    static string Text(QuestLocation l) => l == null ? "" : (l.GetLocalized() ?? "");

    static string TraderName(Quest q)
    {
        var id = q.Template.TraderId ?? "";
        if (!TraderCache.TryGetValue(id, out var s))
            TraderCache[id] = s = (id + " Nickname").Localized() ?? "";
        return s;
    }

    static string QuestName(Quest q)
    {
        var id = q.Template.Id ?? "";
        if (!QuestCache.TryGetValue(id, out var s))
            QuestCache[id] = s = (id + " name").Localized() ?? "";
        return s;
    }
}

class QuestLocationComparerPatch : ModulePatch
{
    static bool _logged;

    protected override MethodBase GetTargetMethod()
        // указываем типы параметров — отсекаем явную реализацию интерфейса
        => AccessTools.Method(typeof(QuestLocationComparer), "Compare",
                              new[] { typeof(Quest), typeof(Quest) });

    [PatchPrefix]
    public static bool Prefix(
        [HarmonyArgument(0)] Quest quest1,   // привязка по индексу, имя не важно
        [HarmonyArgument(1)] Quest quest2,
        ref int __result)
    {
        try
        {
            if (!_logged)
            {
                _logged = true;
                Plugin.Instance.Log.LogInfo("[TLL] QuestLocationComparer.Compare hooked");
            }

            __result = QuestLocationSort.Compare(quest1, quest2);
            return false;   // оригинал не выполняем
        }
        catch (Exception e)
        {
            Plugin.Instance.Log.LogError(e);
            return true;    // при ошибке — отдать игре
        }
    }
}