using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

internal sealed class MokaMark : Form
{
    readonly TextBox input=new TextBox{MaxLength=80,Width=530,Margin=new Padding(0,5,0,12)};
    readonly ComboBox face=Choice(196),layer=Choice(208),angle=Choice(84);
    readonly CheckBox bold=new CheckBox{Text="加粗",AutoSize=true},mirror=new CheckBox{Text="镜像",AutoSize=true};
    readonly NumericUpDown height=new NumericUpDown{Minimum=0.1M,Maximum=100,DecimalPlaces=2,Increment=0.1M,Value=1.5M,Width=90};
    readonly Panel view=new Panel{BackColor=Color.FromArgb(15,48,48),Width=530,Height=148,Margin=new Padding(0,8,0,4)};
    readonly Label info=LabelFor("");
    static ComboBox Choice(int width){return new ComboBox{Width=width,DropDownStyle=ComboBoxStyle.DropDownList};}
    static Label LabelFor(string text){return new Label{Text=text,AutoSize=true,Margin=new Padding(0,6,5,6)};}
    static FlowLayoutPanel Row(params Control[] items){
        var p=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,3,0,4)};
        p.Controls.AddRange(items);return p;
    }
    MokaMark(string dest){
        Text="Moka Skill  /  PCB 标识  /  中文字符";
        Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;ForeColor=Color.FromArgb(24,53,76);
        AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        var body=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,Padding=new Padding(18)};
        Controls.Add(body);
        foreach(var f in new[]{"Microsoft YaHei","SimHei","SimSun","KaiTi","FangSong","Microsoft JhengHei"}){
            try{using(var family=new FontFamily(f))face.Items.Add(f);}catch(ArgumentException){}
        }
        if(face.Items.Count==0)throw new Exception("请先安装微软雅黑或宋体等中文字体。");
        layer.Items.AddRange(new[]{"SILKSCREEN_TOP","SILKSCREEN_BOTTOM","ASSEMBLY_TOP","ASSEMBLY_BOTTOM","DIMENSION"});
        angle.Items.AddRange(new[]{"0","90","180","270"});
        face.SelectedIndex=layer.SelectedIndex=angle.SelectedIndex=0;
        var ok=new Button{Text="回板放置",BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Width=125,Height=36};
        var cancel=new Button{Text="取消",Width=90,Height=36,DialogResult=DialogResult.Cancel};
        body.Controls.AddRange(new Control[]{LabelFor("标识文字  /  中文、英文和数字"),input,
            Row(LabelFor("字体"),face,LabelFor("字高 (mm)"),height,bold),
            Row(LabelFor("图层"),layer,LabelFor("旋转 (°)"),angle,mirror),view,info,Row(ok,cancel)});
        CancelButton=cancel;AcceptButton=ok;
        layer.SelectedIndexChanged+=delegate{mirror.Checked=layer.Text.EndsWith("_BOTTOM");};
        EventHandler refresh=delegate{view.Invalidate();};
        face.SelectedIndexChanged+=refresh;layer.SelectedIndexChanged+=refresh;angle.SelectedIndexChanged+=refresh;
        input.TextChanged+=refresh;bold.CheckedChanged+=refresh;mirror.CheckedChanged+=refresh;height.ValueChanged+=refresh;
        view.Paint+=delegate(object sender,PaintEventArgs e){
            info.Text="输入文字后预览，点选中心放置。";
            if(String.IsNullOrWhiteSpace(input.Text))return;
            try{
                using(var g=Outline()){
                    var b=g.GetBounds();
                    info.Text=String.Format("实际范围  {0:0.###} × {1:0.###} mm    /    BOARD GEOMETRY/{2}",b.Width*ScaleMm,b.Height*ScaleMm,layer.Text);
                    var a=e.Graphics;a.SmoothingMode=SmoothingMode.AntiAlias;
                    float k=Math.Min((view.Width-34)/b.Width,(view.Height-34)/b.Height);
                    a.TranslateTransform(view.Width/2f,view.Height/2f);a.ScaleTransform(k,k);
                    a.TranslateTransform(-b.X-b.Width/2,-b.Y-b.Height/2);a.FillPath(Brushes.WhiteSmoke,g);
                }
            }catch(Exception ex){info.Text=ex.Message;}
        };
        ok.Click+=delegate{
            try{WritePlan(dest);DialogResult=DialogResult.OK;}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"请检查文字");}
        };
        Shown+=delegate{input.Focus();Activate();};
    }
    double ScaleMm;
    GraphicsPath Outline(){
        if(String.IsNullOrWhiteSpace(input.Text))throw new Exception("请输入标识文字。");
        using(var family=new FontFamily(face.Text))
        using(var fmt=StringFormat.GenericTypographic)
        using(var reference=new GraphicsPath())
        using(var matrix=new Matrix()){
            int style=(int)(bold.Checked?FontStyle.Bold:FontStyle.Regular);
            reference.AddString("国",family,style,100,PointF.Empty,fmt);
            ScaleMm=(double)height.Value/reference.GetBounds().Height;
            var path=new GraphicsPath();
            path.AddString(input.Text.Trim(),family,style,100,PointF.Empty,fmt);
            if(path.PointCount==0){path.Dispose();throw new Exception("没有可用轮廓，请更换字体。");}
            if(mirror.Checked)matrix.Scale(-1,1);
            matrix.Rotate(-90*angle.SelectedIndex,MatrixOrder.Append);
            path.Transform(matrix);
            return path;
        }
    }
    void WritePlan(string file){
        using(var path=Outline())
        using(var w=new StreamWriter(file,false,Encoding.ASCII)){
            var b=path.GetBounds();
            w.WriteLine("M {0} {1:F6} {2:F6}",layer.Text,b.Width*ScaleMm,b.Height*ScaleMm);
            Glyphs(w,path,0,0,ScaleMm);
        }
    }
    [STAThread] static int Main(string[] args){
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        Application.EnableVisualStyles();
        if(args.Length!=2)return 1;
        try{using(var f=new MokaMark(args[1])){
            if(args[0]=="test"){
                f.input.Text="电源输入 12V  回田 08";f.Show();Application.DoEvents();
                using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,f.Width,f.Height));bmp.Save(args[1]+".png",System.Drawing.Imaging.ImageFormat.Png);}
                f.WritePlan(args[1]);
                f.layer.SelectedIndex=1; f.angle.SelectedIndex=1;
                if(!f.mirror.Checked)throw new Exception("Mirror");
                f.WritePlan(args[1]+".bottom");return 0;
            }
            if(args[0]!="place")return 1;
            return f.ShowDialog()==DialogResult.OK?0:2;
        }}catch(Exception ex){if(args[0]!="test")MessageBox.Show(ex.Message,"Moka Skill");return 1;}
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
