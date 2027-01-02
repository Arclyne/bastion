using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Screens;
using Xunit;

namespace Bastion.Client.Tests.Screens;

public sealed class TestAccountLockText
{
    private const int OneMinute = 1;
    private const int FiveMinutes = 5;

    [Fact]
    public void DescribeLock_OneMinute_UsesTheSingular()
    {
        string lockText = AccountLockText.DescribeLock(OneMinute);

        Assert.Equal(Strings.LoginAccountLockedOneMinuteTitle, lockText);
    }

    [Fact]
    public void DescribeLock_SeveralMinutes_SaysHowMany()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.LoginAccountLockedTitleFormat,
            FiveMinutes);

        string lockText = AccountLockText.DescribeLock(FiveMinutes);

        Assert.Equal(expectedText, lockText);
    }

    [Fact]
    public void DescribeWait_OneMinute_UsesTheSingular()
    {
        string waitText = AccountLockText.DescribeWait(OneMinute);

        Assert.Equal(Strings.TwoFactorAccountLockedOneMinute, waitText);
    }

    [Fact]
    public void DescribeWait_SeveralMinutes_SaysHowMany()
    {
        string expectedText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.TwoFactorAccountLockedFormat,
            FiveMinutes);

        string waitText = AccountLockText.DescribeWait(FiveMinutes);

        Assert.Equal(expectedText, waitText);
    }
}
