using CommandBattle.Online;
using CommandBattle.Server.MagicOnion;
using CommandBattle.Scenarios;
using Cysharp.Runtime.Multicast;
using Cysharp.Runtime.Multicast.InMemory;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using MagicOnion.Server;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

var persistencePath = builder.Configuration["persistence"];
var scenarioDirectory = ResolveDirectory(builder.Configuration["scenario-dir"] ?? builder.Configuration["scenarioDirectory"]);
if (string.IsNullOrWhiteSpace(persistencePath))
{
    builder.Services.AddSingleton<OnlineBattleApplication>();
}
else
{
    builder.Services.AddSingleton<IOnlineBattleRepository>(_ =>
        new FileBackedOnlineBattleRepository(
            Path.Combine(persistencePath, "battles"),
            new BattleScenarioSource(scenarioDirectory).CreateRulesRegistry()));
    builder.Services.AddSingleton<IIdempotencyStore>(_ =>
        new FileBackedIdempotencyStore(Path.Combine(persistencePath, "idempotency.json")));
    builder.Services.AddSingleton(serviceProvider =>
        new OnlineBattleApplication(
            serviceProvider.GetRequiredService<IOnlineBattleRepository>(),
            serviceProvider.GetRequiredService<IIdempotencyStore>()));
}
builder.Services.AddSingleton<IMulticastGroupProvider, InMemoryGroupProvider>();
builder.Services.AddSingleton(new BattleScenarioSource(scenarioDirectory));
builder.Services.AddSingleton<IOnlineBattleDefinitionFactory, ScenarioOnlineBattleDefinitionFactory>();
builder.Services.AddSingleton<OnlinePlatformApplication>();
builder.Services.AddSingleton<BattleHubPushService>();
builder.Services.AddMagicOnion();

var app = builder.Build();

app.MapGet("/", () => string.IsNullOrWhiteSpace(persistencePath)
    ? "CommandBattle MagicOnion server"
    : $"CommandBattle MagicOnion server (persistence: {persistencePath})");
app.MapMagicOnionService();

app.Run();

static string? ResolveDirectory(string? path)
{
    if (string.IsNullOrWhiteSpace(path))
    {
        return null;
    }

    if (Directory.Exists(path))
    {
        return Path.GetFullPath(path);
    }

    if (Path.IsPathRooted(path))
    {
        return path;
    }

    var current = Directory.GetCurrentDirectory();
    while (!string.IsNullOrWhiteSpace(current))
    {
        var candidate = Path.Combine(current, path);
        if (Directory.Exists(candidate))
        {
            return Path.GetFullPath(candidate);
        }

        current = Directory.GetParent(current)?.FullName;
    }

    return path;
}
