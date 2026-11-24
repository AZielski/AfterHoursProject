namespace Zaliczenie.Mobile.Pages;

public partial class ReportDetailPage : ContentPage
{
    public ReportDetailPage(ReportDetailPageModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}
