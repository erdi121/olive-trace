using Microsoft.EntityFrameworkCore;
using OliveTrace.Core;

namespace OliveTrace.Postgres;

/// <summary>Maps stored events to the table in <c>db/schema.sql</c>.</summary>
public sealed class EventsDbContext(DbContextOptions<EventsDbContext> options) : DbContext(options)
{
    public DbSet<StoredEvent> Events => Set<StoredEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<StoredEvent>(events =>
    {
        events.ToTable("events");
        events.HasKey(stored => stored.Sequence);
        events.Property(stored => stored.Sequence).HasColumnName("sequence").ValueGeneratedNever();
        events.Property(stored => stored.RecordedAt).HasColumnName("recorded_at");
        events.Property(stored => stored.RecordedBy).HasColumnName("recorded_by");
        events.Property(stored => stored.Payload).HasColumnName("payload").HasColumnType("json");
        events.Property(stored => stored.PreviousHash).HasColumnName("previous_hash");
        events.Property(stored => stored.Hash).HasColumnName("hash");
    });
}
