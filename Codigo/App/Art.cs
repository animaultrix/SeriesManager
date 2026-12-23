using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SeriesManager;

internal static class Art
{
    static Color C(string value) => (Color)ColorConverter.ConvertFromString(value);
    public static ImageSource Load(string path)
    {
        using var stream = File.OpenRead(path);
        var img = new BitmapImage();
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.DecodePixelWidth = 720;
        img.StreamSource = stream;
        img.EndInit();
        img.Freeze();
        return img;
    }

    public static Brush Cover(string data, Show? show, bool wide = false)
    {
        if (show?.Cover is string file)
        {
            try { return new ImageBrush(Load(Path.Combine(data,Path.GetFileName(file)))) { Stretch=Stretch.UniformToFill }; }
            catch { /* Una portada ausente no debe impedir acceder a la ficha. */ }
        }
        int seed = (show?.Name ?? "Series").Aggregate(0,(n,c)=>(n*31+c)%100003);
        bool dusk = show?.Name.Contains("Shipp",StringComparison.OrdinalIgnoreCase) == true;
        var random = new Random(seed);
        double w = wide ? 1080 : 320, h = wide ? 220 : 428;
        double x = w*(wide ? .78 : .53), y=h*(wide ? .44 : .365), r=wide ? 60 : 88;
        var group = new DrawingGroup();
        using(var dc = group.Open())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            var colors = dusk ? new[]{"#19143F","#7654BF","#F187AD","#F6EEFF","#543990","#352361","#191536"} :
                seed%2 == 0 || show?.Name=="Naruto" ? new[]{"#6B2A62","#EC5865","#FFB05A","#FFF0AB","#D34A50","#912E4A","#351A39"} :
                new[]{"#0D2854","#106C99","#87E8D0","#E4FFF0","#237F97","#135170","#102344"};
            var sky = new LinearGradientBrush(C(colors[0]),C(colors[2]),90);
            sky.GradientStops.Add(new(C(colors[1]),.34));
            sky.GradientStops.Add(new(C(colors[2]),.62));
            dc.DrawRectangle(sky,null,new Rect(0,0,w,h));
            for(int i=0;i<95;i++)
                dc.DrawEllipse(new SolidColorBrush(C("#77FFFFFF")),null,new Point(random.NextDouble()*w,random.NextDouble()*h*.46),1,1);
            dc.DrawEllipse(new SolidColorBrush(C(colors[3])),null,new Point(x,y),r,r);
            for(int i=0;i<14;i++)
                dc.DrawRoundedRectangle(new SolidColorBrush(C("#42FFDFD4")),null,
                    new Rect(random.NextDouble()*w-40,h*(.18+random.NextDouble()*.38),30+random.Next(150),1+random.Next(5)),4,4);
            for(int layer=0;layer<3;layer++)
            {
                var shape = new StreamGeometry();
                using(var ctx = shape.Open())
                {
                    ctx.BeginFigure(new(0,h),true,true);
                    for(double dx=0;dx<=w+7;dx+=7)
                    {
                        double dy = h*(.54+.13*layer+.075*Math.Sin(dx/50+layer*2+seed)+.037*Math.Cos(dx/24+seed)+.026*random.NextDouble());
                        ctx.LineTo(new(dx,dy),true,false);
                    }
                    ctx.LineTo(new(w,h),true,false);
                }
                dc.DrawGeometry(new SolidColorBrush(C(colors[layer+4])),null,shape);
            }
            // Silueta de un torii sobre la cresta.
            var ink = new SolidColorBrush(C(colors[6]));
            double top=h*.49;
            foreach(double p in new[]{-32d,32d}) dc.DrawRectangle(ink,null,new Rect(x+p-4,top,8,h*.4));
            dc.DrawRectangle(ink,null,new Rect(x-49,top+14,98,6));
            dc.DrawRectangle(ink,null,new Rect(x-6,top,12,17));
            dc.DrawGeometry(null,new Pen(ink,10),new PathGeometry(new[]{
                new PathFigure(new(x-64,top-5),new PathSegment[]{new QuadraticBezierSegment(new(x,top+5),new(x+64,top-5),true)},false)}));
            dc.DrawRectangle(new LinearGradientBrush(C(wide ? "#FF141827" : "#00131A29"),C(wide ? "#00131829" : "#D8101124"),wide ? 0 : 90),null,new Rect(0,0,w,h));
            dc.Pop();
        }
        group.Freeze();
        return new DrawingBrush(group) { Stretch=Stretch.Fill };
    }
}
