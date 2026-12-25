using System.ComponentModel;
using System.Windows;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Web.WebView2.Core;
using NLog;
using SoTF.Editor.Desktop.Interop;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Desktop;

public sealed partial class MainWindow : Window
{
    private const string DropMessage = "SavegameDropped";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly MainViewModel _mainViewModel;

    public bool ClosesWithoutAsking { get; set; }

    public bool IsUpdating { get; set; }

    public MainWindow(IServiceProvider services, MainViewModel mainViewModel)
    {
        InitializeComponent();
        MinWidth = Math.Min(MinWidth, SystemParameters.WorkArea.Width);
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _mainViewModel = mainViewModel;
        WebView.Services = services;
        WebView.BlazorWebViewInitialized += (_, eventArgs) =>
            SetUpBrowser(eventArgs.WebView.CoreWebView2);
        WebView.UrlLoading += (_, eventArgs) =>
        {
            if (eventArgs.UrlLoadingStrategy == UrlLoadingStrategy.OpenExternally)
            {
                eventArgs.UrlLoadingStrategy = UrlLoadingStrategy.CancelLoad;
                Explorer.OpenLink(eventArgs.Url.AbsoluteUri);
            }
        };
        SourceInitialized += (_, _) => WindowCaptionTheme.Apply(this);
        Closing += ConfirmClose;
    }

    private void ConfirmClose(object? sender, CancelEventArgs eventArgs)
    {
        if (ClosesWithoutAsking)
        {
            return;
        }

        if (IsUpdating)
        {
            eventArgs.Cancel = true;
            MessageBox.Show(
                this,
                AppText.Get("UpdatingText"),
                AppText.Get("UpdatingTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
            return;
        }

        bool hasUnsavedChanges;
        try
        {
            hasUnsavedChanges = _mainViewModel.HasUnsavedChanges();
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Failed To Check For Unsaved Changes");
            hasUnsavedChanges = true;
        }

        eventArgs.Cancel =
            hasUnsavedChanges
            && MessageBox.Show(
                this,
                AppText.Get("CloseUnsavedText"),
                AppText.Get("CloseUnsavedTitle"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning
            ) != MessageBoxResult.Yes;
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            SystemCommands.RestoreWindow(this);
        }

        Activate();
    }

    private void SetUpBrowser(CoreWebView2 browser)
    {
        WebView.WebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x20, 0x20, 0x20);

        browser.Settings.AreBrowserAcceleratorKeysEnabled = false;

        browser.Settings.IsZoomControlEnabled = false;
        browser.Settings.IsPinchZoomEnabled = false;

        browser.AddWebResourceRequestedFilter(
            LocalFiles.Host + "*",
            CoreWebView2WebResourceContext.Image
        );
        browser.WebResourceRequested += (_, eventArgs) => ServeLocalFile(browser, eventArgs);
        browser.WebMessageReceived += (_, eventArgs) => OpenDroppedSavegame(eventArgs);
        browser.ProcessFailed += (_, eventArgs) =>
        {
            s_logger.Error($"Failed In The Browser Kind={eventArgs.ProcessFailedKind}");
            if (
                eventArgs.ProcessFailedKind
                is CoreWebView2ProcessFailedKind.RenderProcessExited
                    or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive
            )
            {
                browser.Reload();
            }
        };
    }

    private static void ServeLocalFile(
        CoreWebView2 browser,
        CoreWebView2WebResourceRequestedEventArgs eventArgs
    )
    {
        if (LocalFiles.PathOf(eventArgs.Request.Uri) is not { } path)
        {
            return;
        }

        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => null,
        };
        if (contentType == null || ReadOrNull(path) is not { } bytes)
        {
            eventArgs.Response = browser.Environment.CreateWebResourceResponse(
                null,
                404,
                "Not Found",
                ""
            );
            return;
        }

        eventArgs.Response = browser.Environment.CreateWebResourceResponse(
            new MemoryStream(bytes),
            200,
            "OK",
            $"Content-Type: {contentType}"
        );
    }

    private static byte[]? ReadOrNull(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void OpenDroppedSavegame(CoreWebView2WebMessageReceivedEventArgs eventArgs)
    {
        if (eventArgs.TryGetWebMessageAsString() == DropMessage)
        {
            var dropped = eventArgs.AdditionalObjects.OfType<CoreWebView2File>().FirstOrDefault();
            _mainViewModel.RequestOpen(SavegameIn(dropped?.Path));
        }
    }

    private static Savegame? SavegameIn(string? path)
    {
        var directory = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        try
        {
            if (
                Directory.Exists(directory)
                && Directory.GetFiles(directory, "SaveData.*").Length > 0
            )
            {
                return SavegameManager.Load(directory);
            }

            s_logger.Info($"Ignored Dropped Folder Without Save Data Path={directory}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Error(exception, $"Failed To Read Dropped Folder Path={directory}");
        }

        return null;
    }
}
