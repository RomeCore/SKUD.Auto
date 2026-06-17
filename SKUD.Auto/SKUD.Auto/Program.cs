using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Services;
using SKUD.Auto.Services.Detection;
using SKUD.Auto.Gate;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

// Cookie-аутентификация
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "SKUD.Auto.Cookies";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(24);
        options.SlidingExpiration = true;
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/access-denied";
    });
builder.Services.AddAuthorization();

// API Controllers
builder.Services.AddControllers();

// Gate controllers
builder.Services.Configure<GateControllersOptions>(
    builder.Configuration.GetSection(GateControllersOptions.SectionName));
builder.Services.AddSingleton<GateControllerFactory>();

// Add Entity Framework Core with PostgreSQL
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Add services
builder.Services.AddSingleton<SKUD.Auto.Detection.IPlateDetector, SKUD.Auto.Detection.PlateDetector>();
builder.Services.AddSingleton<SKUD.Auto.Detection.IPlateRecognizer, SKUD.Auto.Detection.PlateRecognizer>();
builder.Services.AddScoped<DetectionPipelineService>();
builder.Services.AddSingleton<CameraStreamBackgroundService>();
builder.Services.AddHostedService<CameraStreamBackgroundService>(sp => sp.GetRequiredService<CameraStreamBackgroundService>());
builder.Services.AddSingleton<MonitoringStateService>();

builder.Services.AddScoped<IPasswordHashingService, PasswordHashingService>();
builder.Services.AddScoped<ICameraService, CameraService>();
builder.Services.AddScoped<ICheckpointService, CheckpointService>();
builder.Services.AddScoped<IOwnerService, OwnerService>();
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddScoped<IAccessRuleService, AccessRuleService>();
builder.Services.AddScoped<IJournalService, JournalService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();

    // Apply migrations automatically in development
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapRazorComponents<SKUD.Auto.Components.App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(SKUD.Auto.Client._Imports).Assembly);

app.Run();
