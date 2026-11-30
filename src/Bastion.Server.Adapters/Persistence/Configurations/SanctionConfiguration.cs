using System;
using Bastion.Domain.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class SanctionConfiguration : IEntityTypeConfiguration<Sanction>
{
    private const int ScopeLength = 10;
    private const int ReasonLength = 500;
    private const string EndsAtColumn = "EndedAt";

    public void Configure(EntityTypeBuilder<Sanction> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(Sanction));
        builder.HasKey(sanction => sanction.SanctionId);

        builder.Property(sanction => sanction.Scope).HasUpperSnakeCaseConversion(ScopeLength);
        builder.Property(sanction => sanction.Reason).HasMaxLength(ReasonLength);
        builder.Property(sanction => sanction.EndsAt).HasColumnName(EndsAtColumn);
    }
}
