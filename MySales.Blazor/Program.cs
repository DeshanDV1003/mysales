using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

// Add the missing using directive for WebAssemblyHostBuilder


var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

var apiBase = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5071";
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBase) });
builder.Services.AddScoped<AuthService>();

await builder.Build().RunAsync();

internal class AuthService
{
}