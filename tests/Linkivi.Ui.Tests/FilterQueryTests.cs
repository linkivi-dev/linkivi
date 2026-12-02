namespace Linkivi.Ui.Tests;

/// <summary>The links of the « Filtres » panel (interface.md, rules 7 to 11).</summary>
public class FilterQueryTests
{
    private static FilterQuery Query(string address) =>
        FilterQuery.Read("/media", "https://linkivi.test" + address, ["q", "type", "state", "sort"]);

    [Fact]
    public void A_choice_turns_on_then_off_and_keeps_the_others()
    {
        var query = Query("/media?q=hall&type=video&count=120&other=1");

        var video = query.Option("type", "video", "Vidéos");
        var image = query.Option("type", "image", "Images");

        Assert.True(video.On);
        Assert.Equal("/media?q=hall", video.Href);
        Assert.False(image.On);
        Assert.Equal("/media?q=hall&type=image", image.Href);
        Assert.True(query.Filtered);
        Assert.Equal("/media?q=hall", query.Cleared);
        Assert.Equal("&q=hall&type=video", query.Query);
    }

    [Fact]
    public void The_sort_and_the_search_are_not_filters()
    {
        var query = Query("/media?q=%C3%A9t%C3%A9&sort=name");

        Assert.False(query.Filtered);
        Assert.Equal("été", query.Search);
        Assert.True(query.Sort("name", "Nom").On);
        Assert.False(query.Sort(null, "Plus récents").On);
        Assert.Equal("/media?q=%C3%A9t%C3%A9", query.Sort(null, "Plus récents").Href);
        Assert.Equal([new KeyValuePair<string, string>("sort", "name")], query.Kept);
    }

    [Fact]
    public void Empty_values_are_left_out()
    {
        var query = Query("/media?q=+&type=");

        Assert.Null(query.Search);
        Assert.False(query.Filtered);
        Assert.Equal("/media", query.Cleared);
    }
}
