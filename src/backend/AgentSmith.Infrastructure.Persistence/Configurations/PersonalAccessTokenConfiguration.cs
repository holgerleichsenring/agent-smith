using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-11-29-6a82: the personal access tokens, one row per public id, looked up by that id alone.</summary>
public sealed class PersonalAccessTokenConfiguration : IEntityTypeConfiguration<PersonalAccessToken>
{
    public void Configure(EntityTypeBuilder<PersonalAccessToken> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PersonalAccessTokens");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasMaxLength(32);
        builder.Property(e => e.OwnerSubject).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.OwnerName).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.Label).HasMaxLength(PersistenceLimits.IndexedString).IsRequired();
        builder.Property(e => e.Scope).HasMaxLength(16).IsRequired();
        builder.Property(e => e.RevokedBy).HasMaxLength(PersistenceLimits.IndexedString);
        builder.Property(e => e.KeyId).HasMaxLength(256).IsRequired();
        builder.Property(e => e.Hash).IsRequired();
        builder.HasIndex(e => e.OwnerSubject);
    }
}
