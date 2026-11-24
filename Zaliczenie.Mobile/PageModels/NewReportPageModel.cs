using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.PageModels;

public partial class NewReportPageModel(ILocationService locationService) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MediaText))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string? MediaPath { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationText), nameof(LocationWarning), nameof(HasLocationWarning))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial LocationResultDto? Location { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationText))]
    public partial string? LocationError { get; set; }

    [ObservableProperty]
    public partial bool IsLocating { get; set; }

    public string LocationText => Location is { } l
        ? $"{l.Latitude:F5}, {l.Longitude:F5}\n±{l.AccuracyMeters:F0} m · pomiar {l.TimestampUtc.ToLocalTime():HH:mm:ss}"
        : LocationError ?? "Ustalanie lokalizacji…";

    [ObservableProperty]
    public partial DateTime? CapturedAtUtc { get; set; }

    [ObservableProperty]
    public partial string? Description { get; set; }

    public string MediaText => MediaPath is null ? "Brak zdjęcia ani nagrania" : $"Dodano: {Path.GetFileName(MediaPath)}";

    [RelayCommand]
    private void TakePhoto() => MediaPath = "atrapa_zdjecie.jpg";

    [RelayCommand]
    private void RecordVideo() => MediaPath = "atrapa_wideo.mp4";

    public string? LocationWarning => Location switch
    {
        null => null,
        { IsFromMockProvider: true } => "Uwaga: lokalizacja pochodzi z aplikacji symulującej GPS.",
        { AccuracyMeters: > 100 } => "Niska dokładność. Czy nadano tylko przybliżoną lokalizację?",
        _ => null
    };

    public bool HasLocationWarning => LocationWarning is not null;

    private bool CanSubmit() => MediaPath is not null && Location is not null;

    private async Task LoadLocationAsync(bool allowCached)
    {
        if (IsLocating)
        {
            return;
        }

        IsLocating = true;
        LocationError = null;

        try
        {
            Location = await locationService.GetCurrentLocationAsync(allowCached);
        }
        catch (LocationUnavailableException ex)
        {
            Location = null;
            LocationError = ex.Message;

            if (ex.CanOpenSettings
                && await Shell.Current.DisplayAlertAsync("Brak uprawnienia", ex.Message, "Otwórz ustawienia", "Anuluj"))
            {
                AppInfo.Current.ShowSettingsUI();
            }
        }
        finally
        {
            IsLocating = false;
        }
    }

    [RelayCommand]
    private Task RefreshLocationAsync() => LoadLocationAsync(allowCached: false);

    [RelayCommand]
    private Task AppearingAsync() =>
        Location is null || DateTimeOffset.UtcNow - Location.TimestampUtc > TimeSpan.FromMinutes(2)
            ? LoadLocationAsync(allowCached: true)
            : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        await Shell.Current.DisplayAlertAsync("Zgłoszenie", "Wysyłanie dojdzie w etapie M5.", "OK");

        MediaPath = null;
        CapturedAtUtc = null;
        Description = null;
    }
}