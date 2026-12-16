using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Resend;
using TravelBook.Api.Data;
using TravelBook.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var renderPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(renderPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{renderPort}");
}

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString =
    builder.Configuration.GetConnectionString("ServerDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'ServerDatabase' was not found.");

var useSqlite =
    connectionString.TrimStart().StartsWith(
        "Data Source=",
        StringComparison.OrdinalIgnoreCase);

if (!builder.Environment.IsDevelopment() && useSqlite)
{
    throw new InvalidOperationException(
        "Production requires PostgreSQL. Set ConnectionStrings__ServerDatabase to the Neon Npgsql connection string.");
}

builder.Services.AddDbContext<ServerDbContext>(options =>
{
    if (useSqlite)
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseNpgsql(
            connectionString,
            npgsqlOptions =>
                npgsqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(10),
                    errorCodesToAdd: null));
    }
});

var jwtIssuer =
    builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "Jwt:Issuer is not configured.");

var jwtAudience =
    builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "Jwt:Audience is not configured.");

var jwtSigningKey =
    builder.Configuration["Jwt:SigningKey"];

if (string.IsNullOrWhiteSpace(jwtSigningKey))
{
    throw new InvalidOperationException(
        "Jwt:SigningKey is not configured.");
}

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,
                ValidateAudience = true,
                ValidAudience = jwtAudience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSigningKey)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };
    });

builder.Services.AddAuthorization();

var resendApiToken = builder.Configuration["Resend:ApiToken"];

if (string.IsNullOrWhiteSpace(resendApiToken))
{
    throw new InvalidOperationException(
        "Resend API token is not configured.");
}

builder.Services.AddOptions();
builder.Services.AddHttpClient<ResendClient>();
builder.Services.Configure<ResendClientOptions>(options =>
{
    options.ApiToken = resendApiToken;
});
builder.Services.AddTransient<IResend, ResendClient>();

builder.Services.AddScoped<OtpService>();
builder.Services.AddScoped<ResendEmailService>();
builder.Services.AddSingleton<RefreshTokenService>();
builder.Services.AddSingleton<JwtTokenService>();

var app = builder.Build();

if (app.Environment.IsProduction() &&
    string.Equals(app.Configuration["Database:Bootstrap"], "true", StringComparison.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ServerDbContext>();

    await db.Database.OpenConnectionAsync();
    using var command = db.Database.GetDbConnection().CreateCommand();
    command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE';";
    var tableCount = Convert.ToInt32(await command.ExecuteScalarAsync());
    await db.Database.CloseConnectionAsync();

    if (tableCount == 0)
    {
        await db.Database.EnsureCreatedAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseHttpsRedirection();
}

using (var scope = app.Services.CreateScope())
{
    var dbContext =
        scope.ServiceProvider.GetRequiredService<ServerDbContext>();

    await dbContext.Database.EnsureCreatedAsync();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
