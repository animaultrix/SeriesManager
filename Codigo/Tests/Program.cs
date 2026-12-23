using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SeriesManager;

static class Program
{
    static int checks;
    static void Check(bool value,string label)
    {
        if (!value) throw new Exception(label);
        Console.WriteLine("OK  "+label);
        checks++;
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--seed") && args.Contains("--render"))
            throw new ArgumentException("La prueba de interfaz requiere una biblioteca temporal.");
        var temp=Path.Combine(Path.GetTempPath(),"SeriesManager-"+Guid.NewGuid());
        Directory.CreateDirectory(temp);
        try
        {
            Core(temp);
            NoticesAndSearch(temp);
            int library=Array.IndexOf(args,"--verify");
            if (library>=0) CheckLibrary(temp,args[library+1]);
            if (args.Contains("--player")) Video(temp);
            if (args.Contains("--menu") && !args.Contains("--render"))
            {
                var app=new App();
                app.InitializeComponent();
                using var db=new Storage(Path.Combine(temp,"Menus"));
                var show=new Show { Name="Naruto" };
                show.AddBatch("",25,2,"Capítulo","Naruto");
                show.Episodes[0].Notices=[new("Sigue con el capítulo 27. Abre el vídeo doble.",false,null)];
                db.Shows.Add(show);
                var win=new MainWindow(db) { ShowInTaskbar=false,ShowActivated=false,
                    WindowStartupLocation=WindowStartupLocation.Manual,Left=-9000,Top=-9000 };
                win.Show();
                win.Open(show);
                win.UpdateLayout();
                CheckMenu(win,0,3);
                CheckMenu(win,1,2);
                win.Close();
            }
            if (args.Contains("--real")) Real(args,temp);
            Console.WriteLine($"{checks} pruebas superadas.");
        }
        finally { Directory.Delete(temp,true); }
    }

    static void Core(string temp)
    {
        var home=Path.Combine(temp,"disco A","Gestor");
        var folder=Directory.CreateDirectory(Path.Combine(temp,"disco A","Vídeos")).FullName;
        foreach(var name in new[]{"Ep 10.mkv","Ep 02.avi","Ep 1.mp4","texto.txt","Ep 03-04.mkv"})
            File.WriteAllText(Path.Combine(folder,name),"prueba");
        var files=Importer.Scan(home,folder);
        Check(files.Select(e=>e.Number).SequenceEqual(new int?[]{1,2,3,10}),"Orden numérico y filtro de extensiones");
        Check(Importer.Parse("Serie S02E03 [1080p].mkv") is { Season:"Temporada 2",Number:3 },"S02E03 y resolución");
        Check(Importer.Parse("Serie 1x09 - inicio.mkv").Number==9,"1x09");
        Check(Importer.Parse("Naruto - 066 - 067.avi").Count==2 && files[2].Count==2,"Dobles con y sin espacios");
        var s=new Show { Name="Árbol" };
        Importer.Merge(s,files,home);
        s.Move(files[^1],files[0]);
        s.AddBatch("Extra",1,2,"OVA","");
        var first=s.Episodes[0];
        var original=first.Id;
        var ids=s.Episodes.Select(e=>e.Id).ToList();
        File.WriteAllText(Path.Combine(folder,"Ep 5.MKV"),"prueba");
        Check(Importer.Merge(s,Importer.Scan(home,folder),home)==1 &&
            ids.SequenceEqual(s.Episodes.Take(6).Select(e=>e.Id)) && s.Episodes.Last().Number==5,"Respeta el orden manual y añade solo novedades");
        using(var db=new Storage(home))
        {
            db.Shows.Add(s);
            db.SaveShows();
            db.History.Edit(s.Episodes[4]).Mark(true);
            db.History.Edit(first).Seconds=42.5;
            db.SaveHistory();
            Check(db.History.Stats(s)==(1,8) && db.History.Next(s)==first,"Seguimiento sin archivo, combinación y continuación");
            s.Name="Cambio";
            db.SaveShows();
            Check(!File.ReadAllText(Path.Combine(db.Data,"colecciones.json")).Contains(Path.GetPathRoot(home)!),"Sin letras de unidad en JSON");
            bool locked=false;
            try { using var other=new Storage(home); } catch(IOException) { locked=true; }
            Check(locked,"Exclusión de escrituras simultáneas");
        }
        Directory.Move(Path.Combine(temp,"disco A"),Path.Combine(temp,"disco B"));
        home=Path.Combine(temp,"disco B","Gestor");
        using(var db=new Storage(home))
        {
            s=db.Shows.Single();
            Check(s.Id!=Guid.Empty && s.Name=="Cambio" && s.Episodes[0].Id==original && db.History[original].Seconds==42.5,
                "Persistencia de identificadores y progreso tras traslado");
            Check(File.Exists(s.Episodes[0].File!.Find(home)) &&
                Importer.Merge(s,Importer.Scan(home,Path.Combine(temp,"disco B","Vídeos")),home)==0,"Vídeo localizado y reimportación sin duplicados al mover el conjunto");
            File.WriteAllText(Path.Combine(db.Data,"colecciones.json"),"{");
        }
        using(var db=new Storage(home))
        {
            Check(db.Shows.Single().Name=="Árbol" && db.Recovered.Count==1 && db.History[original].Seconds==42.5,
                "Recuperación de la versión anterior sin perder progreso");
        }
    }

