using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zaliczenie.Mobile.Exceptions;
using Zaliczenie.Mobile.Services.Auth;

namespace Zaliczenie.Mobile.PageModels;

public partial class LoginPageModel(OidcAuthService auth) : ObservableObject
{
    private bool restoreAttempted;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; set; }

    public bool HasError => ErrorMessage is not null;

    [RelayCommand]
    private async Task AppearingAsync()
    {
        if (restoreAttempted)
        {
            return;
        }

        restoreAttempted = true;

        IsBusy = true;
        try
        {
            if (await auth.TryRestoreAsync())
            {
                await GoToMainAsync();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        ErrorMessage = null;
        IsBusy = true;

        try
        {
            if (await auth.LoginAsync())
            {
                await GoToMainAsync();
            }
        }
        catch (AuthException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorMessage =
                $"Nie udało się połączyć z serwerem logowania. ({ex.GetType().Name}: {ex.Message})";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static Task GoToMainAsync()
    {
        return Shell.Current.GoToAsync("//main/new");
    }
}
