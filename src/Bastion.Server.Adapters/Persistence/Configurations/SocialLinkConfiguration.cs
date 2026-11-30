using System;
using Bastion.Domain.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class SocialLinkConfiguration : IEntityTypeConfiguration<SocialLink>
{
    public void Configure(EntityTypeBuilder<SocialLink> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(SocialLink));
        builder.HasKey(link => link.SocialLinkId);
        builder.Property(link => link.Url).HasMaxLength(ProfilePolicy.MaximumLinkLength);
    }
}
