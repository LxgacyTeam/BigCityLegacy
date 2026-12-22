using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using Newtonsoft.Json.Linq;
using UnityEngine;

internal static class LegacyRaceCarPool
{
    private static Dictionary<string, string[]> raceCategories;
    private static Dictionary<string, string[]> parkourCategories;
    private static bool useCustom;
    private static readonly HashSet<string> reportedMissing = new HashSet<string>(StringComparer.Ordinal);

    internal static void Configure()
    {
        useCustom = LegacyCommandLine.HasArg("-raceUseCustomCars");
        string path = LegacyCommandLine.GetArgValue("-raceCarPools");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (!Path.IsPathRooted(path)) path = Path.Combine(Paths.GameRootPath, path);
            var document = JObject.Parse(File.ReadAllText(path));
            raceCategories = ReadCategories(document["race"]);
            parkourCategories = ReadCategories(document["parkour"]);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
            exception is ArgumentException || exception is Newtonsoft.Json.JsonException || exception is FormatException)
        {
            raceCategories = parkourCategories = null;
            BigCityLegacyPlugin.Log.LogWarning("Cannot read race car pools from " + path + ": " + exception.Message);
        }
    }

    private static Dictionary<string, string[]> ReadCategories(JToken value)
    {
        if (value == null) return null;
        if (!(value is JObject categories)) throw new FormatException("A race car pool must be an object of named categories.");
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var category in categories.Properties())
        {
            if (!(category.Value is JArray cars) || cars.Any(car => car.Type != JTokenType.String))
                throw new FormatException("Expected an array of prefab names in category " + category.Name);
            result.Add(category.Name, cars.Values<string>().Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim()).Distinct(StringComparer.Ordinal).ToArray());
        }
        return result;
    }

    internal static void Apply(NetRace race)
    {
        var catalog = ControlArray.byType(ControlArray.Type.Car);
        if (!catalog) return;
        var available = new HashSet<string>(catalog.controls
            .Where(item => item.control is CarControl car && car && (useCustom || !LegacyCarBundles.Plugin.HasBundleCar(item.name)))
            .Select(item => item.name), StringComparer.Ordinal);
        var categories = race.isParkur ? parkourCategories : raceCategories;
        var eligible = new List<string[]>();
        if (categories != null)
        {
            foreach (var category in categories)
            {
                var cars = category.Value.Where(available.Contains).ToArray();
                foreach (string name in category.Value)
                    if (!available.Contains(name) && reportedMissing.Add(name))
                        BigCityLegacyPlugin.Log.LogWarning("Race car pool skipped unavailable or disabled prefab " + name);
                if (cars.Length > 0) eligible.Add(cars);
            }
        }

        string[] selected;
        if (eligible.Count > 0)
            selected = eligible[mRandom.Range(0, eligible.Count)];
        else
        {
            selected = race.carNames.Where(available.Contains).ToArray();
            if (selected.Length == race.carNames.Count && selected.Length > 0) return;
            if (selected.Length == 0)
            {
                foreach (var engine in CarEngine.GetEnginesForRade())
                {
                    var cars = CarData.GetCarsByEngine(engine).Select(car => car.name).Where(available.Contains).ToArray();
                    if (cars.Length > 0) eligible.Add(cars);
                }
                selected = eligible.Count > 0 ? eligible[mRandom.Range(0, eligible.Count)] : available.ToArray();
                if (selected.Length == 0)
                {
                    Debug.LogError("[BCL Events] No eligible car prefabs for " + race.name);
                    return;
                }
            }
        }

        race.carNames.Clear();
        foreach (string name in selected) race.carNames.Add(name);
    }
}
