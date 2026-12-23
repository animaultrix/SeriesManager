using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SeriesManager;

public partial class MainWindow : Window
{
    readonly Storage db;
    History History => db.History;
    Show? current;
    string? season;
    bool busy;
    bool dirty;
    static SolidColorBrush Color(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    readonly Brush muted = Color("#A8B1CA"), accent = Color("#60E6BD");
    public MainWindow(Storage db)
    {
        this.db=db;
        InitializeComponent();
        PreviewKeyDown+=(_,e)=>{
            if (e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control)
            { Search.Focus(); Search.SelectAll(); e.Handled=true; }
        };
        MaxHeight=SystemParameters.WorkArea.Height;
        MaxWidth=SystemParameters.WorkArea.Width;
        Closing += (_,e)=>{
            if (busy) { e.Cancel=true; MessageBox.Show(this,"Cierra primero el reproductor o espera a que termine la importación."); }
            else if (dirty && !SaveAll())
                e.Cancel = MessageBox.Show(this,"Quedan cambios sin guardar. ¿Salir y perderlos?","SeriesManager",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes;
        };
        Render();
    }
    bool SaveAll()
    {
        try { db.SaveShows(); db.SaveHistory(); dirty=false; return true; }
        catch(Exception ex) { dirty=true; Error(ex); return false; }
    }
    void Error(Exception ex) => MessageBox.Show(this,ex.Message,"SeriesManager",MessageBoxButton.OK,MessageBoxImage.Warning);
    void Save(bool history=false)
    {
        try
        {
            if (dirty) SaveAll();
            else if (history) db.SaveHistory();
            else db.SaveShows();
        }
        catch(Exception ex) { dirty=true; Error(ex); }
        Render();
    }
    void Home(object sender,RoutedEventArgs e) => Open(null);
    internal void Open(Show? show)
    {
        current=show;
        season=null;
        Search.Text="";
        Render();
        if (show!=null && Rows.Items.Count>0) Rows.ScrollIntoView(Rows.Items[0]);
    }
    void SearchChanged(object sender,TextChangedEventArgs e)
    {
        if (!IsInitialized) return;
        if (current==null) Render();
        else { SearchControls(); RenderRows(current); }
    }
    void ClearQuery(object sender,RoutedEventArgs e) { Search.Clear(); Search.Focus(); }
    void SearchKey(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Escape) Search.Clear();
        if (e.Key!=Key.Enter) return;
        if (current==null && Hits.Items.Count>0 && ResultsPanel.IsVisible) Navigate((Destination)Hits.Items[0]);
        else if (current!=null && Rows.Items.Count>0) Navigate(new(current,((Row)Rows.Items[0]).Item));
    }
    void SearchControls()
    {
        Hint.Visibility=Search.Text=="" ? Visibility.Visible : Visibility.Hidden;
        ClearSearch.Visibility=Search.Text=="" ? Visibility.Collapsed : Visibility.Visible;
        Hint.Text=current==null ? "Buscar títulos y capítulos…" : "Buscar capítulo o número…";
    }
    static string Clock(double seconds) => TimeSpan.FromSeconds(seconds).ToString(seconds>=3600 ? @"h\:mm\:ss" : @"mm\:ss");
    static TextBlock Text(string text,double size,Brush? color=null,bool bold=false,double top=0) =>
        new() { Text=text, FontSize=size, TextTrimming=TextTrimming.CharacterEllipsis, Foreground=color ?? Brushes.White,
            FontWeight=bold ? FontWeights.Bold : FontWeights.Normal, Margin=new(0,top,0,0) };
    Button ActionButton(string text,Action click,bool primary=true)
    {
        var b = new Button { Content=Text(text,14,primary ? Color("#102824") : Brushes.White,true),
            HorizontalAlignment=HorizontalAlignment.Left, Margin=new(0,0,7,5) };
        if (primary) b.Style=(Style)FindResource("Primary");
        b.Click += (_,_)=>click();
        return b;
    }
    FrameworkElement Meter(Show s,double width)
    {
        var (done,total)=History.Stats(s);
        var panel = new StackPanel { Width=width, HorizontalAlignment=HorizontalAlignment.Left };
        var line = new Grid { Margin=new(0,6,0,8) };
        line.Children.Add(Text($"{done} de {total} vistos",13,muted));
        double fraction=total>0 ? (double)done/total : 0;
        var percent=Text($"{Math.Floor(fraction*100)} %",13,accent,true);
        percent.HorizontalAlignment=HorizontalAlignment.Right;
        line.Children.Add(percent); panel.Children.Add(line);
        panel.Children.Add(new Border { Background=Color("#354055"),Height=5,CornerRadius=new(3),
            Child=new Border { Background=accent,Width=width*fraction,CornerRadius=new(3),HorizontalAlignment=HorizontalAlignment.Left } });
        return panel;
    }
    Button NextButton(Show s,Episode next)
    {
        var p=History.State(next);
        var text=next.File==null ? "✓   Marcar visto" : p.Seconds>0 ? "▶   Continuar en "+Clock(p.Seconds) :
            s.Episodes.Any(e=>History.State(e).Watched) ? "▶   Continuar" : "▶   Reproducir";
        return ActionButton(text,()=>{ if (next.File==null) ToggleEpisode(next); else Play(next); });
    }
    void Render()
    {
        bool home=current==null;
        bool searching=home && !string.IsNullOrWhiteSpace(Search.Text);
        New.Visibility=home ? Visibility.Visible : Visibility.Collapsed;
        Library.Visibility=home && !searching ? Visibility.Visible : Visibility.Collapsed;
        ResultsPanel.Visibility=searching ? Visibility.Visible : Visibility.Collapsed;
        Details.Visibility=home ? Visibility.Collapsed : Visibility.Visible;
        SearchControls();
        Status.Text=home ? "Biblioteca local   ·   "+db.Shows.Sum(s=>s.Episodes.Sum(e=>e.Count))+" capítulos y extras" :
            "Arrastra para ordenar   ·   •••  para editar o añadir avisos   ·   En MPV, A cambia el audio y S los subtítulos";
        if (searching)
        {
            Hits.ItemsSource=new CatalogSearch(Search.Text).Results(db.Shows).ToList();
            Found.Text=Hits.Items.Count switch { 0=>"Sin coincidencias",1=>"1 resultado",var n=>$"{n} resultados" };
            if (Hits.Items.Count>0) Hits.ScrollIntoView(Hits.Items[0]);
        }
        else if (home) RenderLibrary();
        else RenderDetails(current!);
        if (dirty) Status.Text="Hay cambios sin guardar. Comprueba el espacio y los permisos del disco.";
    }
    void RenderLibrary()
    {
        var feature=db.Shows.Where(s=>History.Next(s)!=null)
            .OrderByDescending(s=>s.Episodes.Max(e=>History.State(e).Updated)).FirstOrDefault();
        Hero.Visibility=feature==null && db.Shows.Count>0 ? Visibility.Collapsed : Visibility.Visible;
        Hero.Background=Art.Cover(db.Data,feature,true);
        var banner=new StackPanel { Margin=new(28,0,0,0),VerticalAlignment=VerticalAlignment.Center,MaxWidth=530,HorizontalAlignment=HorizontalAlignment.Left };
        Hero.Child=new Border { CornerRadius=new(17),Background=new LinearGradientBrush(Color("#FF141827").Color,Color("#00141827").Color,0),Child=banner };
        var next=feature==null ? null : History.Next(feature);
        HomeNotices.ItemsSource=OnHome(feature,next);
        banner.Children.Add(Text(feature==null ? "SERIESMANAGER" : feature.Episodes.Any(e=>History.State(e).Updated!=default) ? "SEGUIR VIENDO" : "PARA EMPEZAR",12,accent,true));
        banner.Children.Add(Text(feature?.Name ?? "Tu biblioteca portátil",32,null,true,4));
        banner.Children.Add(Text(next?.Title ?? "Crea una ficha para importar vídeos o llevar la cuenta a mano.",15,Brushes.WhiteSmoke,false,3));
        var buttons=new StackPanel { Orientation=Orientation.Horizontal, Margin=new(0,18,0,0) };
        banner.Children.Add(buttons);
        if (feature!=null && next!=null)
        {
            buttons.Children.Add(NextButton(feature,next));
            buttons.Children.Add(ActionButton("Ver ficha",()=>Open(feature),false));
        }
        else buttons.Children.Add(ActionButton("＋   Crear mi primera ficha",()=>ShowForm(null)));
        Cards.Children.Clear();
        var shows=db.Shows;
        Total.Text=shows.Count==1 ? "1 título" : $"{shows.Count} títulos";
        foreach(var s in shows)
        {
            var stack = new StackPanel { Width=218 };
            var art=new Border { Height=255, Background=Art.Cover(db.Data,s), CornerRadius=new(12) };
            var overlay=new Grid();
            overlay.Children.Add(new Border { HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                Background=Color("#CD121523"), CornerRadius=new(6), Margin=new(12),Padding=new(10,4,10,5),Child=Text(s.Kind,12,null,true) });
            if (s.Cover==null)
            {
                var title=Text(s.Name.ToUpperInvariant(),23,null,true);
                title.TextWrapping=TextWrapping.Wrap; title.MaxHeight=65; title.Margin=new(15,0,12,16);
                title.VerticalAlignment=VerticalAlignment.Bottom; overlay.Children.Add(title);
            }
            art.Child=overlay; stack.Children.Add(art);
            stack.Children.Add(Text(s.Name,17,null,true,11));
            stack.Children.Add(Meter(s,218));
            var card=new Button { Content=stack,Background=Brushes.Transparent,Padding=new(0),Margin=new(0,0,22,12),ToolTip=s.Name };
            card.Click+=(_,_)=>Open(s);
            Cards.Children.Add(card);
        }
    }

    sealed record Row(Episode Item,string Index,string Title,string Meta,string Mark,Brush Color,string Action,
        NoteView[]? Before,NoteView[]? After);
    void RenderDetails(Show s)
    {
        var box=new DockPanel();
        Summary.Child=box;
        box.Children.Add(new Border { Width=100,Height=136,Background=Art.Cover(db.Data,s),CornerRadius=new(8),Margin=new(0,0,20,0) });
        var next=History.Next(s);
        Upcoming.ItemsSource=s.Episodes.Count>1 ? Related(s,next) : null;
        if (next!=null)
        {
            var button=NextButton(s,next);
            DockPanel.SetDock(button,Dock.Right);
            button.VerticalAlignment=VerticalAlignment.Center; box.Children.Add(button);
        }
        var info=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
        info.Children.Add(Text(s.Kind.ToUpperInvariant(),12,accent,true));
        info.Children.Add(Text(s.Name,25,null,true));
        info.Children.Add(Meter(s,270));
        info.Children.Add(Text(next==null ? (s.Episodes.Count>0 ? "Todo visto" : "Importa una carpeta o añade capítulos sin vídeo.") :
            "Siguiente · "+next.Title+(next.File==null ? "  (sin archivo)" : ""),13,muted,false,10));
        box.Children.Add(info);
        Filters.Children.Clear();
        var seasons=s.Groups().ToList();
        if (season!=null && !seasons.Contains(season)) season=null;
        if (seasons.Any(t=>t!=""))
            foreach(var value in seasons.Cast<string?>().Prepend(null))
            {
                var button=ActionButton(value==null ? "Todos" : value=="" ? "Sin temporada" : value,
                    ()=>{season=value;Render();},season==value);
                button.Padding=new(12,5,12,5);
                Filters.Children.Add(button);
            }
        if (season is not (null or "")) Filters.Children.Add(ActionButton("Editar temporada",EditSeason,false));
        RenderRows(s);
    }
    void RenderRows(Show s)
    {
        var query=new CatalogSearch(Search.Text);
        var rows=s.Episodes.Select((e,i)=>(e,i))
            .Where(x=>(season==null || x.e.Season==season) && query.Includes(s,x.e))
            .Select(x=>{
            var (e,i)=x;
            var p=History.State(e);
            var meta=string.Join("  ·  ",new[]{e.Season,e.Count==2 ? $"Doble {e.Number}–{e.Number+1}" : e.Kind,
                e.File==null ? "Sin archivo" : Path.GetExtension(e.File.FromRoot).TrimStart('.').ToUpperInvariant(),
                p.Seconds>0 ? Clock(p.Seconds)+" / "+Clock(p.Duration) : ""}.Where(x=>x!=""));
            return new Row(e,(i+1).ToString("00"),e.Title,meta,p.Watched ? "✓  Visto" : "○  Pendiente",
                p.Watched ? accent : muted,e.File==null ? "Vincular" : p.Seconds>0 ? "▶  Continuar" : "▶  Ver",
                Notes(e,true),Notes(e,false));
        }).ToList();
        // Al alternar el estado de una fila, conserva el punto de lectura de la lista.
        var scroll=VisualTreeHelper.GetChildrenCount(Rows)>0 &&
            VisualTreeHelper.GetChild(Rows,0) is Border { Child:ScrollViewer viewer } ? viewer : null;
        var offset=scroll?.VerticalOffset ?? 0;
        bool sameRows=Rows.ItemsSource is List<Row> previous && previous.Count==rows.Count &&
            previous.Select(r=>r.Item).SequenceEqual(rows.Select(r=>r.Item));
        Rows.ItemsSource=rows;
        if (sameRows) scroll?.ScrollToVerticalOffset(offset);
        RowCount.Text=rows.Count switch { 0=>"Sin capítulos",1=>"1 entrada",var n=>$"{n} entradas" };
    }
    void Toggle(object sender,RoutedEventArgs e) => ToggleEpisode(Item(sender));
    static Episode Item(object sender) => ((Row)((Button)sender).DataContext).Item;
    void ToggleEpisode(Episode ep)
    {
        History.Edit(ep).Mark(!History.State(ep).Watched);
        Save(true);
    }
    void PlayRow(object sender,RoutedEventArgs e)
    {
        if (Item(sender).File==null) EditEpisode(sender,e);
        else Play(Item(sender));
    }
    async void Play(Episode ep)
    {
        if (busy) return;
        try
        {
            busy=true; IsEnabled=false;
            Status.Text="Reproduciendo   ·   A  Audio     S  Subtítulos     Espacio  Pausa     Q  Salir";
            var file=ep.File!.Find(db.Home) ?? throw new IOException("No se encontró una copia única del vídeo. Abre SeriesManager desde el disco de la serie o usa ••• para volver a vincularlo.");
            await Player.Play(db.Home,file,History.Edit(ep),db.SaveHistory);
        }
        catch(Exception ex) { Error(ex); }
        finally { busy=false; IsEnabled=true; Render(); }
    }
}
