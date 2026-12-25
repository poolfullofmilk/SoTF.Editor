using System.Globalization;
using Newtonsoft.Json.Linq;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Services.Tools;

public sealed class ModifyConsumedItemsViewModel
{
    public const string Prefix = "consumed.";

    private readonly Savegame _savegame;

    public ModifyConsumedItemsViewModel(Savegame savegame, GameData gameData)
    {
        _savegame = savegame;
        ConsumedItems =
        [
            .. PlayerEntries
                .ByName(PlayerEntries.Of(_savegame.SavegameStore)?.Entries)
                .Where(entry => entry.Key.StartsWith(Prefix, StringComparison.Ordinal))
                .Select(entry => new ConsumedItemWrapper(
                    entry.Key,
                    entry.Value[Constants.SettingValueKeys.IntValue]?.Value<int>() ?? 0,
                    int.TryParse(
                        entry.Key[Prefix.Length..],
                        CultureInfo.InvariantCulture,
                        out var itemId
                    )
                        ? gameData.Items.GetItemOrUnknown(itemId)
                        : null
                ))
                .OrderBy(wrapper => wrapper.Name),
        ];
    }

    public List<ConsumedItemWrapper> ConsumedItems { get; }

    public void RemoveAll()
    {
        Remove(ConsumedItems);
    }

    public void Save()
    {
        Remove(ConsumedItems.Where(wrapper => wrapper.Remove));
    }

    private void Remove(IEnumerable<ConsumedItemWrapper> wrappers)
    {
        if (PlayerEntries.Of(_savegame.SavegameStore) is not (var saveDataWrapper, var entries))
        {
            return;
        }

        var names = wrappers.Select(wrapper => wrapper.Key).ToHashSet();
        var removedEntries = entries
            .Where(entry => entry["Name"]?.Value<string>() is { } name && names.Contains(name))
            .ToList();
        removedEntries.ForEach(entry => entry.Remove());
        if (removedEntries.Count > 0)
        {
            saveDataWrapper.MarkAsModified(Constants.JsonKeys.PlayerState);
        }
    }

    public sealed class ConsumedItemWrapper(string key, int count, Item? item)
    {
        public bool Remove { get; set; }

        public string Key { get; } = key;

        public int Count { get; } = count;

        public string Name => item?.Name ?? Key;

        public string? ImageUrl => item?.ImageUrl;
    }
}
