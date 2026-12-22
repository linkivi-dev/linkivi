using System.Net;
using System.Text;
using System.Text.Json;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Integrations.Contracts;
using Linkivi.Playlists;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Linkivi.Integration.Tests.Google;

/// <summary>What Google answers, read without network (ADR 0043), and the rules of the slides (applications.md, rules 122 to 126).</summary>
public class GoogleRulesTests
{
    private const string Scopes = "openid email https://www.googleapis.com/auth/drive.file";

    [Fact]
    public void Google_is_asked_for_the_files_chosen_only_and_for_a_lasting_access()
    {
        using var provider = new WebGoogleProvider(Options.Create(new GoogleOptions()), NullLogger<WebGoogleProvider>.Instance);

        var address = new Uri(provider.AuthorizeAddress(new ProviderCredentials("4242-abc", "secret"), "state", "challenge", "https://app.example/google/callback"));
        var query = QueryHelpers.ParseQuery(address.Query);

        Assert.Equal("accounts.google.com", address.Host);
        Assert.Equal(Scopes, query["scope"]);
        Assert.Equal(("offline", "S256", "https://app.example/google/callback"), (query["access_type"].ToString(), query["code_challenge_method"].ToString(), query["redirect_uri"].ToString()));
        Assert.DoesNotContain("secret", address.Query, StringComparison.Ordinal);
    }

    [Fact]
    public void The_account_is_read_in_the_answer_of_Google_and_refused_without_the_files()
    {
        var full = WebGoogleProvider.Read(Answer(Scopes, "refresh"));
        var unticked = WebGoogleProvider.Read(Answer("openid email", "refresh"));
        var fleeting = WebGoogleProvider.Read(Answer(Scopes, null));

        Assert.Equal(new GoogleGrant("refresh", "42", "affichage@horizon-sa.example"), full.Grant);
        Assert.Equal((null, true), (unticked.Grant, unticked.Unticked));
        Assert.Equal((null, false), (fleeting.Grant, fleeting.Unticked));
    }

    [Fact]
    public void The_slides_of_a_presentation_are_read_with_the_skipped_ones_and_its_shape()
    {
        using var deck = JsonDocument.Parse("""
            {"pageSize":{"width":{"magnitude":9144000,"unit":"EMU"},"height":{"magnitude":5143500,"unit":"EMU"}},
             "slides":[{"objectId":"p1","slideProperties":{}},{"objectId":"p2","slideProperties":{"isSkipped":true}},{"objectId":"p3"}]}
            """);

        var read = WebGoogleFiles.ReadDeck("id", "Accueil", null, deck.RootElement);

        Assert.Equal((1920, 1080), (read.Width, read.Height));
        Assert.Equal([("p1", false), ("p2", true), ("p3", false)], read.Slides.Select(s => (s.Id, s.Skipped)));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "", "Gone")]
    [InlineData(HttpStatusCode.Forbidden, "{\"reason\":\"appNotAuthorizedToFile\"}", "Gone")]
    [InlineData(HttpStatusCode.Forbidden, "{\"reason\":\"userRateLimitExceeded\"}", "Slow")]
    [InlineData(HttpStatusCode.TooManyRequests, "", "Slow")]
    [InlineData(HttpStatusCode.Unauthorized, "", "Access")]
    [InlineData(HttpStatusCode.Forbidden, "{\"reason\":\"SERVICE_DISABLED\"}", "Down")]
    [InlineData(HttpStatusCode.InternalServerError, "", "Down")]
    public void A_refusal_of_Google_says_what_to_do(HttpStatusCode status, string body, string expected) =>
        Assert.Equal(expected, WebGoogleFiles.Judge(status, body).ToString());

    [Theory]
    [InlineData("123456-abc.apps.googleusercontent.com", "123456")]
    [InlineData("not-a-number", "")]
    public void The_project_of_Google_window_comes_from_the_client_id(string clientId, string project) =>
        Assert.Equal(project, GoogleFileEndpoints.Project(clientId));

    [Fact]
    public void The_fake_Google_is_refused_in_Production()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("environment", "Production"), new("Google:Source", "Fake")]).Build();

        var error = Assert.Throws<InvalidOperationException>(() => new GoogleModule().AddServices(new ServiceCollection(), configuration));

        Assert.Contains("refused in Production", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_update_counts_the_slides_chosen_not_the_whole_presentation()
    {
        var file = new GoogleFile("f", "Accueil", 90, 0, 1920, 1080, null);
        var skipped = file with { Slides = 3, Skipped = 3 };

        Assert.Equal((GoogleAddOutcome.TooLong, null), (GoogleSlidesEditor.Refusal(file, 60), GoogleSlidesEditor.Refusal(file, 60, 5)));
        Assert.Equal((GoogleAddOutcome.NoSlide, null), (GoogleSlidesEditor.Refusal(skipped, 10), GoogleSlidesEditor.Refusal(skipped, 10, 1)));
    }

    [Fact]
    public void All_follows_the_presentation_without_the_skipped_slides_and_a_tick_puts_one_back()
    {
        var pages = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var all = new GoogleSlidesSettings { Pages = pages, Skipped = [2], SecondsPerPage = 10 };
        var some = all with { AllPages = false, Chosen = [1, 2] };

        Assert.Equal((3, 30), (all.PlayedCount, all.TotalSeconds));
        Assert.Equal([pages[0], pages[2], pages[3]], all.Played);
        Assert.Equal([pages[0], pages[1]], some.AsSlideshow().Media.Select(m => m.MediaId));
    }

    [Fact]
    public void A_slide_chosen_that_left_the_presentation_leaves_the_choice()
    {
        var update = Guid.NewGuid();
        var done = new GoogleCopyView(update, "f", GoogleCopyState.Done, 2, [Guid.NewGuid(), Guid.NewGuid()], [], DateTimeOffset.UnixEpoch, GoogleCopyProblem.None);
        var settings = new GoogleSlidesSettings { UpdateId = update, AllPages = false, Chosen = [2, 6] };

        var joined = GoogleJoin.Joined(settings, done);
        var emptied = GoogleJoin.Joined(settings with { Chosen = [6] }, done);

        Assert.Equal((null, false), (joined.UpdateId, joined.AllPages));
        Assert.Equal([2], joined.Chosen);
        Assert.True(emptied.AllPages);
    }

    private static JsonElement Answer(string scope, string? refresh)
    {
        var claims = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("{\"sub\":\"42\",\"email\":\"affichage@horizon-sa.example\"}"));
        return JsonSerializer.SerializeToElement(new { access_token = "a", scope, refresh_token = refresh, id_token = $"h.{claims}.s" });
    }
}
