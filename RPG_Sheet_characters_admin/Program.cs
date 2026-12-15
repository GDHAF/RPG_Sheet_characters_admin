using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RPG_Sheet_characters_admin.Models;
using System.Data.Common;
using System.IO;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);


var keysPath = Directory.Exists("/app")
    ? "/app/keys"
    : Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(
        new DirectoryInfo(keysPath))
    .SetApplicationName("RPG_Sheet_characters_admin");

// MVC
builder.Services.AddControllersWithViews();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// Banco de dados
var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(rawConnectionString))
{
    rawConnectionString = Environment.GetEnvironmentVariable("DATABASE_URL");
}

if (string.IsNullOrWhiteSpace(rawConnectionString))
{
    throw new InvalidOperationException(
        "A connection string 'DefaultConnection' não foi encontrada."
    );
}

var connectionString = NormalizePostgresConnectionString(rawConnectionString);

builder.Services.AddDbContext<ScareContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null)));

// Autenticação
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login/Login";
        options.AccessDeniedPath = "/Login/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    });

var app = builder.Build();

var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

// Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Login/Error");
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    context.Response.Headers.TryAdd(
        "Content-Security-Policy",
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data:; " +
        "object-src 'none'; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self';");
    await next();
});

app.UseStaticFiles();

app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Login}/{id?}");

app.Run();

static string NormalizePostgresConnectionString(string rawConnectionString)
{
    rawConnectionString = rawConnectionString.Trim();

    if (rawConnectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        rawConnectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        var uri = new Uri(rawConnectionString);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty;
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
        var database = uri.AbsolutePath.TrimStart('/');

        var uriCsb = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = database,
            Username = username,
            Password = password,
            // Usa Prefer quando sslmode não é informado: negocia TLS quando suportado (externo) sem falhar em redes internas sem SSL.
            SslMode = SslMode.Prefer
        };

        var query = QueryHelpers.ParseQuery(uri.Query);
        if (query.TryGetValue("sslmode", out var sslModeValues) &&
            sslModeValues.FirstOrDefault() is string rawSslMode &&
            Enum.TryParse<SslMode>(NormalizeSslModeValue(rawSslMode), ignoreCase: true, out var parsedSslMode))
        {
            uriCsb.SslMode = parsedSslMode;
        }

        return uriCsb.ConnectionString;
    }

    var generic = new DbConnectionStringBuilder
    {
        ConnectionString = rawConnectionString
    };

    var csb = new NpgsqlConnectionStringBuilder();
    foreach (string key in generic.Keys)
    {
        var normalizedKey = key.Trim().ToLowerInvariant() switch
        {
            "server" => "Host",
            "user" or "uid" => "Username",
            "pwd" => "Password",
            "ssl-mode" or "sslmode" or "ssl mode" => "SSL Mode",
            _ => key
        };
        var value = generic[key];
        if (normalizedKey == "SSL Mode" && value is string sslValue)
        {
            value = NormalizeSslModeValue(sslValue);
        }
        csb[normalizedKey] = value;
    }

    if (!generic.ContainsKey("ssl mode") &&
        !generic.ContainsKey("sslmode") &&
        !generic.ContainsKey("ssl-mode") &&
        !string.Equals(csb.Host, "localhost", StringComparison.OrdinalIgnoreCase) &&
        csb.Host != "127.0.0.1")
    {
        csb.SslMode = SslMode.Prefer;
    }

    return csb.ConnectionString;

    static string NormalizeSslModeValue(string value) =>
        value.Trim().Replace("-", string.Empty).ToLowerInvariant() switch
        {
            "required" or "require" => "Require",
            "preferred" or "prefer" => "Prefer",
            "disabled" or "disable" => "Disable",
            "allow" => "Allow",
            "verifyca" => "VerifyCA",
            "verifyfull" => "VerifyFull",
            _ => value
        };
}