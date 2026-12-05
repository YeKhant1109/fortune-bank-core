using Isopoh.Cryptography.Argon2;

namespace Bank.Api.Security;

public sealed class PasswordHasher
{
    public string Hash(string secret) =>
        Argon2.Hash(
            password: secret,
            timeCost: 3,
            memoryCost: 65536,
            parallelism: 1,
            type: Argon2Type.HybridAddressing,
            hashLength: 32);

    public bool Verify(string encodedHash, string candidate)
    {
        if (string.IsNullOrWhiteSpace(encodedHash) || string.IsNullOrWhiteSpace(candidate))
            return false;

        return Argon2.Verify(encodedHash, candidate);
    }
}