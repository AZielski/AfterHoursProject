namespace Zaliczenie.Mobile.Pages;

public partial class NewReportPage : ContentPage
{
    public NewReportPage(NewReportPageModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}
