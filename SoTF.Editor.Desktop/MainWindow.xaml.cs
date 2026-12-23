using System.ComponentModel;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using NLog;
using SoTF.Editor.Desktop.Interop;
using SoTF.Editor.Services.Savegames;

namespace SoTF.Editor.Desktop;

public partial class MainWindow : Window
{
    private const string DropMessage = "SavegameDropped";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly MainViewModel _mainViewModel;

    public bool ClosesWithoutAsking { get; set; }

    public bool IsUpdating { get; set; }

    public MainWindow(IServiceProvider services, MainViewModel mainViewModel)
    {
        InitializeComponent();
        _mainViewModel = mainViewModel;
        WebView.Services = services;
        WebView.BlazorWebViewInitialized += (_, eventArgs) =>
            SetUpBrowser(eventArgs.WebView.CoreWebView2);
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
            WindowState = WindowState.Normal;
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
        if (
            eventArgs.TryGetWebMessageAsString() != DropMessage
            || eventArgs.AdditionalObjects.OfType<CoreWebView2File>().FirstOrDefault()?.Path
                is not { } path
        )
        {
            return;
        }

        var directory = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (
            directory == null
            || !Directory.Exists(directory)
            || Directory.GetFiles(directory, "SaveData.*").Length == 0
        )
        {
            s_logger.Info($"Ignored Dropped Folder Without Save Data {directory}");
            return;
        }

        if (SavegameManager.Load(directory) is { } savegame)
        {
            _mainViewModel.RequestOpen(savegame);
        }
    }
}
