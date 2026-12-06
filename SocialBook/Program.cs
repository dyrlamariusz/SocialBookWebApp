using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddSignalR();

builder.Services.AddScoped<CustomAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(provider => provider.GetRequiredService<CustomAuthenticationStateProvider>());

builder.Services.AddAuthorizationCore();

// Backend URLs come from configuration (appsettings.json / environment variables in docker-compose).
// Each service attaches the user's JWT from ProtectedLocalStorage before calling an API.
Uri ApiUrl(ApiService service) => new(new Uri(ApiHealthChecker.GetBaseUrl(builder.Configuration, service)), "api/");

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = ApiUrl(ApiService.Identity) });
builder.Services.AddScoped<ProtectedLocalStorage>();

builder.Services.AddHttpClient();
builder.Services.AddSingleton<ApiHealthChecker>();
builder.Services.AddHttpClient<IdentityService>(client => client.BaseAddress = ApiUrl(ApiService.Identity));
builder.Services.AddHttpClient<PeopleService>(client => client.BaseAddress = ApiUrl(ApiService.People));
builder.Services.AddHttpClient<PostService>(client => client.BaseAddress = ApiUrl(ApiService.Post));

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();

app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

app.Run();
