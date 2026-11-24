using CommunityToolkit.Maui;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Syncfusion.Maui.Toolkit.Hosting;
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

            builder.Services.AddHttpClient<DroneApiClient>(c =>
            {
                c.BaseAddress = new Uri("https+http://apiservice");
            });

            builder.Services.AddSingleton<NewReportPageModel>();
            builder.Services.AddSingleton<NewReportPage>();
            builder.Services.AddSingleton<MyReportsPageModel>();
            builder.Services.AddSingleton<MyReportsPage>();
            builder.Services.AddSingleton(Geolocation.Default);
            builder.Services.AddSingleton<ILocationService, LocationService>();

            builder.Services.AddTransient<DiagnosticsPage>();

            builder.Services.AddTransientWithShellRoute<ReportDetailPage, ReportDetailPageModel>("report");

            return builder.Build();
        }
    }
}
