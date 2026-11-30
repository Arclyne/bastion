using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Friends;
using Bastion.Domain.Profiles;
using Bastion.Server.Adapters.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    private const int TypeLength = 10;
    private const int StatusLength = 10;
    private const int LanguageLength = 10;
    private const int TermsVersionLength = 20;
    private const string FailedLoginCountColumn = "FailedAttempts";
    private const string LastFailedLoginAtColumn = "LastFailedAttemptAt";
    private const int TwoFactorSecretLength = AesGcmSecretProtector.HeaderByteCount + TotpTwoFactorProvider.SecretByteCount;

    public void Configure(EntityTypeBuilder<Account> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(Account));
        builder.HasKey(account => account.AccountId);

        builder.Property(account => account.AccountType).HasUpperSnakeCaseConversion(TypeLength);
        builder.Property(account => account.AccountStatus).HasUpperSnakeCaseConversion(StatusLength);

        builder.Property(account => account.Nickname).HasMaxLength(AccountPolicy.MaximumNicknameLength);
        builder.Property(account => account.Email).HasMaxLength(AccountPolicy.MaximumEmailLength);
        builder.Property(account => account.PasswordHash).HasMaxLength(PasswordHasher.HashLength);
        builder.Property(account => account.PasswordSalt).HasMaxLength(PasswordHasher.SaltLength);
        builder.Property(account => account.PreferredLanguage).HasMaxLength(LanguageLength).IsUnicode(false);
        builder.Property(account => account.FailedLoginCount).HasColumnName(FailedLoginCountColumn);
        builder.Property(account => account.LastFailedLoginAt).HasColumnName(LastFailedLoginAtColumn);
        builder.Property(account => account.TwoFactorSecret).HasMaxLength(TwoFactorSecretLength);
        builder.Property(account => account.FriendCode)
            .HasMaxLength(FriendCodePolicy.Length)
            .IsFixedLength()
            .IsUnicode(false);
        builder.Property(account => account.TermsVersion).HasMaxLength(TermsVersionLength).IsUnicode(false);
        builder.Property(account => account.TermsLanguage).HasMaxLength(LanguageLength).IsUnicode(false);
        builder.Property(account => account.LastVerificationSentAt).IsConcurrencyToken();
        builder.Property(account => account.PhotoFileName)
            .HasMaxLength(ProfilePhotoPolicy.FileNameLength)
            .IsUnicode(false);
        builder.Ignore(account => account.HasPhoto);
    }
}
