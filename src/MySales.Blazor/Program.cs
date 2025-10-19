using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MySales.Blazor;
using MySales.Blazor.Services; // <-- so AddScoped<AuthService>() compiles

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");

var apiBase = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5071";
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBase) });
builder.Services.AddScoped<AuthService>();  // <-- registered

await builder.Build().RunAsync();
