using System.Windows;

namespace SeriesManager;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var storage = new Storage(AppContext.BaseDirectory);
            Exit += (_,_) => storage.Dispose();
            var main = new MainWindow(storage);
            main.Show();
            if (storage.Recovered.Count > 0)
                MessageBox.Show(main,"Se ha restaurado la copia de seguridad de "+string.Join(", ",storage.Recovered)+".","Recuperación");
        }
        catch(Exception ex)
        {
            MessageBox.Show(ex.Message, "SeriesManager");
            Shutdown(1);
        }
    }
}