    static void NoticesAndSearch(string temp)
    {
        var show=new Show { Name="Árbol", Kind="Anime" };
        show.AddBatch("",493,2,"Capítulo","Viaje");
        var movie=new Show { Name="La luna",Kind="Película" };
        movie.AddBatch("",1,1,"Película","La luna");
        var first=show.Episodes[0];
        var second=show.Episodes[1];
        var home=Path.Combine(temp,"Biblioteca");
        using(var db=new Storage(home))
        {
            db.Shows.AddRange([show,movie]);
            db.SaveShows();
            Check(!File.ReadAllText(Path.Combine(db.Data,"colecciones.json")).Contains("Notices"),"Formato anterior sin avisos");
            first.Notices=[new("Nota libre",true,null),new("Ver película",false,movie.Id)];
            movie.Episodes[0].Notices=[new("Regresa",false,second.Id)];
            db.History.Edit(first).Mark(true);
            db.SaveHistory();
            Check(db.History.Stats(show)==(1,2) && db.History.Next(show)==second,"Los avisos no afectan al progreso ni al siguiente");
            show.Move(second,first);
            movie.Name="El sol";
            second.Title="Regreso";
            db.SaveShows();
            Check(new CatalogSearch("arbol 0494").Results(db.Shows).Single().Id==second.Id,"Búsqueda combinada sin tildes y con ceros");
            Check(new CatalogSearch("capitulo").Results(db.Shows).Select(d=>d.Id).SequenceEqual(new[]{second.Id,first.Id}),"Orden manual al buscar");
            Check(new CatalogSearch("pelicula").Results(db.Shows).First().Id==movie.Id,"Buscar por tipo de ficha");
            var pair=Importer.Parse("Naruto - 026-027.avi");
            Check(new CatalogSearch("27").Includes(show,pair) && !new CatalogSearch("7").Includes(show,pair),"Segundo número de un doble y números exactos");
            show.AddBatch("",1,1,"OVA","Noche");
            Check(new CatalogSearch("OVA").Results(db.Shows).Single().Title=="Noche","Buscar OVA sin que figure en su título");
        }
        var moved=Path.Combine(temp,"Nueva ubicación");
        Directory.Move(home,moved);
        using(var db=new Storage(moved))
        {
            var notes=db.Shows[0].Episodes[1].Notices!;
            var back=db.Shows[1].Episodes[0].Notices!.Single();
            Check(notes[0].Before && notes[0].TargetId==null && !notes[1].Before && notes[1].TargetId==movie.Id,
                "Avisos antes y después permanecen al mover el capítulo");
            Check(Destination.Find(db.Shows,notes[1].TargetId)?.Title=="El sol" &&
                Destination.Find(db.Shows,back.TargetId)?.Title=="Regreso","Enlaces por ID tras renombrar y trasladar");
            db.Shows.RemoveAt(1);
            db.SaveShows();
        }
        using(var db=new Storage(moved))
        {
            var note=db.Shows.Single().Episodes[1].Notices![1];
            Check(note.Message=="Ver película" && Destination.Find(db.Shows,note.TargetId)==null,"Enlace roto conserva el mensaje tras reiniciar");
        }
    }

