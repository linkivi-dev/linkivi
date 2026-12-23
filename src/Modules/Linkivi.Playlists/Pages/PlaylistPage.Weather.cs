namespace Linkivi.Playlists.Pages;

/// <summary>The window of a Météo content in a playlist: add, save, remove (applications.md, rules 71 to 74).</summary>
public partial class PlaylistPage
{
    /// <summary>The fields as posted, after a refusal.</summary>
    private WeatherValues? weatherPosted;

    private string? zone;

    /// <summary>Saved only with a place and when no setting is refused; <paramref name="content"/> is null for a new content.</summary>
    private async Task SaveWeatherAsync(ContentView? content)
    {
        if (!Access.CanEdit)
        {
            return;
        }

        if (Form("act") == "remove" && content is not null)
        {
            await AfterAsync(await Editor.RemoveAsync(Id, content.Id, PostedVersion), "?done=Removed");
            return;
        }

        var read = WeatherForm.Read(Form, content?.Weather ?? new WeatherSettings(), content?.DurationSeconds ?? WeatherSettings.DefaultSeconds);
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            weatherPosted = WeatherValues.Posted(Form);
            return;
        }

        var name = read.Settings.Name ?? T["WeatherDefaultName", read.Settings.Location].Value;
        var settings = read.Settings with { Name = name[..Math.Min(name.Length, ContentSettings.NameMaxLength)] };
        var outcome = content is null
            ? await WeatherContents.AddAsync(Id, PostedVersion, settings, read.DurationSeconds, Position - 1)
            : await WeatherContents.SaveAsync(Id, content.Id, PostedVersion, settings, read.DurationSeconds);
        await AfterAsync(outcome, content is null ? "?done=Added" : "?done=Saved");
    }
}
