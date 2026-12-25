using Microsoft.AspNetCore.Components;
using MudBlazor;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.Models.Actors;
using SoTF.Editor.Desktop.Components.Shared.Common;
using SoTF.Editor.Desktop.Components.Shared.Dialogs;
using SoTF.Editor.Services.Pages;

namespace SoTF.Editor.Desktop.Components.Pages;

public sealed partial class Npcs : EditorPageBase
{
    [Inject]
    public required NpcsPageViewModel NpcsPage { get; set; }

    private bool _byFamily;
    private string? _selectedName;
    private string? _filter;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        _selectedName = FirstShownName();
    }

    private string? FirstShownName()
    {
        return Groupings().SelectMany(group => group.Collections).FirstOrDefault()?.Name;
    }

    private List<CollectionGroup> Groupings()
    {
        return
        [
            .. (
                _byFamily
                    ? NpcsPage.ActorsByFamily.Select(grouping => new CollectionGroup(
                        grouping.Name,
                        grouping.ActorCollections
                    ))
                    : [new CollectionGroup(null, NpcsPage.ActorsByType)]
            )
                .Select(group =>
                    group.Title is { } title && Formatter.Matches(title, _filter)
                        ? group
                        : group with
                        {
                            Collections = [.. group.Collections.Where(Matches)],
                        }
                )
                .Where(group => group.Collections.Count > 0),
        ];
    }

    private bool Matches(ActorCollection collection)
    {
        return Formatter.Matches(collection.Name, _filter)
            || Formatter.Matches(DetailOf(collection.SharedType), _filter)
            || collection.Actors.Any(actor =>
                Formatter.Matches(actor.ActorType?.Name ?? "", _filter)
            );
    }

    private ActorCollection? SelectedIn(List<CollectionGroup> groupings)
    {
        return _selectedName == null
            ? null
            : groupings
                .SelectMany(group => group.Collections)
                .FirstOrDefault(collection => collection.Name == _selectedName);
    }

    private void SetByFamily(bool byFamily)
    {
        if (_byFamily != byFamily)
        {
            _byFamily = byFamily;
            _selectedName = FirstShownName();
        }
    }

    private static string DetailOf(ActorType? actorType)
    {
        return Formatter.JoinParts(actorType?.PrintableClassification, actorType?.PrintableGender);
    }

    private string HeaderTitleOf(ActorCollection collection)
    {
        return _byFamily ? AppText.Format("FamilyTitle", collection.Name) : collection.Name;
    }

    private async Task EditAsync(Actor actor)
    {
        await EditActorDialog.ShowAsync(DialogService, actor);
    }

    private sealed record CollectionGroup(string? Title, List<ActorCollection> Collections);
}
