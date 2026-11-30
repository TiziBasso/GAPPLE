using Blazored.LocalStorage;
using Blazored.SessionStorage;
using GAPPLE.Client;
using GAPPLE.Client.Extensiones;
using GAPPLE.Client.Helpers;
using GAPPLE.Client.Services;
using GAPPLE.Client.Tools;
using GAPPLE.Shared.Model;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Radzen;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress), Timeout = TimeSpan.FromDays(2) });

builder.Services.AddBlazoredLocalStorage();

Services(builder.Services);

builder.Services.AddRadzenComponents();

await builder.Build().RunAsync();

static void Services(IServiceCollection services)
{
    services.AddBlazoredSessionStorage();
    services.AddScoped<AuthenticationStateProvider, AutenticacionExtension>();
    services.AddAuthorizationCore();
    services.AddSingleton<ParametrosDeConsulta>();
    services.AddScoped<OfertasService>();
    services.AddScoped<SeguridadService>();
    services.AddScoped<DialogService>();
    services.AddScoped<RadzenDialogService>();
    services.AddScoped<ProductosService>();
    services.AddScoped<ToolsHelpers>();
    services.AddScoped<ClientesService>();
    services.AddScoped<VendedoresPorClienteService>();
    services.AddScoped<ListasPrecioService>();
    services.AddScoped<NotasPedidoService>();
    services.AddScoped<RadzenCustom>();
    services.AddScoped<OrdenesService>();
    services.AddScoped<IJSFunction, JSFunction>();
    services.AddScoped<IJSFunctionRadzen, JSFunctionRadzen>();
    services.AddSingleton<SesionDTO>();
    services.AddSingleton<SignalRService>();
    services.AddScoped<DepositosService>();
    services.AddScoped<ToolsService>();
    services.AddScoped<MotivosService>();
    services.AddScoped<ComprobantesService>();
    services.AddScoped<AcuerdosService>();
    services.AddScoped<ProgressBarService>();
    services.AddScoped<FileService>();
    services.AddScoped<ReclamosService>();
    services.AddScoped<BackupService>();
    services.AddScoped<StockService>();
    services.AddScoped<ExpedicionEnviosService>();
}