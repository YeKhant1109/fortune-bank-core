using System.ComponentModel.DataAnnotations;

namespace Bank.Shared.Contracts;

public sealed record CustomerRegisterRequest(
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, MaxLength(32)] string Phone,
    [Required, MaxLength(150)] string FullName,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "Transaction PIN must be exactly 6 digits.")] string Pin,
    [Required, MaxLength(64)] string NationalIdNumber,
    [Required, MaxLength(255)] string DocumentRef
);

public sealed record CustomerLoginRequest(
    [Required] string EmailOrPhone,
    [Required] string Password
);

public sealed record EmployeeLoginRequest(
    [Required] string Username,
    [Required] string Password
);

public sealed record AuthTokenResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    Guid ActorId,
    string FullName,
    string Role,
    string Channel,
    string? AccountNumber = null
);