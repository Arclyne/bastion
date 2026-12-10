using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestAccountPolicy
{
    private const string IncompleteEmail = "marta@";

    [Theory]
    [InlineData("marta_muros")]
    [InlineData("Ana")]
    [InlineData("jugador_con_30_caracteres_ok_1")]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    [InlineData("PINGÜINO_ÁGIL")]
    public void IsValidNickname_ValidNickname_ReturnsTrue(string nickname)
    {
        bool isValidNickname = AccountPolicy.IsValidNickname(nickname);

        Assert.True(isValidNickname);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("marta muros")]
    [InlineData("marta@muros")]
    [InlineData("jugador_con_31_caracteres_ok_12")]
    [InlineData("пешка_1")]
    [InlineData("marta_muros\n")]
    [InlineData(null)]
    public void IsValidNickname_InvalidNickname_ReturnsFalse(string? nickname)
    {
        bool isValidNickname = AccountPolicy.IsValidNickname(nickname);

        Assert.False(isValidNickname);
    }

    [Theory]
    [InlineData("marta@example.com")]
    [InlineData("a.villalobos@correo-universitario.uv.mx")]
    [InlineData("a.wolf@university-mail.edu")]
    [InlineData("marta+muros@correo.mx")]
    [InlineData("o'brien@correo.mx")]
    public void IsValidEmail_ValidEmail_ReturnsTrue(string email)
    {
        bool isValidEmail = AccountPolicy.IsValidEmail(email);

        Assert.True(isValidEmail);
    }

    [Theory]
    [InlineData("marta@")]
    [InlineData("marta@example")]
    [InlineData("marta example@uv.mx")]
    [InlineData("marta..muros@correo.mx")]
    [InlineData(".marta@correo.mx")]
    [InlineData("marta.@correo.mx")]
    [InlineData("marta@example.com\n")]
    [InlineData("ana(b@correo.mx")]
    [InlineData("ana,luis@correo.mx")]
    [InlineData("ana<b@correo.mx")]
    [InlineData("marta@-correo.mx")]
    [InlineData("marta@correo-.mx")]
    [InlineData("josé.peña@correo.mx")]
    [InlineData("jugadora@peña.mx")]
    public void IsValidEmail_InvalidEmail_ReturnsFalse(string email)
    {
        bool isValidEmail = AccountPolicy.IsValidEmail(email);

        Assert.False(isValidEmail);
    }

    [Theory]
    [InlineData("marta_muros")]
    [InlineData("marta@example.com")]
    [InlineData("peón_ñandú")]
    [InlineData("josé.peña@correo.mx")]
    [InlineData("jugadora@peña.mx")]
    public void IsValidLoginIdentifier_NicknameOrEmail_ReturnsTrue(string identifier)
    {
        bool isValidLoginIdentifier = AccountPolicy.IsValidLoginIdentifier(identifier);

        Assert.True(isValidLoginIdentifier);
    }

    [Fact]
    public void IsValidLoginIdentifier_NeitherNicknameNorEmail_ReturnsFalse()
    {
        bool isValidLoginIdentifier = AccountPolicy.IsValidLoginIdentifier(IncompleteEmail);

        Assert.False(isValidLoginIdentifier);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es-MX")]
    public void IsSupportedLanguage_SupportedLanguage_ReturnsTrue(string languageCode)
    {
        bool isSupportedLanguage = AccountPolicy.IsSupportedLanguage(languageCode);

        Assert.True(isSupportedLanguage);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("EN")]
    [InlineData("fr")]
    [InlineData(null)]
    public void IsSupportedLanguage_OtherLanguage_ReturnsFalse(string? languageCode)
    {
        bool isSupportedLanguage = AccountPolicy.IsSupportedLanguage(languageCode);

        Assert.False(isSupportedLanguage);
    }
}
