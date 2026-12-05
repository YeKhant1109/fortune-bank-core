using System.Data;
using System.Text.Json;
using Bank.Api.Data;
using Dapper;

namespace Bank.Api.Services;

public sealed class AuditService(DbConnectionFactory db)
{
    private const string InsertSql = """
        INSERT INTO security_audit_logs (actor_id, actor_role, action, target_entity, target_id, ip_address, metadata)
        VALUES (@ActorId, @ActorRole, @Action, @TargetEntity, @TargetId, @IpAddress, CAST(@Metadata AS jsonb));
        """;

    public async Task LogAsync(
        Guid? actorId,
        string actorRole,
        string action,
        string targetEntity,
        string? targetId,
        string? ipAddress,
        object? metadata = null,
        IDbConnection? existingConn = null,
        IDbTransaction? existingTx = null)
    {
        var payload = new
        {
            ActorId = actorId,
            ActorRole = actorRole,
            Action = action,
            TargetEntity = targetEntity,
            TargetId = targetId,
            IpAddress = ipAddress,
            Metadata = JsonSerializer.Serialize(metadata ?? new { })
        };

        if (existingConn is not null)
        {
            await existingConn.ExecuteAsync(InsertSql, payload, existingTx);
            return;
        }

        await using var conn = await db.OpenConnectionAsync();
        await conn.ExecuteAsync(InsertSql, payload);
    }
}