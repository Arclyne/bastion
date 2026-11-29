using System;
using Bastion.Domain.Sessions;
using Bastion.Server.Adapters.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    private const int CloseReasonLength = 20;

    public void Configure(EntityTypeBuilder<Session> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(Session));
        builder.HasKey(session => session.SessionId);
        builder.Property(session => session.TokenHash).HasMaxLength(SessionTokenGenerator.TokenHashLength);
        builder.Property(session => session.IpAddress)
            .HasMaxLength(ClientConnection.MaximumIpAddressLength)
            .IsUnicode(false);
        builder.Property(session => session.DeviceFingerprint)
            .HasMaxLength(ClientConnection.MaximumDeviceFingerprintLength)
            .IsUnicode(false);
        builder.Property(session => session.ClientVersion)
            .HasMaxLength(ClientConnection.MaximumClientVersionLength)
            .IsUnicode(false);
        builder.Property(session => session.CloseReason).HasUpperSnakeCaseConversion(CloseReasonLength);
    }
}
