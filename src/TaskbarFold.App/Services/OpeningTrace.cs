using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Windows.Media;
using TaskbarFold.App.Views;

namespace TaskbarFold.App.Services;

/// <summary>
/// Optional ETW markers for the click path. ETW buffers events in memory instead
/// of writing to the application log on the UI thread. Enable with -p:OpeningTrace=true.
/// </summary>
[EventSource(Name = "TaskbarFold-Opening")]
internal sealed class OpeningTrace : EventSource
{
    private static readonly OpeningTrace Source = new();

    [Conditional("OPENING_TRACE")]
    internal static void Mark(string stage) => Source.Stage(stage);

    [Event(1)]
    public void Stage(string stage) => WriteEvent(1, stage);

    [Conditional("OPENING_TRACE")]
    internal static void WatchFrame(FlyoutWindow window)
    {
        if (!Source.IsEnabled())
        {
            return;
        }

        var started = false;
        void Render(object? sender, EventArgs args)
        {
            if (!window.IsVisible)
            {
                CompositionTarget.Rendering -= Render;
                return;
            }
            if (!started && window.Opacity > 0)
            {
                started = true;
                Mark("first-nonzero-opacity");
            }
            if (window.Opacity >= 1)
            {
                CompositionTarget.Rendering -= Render;
                Mark("animation-complete");
            }
        }
        CompositionTarget.Rendering += Render;
    }
}
