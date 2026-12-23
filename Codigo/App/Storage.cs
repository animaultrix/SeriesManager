using System.IO;
using System.Text.Json;

namespace SeriesManager;

public sealed class Storage : IDisposable
{
    readonly FileStream session;
    public string Home { get; }
    public string Data { get; }
    public List<Show> Shows { get; }
    public History History { get; }
    public List<string> Recovered { get; } = [];
    static readonly JsonSerializerOptions format = new() { WriteIndented = true };

    public Storage(string home)
    {
        Home = Path.GetFullPath(home);
        Data = Path.Combine(Home, "Datos");
        Directory.CreateDirectory(Data);
        try { session = File.Open(Path.Combine(Data,"sesion.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException ex) { throw new IOException("No se pudo abrir la biblioteca para escritura. Comprueba si ya está abierta.",ex); }
        try
        {
            Shows = Read<List<Show>>("colecciones");
            History = Read<History>("progreso");
        }
        catch { Dispose(); throw; }
    }

    T Read<T>(string name) where T : new()
    {
        var path = Path.Combine(Data,name+".json");
        if (!File.Exists(path) && !File.Exists(path+".bak")) return new();
        foreach (var file in new[]{path,path+".bak"})
        {
            if (!File.Exists(file)) continue;
            try
            {
                var value = JsonSerializer.Deserialize<T>(File.ReadAllBytes(file)) ?? throw new JsonException();
                if (value is List<Show> list)
                {
                    if (list.Any(s=>s == null || s.Episodes == null || s.Seasons == null || string.IsNullOrWhiteSpace(s.Name) ||
                        s.Episodes.Any(e=> e == null || e.Title == null || e.Season == null || e.Count < 1 ||
                            e.Notices?.Any(n=>n==null || string.IsNullOrWhiteSpace(n.Message))==true))) throw new JsonException();
                    var ids = list.SelectMany(s=>s.Episodes.Select(e=>e.Id).Append(s.Id)).ToList();
                    if (ids.Contains(Guid.Empty) || ids.Distinct().Count()!=ids.Count) throw new JsonException();
                }
                if (value is History history && history.Values.Any(p=>p == null)) throw new JsonException();
                if (file != path)
                {
                    if (File.Exists(path)) File.Move(path,path+"."+Guid.NewGuid()+".corrupto");
                    File.Copy(file,path);
                    Recovered.Add(name);
                }
                return value;
            }
            catch(JsonException) { }
        }
        throw new InvalidDataException($"No se pudo leer {path} ni su copia. Se conservan ambos para revisión.");
    }

    void Write<T>(string name, T value)
    {
        string path = Path.Combine(Data, name+".json"), tmp = path+".tmp", backup = path+".bak";
        using(var stream = new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            JsonSerializer.Serialize(stream,value,format);
            stream.Flush(true);
        }
        if (File.Exists(path))
        {
            File.Copy(path,backup+".tmp",true);
            File.Move(backup+".tmp",backup,true);
        }
        else if (!File.Exists(backup)) File.Copy(tmp,backup);
        File.Move(tmp,path,true);
    }
    public void SaveShows() => Write("colecciones",Shows);
    public void SaveHistory() => Write("progreso",History);
    public void Dispose() => session.Dispose();
}
