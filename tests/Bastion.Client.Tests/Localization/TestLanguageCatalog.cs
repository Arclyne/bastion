using Bastion.Client.Localization;
using Bastion.Domain.Common;
using Xunit;

namespace Bastion.Client.Tests.Localization;

public sealed class TestLanguageCatalog
{
    private const string SpanishCultureName = "es-MX";

    [Fact]
    public void FindPreferred_BlankLanguage_FindsNoLanguage()
    {
        Lookup<SupportedLanguage> foundLanguage = LanguageCatalog.FindPreferred(" ");

        Assert.False(foundLanguage.IsFound);
    }

    [Fact]
    public void FindPreferred_SupportedCulture_FindsThatLanguage()
    {
        Lookup<SupportedLanguage> foundLanguage = LanguageCatalog.FindPreferred(SpanishCultureName);

        Assert.Equal(SpanishCultureName, foundLanguage.GetValue().CultureName);
    }

    [Fact]
    public void FindPreferred_OtherCultureOfTheSameLanguage_FindsTheSupportedOne()
    {
        Lookup<SupportedLanguage> foundLanguage = LanguageCatalog.FindPreferred("es-ES");

        Assert.Equal(SpanishCultureName, foundLanguage.GetValue().CultureName);
    }
}
