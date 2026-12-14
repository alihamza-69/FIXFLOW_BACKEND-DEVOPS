using FixFlow.SharedUI.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace FixFlow.Web;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        var configuredBaseUrl = builder.Configuration["ApiBaseUrl"];
        var apiBaseUri = !string.IsNullOrWhiteSpace(configuredBaseUrl)
            ? new Uri(configuredBaseUrl)
            : new Uri("http://localhost:5080/");

        builder.Services.AddAuthorizationCore();
        builder.Services.AddSingleton<FixFlowSessionState>();
        builder.Services.AddScoped<AuthenticationStateProvider, FixFlowAuthStateProvider>();
        builder.Services.AddSingleton(sp => new FixFlowRealtimeClient(
            sp.GetRequiredService<FixFlowSessionState>(),
            apiBaseUri));

        builder.Services.AddHttpClient<IFixFlowApiClient, FixFlowApiClient>(client =>
        {
            client.BaseAddress = apiBaseUri;
        });

        await builder.Build().RunAsync();
    }
}
