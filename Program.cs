using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication;
using MotoMobiNardo.Models;
using MotoMobiNardo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Data;
using Npgsql;
using System.Globalization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    var messages = options.ModelBindingMessageProvider;
    messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"La valeur « {value} » est invalide pour {field}.");
    messages.SetValueMustBeANumberAccessor(field => $"Saisissez un nombre pour {field}.");
    messages.SetValueMustNotBeNullAccessor(_ => "Ce champ est obligatoire.");
});
builder.Services.AddRateLimiter(options =>
{
    foreach (var policy in new[] { "customer-inquiries", "account-registration" })
    options.AddPolicy(policy, context =>
    {
        var remoteIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            remoteIp,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});
var demoMode = string.Equals(builder.Configuration["MOBI_NARDO_DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase);
var postgresConnection = builder.Configuration["DATABASE_URL"]
    ?? builder.Configuration["POSTGRES_URL"]
    ?? builder.Configuration.GetConnectionString("Postgres");
var runningOnVercel = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VERCEL"));
if (runningOnVercel && string.IsNullOrWhiteSpace(postgresConnection))
    throw new InvalidOperationException("Configure a durable PostgreSQL DATABASE_URL integration before deploying this app to Vercel.");

if (!string.IsNullOrWhiteSpace(postgresConnection))
{
    var connectionString = NormalizePostgresConnectionString(postgresConnection);
    builder.Services.AddDbContext<PostgresMotoMobiDbContext>(options => options.UseNpgsql(connectionString));
    builder.Services.AddScoped<MotoMobiDbContext>(services => services.GetRequiredService<PostgresMotoMobiDbContext>());
    builder.Services.AddDataProtection().PersistKeysToDbContext<PostgresMotoMobiDbContext>();
}
else
{
    var configuredDatabaseDirectory = Environment.GetEnvironmentVariable("MOBI_NARDO_DATA_PATH");
    var databaseDirectory = string.IsNullOrWhiteSpace(configuredDatabaseDirectory)
        ? Path.Combine(builder.Environment.ContentRootPath, "App_Data")
        : Path.GetFullPath(configuredDatabaseDirectory);
    if (demoMode && !string.Equals(Path.GetFileName(databaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "mobi-nardo-demo", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Demo mode requires a separate data directory named 'mobi-nardo-demo'. Use tools/Start-Demo.ps1 so demo records cannot mix with live data.");
    Directory.CreateDirectory(databaseDirectory);
    var databasePath = Path.Combine(databaseDirectory, "moto-mobi-nardo.db");
    builder.Services.AddDbContext<MotoMobiDbContext>(options =>
        options.UseSqlite($"Data Source={databasePath};Foreign Keys=True;"));
}
builder.Services.AddIdentity<Utilisateur, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 12;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
    .AddEntityFrameworkStores<MotoMobiNardo.Data.MotoMobiDbContext>()
    .AddClaimsPrincipalFactory<AccountPrincipalFactory>()
    .AddErrorDescriber<FrenchIdentityErrors>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = appEnvironmentIsDevelopment(builder.Environment)
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events.OnValidatePrincipal = async context =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);
        if (context.Principal?.Identity?.IsAuthenticated != true) return;
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<Utilisateur>>();
        var user = await userManager.GetUserAsync(context.Principal);
        var stampType = context.HttpContext.RequestServices.GetRequiredService<IOptions<IdentityOptions>>()
            .Value.ClaimsIdentity.SecurityStampClaimType;
        if (user is { IsActive: true } && user.SecurityStamp == context.Principal.FindFirstValue(stampType) &&
            context.Principal.IsInRole(user is Administrateur ? AccountRoles.Admin : AccountRoles.Customer))
            return;
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
    };
});
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireRole(AccountRoles.Admin).Build());

PdfSharp.Fonts.GlobalFontSettings.FontResolver = new InvoicePdf.FontResolver();
var app = builder.Build();

using (var scope = app.Services.CreateScope())
    DealershipSeed.Initialize(scope.ServiceProvider.GetRequiredService<MotoMobiDbContext>(), builder.Configuration, demoMode);

// Configure the HTTP request pipeline.
var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeaders.KnownIPNetworks.Clear();
forwardedHeaders.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeaders);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.MapGet("/health", () => Results.Json(new { status = "ok" })).AllowAnonymous();

app.UseStaticFiles();
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("fr-MA")
    .AddSupportedCultures("fr-MA")
    .AddSupportedUICultures("fr-MA"));
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Showroom}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapFallback(() => Results.NotFound()).AllowAnonymous();


app.Run();

static bool appEnvironmentIsDevelopment(IWebHostEnvironment environment) => environment.IsDevelopment();

static string NormalizePostgresConnectionString(string value)
{
    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
        (uri.Scheme != "postgres" && uri.Scheme != "postgresql"))
        return value;

    var separator = uri.UserInfo.IndexOf(':');
    var username = separator < 0 ? uri.UserInfo : uri.UserInfo[..separator];
    var password = separator < 0 ? "" : uri.UserInfo[(separator + 1)..];
    var settings = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
        Username = Uri.UnescapeDataString(username),
        Password = Uri.UnescapeDataString(password),
        SslMode = SslMode.Require,
        Timeout = 15,
        CommandTimeout = 30,
        MaxPoolSize = 5
    };
    return settings.ConnectionString;
}
