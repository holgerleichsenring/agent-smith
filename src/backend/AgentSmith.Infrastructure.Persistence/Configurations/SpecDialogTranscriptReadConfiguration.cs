using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgentSmith.Infrastructure.Persistence.Configurations;

/// <summary>2026-11-29-c7c2d: the admin reads of a transcript, read by session id. Only the session id is indexed, so the
/// reader's columns are declared by nothing — a long name never refuses the read it records.</summary>
public sealed class SpecDialogTranscriptReadConfiguration : IEntityTypeConfiguration<SpecDialogTranscriptRead>
{
    public void Configure(EntityTypeBuilder<SpecDialogTranscriptRead> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.SessionId).HasMaxLength(PersistenceLimits.IndexedString);
        builder.HasIndex(r => r.SessionId);
    }
}
