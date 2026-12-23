using System.Globalization;
using System.Text.RegularExpressions;

namespace SeriesManager;

internal sealed record Destination(Show Show, Episode? Episode=null)
{
    public Guid Id => Episode?.Id ?? Show.Id;
    public string Title => Episode?.Title ?? Show.Name;
    public string Detail => Episode==null ? "Ficha · "+Show.Kind :
        string.Join("  ·  ",new[]{Show.Name,Episode.Season,Episode.Kind,Episode.Number?.ToString()}.Where(v=>!string.IsNullOrEmpty(v)));
    public string Label => Episode==null ? Show.Name : $"{Show.Name}  ›  {Episode.Title}";
    public static Destination? Find(IEnumerable<Show> shows,Guid? id)
    {
        if (id==null) return null;
        foreach(var show in shows)
        {
            if (show.Id==id) return new(show);
            if (show.Episodes.Find(e=>e.Id==id) is Episode episode) return new(show,episode);
        }
        return null;
    }
}

internal sealed class CatalogSearch
{
    static readonly Regex words=new(@"\p{L}+|[0-9]+",RegexOptions.Compiled);
    static readonly CompareInfo compare=CultureInfo.InvariantCulture.CompareInfo;
    readonly string[] terms;
    public CatalogSearch(string query) => terms=words.Matches(query).Select(m=>m.Value).ToArray();

    bool Match(string text,Episode? ep=null)
    {
        foreach(string term in terms)
        {
            if (int.TryParse(term,out var n))
            {
                if (ep?.Number is int start && n>=start && n-start<ep.Count) continue;
                if (text.Any(char.IsDigit) && words.Matches(text).Any(m=>int.TryParse(m.Value,out int i) && i==n)) continue;
                return false;
            }
            if (compare.IndexOf(text,term,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)<0) return false;
        }
        return true;
    }

    public bool Includes(Show show,Episode e) => terms.Length==0 ||
        Match($"{show.Name} {e.Title} {e.Kind}",e);
    public IEnumerable<Destination> Results(IEnumerable<Show> shows)
    {
        foreach(var s in shows)
            if (Match($"{s.Name} {s.Kind}")) yield return new(s);
        foreach(var s in shows)
            foreach(var e in s.Episodes)
                if (Includes(s,e)) yield return new(s,e);
    }
}
