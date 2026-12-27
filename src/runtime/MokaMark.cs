using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;

using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Headless bridge. Only the native Allegro form interacts with the user.
internal static class MokaMark
{
    static int Main(string[] args)
    {
        if(args.Length!=2) return 2;
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        string file=args[1].Replace("__MOKA_SP__"," ");
        try {
            if(args[0]=="test"){
                Render(file,"电源输入 回田 08","Microsoft YaHei","SILKSCREEN_TOP",0,1.5,false,false,false);
                Render(file+".bottom","电源输入 回田 08","Microsoft YaHei","SILKSCREEN_BOTTOM",90,1.5,false,true,false);
                return 0;
            }
            if(args[0]!="preview" && args[0]!="place")return 2;
            string[] v;
            try { v=File.ReadAllLines(file+".in",new UTF8Encoding(false,true)); }
            catch(DecoderFallbackException) { v=File.ReadAllLines(file+".in",Encoding.Default); }
            if(v.Length!=7 || !new[]{"0","90","180","270"}.Contains(v[3]) ||
                !new[]{"SILKSCREEN_TOP","SILKSCREEN_BOTTOM","ASSEMBLY_TOP","ASSEMBLY_BOTTOM","DIMENSION"}.Contains(v[2]))
                throw new InvalidDataException("Invalid mark settings.");
            Render(file,v[0],v[1],v[2],Int32.Parse(v[3]),Double.Parse(v[4],NumberStyles.AllowDecimalPoint),
                   v[5]=="1",v[6]=="1",args[0]=="preview");
            return 0;
        } catch(Exception ex) {
            File.WriteAllText(file+".err",ex.Message,Encoding.Default);
            return 1;
        }
    }

    static void Render(string file,string text,string font,string layer,int angle,double height,bool bold,bool mirror,bool preview)
    {
        if(String.IsNullOrWhiteSpace(text)||text.Length>80||height<0.1||height>100)
            throw new InvalidDataException("Enter 1-80 characters and a height of 0.1 to 100 mm.");
        using(var family=new FontFamily(font))
        using(var fmt=StringFormat.GenericTypographic)
        using(var reference=new GraphicsPath())
        using(var matrix=new Matrix())
        using(var path=new GraphicsPath()){
            int style=(int)(bold?FontStyle.Bold:FontStyle.Regular);
            reference.AddString("国",family,style,100,PointF.Empty,fmt);
            double scale=height/reference.GetBounds().Height;
            path.AddString(text.Trim(),family,style,100,PointF.Empty,fmt);
            if(path.PointCount==0)throw new InvalidDataException("No outline for text.");
            if(mirror)matrix.Scale(-1,1);
            matrix.Rotate(-angle,MatrixOrder.Append);
            path.Transform(matrix);
            var b=path.GetBounds();
            if(preview){
                using(var bmp=new Bitmap(720,200,System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                using(var g=Graphics.FromImage(bmp)){
                    g.Clear(Color.FromArgb(15,48,48));
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    float k=Math.Min(692/b.Width,176/b.Height);
                    g.TranslateTransform(360,100);
                    g.ScaleTransform(k,k);
                    g.TranslateTransform(-b.X-b.Width/2,-b.Y-b.Height/2);
                    g.FillPath(Brushes.WhiteSmoke,path);
                    bmp.Save(file+".bmp",System.Drawing.Imaging.ImageFormat.Bmp);
                }
            } else using(var w=new StreamWriter(file,false,Encoding.ASCII)){
                w.WriteLine("M {0} {1:F6} {2:F6}",layer,b.Width*scale,b.Height*scale);
                Glyphs(w,path,0,0,scale);
            }
        }
    }
    static bool Contains(List<PointF> ring, PointF p)
    {
        bool inside=false;
        var a=ring.Last();
        foreach(var b in ring)
        {
            if((a.Y>p.Y)!=(b.Y>p.Y) && p.X<a.X+(p.Y-a.Y)*(b.X-a.X)/(b.Y-a.Y)) inside=!inside;
            a=b;
        }
        return inside;
    }

    static void Glyphs(TextWriter w,GraphicsPath path,double cx,double cy,double scale)
    {
        if(path.PointCount==0) return;
        var box=path.GetBounds();
        path.Flatten(null,0.5f);
        var pts=path.PathPoints; var types=path.PathTypes;
        var rings=new List<List<PointF>>();
        var ring=new List<PointF>();
        for(int i=0;i<pts.Length;i++)
        {
            if((types[i]&7)==0) ring=new List<PointF>();
            if(ring.Count==0 || ring.Last()!=pts[i]) ring.Add(pts[i]);
            if((types[i]&128)==0) continue;
            if(ring.Last()==ring[0]) ring.RemoveAt(ring.Count-1);
            if(ring.Count>=3) rings.Add(ring);
        }
        Action<string,List<PointF>> write=(kind,points)=>{
            w.Write(kind);
            foreach(var p in points.Concat(points.Take(1)))
                w.Write(" {0:F6} {1:F6}",cx+(p.X-box.X-box.Width/2)*scale,cy-(p.Y-box.Y-box.Height/2)*scale);
            w.WriteLine();
        };
        // Even nesting depth is ink. Preserve the counters in 0, 8 and Chinese glyphs.
        int[] depth=rings.Select(r=>rings.Count(q=>q!=r && Contains(q,r[0]))).ToArray();
        for(int i=0;i<rings.Count;i++)
        {
            if(depth[i]%2!=0) continue;
            write("F 0",rings[i]);
            for(int j=0;j<rings.Count;j++)
                if(depth[j]==depth[i]+1 && Contains(rings[i],rings[j][0])) write("H 0",rings[j]);
        }
    }
}
