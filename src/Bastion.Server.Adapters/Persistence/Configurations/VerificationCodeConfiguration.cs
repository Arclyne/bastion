using System;
using Bastion.Domain.Accounts;
using Bastion.Server.Adapters.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class VerificationCodeConfiguration : IEntityTypeConfiguration<VerificationCode>
{
    private const int PurposeLength = 15;
    private const int StatusLength = 11;

    public void Configure(EntityTypeBuilder<VerificationCode> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(VerificationCode));
        builder.HasKey(verificationCode => verificationCode.VerificationCodeId);
        builder.Property(verificationCode => verificationCode.Purpose).HasUpperSnakeCaseConversion(PurposeLength);
        builder.Property(verificationCode => verificationCode.Status)
            .HasUpperSnakeCaseConversion(StatusLength)
            .IsConcurrencyToken();
        builder.Property(verificationCode => verificationCode.CodeHash)
            .HasMaxLength(SessionTokenGenerator.TokenHashLength);
        builder.Property(verificationCode => verificationCode.Attempts).IsConcurrencyToken();
    }
}
