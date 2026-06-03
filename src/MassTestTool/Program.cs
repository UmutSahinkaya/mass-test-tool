using MassTestTool.Components;
using MassTestTool.Hubs;
using MassTestTool.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// MASS Test Tool services
builder.Services.AddSingleton<MqttLogService>();
builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    return new MqttConnectionService(
        config["Mqtt:Host"] ?? "localhost",
        int.Parse(config["Mqtt:Port"] ?? "1883"),
        config["Mqtt:ClientId"] ?? "mass-test-tool",
        config["Mqtt:Prefix"] ?? "mass");
});
builder.Services.AddSignalR();

builder.Services.AddSingleton<ScenarioService>();
builder.Services.AddSingleton<TestRunnerService>(sp =>
{
    var mqtt = sp.GetRequiredService<MqttConnectionService>();
    var log = sp.GetRequiredService<MqttLogService>();
    return new TestRunnerService(mqtt, log);
});

builder.Services.AddHostedService<MqttBackgroundService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapHub<TestHub>("/testhub");

app.Run();
