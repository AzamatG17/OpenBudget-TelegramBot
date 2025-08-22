using Microsoft.EntityFrameworkCore;
using TelegramVotingBot;
using TelegramVotingBot.Data;
using TelegramVotingBot.Interfaces;
using TelegramVotingBot.Options;
using TelegramVotingBot.Repositories;
using TelegramVotingBot.Services;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker>();

builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection(TelegramOptions.Telegram));
builder.Services.AddSingleton<UserSessionService>();
builder.Services.AddSingleton<IExternalApiService, ExternalApiService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

var host = builder.Build();
host.Run();