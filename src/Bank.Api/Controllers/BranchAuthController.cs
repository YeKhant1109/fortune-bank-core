using Bank.Api.Data;
using Bank.Api.Security;
using Bank.Api.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[ApiController]
[Route(DomainConstants.Routes.BranchPrefix + "/auth")]
public sealed class BranchAuthController(
    DbConnectionFactory db,
    PasswordHasher hasher,
    JwtTokenService jwt,
    RedisSecurityService redisSecurity,
    AuditService audit) : ControllerBase
{
    private sealed record EmployeeAuthRow(Guid Id, string FullName, string PasswordHash, string Role, bool IsActive);

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] EmployeeLoginRequest req, CancellationToken ct)
    {
        var username = req.Username.Trim().ToLowerInvariant();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        if (await redisSecurity.IsLockedOutAsync("branch_login", username))
            return StatusCode(429, new { error = "Employee login temporarily locked. Wait 5 minutes." });

        await using var conn = await db.OpenConnectionAsync(ct);
        var employee = await conn.QuerySingleOrDefaultAsync<EmployeeAuthRow>(
            "SELECT id, full_name, password_hash, role, is_active FROM bank_employees WHERE LOWER(username) = @Username;",
            new { Username = username });

        if (employee is null || !employee.IsActive || !hasher.Verify(employee.PasswordHash, req.Password))
        {
            await redisSecurity.RecordFailureAsync("branch_login", username);
            await audit.LogAsync(employee?.Id, employee?.Role ?? "UNKNOWN", "STAFF_LOGIN_FAILED", "bank_employees", username, ip);
            return Unauthorized(new { error = "Invalid employee credentials or inactive account." });
        }

        await redisSecurity.ClearFailuresAsync("branch_login", username);
        await audit.LogAsync(employee.Id, employee.Role, "STAFF_LOGIN_SUCCESS", "bank_employees", employee.Id.ToString(), ip);

        return Ok(jwt.CreateBranchToken(employee.Id, employee.FullName, employee.Role));
    }

    [Authorize(Policy = DomainConstants.Policies.BranchTeller)] // Any authenticated branch employee
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var jti = User.FindFirst("jti")?.Value;
        var exp = User.FindFirst("exp")?.Value;
        if (!string.IsNullOrWhiteSpace(jti) && long.TryParse(exp, out var expUnix))
            await redisSecurity.RevokeTokenAsync(jti, DateTimeOffset.FromUnixTimeSeconds(expUnix));

        return Ok(new { message = "Employee session revoked." });
    }
}