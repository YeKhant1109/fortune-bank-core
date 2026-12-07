using System.Threading;
using Isopoh.Cryptography.Argon2;

namespace Bank.Api.Security;

public sealed class PasswordHasher
{
    // Cap concurrent 64MB Argon2id allocations to 2 threads (~128MB peak)
    // to stay safely under Render's 512MB RAM limit and prevent OOM DoS.
    private static readonly SemaphoreSlim Argon2Gate = new(2, 2);

    public string Hash(string secret)
    {
        Argon2Gate.Wait();
        try
        {
            return Argon2.Hash(
                password: secret,
                timeCost: 3,
                memoryCost: 65536,
                parallelism: 1,
                type: Argon2Type.HybridAddressing,
                hashLength: 32);
        }
        finally
        {
            Argon2Gate.Release();
        }
    }

    public bool Verify(string encodedHash, string candidate)
    {
        if (string.IsNullOrWhiteSpace(encodedHash) || string.IsNullOrWhiteSpace(candidate))
            return false;

        Argon2Gate.Wait();
        try
        {
            return Argon2.Verify(encodedHash, candidate);
        }
        finally
        {
            Argon2Gate.Release();
        }
    }
}