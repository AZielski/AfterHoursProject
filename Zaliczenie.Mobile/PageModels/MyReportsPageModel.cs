using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.PageModels;

public partial class MyReportsPageModel(ReportsApiClient api) : ObservableObject
{
    public ObservableCollection<ReportListItem> Reports { get; } = [];

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public bool HasError => ErrorMessage is not null;

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsRefreshing = true;
        ErrorMessage = null;

        try
        {
            var reports = await api.GetMineAsync();

            Reports.Clear();

            foreach (var dto in reports)
            {
                Reports.Add(ReportListItem.FromDto(dto));
            }
        }
        catch (ReportsApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private static Task OpenAsync(ReportListItem report)
    {
        return Shell.Current.GoToAsync($"report?id={report.Id}");
    }
}
