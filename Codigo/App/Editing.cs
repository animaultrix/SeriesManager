using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace SeriesManager;

public partial class MainWindow
{
    void Create(object sender,RoutedEventArgs e) => ShowForm(null);
    void EditShow(object sender,RoutedEventArgs e) => ShowForm(current);
    void ShowForm(Show? existing)
    {
        var s=existing ?? new Show();
        var dialog=new Form(this,existing==null ? "Nueva ficha" : "Editar ficha");
        var name=dialog.Field("Título",s.Name);
        var kind=dialog.Choice("Tipo",s.Kind,"Serie","Anime","Película","OVA","Otro");
        var cover=dialog.FileField(true,s.Cover);
        var count=existing==null ? dialog.Field("Capítulos sin archivo · deja 0 si vas a importar","0") : null;
        dialog.Label("Gestiona las temporadas desde la ficha con «＋ Temporada».");
        if (!dialog.Run(()=>{
            if (string.IsNullOrWhiteSpace(name.Text)) return "Escribe un título.";
            if (!int.TryParse(count?.Text ?? "0",out int n) || n<0 || n>10000) return "Indica entre 0 y 10 000 capítulos.";
            string? file=cover();
            if (file!=null && Path.IsPathRooted(file))
            {
                Art.Load(file);
                string dest=Guid.NewGuid()+Path.GetExtension(file);
                File.Copy(file,Path.Combine(db.Data,dest));
                file=dest;
            }
            s.Name=name.Text.Trim(); s.Kind=kind(); s.Cover=file;
            if (n>0) s.AddBatch("",1,n,s.Kind is "Película" or "OVA" ? s.Kind : "Capítulo",s.Kind=="Película" ? s.Name : "");
            return null;
        },existing!=null)) return;
        if (dialog.Remove) db.Shows.Remove(s);
        else if (existing==null) db.Shows.Add(s);
        Open(dialog.Remove ? null : s);
        Save();
    }

