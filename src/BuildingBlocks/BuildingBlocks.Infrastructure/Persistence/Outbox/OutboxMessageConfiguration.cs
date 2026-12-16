using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BuildingBlocks.Infrastructure.Persistence.Outbox;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever(); // Id'yi biz üretiyoruz (Guid v7)

        builder.Property(m => m.Type).HasMaxLength(200);
        builder.Property(m => m.Content).HasColumnType("jsonb");

        // Polling sorgusu: WHERE processed_at IS NULL ORDER BY occurred_at LIMIT 50.
        // Index sadece işlenmemiş satırları içerir; işlenen satırlar index'ten düşer, index küçük kalır.
        // Filtre kolon adı snake_case adlandırmaya (UseSnakeCaseNamingConvention) dayanır.
        builder.HasIndex(m => m.OccurredAt).HasFilter("processed_at IS NULL");
    }
}
