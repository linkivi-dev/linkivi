using System.Text.Json.Nodes;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Compositions;

namespace Linkivi.Integration.Tests.Playlists;

/// <summary>What the server keeps of a page sent by the browser (compositions.md, rules 24 and 25), without a database.</summary>
public class CompositionCleanerTests
{
    private static readonly Guid Image = Guid.NewGuid();
    private static readonly Guid Video = Guid.NewGuid();
    private static readonly Dictionary<Guid, MediaType> Library = new() { [Image] = MediaType.Image, [Video] = MediaType.Video };

    private static CompositionDocument Clean(string json) => CompositionCleaner.Clean(JsonNode.Parse(json), Library)!;

    [Fact]
    public void A_page_keeps_its_format_background_and_elements_as_they_were_sent()
    {
        var doc = Clean($$"""
            {"v":1,"w":1080,"h":1920,"bg":"#0B1F3A","bgMedia":"{{Image}}","guides":false,"els":[
              {"id":"e1","type":"text","x":86,"y":1050,"w":908,"h":110,"rot":-15,"opacity":0.8,"text":"Bienvenue\nchez Horizon SA","font":"bebas","size":96,"weight":700,"italic":true,"align":"center","spacing":"wide","color":"#FFFFFF"},
              {"id":"e2","type":"qr","x":0,"y":0,"w":300,"h":300,"rot":0,"opacity":1,"url":"https://horizon-sa.test/plan","color":"#0B1F3A","back":"#FFFFFF","locked":true}]}
            """);

        Assert.Equal((1080, 1920, "#0B1F3A", (Guid?)Image, false), (doc.W, doc.H, doc.Bg, doc.BgMedia, doc.Guides));
        var text = doc.Els[0];
        Assert.Equal(("Bienvenue\nchez Horizon SA", "bebas", 96d, 700, true, "center", "wide", "#FFFFFF", -15d, 0.8), (text.Text, text.Font, text.Size, text.Weight, text.Italic, text.Align, text.Spacing, text.Color, text.Rot, text.Opacity));
        Assert.Equal(("https://horizon-sa.test/plan", true), (doc.Els[1].Url, doc.Els[1].Locked));
        Assert.Equal([Image], doc.Media());
    }

    [Fact]
    public void Unknown_types_fonts_and_colours_are_dropped_and_numbers_brought_within_their_bounds()
    {
        var doc = Clean("""
            {"w":99999,"h":10,"bg":"red","els":[
              {"id":"e1","type":"script","x":0},
              {"id":"e2","type":"text","x":"far","y":1e9,"w":-5,"h":0,"rot":720,"opacity":3,"font":"Comic Sans","size":5000,"weight":900,"align":"justify","color":"url(javascript:alert(1))","text":"Bonjour"},
              {"id":"e3","type":"shape","kind":"star","fill":"#12345","stroke":-4,"radius":99},
              {"id":"e4","type":"icon","icon":"../../etc","color":"#2F6FAD"},
              "not an element"]}
            """);

        Assert.Equal((7680, 320, "#FFFFFF"), (doc.W, doc.H, doc.Bg));
        Assert.Equal(["e2", "e3", "e4"], doc.Els.Select(e => e.Id));
        var text = doc.Els[0];
        Assert.Equal((0d, 15360d, 1d, 1d, 180d, 1d), (text.X, text.Y, text.W, text.H, text.Rot, text.Opacity));
        Assert.Equal(("plex", 1000d, 700, "left", "#0B1F3A"), (text.Font, text.Size, text.Weight, text.Align, text.Color));
        Assert.Equal(("rect", 50d), (doc.Els[1].Kind, doc.Els[1].Radius));
        Assert.Equal("star", doc.Els[2].Icon);
    }

    [Fact]
    public void A_media_outside_the_library_or_of_the_wrong_type_leaves_its_element_empty()
    {
        var doc = Clean($$"""
            {"bgMedia":"{{Video}}","els":[
              {"id":"e1","type":"image","media":"{{Guid.NewGuid()}}"},
              {"id":"e2","type":"image","media":"{{Video}}"},
              {"id":"e3","type":"video","media":"{{Video}}","start":2,"end":8}]}
            """);

        Assert.Null(doc.BgMedia);
        Assert.Equal([null, null, (Guid?)Video], doc.Els.Select(e => e.Media));
        Assert.Equal((2d, 8d), (doc.Els[2].Start, doc.Els[2].End));
    }

