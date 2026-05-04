using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using WaferHeatmap.Core;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<WaferHeatmap.App>("#app");
builder.Services.AddScoped<WaferDataStore>();

await builder.Build().RunAsync();
