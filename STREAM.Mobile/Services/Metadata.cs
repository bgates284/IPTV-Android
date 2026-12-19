using System.Text.RegularExpressions;

namespace STREAM.Mobile;

/// <summary>
/// Descriptions, ratings and cast: TVmaze for series (no key needed), OMDb for movies (the free key in Settings).
/// Only titles are sent. Answers are kept on the phone for a week, and used for longer when there's no connection.
/// </summary>
internal static class Metadata
{
    private static string Folder => Path.Combine(Library.Folder, "metadata");
    public static SeriesMetadataClient Series { get; } = new(Folder);
    public static OmdbMetadataClient Movies { get; } = new(Folder, () => Library.Settings.OmdbKey);

    /// <summary>One value from a metadata "Label: value" list, or "".</summary>
    public static string Fact(string facts, string label) =>
        facts.Split('\n').FirstOrDefault(l => l.StartsWith(label + ": ", StringComparison.OrdinalIgnoreCase))?[(label.Length + 2)..].Trim() ?? "";

    public static string Line(params string[] parts) => string.Join("  ·  ", parts.Where(p => p.Length > 0));

    /// <summary>Whether a show is the playlist's one: the same name and, when the playlist gives it, the same year.</summary>
    public static bool IsExactMatch(string playlistTitle, SeriesMetadata show)
    {
        static string Normalize(string s) => Regex.Replace(s, @"[^\p{L}\p{N}]", "").ToUpperInvariant();
        var (title, year) = MovieCatalog.Lookup(playlistTitle);
        return Normalize(title) == Normalize(show.Name) && (year.Length == 0 || show.Premiered.StartsWith(year, StringComparison.Ordinal));
    }
}
