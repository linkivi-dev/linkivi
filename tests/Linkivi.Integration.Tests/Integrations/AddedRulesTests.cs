using System.Net;
using System.Text;
using System.Text.Json;
using Linkivi.Integrations.Added;
using Linkivi.Integrations.SignIn;

namespace Linkivi.Integration.Tests.Integrations;

/// <summary>The rules of an added provider (administration.md, rule 17), without database: addresses, logo, profile fields, changes.</summary>
public class AddedRulesTests
{
    [Theory]
    [InlineData("https://sso.horizon-sa.ch/.well-known/openid-configuration", true)]
    [InlineData("https://203.0.113.9/token", false)]
    [InlineData("https://8.8.8.8/token", true)]
    [InlineData("http://sso.horizon-sa.ch/token", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://localhost/token", false)]
    [InlineData("https://intranet/token", false)]
    [InlineData("https://sso.corp.internal/token", false)]
    [InlineData("https://127.0.0.1/token", false)]
    [InlineData("https://10.1.2.3/token", false)]
    [InlineData("https://172.20.0.1/token", false)]
    [InlineData("https://192.168.1.249/token", false)]
    [InlineData("https://169.254.169.254/latest/meta-data", false)]
    [InlineData("https://100.64.0.1/token", false)]
    [InlineData("https://[::1]/token", false)]
    [InlineData("https://[fd00::1]/token", false)]
    [InlineData("https://[::ffff:10.0.0.1]/token", false)]
    [InlineData("https://user:pass@sso.horizon-sa.ch/token", false)]
    [InlineData("", false)]
    public void Linkivi_calls_only_public_HTTPS_addresses(string address, bool safe) =>
        Assert.Equal(safe, SafeAddress.Check(address) is not null);

    [Fact]
    public void A_name_resolved_to_a_private_address_is_refused_at_the_connection()
    {
        Assert.False(SafeAddress.IsPublic(IPAddress.Parse("10.0.0.5")));
        Assert.False(SafeAddress.IsPublic(IPAddress.Parse("::ffff:127.0.0.1")));
        Assert.False(SafeAddress.IsPublic(IPAddress.Parse("fe80::1")));
        Assert.True(SafeAddress.IsPublic(IPAddress.Parse("2a00:1450:4007::1")));
    }

    [Fact]
    public void An_SVG_logo_keeps_its_drawing_and_loses_what_could_run_or_call_out()
    {
        var svg = """
            <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 24 24" onload="alert(1)">
              <script>alert(2)</script><style>@import url(https://evil.test/a.css);</style>
              <defs><linearGradient id="g"><stop offset="0" stop-color="#fff"/></linearGradient></defs>
              <circle cx="12" cy="12" r="10" fill="url(#g)" onclick="alert(3)"/>
              <rect width="4" height="4" fill="url(https://evil.test/p)"/>
              <use xlink:href="#g"/><use href="https://evil.test/s.svg#x"/>
              <image href="https://evil.test/i.png"/><foreignObject><p>x</p></foreignObject>
              <a href="javascript:alert(4)"><path d="M0 0h1"/></a>
            </svg>
            """;

        var (type, bytes) = LogoFile.Read(Encoding.UTF8.GetBytes(svg))!.Value;
        var kept = Encoding.UTF8.GetString(bytes);

        Assert.Equal(LogoFile.Svg, type);
        Assert.Contains("<circle", kept, StringComparison.Ordinal);
        Assert.Contains("url(#g)", kept, StringComparison.Ordinal);
        Assert.Contains("xlink:href=\"#g\"", kept, StringComparison.Ordinal);
        foreach (var gone in new[] { "script", "onload", "onclick", "@import", "evil.test", "<image", "foreignObject", "javascript", "<a " })
        {
            Assert.DoesNotContain(gone, kept, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_logo_is_a_PNG_or_an_SVG_of_100_KB_at_most()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

        Assert.Equal(LogoFile.Png, LogoFile.Read(png)?.Type);
        Assert.Null(LogoFile.Read([.. png, .. new byte[AddedProvider.LogoMaxBytes]]));
        Assert.Null(LogoFile.Read("GIF89a"u8.ToArray()));
        Assert.Null(LogoFile.Read("<html><body/></html>"u8.ToArray()));
        Assert.Null(LogoFile.Read("""<!DOCTYPE svg [<!ENTITY x SYSTEM "file:///etc/passwd">]><svg xmlns="http://www.w3.org/2000/svg">&x;</svg>"""u8.ToArray()));
    }

    [Fact]
    public void A_profile_field_is_read_by_its_dotted_name_and_a_number_as_its_text()
    {
        using var profile = JsonDocument.Parse("""{"id":42,"data":{"mail":" claire@horizon-sa.test ","ok":"true","no":false},"empty":""}""");

        Assert.Equal("42", ProfileField.Text(profile.RootElement, "id"));
        Assert.Equal("claire@horizon-sa.test", ProfileField.Text(profile.RootElement, "data.mail"));
        Assert.Null(ProfileField.Text(profile.RootElement, "empty"));
        Assert.Null(ProfileField.Text(profile.RootElement, "data.missing.deeper"));
        Assert.True(ProfileField.Flag(profile.RootElement, "data.ok"));
        Assert.False(ProfileField.Flag(profile.RootElement, "data.no"));
    }

    [Fact]
    public void Only_a_change_in_the_way_to_ask_the_provider_needs_a_new_test()
    {
        var input = new AddedInput("custom-1", "Portail", AddedProtocol.OAuth2, null, "https://p.example.com/a", "https://p.example.com/t", "https://p.example.com/me",
            null, "id", "email", null, "name", "client", null, null, SignIn: true);
        var row = new AddedProvider { Key = "custom-1", Name = "", AuthorizeAddress = "", TokenAddress = "" };
        AddedRules.Apply(row, input, found: null);

        Assert.False(AddedRules.Changed(row, input with { Name = "Portail partenaires", SignIn = false }));
        Assert.True(AddedRules.Changed(row, input with { EmailField = "mail" }));
        Assert.True(AddedRules.Changed(row, input with { Token = "https://p.example.com/token" }));
        Assert.True(AddedRules.Changed(row, input with { Protocol = AddedProtocol.OpenIdConnect }));
        Assert.Equal(["Discovery", "Secret"], AddedRules.Check(input with { Protocol = AddedProtocol.OpenIdConnect }, hasSecret: false));
    }
}
