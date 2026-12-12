using EnergySim.Messaging;
using EnergySim.Persistence;
using InfluxDB.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

HostApplicationBuilderSettings hostSettings = new HostApplicationBuilderSettings();
hostSettings.Args = args;
hostSettings.ContentRootPath = AppContext.BaseDirectory; // appsettings.json next to the dll, not the current folder
HostApplicationBuilder builder = Host.CreateApplicationBuilder(hostSettings);

RabbitOptions rabbit;
InfluxOptions influx;
try
{
    rabbit = RabbitOptions.load(builder.Configuration);
    influx = InfluxOptions.load(builder.Configuration);
}
catch (InvalidOperationException exception)
{
    await Console.Error.WriteLineAsync("error: " + exception.Message);
    return 2;
}

builder.Services.AddSingleton(rabbit);
builder.Services.AddSingleton(influx);
builder.Services.AddSingleton(new InfluxDBClient(influx.Url, influx.Token));
builder.Services.AddHostedService<PersistenceWorker>();

using IHost host = builder.Build();
await host.RunAsync(); // Ctrl+C and SIGTERM stop cleanly
return 0;
