namespace TaskListLocations;

//using System;
//using System.Collections.Generic;
//using System.Reflection;
//using EFT.Quests;
//using EFT.UI;
//using HarmonyLib;
//using SPTushonka.Reflection.Patching;
//using System.Linq;
//static class LocationOverride
//{
//    public static readonly Dictionary<IntPtr, string> Wanted = [];

//    public static void Apply(NotesTask task)
//    {
//        if (!Wanted.TryGetValue(task.Pointer, out var text)) return;
//        var label = task._locationLabel;
//        if (label == null) return;
//        if (label.text != text)
//        {
//            label.text = text;
//            label.ForceMeshUpdate(true, true);
//        }
//    }
//}

//class NotesTaskPatch : ModulePatch
//{
//    protected override MethodBase GetTargetMethod()
//        => AccessTools.Method(typeof(NotesTask), nameof(NotesTask.Show));

//    [PatchPostfix]
//    public static void Postfix(Quest quest, NotesTask __instance)
//    {
//        var loc = QuestLocation.FromQuestClass(quest);
//        if (loc == null) return;
//        LocationOverride.Wanted[__instance.Pointer] = loc.GetLocalized();
//        LocationOverride.Apply(__instance);
//    }
//}

//class MarkMaskPatch : ModulePatch
//{
//    protected override MethodBase GetTargetMethod()
//        => AccessTools.Method(typeof(NotesTask), nameof(NotesTask.SetMarkMask));

//    [PatchPostfix]
//    public static void Postfix(NotesTask __instance) => LocationOverride.Apply(__instance);
//}

using System;
using System.Linq;
using System.Reflection;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Patching;
using TMPro;

static class MarkWrapperSync
{
    const BindingFlags InstanceOnly = BindingFlags.Public | BindingFlags.Instance;

    static PropertyInfo[] _strProps, _labelProps;
    static bool _resolved;

    public static void Sync(NotesTask task, TextMeshProUGUI label, string text, string originalText)
    {
        var wrappers = task._reachTextWrappers;
        if (wrappers == null) return;

        for (int i = 0; i < wrappers.Length; i++)
        {
            var w = wrappers[i];
            if (w == null) continue;

            if (!_resolved)
            {
                var t = w.GetType();

                _strProps = t.GetProperties(InstanceOnly)
                    .Where(p => p.PropertyType == typeof(string)
                             && p.SetMethod != null && !p.SetMethod.IsStatic
                             && p.GetMethod != null && !p.GetMethod.IsStatic)
                    .ToArray();

                _labelProps = t.GetProperties(InstanceOnly)
                    .Where(p => p.GetMethod != null && !p.GetMethod.IsStatic
                             && typeof(TMP_Text).IsAssignableFrom(p.PropertyType))
                    .ToArray();

                _resolved = true;
                Plugin.Instance.Log.LogInfo("[TLL] instance string props: " +
                    string.Join(", ", _strProps.Select(p => p.Name)));
            }

            // берём только обёртку нашего лейбла
            bool mine = _labelProps.Any(p =>
                (p.GetValue(w) as Il2CppObjectBase)?.Pointer == label.Pointer);
            if (!mine) continue;

            foreach (var p in _strProps)
            {
                // ★ страховка: это точно кэш исходного текста, а не шаблон/что-то ещё
                if ((string)p.GetValue(w) != originalText) continue;
                p.SetValue(w, text);
            }
        }
    }
}

class NotesTaskPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(NotesTask), "Show");

    [PatchPostfix]
    public static void Postfix(Quest quest, NotesTask __instance)
    {
        try { Apply(__instance, quest); }
        catch (Exception e) { Plugin.Instance.Log.LogError(e); }
    }

    public static void Apply(NotesTask task, Quest quest)
    {
        var ql = QuestLocation.FromQuestClass(quest);
        if (ql == null) return;

        string text = ql.GetLocalized();
        if (string.IsNullOrEmpty(text)) return;

        var label = task._locationLabel;
        if (label == null) return;

        string original = label.text;      // ★ снять ДО записи
        label.text = text;
        label.ForceMeshUpdate(true, true);

        MarkWrapperSync.Sync(task, label, text, original);
    }
}

class SetMarkMaskPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(NotesTask), "SetMarkMask");

    [PatchPostfix]
    public static void Postfix(NotesTask __instance)
    {
        try
        {
            var q = __instance._quest;
            if (q != null) NotesTaskPatch.Apply(__instance, q);
        }
        catch (Exception e) { Plugin.Instance.Log.LogError(e); }
    }
}