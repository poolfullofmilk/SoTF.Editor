using Microsoft.AspNetCore.Components;
using MudBlazor;
using NLog;
using SoTF.Editor.Desktop.Components.Shared.Dialogs;
using SoTF.Editor.Services.Savegames;
using SoTF.Editor.Services.Settings;

namespace SoTF.Editor.Desktop.Components.Shared.Common;

public sealed partial class LanguagePicker
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    [Inject]
    public required NavigationManager NavigationManager { get; set; }

    [Inject]
    public required MainViewModel MainViewModel { get; set; }

    [Inject]
    public required IDialogService DialogService { get; set; }

    private async Task SetCultureAsync(string culture)
    {
        if (
            culture == AppCulture.Current
            || !await DialogService.ConfirmDiscardAsync(MainViewModel)
        )
        {
            return;
        }

        AppCulture.Apply(culture);
        try
        {
            MainViewModel.ReloadSavegame();
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Failed To Reload Savegame");
        }

        NavigationManager.NavigateTo(NavigationManager.Uri, forceLoad: true);
    }
}