    [Fact]
    public void Texts_and_links_are_cut_ids_repeated_once_and_two_hundred_elements_at_most()
    {
        var many = string.Join(",", Enumerable.Range(0, 250).Select(i => $$"""{"id":"e{{i}}","type":"shape","kind":"rect"}"""));
        var doc = Clean($$"""
            {"els":[{"id":"t","type":"text","text":"{{new string('a', 2500)}}"},{"id":"t","type":"qr","url":"https://{{new string('b', 600)}}"},{{many}}]}
            """);

        Assert.Equal(2000, doc.Els[0].Text!.Length);
        Assert.Equal(CompositionDocument.MaxElements, doc.Els.Count);
        Assert.Single(doc.Els, e => e.Id == "t");
    }

    [Fact]
    public void A_page_that_is_not_an_object_or_too_heavy_is_refused()
    {
        Assert.Null(CompositionCleaner.Clean(JsonNode.Parse("[1,2]"), Library));
        Assert.Null(CompositionCleaner.Clean(null, Library));
        Assert.Null(CompositionCleaner.Clean(JsonNode.Parse($$"""{"els":[{"type":"text","text":"{{new string('a', 300_000)}}"}]}"""), Library));
    }

    [Fact]
    public void A_feed_element_keeps_its_address_as_typed_and_its_settings_within_their_bounds()
    {
        var doc = Clean("""
            {"els":[
              {"id":"e1","type":"rss","url":" not a feed ","pres":"wall","count":99,"seconds":0,"speed":"warp","showImage":"yes","font":"Comic Sans","size":4,"align":"justify","color":"red","fill":"#12345"},
              {"id":"e2","type":"rss","url":"https://demo.linkivi.test/actualites.xml","pres":"ticker","count":3.4,"speed":"fast","showSummary":true,"fill":"#0b1f3a"}]}
            """);

        var wrong = doc.Els[0];
        Assert.Equal(("not a feed", "list", 20, 1, "normal"), (wrong.Url, wrong.Pres, wrong.Count, wrong.Seconds, wrong.Speed));
        Assert.Equal((true, false, true, false), (wrong.ShowImage, wrong.ShowSummary, wrong.ShowDate, wrong.ShowSource));
        Assert.Equal(("plex", 8d, "left", "#0B1F3A", (string?)null), (wrong.Font, wrong.Size, wrong.Align, wrong.Color, wrong.Fill));
        var ticker = doc.Els[1];
        Assert.Equal(("ticker", 3, 10, "fast", true, "#0B1F3A"), (ticker.Pres, ticker.Count, ticker.Seconds, ticker.Speed, ticker.ShowSummary, ticker.Fill));
        Assert.Empty(doc.Media());
    }

    [Fact]
    public void A_countdown_keeps_its_moment_and_choices_and_forgets_what_is_not_one()
    {
        var doc = Clean("""
            {"v":1,"w":1920,"h":1080,"bg":"#0B1F3A","els":[
              {"id":"c1","type":"countdown","x":96,"y":96,"w":640,"h":200,"rot":0,"opacity":1,"text":"Ouverture du Siège","at":"2027-03-01T09:00","display":"days","after":"text","done":"C'est aujourd'hui !","size":64,"color":"#FFFFFF"},
              {"id":"c2","type":"countdown","x":0,"y":0,"w":640,"h":200,"rot":0,"opacity":1,"text":"Un titre bien plus long que trente caractères","at":"1.3.2027 09:00","display":"weeks","after":"show"}]}
            """);

        var kept = doc.Els[0];
        Assert.Equal(("Ouverture du Siège", "2027-03-01T09:00", "days", "text", "C'est aujourd'hui !", 64d, "#FFFFFF"), (kept.Text, kept.At, kept.Display, kept.After, kept.Done, kept.Size, kept.Color));
        var fixedUp = doc.Els[1];
        Assert.Equal((30, "", "dhm", "hide", "", (string?)null), (fixedUp.Text!.Length, fixedUp.At, fixedUp.Display, fixedUp.After, fixedUp.Done, fixedUp.Fill));
    }
}
