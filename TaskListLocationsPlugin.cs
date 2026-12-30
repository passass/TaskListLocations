using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTushonka.Custom.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;
using TMPro;

namespace TaskListLocations;

[BepInPlugin("com.passass.tasklistlocations", "TaskListLocations", "2.0.1")]
[BepInDependency("com.SPT.core", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("xyz.drakia.tasklistfixes", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public static Plugin Instance;
    public override void Load()
    {
        Instance = this;
        QuestLocation.InitQuests();

        NotesTaskPatch NotesTaskPatchInstance = new();
        NotesTaskPatchInstance.Enable();

        SetMarkMaskPatch markMaskPatchInstance = new();
        markMaskPatchInstance.Enable();

        if (ClassUtils.IsPluginLoaded("xyz.drakia.tasklistfixes"))
        {
            TaskListFixesComparers testPatch = new();
            TaskListFixesComparers.InitTypes(this);
            testPatch.Enable();
        } else
        {
            QuestLocationComparerPatch questLocationComparerPatch = new();
            questLocationComparerPatch.Enable();
        }
    }
};

public class QuestLocation
{
    private static Dictionary<string, QuestLocation> questLocations { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        options.Converters.Add(new JsonStringEnumConverter<QuestType>());
        return options;
    }

    public static void InitQuests()
    {
        try
        {
            string PluginFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
            string QuestsPath = Path.Combine(PluginFolder, "quests.json");
            string jsonString = File.ReadAllText(QuestsPath);

            questLocations = JsonSerializer.Deserialize<Dictionary<string, QuestLocation>>(jsonString, JsonOptions)
                                ?? new Dictionary<string, QuestLocation>();
            Plugin.Instance.Log.LogInfo("FILE READING SUCCESSFUL: " + questLocations.Count);
        }
        catch (Exception ex)
        {
            Plugin.Instance.Log.LogInfo("FILE READING ERROR: " + ex.Message);
            questLocations = new Dictionary<string, QuestLocation>();
        }
    }

    public static QuestLocation? FromQuestClass(Quest Quest)
    {
        if (questLocations.TryGetValue(Quest.Id, out QuestLocation value))
        {
            return value;
        }

        string existing_location_id = Quest.Template.LocationId;

        if (existing_location_id != "any")
        {
            QuestLocation questLocation = new()
            {
                Type = QuestType.Locations,
                Locations = [existing_location_id]
            };

            questLocations.Add(Quest.Id, questLocation);

            return questLocation;
        }

        return null;
    }

    public int GetLocationPriority()
    {
        var type = Type;
        switch (type)
        {
            case QuestLocation.QuestType.Locations:
                if (Locations == null)
                    return 0;
                if (Locations.Count > 1)
                    return 1;
                return 0;
            case QuestLocation.QuestType.LocationExcluding:
                return 4;
            case QuestLocation.QuestType.Stash:
                return 2;
            case QuestLocation.QuestType.FindInRaid:
                return 3;
            case QuestLocation.QuestType.AnyLocation:
                return 5;
            default:
                return 6;
        }
    }

    public enum QuestType
    {
        [JsonStringEnumMemberName("locations")]
        Locations,

        [JsonStringEnumMemberName("location_excluding")]
        LocationExcluding,

        [JsonStringEnumMemberName("find_in_raid")]
        FindInRaid,

        [JsonStringEnumMemberName("stash")]
        Stash,

        [JsonStringEnumMemberName("any_location")]
        AnyLocation
    }

    [JsonPropertyName("type")]
    public QuestType Type { get; set; }

    [JsonPropertyName("locations")]
    public List<string> Locations { get; set; } = [];

    [JsonIgnore]
    public string? LocalizedText { get; set; } = null;

    public bool IsManyLocation() => Type == QuestType.Locations && Locations != null && Locations.Count >= 5;

    public string GetLocalized()
    {
        if (LocalizedText != null)
            return LocalizedText;

        string currentLanguage = LocalizationManager.Instance.Culture;
        switch (Type)
        {
            case QuestType.LocationExcluding:
            case QuestType.Locations:
                if (Locations == null)
                    return "";
                if (IsManyLocation())
                {
                    LocalizedText = currentLanguage == "ru" ? "Множество локаций" : "Many Locations";
                } else
                {
                    StringBuilder sb = new();
                    foreach (string location in Locations)
                    {
                        sb.Append((location + " Name").Localized());
                        sb.Append(", ");
                    }
                    string result = sb.ToString().TrimEnd(',', ' ');
                    if (Type == QuestType.LocationExcluding)
                        LocalizedText = (currentLanguage == "ru" ? "Все кроме " : "Any location except") + result;
                    else
                        LocalizedText = result;
                }
                        
                break;
            case QuestType.FindInRaid:
                LocalizedText = currentLanguage == "ru" ? "Найти в рейде" : "Found in raid";
                break;
            case QuestType.Stash:
                LocalizedText = ClassUtils.Capitalize("STASH".Localized());
                break;
            case QuestType.AnyLocation:
                LocalizedText = "any Name".Localized();
                break;
        }
        return LocalizedText!;
    }
}

    

//class NotesTaskPatch : ModulePatch
//{
//    protected override MethodBase GetTargetMethod()
//    {
//        return AccessTools.Method(typeof(NotesTask), "Show");
//    }

//    [PatchPostfix]
//    public static void Postfix(
//        Quest quest,
//        NotesTask __instance
//    )
//    {
//        QuestLocation questLocation = QuestLocation.FromQuestClass(quest);
//        if (questLocation != null)
//        {
//            __instance._locationLabel.SetText(questLocation.GetLocalized(), true);
//            __instance._locationLabel.ForceMeshUpdate();
//            Plugin.Instance.Log.LogInfo($"Change text to {questLocation.GetLocalized()}");
//        }
//    }
//}