    static void CheckLibrary(string temp,string path)
    {
        var home=Path.Combine(temp,"Importada");
        var directory=Directory.CreateDirectory(Path.Combine(home,"Datos")).FullName;
        foreach(var file in Directory.GetFiles(Path.Combine(path,"Datos")))
            if (Path.GetFileName(file)!="sesion.lock") File.Copy(file,Path.Combine(directory,Path.GetFileName(file)));
        using var db=new Storage(home);
        Check(db.Recovered.Count==0 && db.Shows.All(s=>s.Cover==null || File.Exists(Path.Combine(directory,s.Cover))),
            $"Biblioteca real leída sin recuperación · {db.Shows.Count} fichas y {db.History.Count} registros de progreso");
        var notes=db.Shows.SelectMany(s=>s.Episodes).SelectMany(e=>e.Notices??[]).ToList();
        Check(notes.All(n=>n.TargetId==null || Destination.Find(db.Shows,n.TargetId)!=null),
            $"Destinos de la copia revisados · {notes.Count} avisos");
        db.SaveShows();
        Check(File.ReadAllBytes(Path.Combine(directory,"colecciones.json")).SequenceEqual(
            File.ReadAllBytes(Path.Combine(path,"Datos","colecciones.json"))),"Guardar la copia mantiene la colección íntegra");
    }

    static void Video(string temp)
    {
        var mpv=Path.GetFullPath(".tools/player/mpv.exe");
        var file=Path.GetFullPath(".tools/prueba.mp4");
        File.Copy("App/seguimiento.lua",Path.Combine(temp,"seguimiento.lua"));
        string stop=Path.Combine(temp,"stop.lua");
        File.WriteAllText(stop,"mp.register_event('playback-restart',function() mp.add_timeout(1.3,function() mp.command('quit') end) end)");
        var p=new Playback();
        var report=new List<double>();
        void Run(params string[] args) => Player.Play(temp,file,p,()=>report.Add(p.Seconds),mpv,
            ["--ao=null","--vo=null",..args]).GetAwaiter().GetResult();
        Run("--script="+stop);
        Check(!p.Watched && p.Seconds>0.6 && p.Seconds<4,"MPV guarda posición al cerrar sin marcar visto");
        double at=p.Seconds;
        report.Clear();
        Run("--speed=3");
        Check(report.Count>1 && Math.Abs(report[0]-at)<0.25,"MPV reanuda en la posición guardada");
        Check(p.Watched && p.Seconds==0,"MPV marca al llegar al final");
    }

