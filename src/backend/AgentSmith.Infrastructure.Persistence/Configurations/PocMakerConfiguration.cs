using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-12-01-9351b: a PoC's co-makers — one row per person per PoC, found by person for the PoC list.</summary>
public sealed class PocMakerConfiguration : IEntityTypeConfiguration<PocMaker>
{
    public void Configure(EntityTypeBuilder<PocMaker> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PocMakers");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Principal).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(m => m.Name).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(m => m.AddedBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.HasIndex(m => new { m.PocId, m.Principal }).IsUnique();
        builder.HasIndex(m => m.Principal);
    }
}
