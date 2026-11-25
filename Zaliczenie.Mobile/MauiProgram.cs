using CommunityToolkit.Maui;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Syncfusion.Maui.Toolkit.Hosting;
using Zaliczenie.Mobile.Services.Auth;
using Zaliczenie.Mobile.Services.Handlers;
using Zaliczenie.Mobile.Services.Interfaces;

namespace Zaliczenie.Mobile
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .ConfigureSyncfusionToolkit()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                    fonts.AddFont("SegoeUI-Semibold.ttf", "SegoeSemibold");
                    fonts.AddFont("FluentSystemIcons-Regular.ttf", FluentUI.FontFamily);
                });

#if DEBUG
            builder.Logging.AddDebug();
            builder.Services.AddLogging(configure => configure.AddDebug());
#endif
            builder.AddServiceDefaults();

            builder
                .Services.AddHttpClient<DroneApiClient>(c =>
                {
                    c.BaseAddress = new Uri("https+http://apiservice");
                })
                .AddHttpMessageHandler<UserSessionHandler>();

            builder
                .Services.AddHttpClient<ReportsApiClient>(client =>
                {
                    client.BaseAddress = new Uri("https+http://apiservice");
                    client.Timeout = Timeout.InfiniteTimeSpan;
                })
                .AddHttpMessageHandler<UserSessionHandler>()
                .ConfigureAdditionalHttpMessageHandlers(
                    (handlers, _) =>
                    {
                        for (var i = handlers.Count - 1; i >= 0; i--)
                        {
                            if (handlers[i] is ResilienceHandler)
                            {
                                handlers.RemoveAt(i);
                            }
                        }
                    }
                )
                .AddStandardResilienceHandler(options =>
                {
                    options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(2);
                    options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(3);
                    options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(4);
                    options.Retry.DisableForUnsafeHttpMethods();
                });

            builder.Services.AddSingleton<NewReportPageModel>();
            builder.Services.AddSingleton<NewReportPage>();
            builder.Services.AddSingleton<MyReportsPageModel>();
            builder.Services.AddSingleton<MyReportsPage>();
            builder.Services.AddSingleton(Geolocation.Default);
            builder.Services.AddSingleton<ILocationService, LocationService>();
            builder.Services.AddSingleton(MediaPicker.Default);
            builder.Services.AddSingleton<IMediaCaptureService, MediaCaptureService>();
            builder.Services.AddSingleton<OidcAuthService>();
            builder.Services.AddSingleton<IUserSession>(sp =>
                sp.GetRequiredService<OidcAuthService>()
            );

            builder.Services.AddSingleton<AppShell>();
            builder.Services.AddSingleton<LoginPageModel>();
            builder.Services.AddSingleton<LoginPage>();
            builder.Services.AddSingleton<AccountPageModel>();
            builder.Services.AddSingleton<AccountPage>();

            builder.Services.AddTransient<UserSessionHandler>();
            builder.Services.AddTransient<DiagnosticsPage>();

            builder.Services.AddTransientWithShellRoute<ReportDetailPage, ReportDetailPageModel>(
                "report"
            );

            return builder.Build();
        }
    }
}
