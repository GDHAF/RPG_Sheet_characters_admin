using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RPG_Sheet_characters_admin.Models;
using System.Data.Common;
using System.IO;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(
        new DirectoryInfo("/app/keys"))
    .SetApplicationName("RPG_Sheet_characters_admin");

// MVC
builder.Services.AddControllersWithViews();

// Banco de dados
var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");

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
    });

var app = builder.Build();

// Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto
});

if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Login}/{id?}");

app.Run();

static string NormalizePostgresConnectionString(string rawConnectionString)
{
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
            SslMode = SslMode.Require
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
        csb.SslMode = SslMode.Require;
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