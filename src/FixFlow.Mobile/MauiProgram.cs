using FixFlow.Application.Interfaces;
using FixFlow.Mobile.Services;
using FixFlow.SharedUI.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging;

namespace FixFlow.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var apiBaseUrl = DeviceInfo.Platform == DevicePlatform.Android
            ? "http://10.0.2.2:5080/"
            : "http://localhost:5080/";
        var apiBaseUri = new Uri(apiBaseUrl);

        builder.Services.AddAuthorizationCore();
        builder.Services.AddSingleton<ILocalOfflineStore>(_ => new SqliteLocalOfflineStore());
        builder.Services.AddSingleton<FixFlowSessionState>();
        builder.Services.AddScoped<AuthenticationStateProvider, FixFlowAuthStateProvider>();
        builder.Services.AddSingleton(sp => new FixFlowRealtimeClient(
            sp.GetRequiredService<FixFlowSessionState>(),
            apiBaseUri));

        builder.Services.AddHttpClient<IFixFlowApiClient, FixFlowApiClient>(client =>
        {
            client.BaseAddress = apiBaseUri;
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        return builder.Build();
    }
}
