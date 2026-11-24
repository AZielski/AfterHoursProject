namespace Zaliczenie.Mobile.Exceptions;

public sealed class LocationUnavailableException(string message, bool canOpenSettings = false)
    : Exception(message)
{
    public bool CanOpenSettings { get; } = canOpenSettings;
}
