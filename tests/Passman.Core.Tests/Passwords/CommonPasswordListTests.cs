using System.Security.Cryptography;
using Passman.Core.Passwords;

namespace Passman.Core.Tests.Passwords;

public class CommonPasswordListTests
{
    [Fact]
    public void EmbeddedFile_IsTheFirst10000LinesOfZxcvbn()
    {
        // SHA-256 of the first 10,000 lines of data/passwords.txt in dropbox/zxcvbn at commit
        // 67c4ece9efc40c9d0a1d7d995b2b22a91be500c2 (see THIRD-PARTY-NOTICES.md). If this fails,
        // the file was changed, for example by a line-ending conversion.
        const string expected = "2755a467647897a3e11c116f02e2f4cf1867a8e537991a9a4c3ccea5cde5dc3d";

        var hash = Convert.ToHexStringLower(SHA256.HashData(CommonPasswordList.ReadResourceBytes()));

        Assert.Equal(expected, hash);
    }

    [Fact]
    public void Ranks_StartWithTheMostCommonPasswords()
    {
        Assert.Equal(10_000, CommonPasswordList.Ranks.Count);
        Assert.Equal(1, CommonPasswordList.Ranks["123456"]);
        Assert.Equal(2, CommonPasswordList.Ranks["password"]);
        Assert.Equal(18, CommonPasswordList.MaximumLength);
    }

    [Fact]
    public void Parse_RefusesDamagedLists()
    {
        var lines = CommonPasswordList.Ranks.OrderBy(p => p.Value).Select(p => p.Key + " 1").ToArray();

        Assert.Equal(10_000, CommonPasswordList.Parse(string.Join('\n', lines)).Count);
        Assert.Throws<InvalidDataException>(() => CommonPasswordList.Parse(string.Join('\n', lines[..^1])));
        Assert.Throws<InvalidDataException>(() => CommonPasswordList.Parse(string.Join('\n', Replace(lines, 5, "Password 1"))));
        Assert.Throws<InvalidDataException>(() => CommonPasswordList.Parse(string.Join('\n', Replace(lines, 5, "nocount"))));
        Assert.Throws<InvalidDataException>(() => CommonPasswordList.Parse(string.Join('\n', Replace(lines, 5, lines[0]))));
    }

    private static string[] Replace(string[] lines, int index, string line)
    {
        var copy = (string[])lines.Clone();
        copy[index] = line;
        return copy;
    }
}
