using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Zaliczenie.Contracts;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.PageModels;

public partial class ReportDetailPageModel(
    ReportsApiClient api,
    ILogger<ReportDetailPageModel> logger
) : ObservableObject, IQueryAttributable
{
    private long reportId;
    private MediaInfoDto? media;

    [ObservableProperty]
    public partial ReportListItem? Report { get; set; }

    [ObservableProperty]
    public partial string? ReceivedAtText { get; set; }

    [ObservableProperty]
    public partial string? AccuracyText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoto))]
    public partial ImageSource? Photo { get; set; }

    public bool HasPhoto => Photo is not null;

    [ObservableProperty]
    public partial bool HasVideo { get; set; }

    [ObservableProperty]
    public partial string? VideoText { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public bool HasError => ErrorMessage is not null;

    public ObservableCollection<StatusHistoryItem> History { get; } = [];

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && long.TryParse(value?.ToString(), out var id))
        {
            reportId = id;
            LoadCommand.Execute(null);
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            var dto = await api.GetDetailsAsync(reportId);

            Report = new ReportListItem
            {
                Id = dto.Id,
                ReportedAtUtc = dto.ReportedAtUtc,
                Status = ReportStatusExtensions.Parse(dto.Status),
                Latitude = dto.Latitude,
                Longitude = dto.Longitude,
                Description = dto.Description,
            };

            ReceivedAtText = dto.ReceivedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
            AccuracyText = dto.GpsAccuracyMeters is { } accuracy
                ? $"±{accuracy:F0} m"
                : "brak danych";

            History.Clear();

            foreach (var entry in dto.History)
            {
                History.Add(StatusHistoryItem.FromDto(entry));
            }

            media = dto.Media[0];
            HasVideo = media?.MediaType == "Video";
            VideoText = HasVideo
                ? $"Odtwórz nagranie ({media!.DurationSeconds:F0} s, {media.SizeBytes / 1024.0 / 1024.0:F1} MB)"
                : null;

            Photo = null;

            if (media?.MediaType == "Photo")
            {
                var bytes = await api.GetMediaBytesAsync(reportId, media.Id);
                Photo = ImageSource.FromStream(() => new MemoryStream(bytes));
            }
        }
        catch (ReportsApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Szczegóły zgłoszenia {Id}: nieoczekiwany błąd", reportId);
            ErrorMessage = "Nie udało się wczytać zgłoszenia.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task OpenVideoAsync()
    {
        if (media is null)
        {
            return;
        }

        try
        {
            var path = await api.DownloadMediaToCacheAsync(reportId, media.Id, media.MimeType);
            await Launcher.Default.OpenAsync(
                new OpenFileRequest("Nagranie zgłoszenia", new ReadOnlyFile(path))
            );
        }
        catch (ReportsApiException ex)
        {
            await Shell.Current.DisplayAlertAsync("Nagranie", ex.Message, "OK");
        }
    }
}
