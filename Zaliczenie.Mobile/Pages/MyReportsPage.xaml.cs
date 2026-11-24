namespace Zaliczenie.Mobile.Pages;

public partial class MyReportsPage : ContentPage
{
    public MyReportsPage(MyReportsPageModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}
