namespace Zaliczenie.Mobile.Pages;

public partial class ReportDetailPage : ContentPage
{
    public ReportDetailPage(ReportDetailPage model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}
