namespace Zaliczenie.Mobile.Exceptions;

public sealed class MediaCaptureException(string message, bool canOpenSettings = false)
    : Exception(message)
{
    public bool CanOpenSettings { get; } = canOpenSettings;
}