    readonly string[] kinds=["Capítulo","Película","OVA","Especial","Otro"];
    void Add(object sender,RoutedEventArgs e)=>Batch(false);
    void AddSeason(object sender,RoutedEventArgs e)=>Batch(true);
    void EditSeason()
    {
        if (season is null or "") return;
        var s=current!;
        var dialog=new Form(this,"Editar temporada");
        var name=dialog.Field("Nombre",season);
        if (!dialog.Run(()=>{
            var value=name.Text.Trim();
            if (value=="" || (value!=season && s.Groups().Contains(value)))
                return "Elige un nombre de temporada distinto.";
            return null;
        },!s.Season(season).Any())) return;
        var old=season;
        season=dialog.Remove ? null : name.Text.Trim();
        int i=s.Seasons.IndexOf(old);
        if (i>=0 && season==null) s.Seasons.RemoveAt(i);
        else if (i>=0) s.Seasons[i]=season!;
        foreach (var ep in s.Season(old).ToList()) ep.Season=season!;
        Save();
    }
    void Batch(bool newSeason)
    {
        var s=current!;
        var dialog=new Form(this,newSeason ? "Nueva temporada" : "Añadir capítulos");
        var seasonBox=dialog.Field("Temporada"+(newSeason ? "" : " (opcional)"),
            newSeason ? $"Temporada {s.Groups().Count(v=>v!="")+1}" : season ?? "");
        var kind=dialog.Choice("Tipo",s.Kind is "Película" or "OVA" ? s.Kind : "Capítulo",kinds);
        var name=dialog.Field("Título o prefijo (opcional)",s.Kind=="Película" ? s.Name : "");
        var start=dialog.Field("Número inicial",newSeason ? "1" : (s.Season(seasonBox.Text).Select(e=>(e.Number??0)+e.Count-1).DefaultIfEmpty().Max()+1).ToString());
        var amount=dialog.Field(newSeason ? "Cantidad · deja 0 si vas a importar" : "Cantidad",newSeason ? "0" : "1");
        if (!dialog.Run(()=>{
            var key=seasonBox.Text.Trim();
            if (newSeason && (key=="" || s.Groups().Contains(key))) return "Elige un nombre de temporada nuevo.";
            if (!int.TryParse(start.Text,out var i) || i<0 || i>99999 ||
                !int.TryParse(amount.Text,out var n) || n<(newSeason ? 0 : 1) || n>10000)
                return "Revisa la numeración y la cantidad (máximo 10 000).";
            if (newSeason) s.Seasons.Add(key);
            s.AddBatch(key,i,n,kind(),name.Text.Trim());
            return null;
        })) return;
        season=seasonBox.Text.Trim()=="" ? null : seasonBox.Text.Trim();
        Search.Text="";
        Save();
        if (Rows.Items.Count>0) Rows.ScrollIntoView(Rows.Items[^1]);
    }
    void EditEpisode(object sender,RoutedEventArgs args)
    {
        var ep=Item(sender);
        var dialog=new Form(this,"Editar entrada");
        var title=dialog.Field("Título en la biblioteca",ep.Title);
        var group=dialog.Field("Temporada (opcional)",ep.Season);
        var kind=dialog.Choice("Tipo",ep.Kind,kinds);
        var index=dialog.Field("Posición en la serie",(current!.Episodes.IndexOf(ep)+1).ToString());
        var video=dialog.FileField(false,ep.File?.FromRoot);
        if (!dialog.Run(()=>{
            if (title.Text.Trim()=="") return "Escribe un título.";
            if (!int.TryParse(index.Text,out var i) || i<1 || i>current.Episodes.Count)
                return $"Indica una posición entre 1 y {current.Episodes.Count}.";
            string? path=video();
            if (path==null) ep.File=null;
            else if (Path.IsPathRooted(path))
            {
                if (current.Episodes.Any(e=>e!=ep && path.Equals(e.File?.Find(db.Home),StringComparison.OrdinalIgnoreCase)))
                    return "Este vídeo ya está vinculado a otra entrada.";
                ep.File=MediaPath.Create(db.Home,path);
            }
            ep.Title=title.Text.Trim(); ep.Kind=kind(); ep.Season=group.Text.Trim();
            current.Move(ep,current.Episodes[i-1]);
            return null;
        },true)) return;
        if (dialog.Remove) current.Episodes.Remove(ep);
        Save();
    }
    async void Import(object sender,RoutedEventArgs e)
    {
        var folder=new OpenFolderDialog { Title="Importar vídeos y subcarpetas"+(season is null or "" ? "" : " en "+season) };
        if (folder.ShowDialog(this)!=true) return;
        var show=current!;
        try
        {
            busy=true; IsEnabled=false; Status.Text="Buscando vídeos…";
            int added=await Task.Run(()=>{
                var files=Importer.Scan(db.Home,folder.FolderName,season ?? "");
                return Importer.Merge(show,files,db.Home);
            });
            Search.Text="";
            if (added>0) Save();
            else Render();
            if (!dirty) Status.Text=added==0 ? "No se encontraron vídeos nuevos. Se conservó el orden." :
                $"Se añadieron {added} vídeos a {show.Name}. Los originales se conservan en su carpeta.";
        }
        catch(Exception ex) { Render(); Error(ex); }
        finally { busy=false; IsEnabled=true; }
    }

    Episode? drag;
    Point origin;
    ListBoxItem? Container(DragEventArgs e) =>
        ItemsControl.ContainerFromElement(Rows,e.OriginalSource as DependencyObject) as ListBoxItem;
    void StartDrag(object sender,MouseButtonEventArgs e)
    {
        drag=null;
        var source=e.OriginalSource as DependencyObject;
        while (source is Visual && source!=Rows)
        {
            if (source is Button) return;
            if (source is ListBoxItem { DataContext: Row row })
            {
                drag=row.Item; origin=e.GetPosition(Rows); return;
            }
            source=VisualTreeHelper.GetParent(source);
        }
    }
    void DragRow(object sender,MouseEventArgs e)
    {
        if (drag==null || e.LeftButton!=MouseButtonState.Pressed || (e.GetPosition(Rows)-origin).Length<7) return;
        try { DragDrop.DoDragDrop(Rows,new DataObject("SeriesManager.Row",drag.Id.ToString()),DragDropEffects.Move); }
        finally { drag=null; }
    }
    void OverRow(object sender,DragEventArgs e)
    {
        e.Handled=true;
        e.Effects=DragDropEffects.None;
        if (drag==null || Container(e) is not ListBoxItem item) return;
        e.Effects=DragDropEffects.Move;
        item.IsSelected=true;
        var y=e.GetPosition(Rows).Y;
        int idx=Rows.SelectedIndex;
        if (y<28 && idx>0) Rows.ScrollIntoView(Rows.Items[idx-1]);
        if (y>Rows.ActualHeight-28 && idx<Rows.Items.Count-1) Rows.ScrollIntoView(Rows.Items[idx+1]);
    }
    void DropRow(object sender,DragEventArgs e)
    {
        if (drag==null || Container(e)?.DataContext is not Row row || row.Item==drag) return;
        current!.Move(drag,row.Item);
        Save();
    }
}
