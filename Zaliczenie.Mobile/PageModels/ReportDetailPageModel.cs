using CommunityToolkit.Mvvm.ComponentModel;
using Zaliczenie.Mobile.Models;

namespace Zaliczenie.Mobile.PageModels;

public partial class ReportDetailPageModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    public partial ReportListItem? Report { get; set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && long.TryParse(value?.ToString(), out var id))
        {
            Report = SampleReports.All.FirstOrDefault(r => r.Id == id);
        }
    }
}
