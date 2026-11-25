using Zaliczenie.Mobile.Services.Auth;

namespace Zaliczenie.Mobile;

public partial class AppShell : Shell
{
    public AppShell(OidcAuthService auth)
    {
        InitializeComponent();

        auth.SessionEnded += (_, _) =>
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await DisplayAlertAsync("Sesja wygasła", "Zaloguj się ponownie.", "OK");
                await GoToAsync("//login");
            });
    }
}
