using Zaliczenie.Mobile.Services;

namespace Zaliczenie.Mobile.Pages;

public partial class DiagnosticsPage : ContentPage
{
    private readonly DroneApiClient api;

    public DiagnosticsPage(DroneApiClient api)
    {
        InitializeComponent();
        this.api = api;
    }

    private async void OnPingClicked(object? sender, EventArgs e)
    {
        PingButton.IsEnabled = false;
        Busy.IsRunning = true;
        try
        {
            ResultLabel.Text = await api.PingAsync();
        }
        catch (Exception ex)
        {
            ResultLabel.Text = $"Błąd: {ex.GetType().Name}\n{ex.Message}";
        }
        finally
        {
            PingButton.IsEnabled = true;
            Busy.IsRunning = false;
        }
    }
}
