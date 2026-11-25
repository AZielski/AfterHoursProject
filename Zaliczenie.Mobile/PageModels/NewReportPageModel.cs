using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Contracts;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;
using Zaliczenie.Mobile.Models.Enums;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile.PageModels;

public partial class NewReportPageModel(
    ILocationService locationService,
    IMediaCaptureService mediaCaptureService,
    ReportsApiClient reportsApi
) : ObservableObject
{
    private Guid clientReportId = Guid.NewGuid();

    partial void OnMediaChanged(CapturedMedia? value) => clientReportId = Guid.NewGuid();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(
        nameof(SubmitCommand),
        nameof(TakePhotoCommand),
        nameof(RecordVideoCommand),
        nameof(RemoveMediaCommand)
    )]
    public partial bool IsSubmitting { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UploadProgressText))]
    public partial double UploadProgress { get; set; }

    public string UploadProgressText => $"Wysyłanie… {UploadProgress:P0}";

    private bool CanEditMedia() => !IsSubmitting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MediaText))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string? MediaPath { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(LocationText),
        nameof(LocationWarning),
        nameof(HasLocationWarning)
    )]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial LocationResultDto? Location { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationText))]
    public partial string? LocationError { get; set; }

    [ObservableProperty]
    public partial bool IsLocating { get; set; }

    public string LocationText =>
        Location is { } l
            ? $"{l.Latitude:F5}, {l.Longitude:F5}\n±{l.AccuracyMeters:F0} m · pomiar {l.TimestampUtc.ToLocalTime():HH:mm:ss}"
            : LocationError ?? "Ustalanie lokalizacji…";

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(MediaText),
        nameof(PhotoPreview),
        nameof(IsPhoto),
        nameof(HasMedia)
    )]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial CapturedMedia? Media { get; set; }

    public bool HasMedia => Media is not null;
    public bool IsPhoto => Media?.Kind == MediaKind.Photo;
    public ImageSource? PhotoPreview => IsPhoto ? ImageSource.FromFile(Media!.FilePath) : null;

    public string MediaText =>
        Media switch
        {
            null => "Brak zdjęcia ani nagrania",
            { Kind: MediaKind.Photo } m =>
                $"Zdjęcie · {m.SizeBytes / 1024.0 / 1024.0:F1} MB · {m.CapturedAtUtc.ToLocalTime():HH:mm:ss}",
            { } m =>
                $"Nagranie {m.Duration:m\\:ss} · {m.SizeBytes / 1024.0 / 1024.0:F1} MB · {m.CapturedAtUtc.ToLocalTime():HH:mm:ss}",
        };

    [ObservableProperty]
    public partial string? Description { get; set; }

    [RelayCommand(CanExecute = nameof(CanEditMedia))]
    private Task TakePhotoAsync() => CaptureAsync(mediaCaptureService.CapturePhotoAsync);

    [RelayCommand(CanExecute = nameof(CanEditMedia))]
    private Task RecordVideoAsync() => CaptureAsync(mediaCaptureService.CaptureVideoAsync);

    private async Task CaptureAsync(Func<Task<CapturedMedia?>> capture)
    {
        try
        {
            var captured = await capture();
            if (captured is null)
            {
                return;
            }

            if (Media is not null)
            {
                mediaCaptureService.Delete(Media);
            }

            Media = captured;

            if (
                Location is null
                || captured.CapturedAtUtc - Location.TimestampUtc.UtcDateTime
                    > TimeSpan.FromMinutes(2)
            )
            {
                await LoadLocationAsync(allowCached: true);
            }
        }
        catch (MediaCaptureException ex)
        {
            if (
                ex.CanOpenSettings
                && await Shell.Current.DisplayAlertAsync(
                    "Aparat",
                    ex.Message,
                    "Otwórz ustawienia",
                    "Anuluj"
                )
            )
            {
                AppInfo.Current.ShowSettingsUI();
            }
            else if (!ex.CanOpenSettings)
            {
                await Shell.Current.DisplayAlertAsync("Aparat", ex.Message, "OK");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Aparat: nieoczekiwany błąd: {ex}");
            await Shell.Current.DisplayAlertAsync(
                "Aparat",
                "Nie udało się dodać zdjęcia ani nagrania. Spróbuj ponownie.",
                "OK"
            );
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditMedia))]
    private void RemoveMedia()
    {
        if (Media is null)
            return;

        mediaCaptureService.Delete(Media);
        Media = null;
    }

    public string? LocationWarning =>
        Location switch
        {
            null => null,
            { IsFromMockProvider: true } =>
                "Uwaga: lokalizacja pochodzi z aplikacji symulującej GPS.",
            { AccuracyMeters: > 100 } =>
                "Niska dokładność. Czy nadano tylko przybliżoną lokalizację?",
            _ => null,
        };

    public bool HasLocationWarning => LocationWarning is not null;

    private bool CanSubmit() => Media is not null && Location is not null && !IsSubmitting;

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

            if (
                ex.CanOpenSettings
                && await Shell.Current.DisplayAlertAsync(
                    "Brak uprawnienia",
                    ex.Message,
                    "Otwórz ustawienia",
                    "Anuluj"
                )
            )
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
        var media = Media!;
        var location = Location!;

        var metadata = new CreateReportMetadata(
            ClientReportId: clientReportId,
            CapturedAtUtc: media.CapturedAtUtc,
            Latitude: location.Latitude,
            Longitude: location.Longitude,
            GpsAccuracyMeters: location.AccuracyMeters,
            AltitudeMeters: location.AltitudeMeters,
            LocationTimestampUtc: location.TimestampUtc.UtcDateTime,
            LocationFromMockProvider: location.IsFromMockProvider,
            Description: string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            MediaSha256: media.Sha256,
            MediaDurationSeconds: media.Duration?.TotalSeconds,
            DeviceModel: DeviceInfo.Current.Model,
            AppVersion: AppInfo.Current.VersionString
        );

        IsSubmitting = true;
        UploadProgress = 0;
        try
        {
            var progress = new Progress<double>(p => UploadProgress = p);
            var result = await reportsApi.SubmitAsync(
                metadata,
                media,
                progress,
                CancellationToken.None
            );

            mediaCaptureService.Delete(media);
            Media = null;
            Description = null;

            await Shell.Current.DisplayAlertAsync(
                "Zgłoszenie wysłane",
                result.AlreadyExisted
                    ? $"To zgłoszenie zostało już wcześniej przyjęte (nr {result.Id})."
                    : $"Dziękujemy! Zgłoszenie nr {result.Id} zostało przyjęte.",
                "OK"
            );

            await Shell.Current.GoToAsync("//main/mine");
        }
        catch (ReportSubmitException ex)
        {
            await Shell.Current.DisplayAlertAsync("Nie wysłano", ex.Message, "OK");
        }
        finally
        {
            IsSubmitting = false;
        }
    }
}
