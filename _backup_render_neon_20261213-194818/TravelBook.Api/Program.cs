using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Resend;
using TravelBook.Api.Data;
using TravelBook.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Controllers
builder.Services.AddControllers();

// OpenAPI
builder.Services.AddOpenApi();

// ================================================
// SERVER DATABASE
// ================================================

var connectionString =
    builder.Configuration.GetConnectionString("ServerDatabase")
    ?? throw new InvalidOperationException(
        "Connection string 'ServerDatabase' was not found.");

builder.Services.AddDbContext<ServerDbContext>(options =>
{
    options.UseSqlite(connectionString);
});

// ================================================
// JWT AUTHENTICATION
// ================================================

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
                        Encoding.UTF8.GetBytes(
                            jwtSigningKey)),

                ValidateLifetime = true,

                ClockSkew =
                    TimeSpan.FromSeconds(30)
            };
    });


builder.Services.AddAuthorization();

// ================================================
// RESEND
// ================================================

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

// ================================================
// TRAVELBOOK SERVICES
// ================================================

builder.Services.AddScoped<OtpService>();
builder.Services.AddScoped<ResendEmailService>();

builder.Services.AddSingleton<RefreshTokenService>();
builder.Services.AddSingleton<JwtTokenService>();

// ================================================
// BUILD APPLICATION
// ================================================

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();