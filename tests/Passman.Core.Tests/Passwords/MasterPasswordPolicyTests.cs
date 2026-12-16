using Passman.Core.Passwords;

namespace Passman.Core.Tests.Passwords;

public class MasterPasswordPolicyTests
{
    [Fact]
    public void MinimumScore_IsFair() => Assert.Equal(StrengthScore.Fair, MasterPasswordPolicy.MinimumScore);

    [Theory]
    [InlineData("password", false)] // the most common password of all
    [InlineData("P@ssw0rd2026!", false)] // a common password with substitutions and a year
    [InlineData("new master password", false)] // three common words: weak
    [InlineData("correct horse battery", false)] // three random-looking words: about 2^37, still weak
    [InlineData("correct horse battery staple", true)] // four words: about 2^51, fair
    [InlineData("Passman örnek kasa 2026", true)] // the published sample vault password
    public void IsAcceptable_FollowsTheEstimator(string password, bool expected)
    {
        var strength = PasswordStrengthEstimator.Estimate(password);

        Assert.Equal(expected, MasterPasswordPolicy.IsAcceptable(password));
        Assert.Equal(strength.Score >= StrengthScore.Fair, MasterPasswordPolicy.IsAcceptable(strength));
    }

    [Fact]
    public void IsAcceptable_EmptyPassword_IsRefused() => Assert.False(MasterPasswordPolicy.IsAcceptable(string.Empty));

    [Fact]
    public void IsAcceptable_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => MasterPasswordPolicy.IsAcceptable((string)null!));
        Assert.Throws<ArgumentNullException>(() => MasterPasswordPolicy.IsAcceptable((PasswordStrength)null!));
    }
}
