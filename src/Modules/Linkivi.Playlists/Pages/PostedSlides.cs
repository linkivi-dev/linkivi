using Linkivi.Playlists.Picked;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The slides of a slideshow window as posted. One that was waiting for its copy when the window opened is posted under what stood for it: its
/// settings go to the copy that took its place since (applications.md, rule 135).
/// </summary>
internal sealed class PostedSlides(Func<string, string?> field, Func<string, IReadOnlyList<string>> fields, IReadOnlyDictionary<Guid, Guid> arrived)
{
    private readonly Dictionary<string, string> before = arrived.ToDictionary(a => "." + a.Value.ToString("D"), a => "." + a.Key.ToString("D"));

    /// <summary>The media posted, in their order.</summary>
    public IReadOnlyList<Guid> Media { get; } = IdsOf(fields).Select(id => arrived.GetValueOrDefault(id, id)).ToList();

    public static async Task<PostedSlides> ReadAsync(PickedFiles picked, Func<string, string?> field, Func<string, IReadOnlyList<string>> fields) =>
        new(field, fields, await picked.ArrivedAsync(IdsOf(fields)).ConfigureAwait(false));

    public Guid Of(Guid slide) => arrived.GetValueOrDefault(slide, slide);

    public string? Field(string name) => field(name) ?? (Before(name) is { } old ? field(old) : null);

    public IReadOnlyList<string> Fields(string name) =>
        name == "Media" ? Media.Select(id => id.ToString("D")).ToList()
        : fields(name) is { Count: > 0 } values ? values
        : Before(name) is { } old ? fields(old) : [];

    private string? Before(string name) =>
        name.IndexOf('.', StringComparison.Ordinal) is > 0 and var at && before.TryGetValue(name[at..], out var old) ? name[..at] + old : null;

    private static List<Guid> IdsOf(Func<string, IReadOnlyList<string>> fields) =>
        fields("Media").Select(text => Guid.TryParse(text, out var id) ? id : (Guid?)null).OfType<Guid>().ToList();
}
