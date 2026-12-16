using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.Infrastructure.Persistence.Outbox;

public static class OutboxQueries
{
    // Sıradaki işlenmemiş outbox satırlarını alır ve kilitler (ADR-0013).
    // Açık bir transaction içinde çağrılmalı: kilit transaction bitene (commit/rollback) kadar sürer.
    // FOR UPDATE: alınan satırları kilitle. SKIP LOCKED: başka bir okuyucunun kilitlediği satırları bekleme, atla.
    // Böylece birden fazla okuyucu aynı anda çalışırsa her biri farklı satırları alır.
    // {...} string birleştirme değil: EF bunları SQL parametresine çevirir (SQL injection yok).
    // Tablo ve kolon adları snake_case adlandırmaya (UseSnakeCaseNamingConvention) dayanır.
    public static Task<List<OutboxMessage>> LockNextBatchAsync(
        this DbContext db, int batchSize, int maxAttempts, CancellationToken ct) =>
        db.Set<OutboxMessage>()
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE processed_at IS NULL AND attempt_count < {maxAttempts}
                ORDER BY occurred_at
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);
}
