using System.IO;
using System.Diagnostics;
using System.Globalization;

namespace SeriesManager;

public static class Player
{
    public static async Task Play(string home, string file, Playback state, Action save,
        string? testPlayer = null, params string[] options)
    {
        var exe = testPlayer ?? Path.Combine(home,"MPV","mpv.exe");
        if (!File.Exists(exe)) throw new IOException("Falta MPV\\mpv.exe. Restaura la carpeta del reproductor.");
        var start = new ProcessStartInfo(exe) { UseShellExecute=false, CreateNoWindow=true,
            RedirectStandardOutput=true, WorkingDirectory=home };
        foreach(var arg in new[] {"--no-config","--no-load-scripts","--no-ytdl","--no-resume-playback",
            "--no-save-position-on-quit","--terminal=yes","--no-input-terminal","--term-status-msg=",
            "--msg-level=all=warn,seguimiento=info","--script="+Path.Combine(home,"seguimiento.lua"),
            "--watch-later-dir="+Path.Combine(home,"Datos","mpv"),
            "--gpu-shader-cache-dir="+Path.Combine(home,"Datos","cache"),
            "--screenshot-directory="+Path.Combine(home,"Datos","capturas"),
            "--start="+state.Seconds.ToString("0.###",CultureInfo.InvariantCulture)})
            start.ArgumentList.Add(arg);
        foreach (var arg in options) start.ArgumentList.Add(arg);
        start.ArgumentList.Add("--");
        start.ArgumentList.Add(file);
        using var process = Process.Start(start) ?? throw new IOException("No se pudo abrir MPV.");
        bool received = false, failed = false;
        Exception? error = null;
        while (await process.StandardOutput.ReadLineAsync() is string line)
        {
            if (!line.StartsWith("[seguimiento] SM_",StringComparison.Ordinal)) continue;
            var parts = line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length==4 && parts[1]=="SM_POS" &&
                double.TryParse(parts[2],CultureInfo.InvariantCulture,out var pos) &&
                double.TryParse(parts[3],CultureInfo.InvariantCulture,out var duration))
            {
                if (received && Math.Abs(state.Seconds-pos)<0.1) continue;
                state.Seconds = Math.Max(0,pos);
                state.Duration = duration;
                state.Updated = DateTime.UtcNow;
                received = true;
            }
            else if (line.EndsWith("SM_END eof")) state.Mark(true);
            else { failed |= line.EndsWith("SM_END error"); continue; }
            try { save(); error=null; }
            catch(Exception ex) { error = ex; }
        }
        await process.WaitForExitAsync();
        if (error != null) throw new IOException("No se pudo guardar la posición. "+error.Message);
        if (!received || failed || process.ExitCode != 0) throw new IOException("MPV no pudo reproducir el archivo o registrar la posición.");
    }
}
