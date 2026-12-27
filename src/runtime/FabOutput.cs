using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

// Both renderers consume the same confirmed cells. No macros or formulas.
internal static class FabOutput
{
    const string NS="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    const string Rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const string Types="application/vnd.openxmlformats-officedocument.spreadsheetml.";
    const string Rels="<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
    static string Escape(string s) { return SecurityElement.Escape(s); }
    static void Put(ZipArchive z, string name,string xml)
    {
        using(var w=new StreamWriter(z.CreateEntry(name).Open(),new UTF8Encoding(false))) w.Write(xml);
    }
    static double[] Widths(FabSheet s)
    {
        var a=new double[s.Rows[1].Length];
        for(int i=0;i<a.Length;i++)
            a[i]=Math.Max(8,s.Rows.Skip(1).Max(r=>r[i].Sum(c=>c<128?1:2))+4);
        return a;
    }
    internal static void WriteBook(List<FabSheet> sheets,string file)
    {
        using(var fs=File.Create(file))
        using(var zip=new ZipArchive(fs,ZipArchiveMode.Create))
        {
            string types="<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='"+Types+"sheet.main+xml'/><Override PartName='/xl/styles.xml' ContentType='"+Types+"styles+xml'/>";
            string links=Rels+"<Relationship Id='style' Type='"+Rel+"/styles' Target='styles.xml'/>";
            string book="<workbook xmlns='"+NS+"' xmlns:r='"+Rel+"'><sheets>";
            Put(zip,"_rels/.rels",Rels+"<Relationship Id='rId1' Type='"+Rel+"/officeDocument' Target='xl/workbook.xml'/></Relationships>");
            Put(zip,"xl/styles.xml","<styleSheet xmlns='"+NS+@"'>
<fonts count='2'><font><sz val='11'/><name val='Microsoft YaHei'/></font><font><b/><color rgb='FFFFFFFF'/><sz val='11'/><name val='Microsoft YaHei'/></font></fonts>
<fills count='4'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill>
<fill><patternFill patternType='solid'><fgColor rgb='FF16354D'/></patternFill></fill><fill><patternFill patternType='solid'><fgColor rgb='FF006E70'/></patternFill></fill></fills>
<borders count='2'><border/><border><left style='thin'/><right style='thin'/><top style='thin'/><bottom style='thin'/></border></borders>
<cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs>
<cellXfs count='3'><xf fontId='0' fillId='0' borderId='1' xfId='0' applyAlignment='1'><alignment horizontal='center' vertical='center' wrapText='1'/></xf>
<xf fontId='1' fillId='2' borderId='1' xfId='0' applyAlignment='1' applyFill='1' applyFont='1'><alignment horizontal='center' vertical='center'/></xf>
<xf fontId='1' fillId='3' borderId='1' xfId='0' applyAlignment='1' applyFill='1' applyFont='1'><alignment horizontal='center' vertical='center'/></xf></cellXfs>
<cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles></styleSheet>");
            int n=0;
            foreach(var s in sheets)
            {
                ++n;
                string part="worksheets/sheet"+n+".xml";
                types+="<Override PartName='/xl/"+part+"' ContentType='"+Types+"worksheet+xml'/>";
                links+="<Relationship Id='r"+n+"' Type='"+Rel+"/worksheet' Target='"+part+"'/>";
                book+="<sheet name='"+Escape(s.Name)+"' sheetId='"+n+"' r:id='r"+n+"'/>";
                var x=new StringBuilder("<worksheet xmlns='"+NS+"'><sheetPr><pageSetUpPr fitToPage='1'/></sheetPr><sheetViews><sheetView workbookViewId='0'><pane ySplit='2' topLeftCell='A3' state='frozen'/></sheetView></sheetViews><cols>");
                var widths=Widths(s);
                for(int c=1;c<=widths.Length;c++)
                    x.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"<col min='{0}' max='{0}' width='{1}' customWidth='1'/>",c,Math.Min(100,Math.Max(15,widths[c-1]*1.2)));
                x.Append("</cols><sheetData>");
                for(int r=0;r<s.Rows.Count;r++)
                {
                    var row=s.Rows[r];
                    int height= r==0?32:24*(int)Math.Ceiling(1.0*row.Max(v=>v.Sum(ch=>ch<128?1:2)+2)/80);
                    x.AppendFormat("<row r='{0}' ht='{1}' customHeight='1'>",r+1,height);
                    for(int c=0;c<row.Length;c++)
                        x.AppendFormat("<c r='{0}{1}' t='inlineStr' s='{2}'><is><t xml:space='preserve'>{3}</t></is></c>",(char)(65+c),r+1,r==0?1:s.Heads.Contains(r)?2:0,Escape(row[c]));
                    x.Append("</row>");
                }
                x.Append("</sheetData><mergeCells count='1'><mergeCell ref='A1:"+(char)(64+widths.Length)+"1'/></mergeCells><pageSetup orientation='landscape' fitToWidth='1' fitToHeight='0'/></worksheet>");
                Put(zip,"xl/"+part,x.ToString());
            }
            Put(zip,"[Content_Types].xml",types+"</Types>");
            Put(zip,"xl/_rels/workbook.xml.rels",links+"</Relationships>");
            Put(zip,"xl/workbook.xml",book+"</sheets></workbook>");
        }
    }

