using System;
using System.IO;
using System.Xml;
using System.Data;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Collections.Generic;

// Compiled with the existing bridge to share the legacy and wholeFile TCF readers.
internal static partial class MokaStackupBridge
{
    // Keep conductors, external coatings and physical constraints intact.
    internal static void PatchDielectrics(string file,string output,DataSet doc,DataSet live)
    {
        var xml=LoadXml(file);
        string units=GetUnits(xml).Trim().ToLowerInvariant();
        if(units=="microns") units="micron";
        var all=LayerElements(xml);
        var copper=all.Where(x=>LayerType(x)=="CONDUCTOR" || LayerType(x)=="PLANE").ToList();
        if(copper.Count<2) throw new InvalidDataException("TCF 至少需要两层铜，未写入叠层。");
        int first=all.IndexOf(copper.First()),last=all.IndexOf(copper.Last());
        var src=all.GetRange(first,last-first+1);
        var baseline=live.Tables[1].Rows;
        var rows=doc.Tables[1].Rows;
        foreach(DataRow row in rows)
            if(row.ItemArray.Take(6).Any(v=>!FabData.Printable(v.ToString())))
                throw new Exception("Use English ASCII text in the stackup before importing.");
        if(src.Count!=baseline.Count || rows.Count<3 ||
            !FabData.Baseline(doc).SequenceEqual(FabData.Baseline(live)))
            throw new Exception("叠层结构不匹配，请重新读取。");
        int group=-1, count=0;
        var usedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(DataRow r in rows) {
            int id;
            if(!Int32.TryParse(r[6].ToString(),out id) || id<0 || id>=src.Count)
                throw new Exception("无法定位介质来源，请重新读取。");
            var node=src[id];
            string name=r[1].ToString().Trim();
            if(name!="" && !usedNames.Add(name)) throw new Exception("层名重复："+name);
            if(r[0].ToString()!=""){
                group++;
                if(group>=copper.Count || node!=copper[group] || (group>0 && count==0) ||
                   !r.ItemArray.Take(6).Select(x=>x.ToString()).SequenceEqual(baseline[id].ItemArray.Take(6).Select(x=>x.ToString())))
                    throw new Exception("写回仅限介质，请保留原铜层、顺序和参数。");
                count=0;continue;
            }
            if(group<0 || group+1>=copper.Count || LayerType(node)!="DIELECTRIC" ||
                id<=src.IndexOf(copper[group]) || id>=src.IndexOf(copper[group+1]))
                throw new Exception("仅支持相邻铜层之间的普通介质。");
            string mat=r[3].ToString().Trim();
            if(mat=="" || !FabData.Positive(r[4]) || !FabData.Positive(r[5]) ||
                !new[]{"PP","CORE","DIELECTRIC"}.Contains(r[2].ToString().Trim().ToUpperInvariant()))
                throw new Exception("请补齐第 "+(group+1)+" 个层间的类型（PP、CORE 或 DIELECTRIC）、材料、厚度和 Dk。");
            var copy=(XmlElement)node.CloneNode(true);
            if(name=="" && node.LocalName=="layer") {
                int serial=1;
                do { name="MOKA_DIEL_"+group+"_"+serial++; }
                while(rows.Cast<DataRow>().Any(x=>String.Equals(x[1].ToString().Trim(),name,StringComparison.OrdinalIgnoreCase)));
                r[1]=name;usedNames.Add(name);
            }
            if(name!=LayerName(node)) SetLayerName(xml,copy,name);
            if(mat!=LayerAttribute(node,"CDS_LAYER_MATERIAL")) SetLayerAttribute(xml,copy,"CDS_LAYER_MATERIAL",mat);
            if(r[4].ToString()!=baseline[id][4].ToString())
                SetLayerAttribute(xml,copy,"CDS_LAYER_THICKNESS",FromMil(ParseDouble(r[4].ToString(),0)/0.0254,units).ToString("0.############",CultureInfo.InvariantCulture));
            if(r[5].ToString()!=baseline[id][5].ToString())
                SetLayerAttribute(xml,copy,"CDS_LAYER_DIELECTRIC_CONSTANT",r[5].ToString());
            var after=copper[group+1];
            after.ParentNode.InsertBefore(copy,after);
            count++;
        }
        if(group+1!=copper.Count)throw new Exception("铜层不完整。");
        foreach(var n in src.Where(n=>!copper.Contains(n))) {
            if(LayerType(n)!="DIELECTRIC")throw new Exception("不支持特殊层结构。");
            n.ParentNode.RemoveChild(n);
        }
        SaveDocument(xml,output);
        var check=ReadFab(output,"check").Tables[1].Rows;
        if(check.Count!=rows.Count) throw new Exception("写回文件行数校验失败。");
        for(int i=0;i<rows.Count;i++)
            foreach(int c in new[]{0,1,3,4,5})
                if(check[i][c].ToString().Trim()!=rows[i][c].ToString().Trim() &&
                    !(c>=4 && Math.Abs(ParseDouble(check[i][c].ToString(),-1)-ParseDouble(rows[i][c].ToString(),-2))<0.00000051))
                    throw new Exception("写回前校验失败，第 "+(i+1)+" 行。");
    }
    internal static DataSet ReadFab(string file, string board)
    {
        var xml = LoadXml(file);
        var data = FabData.Blank(board);
        string units = GetUnits(xml).Trim().ToLowerInvariant();
        if (!new[]{"mil","mils","millimeter","millimeters","mm","inch","inches","um","micron","microns"}.Contains(units))
            throw new InvalidDataException("无法确认叠层单位：" + units);
        if (units == "microns") units = "micron";
        var layers = GetEtchLayerNames(xml);
        int num = 0;
        bool started = false;
        foreach (var node in LayerElements(xml))
        {
            string type = LayerType(node), mat = LayerAttribute(node,"CDS_LAYER_MATERIAL");
            bool cu = type == "CONDUCTOR" || type == "PLANE";
            if (cu) started = true;
            if (!started || num == layers.Count || type == "SURFACE" || type == "MASK") continue;
            string thick = LayerAttribute(node,"CDS_LAYER_THICKNESS");
            double value = ParseDouble(thick, Double.NaN);
            string kind = type == "PLANE" ? "平面铜" : cu ? "信号铜" :
                Regex.IsMatch(mat,@"(?i)PREPREG|\bPP\b") ? "PP" :
                Regex.IsMatch(mat,@"(?i)CORE") ? "CORE" : "介质";
            data.Tables["Layers"].Rows.Add(cu ? "L"+(++num) : "", LayerName(node), kind, mat,
                value > 0 ? FabData.Fmt(ToMil(value, units)*0.0254) : "",
                cu ? "" : LayerAttribute(node,"CDS_LAYER_DIELECTRIC_CONSTANT"),data.Tables[1].Rows.Count.ToString());
        }
        if (num == 0 || num != layers.Count) throw new InvalidDataException("铜层数量不一致");
        foreach (var cs in PhysicalCSetElements(xml))
        {
            string name = ObjectName(cs);
            var target = Regex.Match(name,@"(?i)(\d+(?:\.\d+)?)\s*(?:ohms?|Ω)");
            var tolerance = Regex.Match(name,@"(?:±|\+/-)?\s*\d+(?:\.\d+)?\s*%");
            var ohms = ReadConstraintArray(LayerAttribute(cs,"TARGET_IMPEDANCE"),num);
            var refs = ReadConstraintArray(LayerAttribute(cs,"REFERENCE_LAYER"),num);
            var limits = ReadConstraintArray(LayerAttribute(cs,"IMPEDANCE_TOLERANCE"),num);
            var w = ReadConstraintArray(LayerAttribute(cs,"MIN_LINE_WIDTH"),num);
            var g = ReadConstraintArray(LayerAttribute(cs,"DIFFP_PRIMARY_GAP"),num);
            for (int i = 0; i < num; ++i)
            {
                double width = ParseDouble(w[i],0), gap = ParseDouble(g[i],0);
                if (width <= 0) continue;
                string ohm=FabData.Positive(ohms[i]) ? ohms[i] : target.Groups[1].Value;
                string tol=limits[i].Contains("%") ? limits[i] : tolerance.Value.Trim();
                string reference=layers.Any(x=>String.Equals(x,refs[i],StringComparison.OrdinalIgnoreCase)) ? refs[i] : "";
                data.Tables["Rules"].Rows.Add(false, gap>0 ? "差分" : "单线", name, layers[i],
                    ohm, FabData.Fmt(ToMil(width,units)),gap>0 ? FabData.Fmt(ToMil(gap,units)) : "",
                    tol, reference, "板内");
            }
        }
        FabData.Snapshot(data);
        FabData.Normalize(data);
        return data;
    }
}

