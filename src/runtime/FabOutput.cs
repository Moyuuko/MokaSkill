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
        w.WriteLine("L 0.10 {0:F4} {1:F4} {2:F4} {3:F4}",x,y,xx,yy);
    }
    static void Glyphs(TextWriter w, FontFamily font,string text,double cx,double cy,double width,bool title)
    {
        if(String.IsNullOrWhiteSpace(text)) return;
        using(var path=new GraphicsPath())
        {
            path.AddString(text,font,(int)FontStyle.Regular,100,PointF.Empty,StringFormat.GenericTypographic);
            if(path.PointCount==0) return;
            var box=path.GetBounds();
            double f=Math.Min(title?0.017:0.013,(width-1.2)/Math.Max(1,box.Width));
            if(f<0.008) throw new InvalidDataException("内容过长，请缩短文字。");
            path.Flatten(null,1.3f);
            var pts=path.PathPoints; var types=path.PathTypes;
            var line=new StringBuilder();
            string start="",last="";
            for(int i=0;i<pts.Length;i++)
            {
                string p=String.Format(" {0:F4} {1:F4}",cx+(pts[i].X-box.X-box.Width/2)*f,cy-(pts[i].Y-box.Y-box.Height/2)*f);
                if((types[i]&7)==0) { line.Clear(); line.Append("L 0.045"); start=p; last=""; }
                if(p!=last) line.Append(p);
                last=p;
                if((types[i]&128)!=0 && line.Length>29)
                {
                    if(p!=start) line.Append(start);
                    w.WriteLine(line);
                }
            }
        }
    }
    internal static void Plan(List<FabSheet> sheets,string path)
    {
        using(var w=new StreamWriter(path,false,Encoding.ASCII))
        using(var font=new FontFamily("Microsoft YaHei"))
        foreach(var s in sheets)
        {
            var cols=Widths(s).Select(v=>v*0.88+2.0).ToArray();
            double width=Math.Max(cols.Sum(),Math.Max(65,s.Rows[0][0].Length*1.8+4));
            double extra=(width-cols.Sum())/cols.Length;
            const double h=3.4;
            double top=h*s.Rows.Count;
            w.WriteLine("T {0} {1:F4} {2:F4}",Array.IndexOf(FabData.Names,s.Name)+1,width,top);
            for(int r=0;r<=s.Rows.Count;r++) Line(w,0,r*h,width,r*h);
            Line(w,0,0,0,top); Line(w,width,0,width,top);
            double left=0;
            for(int c=0;c<cols.Length-1;c++) { left+=cols[c]+extra; Line(w,left,0,left,top-h); }
            for(int r=0;r<s.Rows.Count;r++)
            {
                left=0;
                for(int c=0;c<s.Rows[r].Length;c++)
                {
                    double cw=r==0?width:cols[c]+extra;
                    Glyphs(w,font,s.Rows[r][c],left+cw/2,top-h*(r+0.5),cw,r==0);
                    left+=cw;
                }
            }
        }
    }
}