    // Numeric paths only, in mm. SKILL never evaluates file contents.
    static void Line(TextWriter w, double x, double y, double xx, double yy)
    {
        w.WriteLine("L 0.075 {0:F4} {1:F4} {2:F4} {3:F4}",x,y,xx,yy);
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

    static void Glyphs(TextWriter w,GraphicsPath path,double cx,double cy,double scale,bool outline)
    {
        if(path.PointCount==0) return;
        var box=path.GetBounds();
        path.Flatten(null,0.8f);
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
                w.Write(" {0:F4} {1:F4}",cx+(p.X-box.X-box.Width/2)*scale,cy-(p.Y-box.Y-box.Height/2)*scale);
            w.WriteLine();
        };
        if(outline) { foreach(var r in rings) write("L 0.08",r); return; }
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
    internal static void Plan(List<FabSheet> sheets,string path,double height=1.5,bool bold=false,bool outline=false)
    {
        using(var w=new StreamWriter(path,false,Encoding.ASCII))
        using(var font=new FontFamily("Microsoft YaHei"))
        using(var format=StringFormat.GenericTypographic)
        foreach(var s in sheets)
        {
            double f=height/76.0, h=height*2.15;
            var cols=new double[s.Rows[1].Length];
            var cells=new List<GraphicsPath>();
            try
            {
                double minWidth=0;
                for(int r=0;r<s.Rows.Count;r++)
                for(int c=0;c<s.Rows[r].Length;c++)
                {
                    var g=new GraphicsPath(); cells.Add(g);
                    string value=s.Rows[r][c];
                    if(!String.IsNullOrWhiteSpace(value))
                        g.AddString(value,font,(int)(bold || r==0 || s.Heads.Contains(r)?FontStyle.Bold:FontStyle.Regular),100,PointF.Empty,format);
                    double width=(g.PointCount==0?0:g.GetBounds().Width)*f;
                    if(r==0) minWidth=width*1.2+2*height;
                    else cols[c]=Math.Max(cols[c],width+height*1.35);
                }
                double total=Math.Max(minWidth,cols.Sum()), top=h*s.Rows.Count;
                double extra=(total-cols.Sum())/cols.Length;
                w.WriteLine("T {0} {1:F4} {2:F4}",Array.IndexOf(FabData.Names,s.Name)+1,total,top);
                for(int r=0;r<=s.Rows.Count;r++) Line(w,0,r*h,total,r*h);
                Line(w,0,0,0,top); Line(w,total,0,total,top);
                double left=0;
                for(int c=0;c<cols.Length-1;c++) { left+=cols[c]+extra; Line(w,left,0,left,top-h); }
                int k=0;
                for(int r=0;r<s.Rows.Count;r++)
                {
                    left=0;
                    for(int c=0;c<s.Rows[r].Length;c++)
                    {
                        double cw=r==0?total:cols[c]+extra;
                        Glyphs(w,cells[k++],left+cw/2,top-h*(r+0.5),r==0?f*1.2:f,outline);
                        left+=cw;
                    }
                }
            }
            finally { foreach(var g in cells) g.Dispose(); }
        }
    }
}
