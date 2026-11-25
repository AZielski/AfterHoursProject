using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Mobile.Services.Auth;

namespace Zaliczenie.Mobile.PageModels;

public partial class AccountPageModel(OidcAuthService auth, DroneApiClient api) : ObservableObject
{
    public string DisplayName => auth.DisplayName ?? "(nieznany użytkownik)";

    [ObservableProperty]
    public partial string? ApiResult { get; set; }

    [RelayCommand]
    private void Appearing() => OnPropertyChanged(nameof(DisplayName));

    [RelayCommand]
    private async Task CheckApiAsync()
    {
        try
        {
            ApiResult = await api.GetMeRawAsync();
        }
        catch (Exception ex)
        {
            ApiResult = $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (
            !await Shell.Current.DisplayAlertAsync(
                "Wylogowanie",
                "Czy na pewno chcesz się wylogować?",
                "Wyloguj",
                "Anuluj"
            )
        )
        {
            return;
        }

        await auth.LogoutAsync();
        ApiResult = null;
        await Shell.Current.GoToAsync("//login");
    }
}
