using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace SeriesManager;

public partial class MainWindow
{
    internal sealed record NoteView(Episode Owner,Notice Note,int Index)
    {
        public string Preview => Note.Message.ReplaceLineEndings(" ");
        public string Cue => Note.TargetId==null ? "Leer  ›" : "Ver enlace  ↗";
    }
    static NoteView[]? Notes(Episode episode,bool before) =>
        episode.Notices?.Select((n,i)=>new NoteView(episode,n,i)).Where(v=>v.Note.Before==before).ToArray();

    IEnumerable<NoteView> OnHome(Show? feature,Episode? next)
    {
        var last=db.Shows.SelectMany(s=>s.Episodes).MaxBy(e=>History.State(e).Updated);
        if (last!=null && History.State(last).Watched)
            foreach(var view in Notes(last,false) ?? []) yield return view;
        if (feature!=null)
            foreach(var view in Related(feature,next))
                if (view.Owner!=last || view.Note.Before) yield return view;
    }

    IEnumerable<NoteView> Related(Show show,Episode? next)
    {
        int position=next==null ? show.Episodes.Count : show.Episodes.IndexOf(next);
        if (position>0 && show.Episodes[position-1] is Episode previous && History.State(previous).Watched)
            foreach(var view in Notes(previous,false) ?? [])
            {
                // Mantener la anotación en la fila, sin volver a sugerir una película ya vista.
                var target=Destination.Find(db.Shows,view.Note.TargetId);
                if (target is {Episode:null} && target.Show.Episodes.Count>0 &&
                    target.Show.Episodes.All(e=>History.State(e).Watched)) continue;
                yield return view;
            }
        if (next!=null)
            foreach(var view in Notes(next,true) ?? []) yield return view;
    }

    internal void Navigate(Destination target)
    {
        Open(target.Show);
        if (target.Episode==null) return;
        var row=Rows.Items.Cast<Row>().FirstOrDefault(r=>r.Item==target.Episode);
        if (row==null) return;
        Rows.SelectedItem=row;
        Rows.UpdateLayout();
        int i=Rows.SelectedIndex;
        Rows.ScrollIntoView(Rows.Items[Math.Min(Rows.Items.Count-1,i+2)]);
        Rows.ScrollIntoView(row);
        Rows.Focus();
    }

    void EpisodeMenu(object sender,RoutedEventArgs args)
    {
        var anchor=(Button)sender;
        var ep=Item(anchor);
        var menu=new ContextMenu { PlacementTarget=anchor, Placement=PlacementMode.Bottom,
            Style=(Style)FindResource("EpisodeMenuStyle") };
        void Option(string caption,Action action)
        {
            var item=new MenuItem { Header=caption,Style=(Style)FindResource("EpisodeOption") };
            item.Click+=(_,_)=>action();
            menu.Items.Add(item);
        }
        Option("Editar capítulo o vincular vídeo",()=>EditEpisode(anchor,args));
        Option("Añadir aviso",()=>EditNotice(ep,null));
        foreach(var view in (Notes(ep,true) ?? []).Concat(Notes(ep,false) ?? []))
        {
            var preview=view.Preview;
            Option("Editar aviso · "+(preview.Length>32 ? preview[..32]+"…" : preview),()=>EditNotice(ep,view));
        }
        anchor.ContextMenu=menu;
        menu.Closed+=(_,_)=>anchor.ContextMenu=null;
        menu.IsOpen=true;
    }

