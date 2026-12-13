using Passman.Core;

namespace Passman.Core.Tests;

public class PassmanInfoTests
{
    [Fact]
    public void Name_IsPassman() => Assert.Equal("Passman", PassmanInfo.Name);

    [Fact]
    public void Core_DoesNotReferenceNetworkingAssemblies()
    {
        // Verifies that the core library does not depend on the networking stack.
        var references = typeof(PassmanInfo).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty);

        Assert.DoesNotContain(references, n => n.StartsWith("System.Net", StringComparison.Ordinal));
    }
}
