using System.Text;
using Bank.Api.Data;
using Bank.Api.Middleware;
using Bank.Api.Security;
using Bank.Api.Services;
using Bank.Shared.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// 1. Core Services & Connections
builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<RedisSecurityService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<LedgerService>();
builder.Services.AddTransient<DevSeedHashUpgrader>();
builder.Services.AddScoped<Bank.Api.Services.CustomerTierAndDuplicateService>();

// 2. Strict JWT Authentication (Preserve clean "sub", "jti", "role", "channel" claims)
var jwtSection = builder.Configuration.GetSection("Jwt");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSection["SigningKey"]!));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidateAudience = true,
            ValidAudiences = new[] { jwtSection["RetailAudience"]!, jwtSection["BranchAudience"]! },
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });

// 3. Isolated Channel + Role Authorization Policies (Synced with Part 1)
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(DomainConstants.Policies.RetailCustomer, p => p
        .RequireClaim("channel", "RETAIL")
        .RequireClaim("aud", jwtSection["RetailAudience"]!)
        .RequireRole("RETAIL_CUSTOMER"))
    .AddPolicy(DomainConstants.Policies.BranchTeller, p => p
        .RequireClaim("channel", "BRANCH")
        .RequireClaim("aud", jwtSection["BranchAudience"]!)
        .RequireRole("BRANCH_TELLER", "SYSTEM_ADMIN"))
    .AddPolicy(DomainConstants.Policies.ComplianceOfficer, p => p
        .RequireClaim("channel", "BRANCH")
        .RequireClaim("aud", jwtSection["BranchAudience"]!)
        .RequireRole("COMPLIANCE_OFFICER", "SYSTEM_ADMIN"))
    .AddPolicy(DomainConstants.Policies.SystemAdmin, p => p
        .RequireClaim("channel", "BRANCH")
        .RequireClaim("aud", jwtSection["BranchAudience"]!)
        .RequireRole("SYSTEM_ADMIN"))
    .AddPolicy("AnyBranchEmployeePolicy", p => p
        .RequireClaim("channel", "BRANCH")
        .RequireClaim("aud", jwtSection["BranchAudience"]!));

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Upgrade seeded placeholder hashes to real Argon2id hashes in Development
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DevSeedHashUpgrader>().UpgradePlaceholderHashesAsync();

    app.MapOpenApi();
    app.MapScalarApiReference(); // Interactive API UI at /scalar/v1
}

app.UseAuthentication();
app.UseMiddleware<RedisGuardMiddleware>(); // Runs AFTER auth so revoked JWT jti is inspected
app.UseAuthorization();
app.MapControllers();

app.Run();