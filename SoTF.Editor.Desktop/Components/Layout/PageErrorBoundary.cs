using Microsoft.AspNetCore.Components.Web;
using NLog;

namespace SoTF.Editor.Desktop.Components.Layout;

public sealed class PageErrorBoundary : ErrorBoundary
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    protected override Task OnErrorAsync(Exception exception)
    {
        s_logger.Error(exception, "Failed To Show Page");
        return Task.CompletedTask;
    }
}
