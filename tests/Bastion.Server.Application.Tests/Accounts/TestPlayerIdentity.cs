using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Profiles;
using Bastion.Server.Application.Accounts;
using Xunit;

namespace Bastion.Server.Application.Tests.Accounts;

public sealed class TestPlayerIdentity
{
    private const string Nickname = "marta_muros";
    private const string Email = "marta@example.com";
    private const byte ChosenIconId = 7;

    private static readonly Guid _photoGuid = new("0123456789abcdef0123456789abcdef");

    [Fact]
    public void FromAccount_AccountWithIcon_CarriesTheIcon()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.ChangeIcon(ChosenIconId);

        var identity = PlayerIdentity.FromAccount(account);

        Assert.Equal(ChosenIconId, identity.IconId);
        Assert.Empty(identity.PhotoId);
    }

    [Fact]
    public void FromAccount_AccountWithPhoto_CarriesThePhotoId()
    {
        Account account = AccountSampleFactory.CreatePending(Nickname, Email);
        account.ChangePhoto(ProfilePhotoPolicy.CreateFileName(_photoGuid));

        var identity = PlayerIdentity.FromAccount(account);

        Assert.Equal(account.PhotoId, identity.PhotoId);
    }
}
