using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OrderSphere.Api.Auth;
using OrderSphere.Api.Endpoints;
using OrderSphere.Api.Health;
using OrderSphere.Api.Middleware;
using OrderSphere.Application;
using OrderSphere.Application.Common.Security;
using OrderSphere.Infrastructure;
using OrderSphere.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

// Configure High-Performance Built-in JSON Structured Logging (ready for log shippers / Kibana)
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    options.UseUtcTimestamp = true;
});

// 1. Register Clean Architecture Layers
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// 2. Register Authentication & Role-Based Authorization (JWT Bearer)
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("JWT configuration section 'Jwt' is missing.");

if (string.IsNullOrWhiteSpace(jwtOptions.SecretKey) || jwtOptions.SecretKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 characters long.");
}

builder.Services.AddSingleton<DemoUserStore>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep standard JWT claim names ("sub", "email", "role") without legacy SOAP URI remapping
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireAdmin", policy => policy.RequireRole("Admin"));
});

// 3. Health Checks verifying BOTH app liveness and real SQLite database connectivity
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("sqlite_database");

// 4. Error handling services (RFC 7807 Problem Details)
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// 5. OpenAPI documentation
builder.Services.AddOpenApi();

var app = builder.Build();

// Ensure SQLite database parent folder exists (needed for Docker bind mounts like /app/data/ordersphere.db)
var connectionString = app.Configuration.GetConnectionString("Database")
    ?? "Data Source=ordersphere.db;Pooling=true;";
var sqliteBuilder = new SqliteConnectionStringBuilder(connectionString);
var dbDirectory = Path.GetDirectoryName(sqliteBuilder.DataSource);
if (!string.IsNullOrWhiteSpace(dbDirectory))
{
    Directory.CreateDirectory(dbDirectory);
}

// Automatically apply database migrations on startup
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();
}

// 6. Configure HTTP Middleware Pipeline (Order matters!)
// Correlation ID middleware runs first so every log & response (even 401/500) gets stamped
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Authentication ("Who are you?") must ALWAYS run before Authorization ("Are you allowed?")
app.UseAuthentication();
app.UseAuthorization();

// 7. Map Health Check endpoint (public so Docker / Kubernetes probes work without a JWT)
app.MapHealthChecks("/health").AllowAnonymous();

// 8. Map Minimal API Endpoints
app.MapAuthEndpoints();
app.MapOrdersEndpoints();
app.MapAdminEndpoints();

app.Run();

// Required for WebApplicationFactory<Program> integration tests
public partial class Program { }
