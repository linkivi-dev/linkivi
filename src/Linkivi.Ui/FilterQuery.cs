using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Ui;

/// <summary>A choice of the filter panel: a link that turns it on, or off when it is already on.</summary>
public sealed record FilterOption(string Label, string Href, bool On);

/// <summary>A group of the filter panel; « Trier par » is a sort, never counted nor shown as a removable filter.</summary>
public sealed record FilterGroup(string Title, IReadOnlyList<FilterOption> Options, bool IsSort = false)
{
    /// <summary>The last group of the panel, titled « Trier par » by the bar.</summary>
    public static FilterGroup Sorting(params FilterOption[] options) => new("", options, IsSort: true);
}

/// <summary>
/// The search, the filters and the sort of a list page, kept in the address only (interface.md, rules 6 to 10):
/// each choice is a link to the same page with one value changed, and « Afficher plus » starts again from the first page.
/// </summary>
public sealed class FilterQuery
{
    public const string SearchKey = "q";
    public const string SortKey = "sort";

    /// <summary>The folder the page shows (interface.md, rule 21): where the search and the filters look, neither a filter nor cleared.</summary>
    public const string FolderKey = "folder";

    private readonly string path;
    private readonly List<KeyValuePair<string, string>> values;

    /// <param name="path">The page, such as « /media ».</param>
    /// <param name="values">The filters read from the address; empty values are left out.</param>
    public FilterQuery(string path, IEnumerable<KeyValuePair<string, string?>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        this.path = path;
        this.values = values.Where(v => !string.IsNullOrWhiteSpace(v.Value)).Select(v => new KeyValuePair<string, string>(v.Key, v.Value!.Trim())).ToList();
    }

    /// <summary>The values of <paramref name="keys"/> in the address <paramref name="uri"/>, the others left out.</summary>
    public static FilterQuery Read(string path, string uri, IEnumerable<string> keys)
    {
        var query = QueryHelpers.ParseQuery(new Uri(uri).Query);
        return new FilterQuery(path, keys.Select(k => new KeyValuePair<string, string?>(k, query.TryGetValue(k, out var v) ? v.ToString() : null)));
    }

    public string? this[string key] => values.FirstOrDefault(v => v.Key == key).Value;

    public string? Search => this[SearchKey];

    /// <summary>A filter is chosen (neither the search nor the sort count).</summary>
    public bool Filtered => values.Any(v => v.Key is not SearchKey and not SortKey and not FolderKey);

    /// <summary>The folder the page shows, if any.</summary>
    public Guid? Folder => Guid.TryParse(this[FolderKey], CultureInfo.InvariantCulture, out var id) ? id : null;

    public bool Is(string key, string value) => this[key] == value;

    /// <summary>The same page with <paramref name="key"/> set to <paramref name="value"/>, or without it when null.</summary>
    public string With(string key, string? value)
    {
        var kept = values.Where(v => v.Key != key).ToList();
        if (value is not null)
        {
            kept.Add(new(key, value));
        }

        return Address(kept);
    }

    /// <summary>A choice of the panel: on, it leads to the page without it; off, to the page with it.</summary>
    public FilterOption Option(string key, string value, string label) => new(label, With(key, Is(key, value) ? null : value), Is(key, value));

    /// <summary>A sort: the default one has no value in the address.</summary>
    public FilterOption Sort(string? value, string label) => new(label, With(SortKey, value), this[SortKey] == value);

    /// <summary>« Effacer les filtres »: only the search and the folder stay.</summary>
    public string Cleared => Address(values.Where(v => v.Key is SearchKey or FolderKey));

    /// <summary>The filters kept by the search form, which sends the new search.</summary>
    public IEnumerable<KeyValuePair<string, string>> Kept => values.Where(v => v.Key != SearchKey);

    /// <summary>The query of the filters, to add to another link of the page (« Afficher plus », a window).</summary>
    public string Query => string.Concat(values.Select(v => $"&{v.Key}={Uri.EscapeDataString(v.Value)}"));

    public static int? Number(string? text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    private string Address(IEnumerable<KeyValuePair<string, string>> kept)
    {
        var query = string.Join("&", kept.Select(v => $"{v.Key}={Uri.EscapeDataString(v.Value)}"));
        return query.Length == 0 ? path : $"{path}?{query}";
    }
}
