using Zaliczenie.BaseStation;
using Zaliczenie.BaseStation.Drivers;
using Zaliczenie.BaseStation.Simulation;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<StationOptions>(builder.Configuration.GetSection("Station"));

var secret =
    builder.Configuration["Iot:MasterKey"]
    ?? throw new InvalidOperationException(
        "Brak Iot:MasterKey — ustaw parametr iot-master-key w AppHost."
    );

builder.Services.AddSingleton(new StationKeys(secret));
builder.Services.AddSingleton<FaultSimulator>();
builder.Services.AddSingleton<DriverRegistry>();
builder.Services.AddSingleton<FlightScenario>();

builder.Services.AddHttpClient<IotUplinkClient>(client =>
    client.BaseAddress = new Uri("https+http://apiservice")
);
builder.Services.AddHostedService<StationWorker>();

await builder.Build().RunAsync();
