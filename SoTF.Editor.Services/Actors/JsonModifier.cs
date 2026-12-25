using Newtonsoft.Json.Linq;
using SoTF.Editor.Data.Models.SaveData.Actor;

namespace SoTF.Editor.Services.Actors;

public static class JsonModifier
{
    public static bool CompareAndModify(
        JToken? token,
        string key,
        Func<float, bool> comparator,
        float newValue
    )
    {
        if (token == null)
        {
            return false;
        }

        if (!comparator(token[key]?.Value<float>() ?? 0f))
        {
            return false;
        }

        token[key] = newValue;
        return true;
    }

    public static bool SetFloat(JToken? token, string key, float newValue)
    {
        return CompareAndModify(token, key, value => Math.Abs(value - newValue) >= 0.001, newValue);
    }

    public static bool RemoveByUniqueId(JToken? entries, HashSet<int> uniqueIds)
    {
        var removed = (entries ?? Enumerable.Empty<JToken>())
            .Where(entry => UniqueIdOf(entry) is { } uniqueId && uniqueIds.Contains(uniqueId))
            .ToList();
        removed.ForEach(entry => entry.Remove());
        return removed.Count > 0;
    }

    public static int? UniqueIdOf(JToken entry)
    {
        return entry["UniqueId"]?.Value<int>();
    }

    public static HashSet<int> UniqueIdsOf(IEnumerable<JToken>? entries)
    {
        return [.. (entries ?? []).Select(UniqueIdOf).OfType<int>()];
    }

    public static Dictionary<int, JToken> NewestById(JToken? entries)
    {
        var newest = new Dictionary<int, JToken>();
        foreach (var entry in entries as JArray ?? [])
        {
            if (UniqueIdOf(entry) is { } uniqueId)
            {
                newest[uniqueId] = entry;
            }
        }

        return newest;
    }

    public static JToken? PlayerInfluenceOf(JToken? memory)
    {
        return memory?["Influences"]?.FirstOrDefault(influence =>
            influence["TypeId"]?.ToString() == Influence.Type.Player
        );
    }

    public static void RestoreEntries(
        JToken? current,
        JToken? loaded,
        Func<JToken, bool> owned,
        Func<JToken, int?>? keyOf = null
    )
    {
        if (current is not JArray currentArray)
        {
            return;
        }

        var byKey = currentArray
            .Where(entry => keyOf?.Invoke(entry) != null)
            .GroupBy(entry => keyOf!(entry)!.Value)
            .ToDictionary(group => group.Key, group => group.ToList());
        var keptInOrder = currentArray.Where(entry => !owned(entry)).ToList();
        var used = new HashSet<JToken>(ReferenceEqualityComparer.Instance);
        var merged = new List<JToken>();
        foreach (var entry in loaded as JArray ?? [])
        {
            var isOwned = owned(entry);
            JToken? match;
            if (keyOf?.Invoke(entry) is { } key)
            {
                match = byKey
                    .GetValueOrDefault(key)
                    ?.FirstOrDefault(candidate =>
                        !used.Contains(candidate)
                        && owned(candidate) == isOwned
                        && (!isOwned || JToken.DeepEquals(candidate, entry))
                    );
            }
            else if (isOwned)
            {
                match = currentArray.FirstOrDefault(candidate =>
                    !used.Contains(candidate)
                    && owned(candidate)
                    && JToken.DeepEquals(candidate, entry)
                );
            }
            else
            {
                match = keptInOrder.FirstOrDefault(candidate => !used.Contains(candidate));
            }

            if (match != null)
            {
                used.Add(match);
                merged.Add(match);
            }
            else if (isOwned)
            {
                merged.Add(entry.DeepClone());
            }
        }

        merged.AddRange(currentArray.Where(entry => !owned(entry) && !used.Contains(entry)));
        if (merged.SequenceEqual(currentArray, ReferenceEqualityComparer.Instance))
        {
            return;
        }

        currentArray.Clear();
        merged.ForEach(currentArray.Add);
    }
}
