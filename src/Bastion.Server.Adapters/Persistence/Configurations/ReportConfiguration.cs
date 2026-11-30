using System;
using Bastion.Domain.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    private const int ReasonLength = 25;
    private const int StatusLength = 20;

    public void Configure(EntityTypeBuilder<Report> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(Report));
        builder.HasKey(report => report.ReportId);

        builder.Property(report => report.Reason).HasUpperSnakeCaseConversion(ReasonLength);
        builder.Property(report => report.Status).HasUpperSnakeCaseConversion(StatusLength);
        builder.Property(report => report.Description).HasMaxLength(ReportPolicy.MaximumDescriptionLength);
    }
}