    internal void EditNotice(Episode ep,NoteView? view)
    {
        var form=new Form(this,view==null ? "Añadir aviso" : "Editar aviso");
        var message=form.Field("Mensaje",view?.Note.Message ?? "");
        message.AcceptsReturn=true;
        message.TextWrapping=TextWrapping.Wrap;
        message.Height=92;
        message.MaxLength=2000;
        message.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var position=form.Choice("Posición · "+ep.Title,view?.Note.Before==true ? "Antes" : "Después","Antes","Después");
        Guid? id=view?.Note.TargetId;
        form.Label("Enlace opcional");
        var line=new DockPanel();
        var remove=new Button { Content=Text("Quitar",14,null,true),Margin=new(0,0,0,5) };
        DockPanel.SetDock(remove,Dock.Right);
        line.Children.Add(remove);
        var select=new Button { HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new(0,0,6,5) };
        line.Children.Add(select);
        form.Add(line);
        void Update()
        {
            var label=id==null ? "Elegir ficha o capítulo…" :
                Destination.Find(db.Shows,id)?.Label ?? "Destino eliminado · cambiar…";
            select.Content=Text(label,13);
            select.ToolTip=label;
            remove.Visibility=id==null ? Visibility.Collapsed : Visibility.Visible;
        }
        remove.Click+=(_,_)=>{ id=null; Update(); };
        select.Click+=(_,_)=>{
            var picker=new Form(form,"Elegir destino") { Width=560 };
            var filter=picker.Field("Busca por título o número de capítulo");
            var list=new ListBox { Height=285, Background=Brushes.Transparent, BorderThickness=new(0),
                Margin=new(0,10,0,10), ItemTemplate=(DataTemplate)FindResource("Hit") };
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            var empty=Text("Sin coincidencias",14,muted);
            void Filter()
            {
                list.ItemsSource=new CatalogSearch(filter.Text).Results(db.Shows).ToList();
                empty.Visibility=list.Items.Count==0 ? Visibility.Visible : Visibility.Collapsed;
                if (list.Items.Count>0) list.ScrollIntoView(list.Items[0]);
            }
            filter.TextChanged+=(_,_)=>Filter();
            filter.KeyDown+=(_,e)=>{
                if (e.Key==Key.Enter && list.Items.Count>0) Choose((Destination)list.Items[0]);
            };
            void Choose(Destination target) { id=target.Id; picker.DialogResult=true; }
            picker.Tag=(Action<Destination>)Choose;
            picker.Add(empty); picker.Add(list); picker.Add(new Button {Content="Cancelar",IsCancel=true});
            Filter();
            if (picker.ShowDialog()==true) Update();
        };
        Update();
        if (!form.Run(()=>string.IsNullOrWhiteSpace(message.Text) ? "Escribe un mensaje." : null,
            view!=null,"¿Eliminar este aviso?")) return;
        var note=new Notice(message.Text.Trim(),position()=="Antes",id);
        if (view==null) (ep.Notices??=[]).Add(note);
        else if (form.Remove)
        {
            ep.Notices!.RemoveAt(view.Index);
            if (ep.Notices.Count==0) ep.Notices=null;
        }
        else ep.Notices![view.Index]=note;
        Save();
    }

    void GoToHit(object sender,RoutedEventArgs args)
    {
        var button=(Button)sender;
        var target=(Destination)button.DataContext;
        if (Window.GetWindow(button)?.Tag is Action<Destination> choose) choose(target);
        else Navigate(target);
    }

    void ReadNotice(object sender,RoutedEventArgs args)
    {
        var view=(NoteView)((Button)sender).DataContext;
        var form=new Form(this,"Aviso");
        form.Label((view.Note.Before ? "Antes de " : "Después de ")+view.Owner.Title);
        form.Add(new TextBlock { Text=view.Note.Message,TextWrapping=TextWrapping.Wrap,FontSize=17,Margin=new(0,4,0,14) });
        var target=Destination.Find(db.Shows,view.Note.TargetId);
        if (target!=null)
        {
            form.Label(target.Label);
            form.Add(ActionButton(target.Episode==null ? "Ir a la ficha  ›" : "Ir al capítulo  ›",
                ()=>{form.Close(); Navigate(target);}));
        }
        else if (view.Note.TargetId!=null) form.Label("El contenido enlazado ya no está en la biblioteca.");
        var actions=new StackPanel { Orientation=Orientation.Horizontal, Margin=new(0,12,0,0) };
        actions.Children.Add(ActionButton("Editar aviso",()=>{form.Close();EditNotice(view.Owner,view);},false));
        actions.Children.Add(new Button { Content="Cerrar",IsCancel=true, Margin=new(0,0,0,5) });
        form.Add(actions);
        form.ShowDialog();
    }
}
