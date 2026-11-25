using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Zaliczenie.Mobile.Platforms.Android;

[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(
    [Intent.ActionView],
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = "zaliczenie",
    DataHost = "callback"
)]
[IntentFilter(
    [Intent.ActionView],
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = "zaliczenie",
    DataHost = "logout"
)]
public class WebAuthenticationCallbackActivity : WebAuthenticatorCallbackActivity { }
