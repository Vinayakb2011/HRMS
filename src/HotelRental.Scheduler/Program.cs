using HotelRental.Application;
using HotelRental.Application.Abstractions;
using HotelRental.Infrastructure;
using HotelRental.Scheduler;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options => options.ServiceName = "HotelRental Scheduler");
builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "HotelRental.Scheduler"));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddScoped<SystemCurrentUser>();
builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<SystemCurrentUser>());
builder.Services.AddHostedService<SchedulerWorker>();

var host = builder.Build();
host.Run();