internal static class FabData
{
    internal static readonly string[] Names = {"Fabrication Notes","Layer Stackup","Impedance"};
    internal static readonly string[] Fields = {"印制板名称","版本","成品板厚 (mm)","板厚公差","板材","阻焊","表面处理","过孔工艺","丝印","其他说明"};
    // Retain the legacy XML keys for existing board settings.
    internal static readonly string[][] Headers={
        new[]{"Item","Requirement"},
        new[]{"Layer No.","Layer Name","Type","Material","Thickness (mm)","Dk","Origin"},
        new[]{"Use","Type","Rule","Layer","Target (ohm)","Width (mil)","Gap (mil)","Tolerance","Reference","Source"}};
    internal static readonly string[] Items={"Board Name","Revision","Finished Thickness (mm)","Thickness Tolerance","Laminate","Solder Mask","Surface Finish","Via Process","Legend","Notes"};
    internal static string English(string value)
    {
        return value.Replace("±","+/-").Replace("Ω","ohm").Replace("µ","u").Replace("μ","u").Replace("°"," deg");
    }
    internal static bool Printable(string value) {return value.All(c=>c>=32 && c<=126);}
    internal static void CheckSheet(FabSheet s)
    {
        for(int i=0;i<s.Rows.Count;i++)
        for(int j=0;j<s.Rows[i].Length;j++)
            if(!Printable(s.Rows[i][j])) throw new InvalidDataException(s.Name+" / row "+(i+1)+", column "+(j+1)+": use English letters, numbers and ASCII punctuation only.");
    }
    internal static void Normalize(DataSet d)
    {
        foreach(DataRow r in d.Tables[1].Rows) {
            string v=r[2].ToString();
            if(v=="信号铜") r[2]="SIGNAL";
            if(v=="平面铜") r[2]="PLANE";
            if(v=="介质") r[2]="DIELECTRIC";
        }
        foreach(DataRow r in d.Tables[2].Rows) {
            if(r[1].ToString()=="单线") r[1]="Single";
            if(r[1].ToString()=="差分") r[1]="Differential";
            if(r[9].ToString()=="板内") r[9]="Board";
            if(r[9].ToString()=="手工") r[9]="Manual";
            r[7]=English(r[7].ToString());
        }
        d.Tables[0].Rows[3][1]=English(d.Tables[0].Rows[3][1].ToString());
    }
    internal static string Fmt(double v) { return v.ToString("0.######",CultureInfo.InvariantCulture); }
    internal static DataSet Blank(string name)
    {
        var d = new DataSet("MokaFabrication");
        var notes = d.Tables.Add("Notes");
        notes.Columns.Add("项目"); notes.Columns.Add("要求");
        foreach (var f in Fields) notes.Rows.Add(f, f==Fields[0] ? name : "");
        var stack = d.Tables.Add("Layers");
        foreach(var c in new[]{"层序","层名","类型","材料","厚度 (mm)","Dk"}) stack.Columns.Add(c);
        stack.Columns.Add("Origin");
        var rules = d.Tables.Add("Rules");
        rules.Columns.Add("选用",typeof(bool)).DefaultValue=false;
        foreach(var c in new[]{"类型","规则","走线层","目标 (Ω)","线宽 (mil)","线距 (mil)","公差","参考层","来源"}) rules.Columns.Add(c);
        d.Tables.Add("Original").Columns.Add("Line");
        return d;
    }
    internal static string[] Baseline(DataSet d)
    { return d.Tables["Original"].Rows.Cast<DataRow>().Select(r=>r[0].ToString()).ToArray(); }
    internal static void Snapshot(DataSet d)
    {
        var snap = d.Tables["Original"]; snap.Clear();
        foreach(var key in new[]{"Layers","Rules"})
            foreach(DataRow row in d.Tables[key].Rows)
                snap.Rows.Add(key+"  "+String.Join(" | ",row.ItemArray.Skip(key=="Rules"?1:0).Take(key=="Rules"?9:6)));
    }
    internal static void Refresh(DataSet d, DataSet live)
    {
        var manual = d.Tables["Rules"].Rows.Cast<DataRow>().Where(r=>r[9].ToString()=="Manual").Select(r=>r.ItemArray).ToList();
        foreach(var key in new[]{"Layers","Rules","Original"}) {
            var t = d.Tables[key]; t.Clear();
            foreach(DataRow r in live.Tables[key].Rows) t.Rows.Add(r.ItemArray);
        }
        foreach(var r in manual) d.Tables["Rules"].Rows.Add(r);
    }
    internal static void Atomic(string path, Action<string> write)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            write(temp);
            if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
        } finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    internal static DataSet Restore(string path)
    {
        var d=Blank(""); d.Tables[0].Clear();
        using(var xr=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8000000}))
            d.ReadXml(xr,XmlReadMode.IgnoreSchema);
        if(!d.Tables[0].Rows.Cast<DataRow>().Select(r=>r[0].ToString()).SequenceEqual(Fields))
            throw new InvalidDataException("制板说明文件字段不完整");
        Normalize(d);
        return d;
    }
    internal static bool Positive(object value)
    {
        double v;
        return Double.TryParse(value.ToString(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v) && v>0 && !Double.IsInfinity(v);
    }
    internal static List<FabSheet> Sheets(DataSet d, int mask)
    {
        var sheets=new List<FabSheet>();
        var notes=d.Tables[0]; var stack=d.Tables[1]; var rules=d.Tables[2];
        string thickness=notes.Rows[2][1].ToString().Trim();
        if((mask&3)!=0 && thickness!="" && !Positive(thickness)) throw new Exception("成品板厚请填写毫米数值，公差单独填写。");
        if((mask&1)!=0) {
            var s = new FabSheet(0,""); sheets.Add(s);
            s.Header(notes,0,2);
            for(int i=0;i<notes.Rows.Count;i++) s.Rows.Add(new[]{Items[i],notes.Rows[i][1].ToString().Trim()});
        }
        if((mask&2)!=0) {
            if(stack.Rows.Count==0) throw new Exception("没有叠层数据。");
            var s=new FabSheet(1,thickness=="" ? "" : "  -  Finished Thickness: "+thickness+" mm  "+notes.Rows[3][1]);
            sheets.Add(s); s.Header(stack,0,6);
            foreach(DataRow r in stack.Rows) {
                if(!Positive(r[4])) throw new Exception("请检查叠层厚度 (mm)  "+r[1]);
                s.Add(r,0,6);
            }
        }
        if((mask&4)!=0) {
            var s=new FabSheet(2,""); sheets.Add(s);
            if(rules.Rows.Cast<DataRow>().Any(r=>true.Equals(r[0]) && !new[]{"Single","Differential"}.Contains(r[1].ToString())))
                throw new Exception("请为选中行指定单线或差分类型。");
            foreach(string kind in new[]{"Single","Differential"}) {
                var selected=rules.Rows.Cast<DataRow>().Where(r=>true.Equals(r[0]) && r[1].ToString()==kind).ToList();
                if(selected.Count==0) continue;
                s.Header(rules,1,8);
                foreach(var r in selected) {
                    if(!Positive(r[4]) || !Positive(r[5]) || (kind=="Differential"&&!Positive(r[6])) ||
                       new[]{3,7,8}.Any(i=>String.IsNullOrWhiteSpace(r[i].ToString())))
                        throw new Exception("请补全选中行的走线层、目标、线宽、差分线距、公差和参考层。  "+r[2]+"  "+r[3]);
                    if(kind=="Single" && !String.IsNullOrWhiteSpace(r[6].ToString())) throw new Exception("单线项目请清空线距。");
                    s.Add(r,1,8);
                }
            }
            if(s.Heads.Count==0) throw new InvalidDataException("请勾选阻抗行，或取消输出阻抗要求。");
        }
        if(sheets.Count==0) throw new Exception("请选择输出内容。");
        foreach(var sheet in sheets) CheckSheet(sheet);
        return sheets;
    }
}

internal class FabSheet
{
    internal readonly string Name;
    internal List<string[]> Rows=new List<string[]>();
    internal List<int> Heads=new List<int>();
    internal FabSheet(int id,string extra) {
        Name=FabData.Names[id]; Rows.Add(new[]{Name+extra});
    }
    internal void Header(DataTable t,int start,int count) {
        Heads.Add(Rows.Count);
        Rows.Add(FabData.Headers[t.DataSet.Tables.IndexOf(t)].Skip(start).Take(count).ToArray());
    }
    internal void Add(DataRow r,int start,int count) {
        Rows.Add(r.ItemArray.Skip(start).Take(count).Select(x=>Regex.Replace(x.ToString(),@"[\r\n\t]+"," ").Trim()).ToArray());
    }
}
