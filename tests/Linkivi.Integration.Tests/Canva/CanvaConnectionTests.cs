using Linkivi.Canva;

namespace Linkivi.Integration.Tests.Canva;

/// <summary>The PKCE challenge sent to Canva (ADR 0034), checked against the example of RFC 7636, appendix B.</summary>
public class CanvaConnectionTests
{
    [Fact]
    public void The_challenge_is_the_S256_of_the_verifier()
    {
        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", CanvaConnection.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"));
    }
}
