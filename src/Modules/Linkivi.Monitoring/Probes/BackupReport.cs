using System.Text.Json;
using System.Text.Json.Serialization;

namespace Linkivi.Monitoring.Probes;

/// <summary>
/// The two small files the nightly backup writes (scripts/linkivi-sauvegarde.sh): « reussite.json » after a success, « essai.json » at each
/// try. The backups themselves stay closed to Linkivi.
/// </summary>
internal static class BackupReport
{
    public static BackupReading Read(string folder)
    {
        var success = Read<SuccessFile>(Path.Combine(folder, "reussite.json"));
        var last = Read<TryFile>(Path.Combine(folder, "essai.json"));
        return new BackupReading(
            success is null ? null : new BackupSuccess(success.At, success.Bytes, success.Kept, success.FolderBytes),
            last is null ? null : new BackupTry(last.At, last.Succeeded));
    }

    private static T? Read<T>(string path)
        where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private sealed record SuccessFile(
        [property: JsonPropertyName("date"), JsonRequired] DateTimeOffset At,
        [property: JsonPropertyName("octets"), JsonRequired] long Bytes,
        [property: JsonPropertyName("gardees"), JsonRequired] int Kept,
        [property: JsonPropertyName("octets_dossier"), JsonRequired] long FolderBytes);

    private sealed record TryFile(
        [property: JsonPropertyName("date"), JsonRequired] DateTimeOffset At,
        [property: JsonPropertyName("reussi"), JsonRequired] bool Succeeded);
}
