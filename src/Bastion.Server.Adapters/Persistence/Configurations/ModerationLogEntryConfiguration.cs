using System;
using Bastion.Domain.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class ModerationLogEntryConfiguration : IEntityTypeConfiguration<ModerationLogEntry>
{
    private const string TableName = "ModerationLog";
    private const int ActionLength = 30;
    private const int DetailLength = 1000;

    public void Configure(EntityTypeBuilder<ModerationLogEntry> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(TableName);
        builder.HasKey(entry => entry.ModerationLogId);

        builder.Property(entry => entry.Action).HasUpperSnakeCaseConversion(ActionLength);
        builder.Property(entry => entry.Detail).HasMaxLength(DetailLength);
    }
}
