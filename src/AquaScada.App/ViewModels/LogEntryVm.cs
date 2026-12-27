using Avalonia.Media;

namespace AquaScada.App.ViewModels;

public enum LogLevel
{
    Info,
    Command,
    Success,
    Warning,
    Error,
}

/// <summary>Entrada del registro de eventos de la aplicación.</summary>
public sealed class LogEntryVm
{
    public string Time { get; }
    public string Badge { get; }
    public string Message { get; }
    public IBrush Brush { get; }

    public LogEntryVm(DateTime time, LogLevel level, string message)
    {
        Time = time.ToString("HH:mm:ss");
        Message = message;
        (Badge, Brush) = level switch
        {
            LogLevel.Command => ("CMD", Parse("#67E8F9")),
            LogLevel.Success => ("OK", Parse("#34D399")),
            LogLevel.Warning => ("AVISO", Parse("#FBBF24")),
            LogLevel.Error => ("ERROR", Parse("#F87171")),
            _ => ("INFO", Parse("#93C5FD")),
        };
    }

    private static IBrush Parse(string hex) => new SolidColorBrush(Color.Parse(hex));
}
