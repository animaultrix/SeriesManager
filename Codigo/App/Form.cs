using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace SeriesManager;

internal sealed class Form : Window
{
    readonly StackPanel stack = new() { Margin=new(26,18,26,24) };
    public bool Remove { get; private set; }
    public Form(Window owner,string title)
    {
        Owner = owner;
        Icon = owner.Icon;
        Style = (Style)FindResource(typeof(Window));
        Title = title;
        Width = 475;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Content = new ScrollViewer { Content=stack, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
        stack.Children.Add(new TextBlock { Text=title, FontSize=23, FontWeight=FontWeights.Bold });
    }
    public void Add(UIElement element) => stack.Children.Add(element);
    public void Label(string text) => Add(new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap, Margin=new(0,14,0,6),Foreground=(Brush)FindResource("Muted") });
    public TextBox Field(string text,string value="")
    {
        Label(text);
        var box = new TextBox { Text=value, MaxLength=160 };
        stack.Children.Add(box);
        if (stack.Children.Count==3) Loaded += (_,_)=>{box.Focus(); box.SelectAll();};
        return box;
    }
    public Func<string> Choice(string label,string current,params string[] items)
    {
        Label(label);
        var wrap = new WrapPanel();
        stack.Children.Add(wrap);
        void Paint()
        {
            foreach(Button btn in wrap.Children)
                btn.Style = (Style)FindResource((string)btn.Content==current ? "Primary" : typeof(Button));
        }
        foreach(var name in items)
        {
            var btn = new Button { Content=name,Padding=new(10,7,10,7),Margin=new(0,0,5,4) };
            btn.Click += (_,_)=>{current=name;Paint();};
            wrap.Children.Add(btn);
        }
        Paint();
        return ()=>current;
    }
    public Func<string?> FileField(bool cover,string? existing)
    {
        Label(cover ? "Portada · JPG, PNG o BMP" : "Vídeo local (opcional)");
        var line = new DockPanel();
        var pick = new Button { Content="Elegir…" };
        var clear = new Button { Content="Quitar" };
        var name = new TextBlock { VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis };
        void Update() => name.Text=existing==null ? (cover ? "Automática" : "Sin archivo") : Path.GetFileName(existing);
        pick.Click += (_,_)=>{
            var dialog = new OpenFileDialog { Filter=cover ? "Imágenes|*.jpg;*.jpeg;*.png;*.bmp" : "Vídeo|"+Importer.Types };
            if (dialog.ShowDialog(this)==true) { existing=dialog.FileName; Update(); }
        };
        clear.Click += (_,_)=>{ existing=null; Update(); };
        Update();
        line.Children.Add(pick); line.Children.Add(clear); line.Children.Add(name); stack.Children.Add(line);
        return ()=>existing;
    }
    public bool Run(Func<string?> validate,bool remove=false,string? confirmation=null)
    {
        var line = new DockPanel { Margin=new(0,24,0,0) };
        if (remove)
        {
            var del = new Button { Content="Eliminar", Foreground=Brushes.LightSalmon, Background=Brushes.Transparent };
            del.Click += (_,_)=>{
                if (MessageBox.Show(this,confirmation ?? "¿Eliminar de la biblioteca? Los archivos originales se conservarán.","Confirmar",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                { Remove=true; DialogResult=true; }
            };
            line.Children.Add(del);
        }
        var buttons = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
        buttons.Children.Add(new Button { IsCancel=true, Content="Cancelar" });
        var ok = new Button { Content="Guardar", IsDefault=true, Style=(Style)FindResource("Primary"),Margin=new(0) };
        ok.Click += (_,_)=>{
            try
            {
                if (validate() is string warning) MessageBox.Show(this,warning,Title);
                else DialogResult=true;
            }
            catch (Exception ex) { MessageBox.Show(this,ex.Message,Title); }
        };
        buttons.Children.Add(ok);
        line.Children.Add(buttons);
        stack.Children.Add(line);
        return ShowDialog()==true;
    }
}
