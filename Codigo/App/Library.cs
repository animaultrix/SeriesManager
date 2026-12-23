using System.IO;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SeriesManager;

public sealed record MediaPath(string? Relative, string FromRoot)
{
    public static MediaPath Create(string home, string path)
    {
        path = Path.GetFullPath(path);
        if (path.StartsWith(@"\\") || !File.Exists(path))
            throw new IOException("Selecciona un archivo en un disco local conectado.");
        var rel = Path.GetRelativePath(home, path);
        return new(Path.IsPathRooted(rel) ? null : rel, path[Path.GetPathRoot(path)!.Length..]);
    }

    public string? Find(string home)
    {
        if (Path.IsPathRooted(FromRoot) || FromRoot.Split('\\','/').Contains("..")) return null;
        if (Relative != null && !Path.IsPathRooted(Relative))
        {
            var local = Path.GetFullPath(Relative, home);
            if (File.Exists(local)) return local;
        }
        var same = Path.Combine(Path.GetPathRoot(home)!, FromRoot);
        if (File.Exists(same)) return same;
        var matches = DriveInfo.GetDrives()
            .Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable)
            .Select(d => Path.Combine(d.Name, FromRoot)).Where(File.Exists).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }
}

public sealed class Episode
{
    [JsonRequired]
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Season { get; set; } = "";
    public string Kind { get; set; } = "Capítulo";
    public int? Number { get; set; }
    public int Count { get; set; } = 1;
    public MediaPath? File { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<Notice>? Notices { get; set; }
}

public sealed record Notice(string Message, bool Before, Guid? TargetId);

public sealed class Show
{
    [JsonRequired]
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Serie";
    public string? Cover { get; set; }
    public List<string> Seasons { get; set; } = [];
    public IEnumerable<string> Groups() => Seasons.Concat(Episodes.Select(e=>e.Season)).Distinct();
    [JsonRequired] public List<Episode> Episodes { get; set; } = [];
    public IEnumerable<Episode> Season(string season) => Episodes.Where(e => e.Season == season);
    public void AddBatch(string season, int start, int count, string kind, string title)
    {
        for (int i = start; i < start + count; i++)
            Episodes.Add(new() { Season = season, Number = i, Kind = kind,
                Title = count == 1 && title != "" ? title : $"{(title == "" ? kind : title)} {i:00}" });
    }
    public void Move(Episode source, Episode target)
    {
        var index = Episodes.IndexOf(target);
        if (index < 0 || !Episodes.Remove(source)) return;
        Episodes.Insert(index, source);
    }
}

public sealed class Playback
{
    public bool Watched { get; set; }
    public double Seconds { get; set; }
    public double Duration { get; set; }
    public DateTime Updated { get; set; }
    public void Mark(bool watched)
    {
        Watched = watched;
        Seconds = 0;
        Updated = DateTime.UtcNow;
    }
}

public sealed class History : Dictionary<Guid,Playback>
{
    public Playback State(Episode e) => TryGetValue(e.Id, out var p) ? p : new();
    public Playback Edit(Episode e) => this[e.Id] = State(e);
    public Episode? Next(Show show) => show.Episodes.Where(e => State(e).Seconds > 0)
        .OrderByDescending(e => State(e).Updated).FirstOrDefault()
        ?? show.Episodes.FirstOrDefault(e => !State(e).Watched);
    public (int done,int total) Stats(Show s) =>
        (s.Episodes.Where(e => State(e).Watched).Sum(e => e.Count), s.Episodes.Sum(e => e.Count));
}

public static class Importer
{
    public const string Types = "*.avi;*.mkv;*.mp4;*.m4v;*.webm;*.mov;*.wmv;*.mpg;*.mpeg;*.flv;*.ts;*.m2ts;*.ogm;*.divx";
    static readonly HashSet<string> extensions = new(Types.Split(';').Select(t => t[1..]), StringComparer.OrdinalIgnoreCase);
    static readonly Regex explicitNumber = new(@"(?i)(?:\bS(?<season>\d{1,2})E|\b(?<season>\d{1,2})x|(?:^|[\s._-])(?:ep(?:isodio)?|cap(?:ítulo)?|e)\.?\s*)(?<n>\d{1,4})(?!\d)(?:\s*[-E]\s*(?<end>\d{1,4})(?!\d))?");
    static readonly Regex number = new(@"(?<!\d)(?<n>\d{1,4})(?!\d|[pPxX])(?:\s*-\s*(?<end>\d{1,4})(?!\d|[pP]))?");
    public static Episode Parse(string path, string season = "")
    {
        var title = Path.GetFileNameWithoutExtension(path);
        var clean = Regex.Replace(title, @"(?i)\[[^\]]*(?:1080|720|2160|x26[45]|[a-f0-9]{8})[^\]]*\]|\b(?:19\d\d|20\d\d|[xh]26[45]|\d{3,4}x\d{3,4})\b", "");
        var match = explicitNumber.Match(clean);
        if (!match.Success) match = number.Matches(clean).LastOrDefault() ?? Match.Empty;
        if (season == "" && int.TryParse(match.Groups["season"].Value, out var s)) season = $"Temporada {s}";
        int? n = int.TryParse(match.Groups["n"].Value, out var start) ? start : null;
        var count = n != null && int.TryParse(match.Groups["end"].Value, out var end) && end == start+1 ? 2 : 1;
        string kind = Regex.IsMatch(title, @"(?i)\bOVA\b") ? "OVA" :
            Regex.IsMatch(title, @"(?i)\b(movie|pel[ií]cula)\b") ? "Película" :
            Regex.IsMatch(title, @"(?i)\b(special|especial)\b") ? "Especial" : "Capítulo";
        return new() { Title = title, Season = season, Number = n, Count = count, Kind = kind };
    }

    public static List<Episode> Scan(string home, string folder, string season = "")
    {
        if (folder.StartsWith(@"\\")) throw new IOException("Elige una carpeta local.");
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System };
        return Directory.EnumerateFiles(folder, "*", options)
            .Where(f => extensions.Contains(Path.GetExtension(f)))
            .Select(f => { var e = Parse(f,season); e.File = MediaPath.Create(home,f); return e; })
            .OrderBy(e => Regex.Replace(e.Season, @"\d+", m => m.Value.PadLeft(8,'0')))
            .ThenBy(e => e.Number ?? int.MaxValue).ThenBy(e => e.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.File!.FromRoot).ToList();
    }

    public static int Merge(Show show, IEnumerable<Episode> incoming, string home)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in show.Episodes)
            if (e.File != null) seen.Add(e.File.FromRoot);
        var candidates = incoming.Where(e => !seen.Contains(e.File!.FromRoot)).ToList();
        // Al trasladar juntos los vídeos y la aplicación puede cambiar la ruta desde la raíz.
        if (candidates.Count>0)
            foreach(var e in show.Episodes)
                if (e.File?.Relative is string rel && !Path.IsPathRooted(rel))
                {
                    var local = Path.GetFullPath(rel,home);
                    if (File.Exists(local)) seen.Add(local[Path.GetPathRoot(local)!.Length..]);
                }
        var added = candidates.Where(e => seen.Add(e.File!.FromRoot)).ToList();
        show.Episodes.AddRange(added);
        return added.Count;
    }
}