    static IEnumerable<T> Descendants<T>(DependencyObject obj) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++)
        {
            var child=VisualTreeHelper.GetChild(obj,i);
            if (child is T t) yield return t;
            foreach(var item in Descendants<T>(child)) yield return item;
        }
    }

    static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static void CheckMenu(MainWindow win,int index,int options)
    {
        var row=(ListBoxItem)win.Rows.ItemContainerGenerator.ContainerFromIndex(index);
        var dots=Descendants<Button>(row).First(b=>b.Content as string=="•••");
        Click(dots);
        var menu=dots.ContextMenu;
        try
        {
            menu.UpdateLayout();
            Check(menu.IsOpen && menu.Items.Count==options,$"Menú con {options} opciones");
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth),(int)Math.Ceiling(menu.ActualHeight),
                96,96,PixelFormats.Pbgra32);
            bmp.Render(menu);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var stream=File.Create($".tools/menu-{options}.png");
            encoder.Save(stream);
            var pixel=new byte[4];
            foreach(MenuItem item in menu.Items)
            {
                int y=(int)item.TranslatePoint(new Point(0,item.ActualHeight/2),menu).Y;
                bmp.CopyPixels(new Int32Rect(9,y,1,1),pixel,4,0);
                Check(pixel[3]==255 && pixel.Take(3).Max()<128,$"Fondo oscuro al inicio de «{item.Header}»");
            }
        }
        finally { menu.IsOpen=false; }
        bool opened=false;
        win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            var form=win.OwnedWindows.OfType<Form>().Single(f=>f.IsVisible);
            opened=form.Title=="Editar entrada" && Descendants<TextBox>(form).First().Text.Length>0;
            form.Close();
        }));
        ((MenuItem)menu.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(opened,"Editar capítulo abre el formulario con el título");
    }

    static void Real(string[] args,string temp)
    {
        string home=args.Contains("--seed") ? Path.GetFullPath("dist/SeriesManager") : Path.Combine(temp,"Real");
        using var db=new Storage(home);
        if (db.Shows.Count>0) throw new Exception("La biblioteca de destino ya contiene fichas. Se cancela la carga inicial.");
        foreach(var (folder,title,count,total) in new[]{
            (@"J:\Naruto\naruto español entero","Naruto",217,220),
            (@"J:\Naruto\naruto shipuden español entero","Naruto Shippuden",500,500)})
        {
            var show=new Show { Name=title,Kind="Anime" };
            var scan=Importer.Scan(home,folder);
            Check(Importer.Merge(show,scan,home)==count && scan.SelectMany(e=>Enumerable.Range(e.Number!.Value,e.Count))
                .SequenceEqual(Enumerable.Range(1,total)),$"{title} · {count} vídeos, 1–{total} sin huecos ni solapamientos");
            Check(Importer.Merge(show,Importer.Scan(home,folder),home)==0,title+" sin duplicados al reimportar");
            string expected=Path.Combine(folder,scan[0].Title+(count==217 ? ".avi" : ".mkv"));
            string localHome=Path.Combine(Path.GetPathRoot(folder)!,"SeriesManager");
            var media=scan[0].File!;
            var copies=DriveInfo.GetDrives().Where(d=>d.DriveType is DriveType.Fixed or DriveType.Removable)
                .Count(d=>File.Exists(Path.Combine(d.Name,media.FromRoot)));
            Check(media.Find(home)==(copies==1 ? expected : null),title+" · solo resuelve una copia inequívoca desde otro disco");
            Check(media.Find(localHome)==expected,title+" · prioridad al propio disco");
            if (args.Contains("--player"))
            {
                var sample=new Playback();
                Player.Play(temp,media.Find(localHome)!,sample,()=>{},Path.GetFullPath(".tools/player/mpv.exe"),
                    "--vo=null","--ao=null","--frames=6").GetAwaiter().GetResult();
                Check(sample.Duration>60,title+" · decodificación de muestra real con MPV");
            }
            db.Shows.Add(show);
        }
        if (args.Contains("--render"))
        {
            var app=new App();
            app.InitializeComponent();
            var win=new MainWindow(db);
            win.ShowInTaskbar=false;
            win.ShowActivated=false;
            win.WindowStartupLocation=WindowStartupLocation.Manual;
            win.Left=-9000;
            win.Top=-9000;
            win.Show();
            void Snapshot(string file)
            {
                var root=(FrameworkElement)win.Content;
                win.UpdateLayout();
                Console.WriteLine($"{root.RenderSize} hero {win.Hero.RenderSize} list {win.Rows.RenderSize}");
                var surface = new DrawingVisual();
                using(var dc = surface.RenderOpen())
                {
                    var rect=new Rect(root.RenderSize);
                    dc.DrawRectangle(win.Background,null,rect);
                    dc.DrawRectangle(new VisualBrush(root){ ViewboxUnits=BrushMappingMode.Absolute, Viewbox=rect },null,rect);
                }
                var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
                bmp.Render(surface);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var stream=File.Create(".tools/"+file+".png");
                encoder.Save(stream);
            }
            Snapshot("biblioteca");
            Check(win.Hero.ActualWidth>win.ActualWidth*.8,"Biblioteca a lo ancho de la ventana");
            win.Open(db.Shows[1]);
            Snapshot("detalle");
            Check(win.Rows.Items.Count==500,"Vista WPF con 500 entradas");
            win.Search.Text="Shippuden - 334";
            Check(win.Rows.Items.Count==1,"Búsqueda en los capítulos");
            win.Open(null);
            win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                var dialog=app.Windows.OfType<Form>().Single();
                var panel=(StackPanel)((ScrollViewer)dialog.Content).Content;
                var fields=panel.Children.OfType<TextBox>().ToList();
                fields[0].Text="Serie de prueba";
                fields[1].Text="12";
                var row=panel.Children.OfType<DockPanel>().Last();
                var save=((StackPanel)row.Children[0]).Children.OfType<Button>().Last();
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            win.New.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(win.Rows.Items.Count==12 && db.Shows.Last().Episodes.All(e=>e.File==null),
                "Creación manual sin temporada inicial y con 12 capítulos");
            var film=new Show { Name="The Last",Kind="Película" };
            film.AddBatch("",1,1,"Película","The Last");
            db.Shows.Add(film);
            var owner=db.Shows[1].Episodes[492];
            var destination=db.Shows[1].Episodes[493];
            win.Open(null);
            win.Search.Text="shippuden 493";
            win.UpdateLayout();
            Snapshot("busqueda");
            Check(win.Hits.Items.Count==1 && ((Destination)win.Hits.Items[0]).Id==owner.Id,"Búsqueda global de capítulo");
            Click(Descendants<Button>(win.Hits).First(b=>b.DataContext is Destination));
            win.UpdateLayout();
            Check(win.Rows.SelectedIndex==492 && win.Rows.Items.Count==500,"Salto al resultado sin perder los demás capítulos");
            void Dialog(Action<Form> action) => win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                var dialog=app.Windows.OfType<Form>().Last(f=>f.IsVisible);
                dialog.UpdateLayout();
                action(dialog);
            }));
            Dialog(form=>{
                Descendants<TextBox>(form).First().Text="Antes de continuar, mira The Last.";
                Dialog(picker=>{
                    Descendants<TextBox>(picker).First().Text="The Last";
                    picker.UpdateLayout();
                    Click(Descendants<Button>(picker).First(b=>b.DataContext is Destination d && d.Id==film.Id));
                });
                Click(Descendants<Button>(form).First(b=>b.ToolTip?.ToString()=="Elegir ficha o capítulo…"));
                Click(Descendants<Button>(form).First(b=>b.IsDefault));
            });
            var container=(ListBoxItem)win.Rows.ItemContainerGenerator.ContainerFromIndex(492);
            var dots=Descendants<Button>(container).First(b=>b.Content as string=="•••");
            Click(dots);
            var menu=dots.ContextMenu;
            var add=menu.Items.OfType<MenuItem>().First(item=>item.Header as string=="Añadir aviso");
            menu.IsOpen=false;
            add.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(owner.Notices!.Single() is { Before:false } note && note.TargetId==film.Id,"Formulario de aviso con enlace a ficha");
            win.Navigate(new(db.Shows[1],owner));
            Snapshot("avisos");
            CheckMenu(win,492,3);
            CheckMenu(win,493,2);
            Dialog(form=>Click(Descendants<Button>(form).First(b=>b.Content is TextBlock t && t.Text.StartsWith("Ir a la ficha"))));
            Click(Descendants<Button>(win.Rows).First(b=>b.DataContext is MainWindow.NoteView));
            Check(win.Rows.Items.Count==1 && win.Rows.Visibility==Visibility.Visible,"Abrir la ficha enlazada");
            film.Episodes[0].Notices=[new("Volver",false,destination.Id)];
            win.Open(film);
            win.UpdateLayout();
            Dialog(form=>Click(Descendants<Button>(form).First(b=>b.Content is TextBlock t && t.Text.StartsWith("Ir al capítulo"))));
            Click(Descendants<Button>(win.Rows).First(b=>b.DataContext is MainWindow.NoteView));
            win.UpdateLayout();
            Check(win.Rows.SelectedIndex==493 && win.Rows.ItemContainerGenerator.ContainerFromIndex(493)!=null,
                "Regreso al capítulo 494 seleccionado y visible");
            foreach(var episode in db.Shows[1].Episodes.Take(493)) db.History.Edit(episode).Mark(true);
            win.Open(db.Shows[1]);
            Check(win.Upcoming.Items.Count==1,"Aviso del 493 junto a Continuar");
            db.History.Edit(film.Episodes[0]).Mark(true);
            win.Open(null);
            Check(win.HomeNotices.Items.Count==1 && ((MainWindow.NoteView)win.HomeNotices.Items[0]).Note.TargetId==destination.Id,
                "Tras ver la película se muestra el regreso al 494 en inicio");
            win.Open(db.Shows[1]);
            Dialog(form=>{
                Descendants<TextBox>(form).First().Text="Aviso editado";
                Click(Descendants<Button>(form).First(b=>b.Content as string=="Antes"));
                Click(Descendants<Button>(form).First(b=>b.Content is TextBlock t && t.Text=="Quitar"));
                Click(Descendants<Button>(form).First(b=>b.IsDefault));
            });
            win.EditNotice(owner,new(owner,owner.Notices![0],0));
            Check(owner.Notices.Single() is { Before:true, TargetId:null, Message:"Aviso editado" },"Editar mensaje, posición y quitar enlace");
            win.Close();
        }
        if (args.Contains("--seed")) { db.SaveShows(); db.SaveHistory(); }
    }
}
