using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Bank.Shared.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace Bank.Api.Security;

public sealed class JwtTokenService(IConfiguration config)
{
    public AuthTokenResponse CreateRetailToken(Guid customerId, string fullName, string accountNumber) =>
        IssueToken(
            actorId: customerId,
            fullName: fullName,
            role: "RETAIL_CUSTOMER",
            channel: "RETAIL",
            audience: config["Jwt:RetailAudience"]!,
            accountNumber: accountNumber);

    public AuthTokenResponse CreateBranchToken(Guid employeeId, string fullName, string role) =>
        IssueToken(
            actorId: employeeId,
            fullName: fullName,
            role: role,
            channel: "BRANCH",
            audience: config["Jwt:BranchAudience"]!,
            accountNumber: null);

    private AuthTokenResponse IssueToken(
        Guid actorId,
        string fullName,
        string role,
        string channel,
        string audience,
        string? accountNumber)
    {
        var issuer = config["Jwt:Issuer"]!;
        var keyBytes = Encoding.UTF8.GetBytes(config["Jwt:SigningKey"]!);
        var minutes = int.Parse(config["Jwt:AccessTokenMinutes"] ?? "15");
        var expires = DateTimeOffset.UtcNow.AddMinutes(minutes);
        var jti = Guid.NewGuid().ToString("N");

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, actorId.ToString()),
            new(JwtRegisteredClaimNames.Jti, jti),
            new("role", role),
            new("channel", channel),
            new("name", fullName)
        };

        if (!string.IsNullOrWhiteSpace(accountNumber))
            claims.Add(new Claim("account_number", accountNumber));

        var credentials = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires.UtcDateTime,
            signingCredentials: credentials);

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
        return new AuthTokenResponse(tokenString, expires, actorId, fullName, role, channel, accountNumber);
    }
}