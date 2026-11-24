using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.PageModels;

public partial class MyReportsPageModel : ObservableObject
{
    public ObservableCollection<ReportListItem> Reports { get; } = [];

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsRefreshing = true;
            await Task.Delay(300);

            Reports.Clear();
            foreach (var report in SampleReports.All)
                Reports.Add(report);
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
