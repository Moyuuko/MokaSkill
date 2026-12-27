using System;
using System.Data;
using System.Linq;
using System.IO;
using System.Text;
using System.Globalization;
internal static class MokaFab {
    static int Main(string[] args){
        if(args.Length!=2)return 2;
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        string p=args[1].Replace("__MOKA_SP__"," ");
        try{
            string b=File.ReadAllText(p+".board",Encoding.Default).Trim(), cfg=b+".moka-fab.xml";
            string op=args[0];
            if(op=="finish"){
                var dest=File.ReadAllText(p+".dest",Encoding.Default).Trim();
                if(!String.Equals(Path.GetExtension(dest),".xlsx",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Select an .xlsx file.");
                FabData.Atomic(dest,tmp=>File.Copy(p+".xlsx",tmp));
                return 0;
            }
            var live=MokaStackupBridge.ReadFab(p+".tcf",Path.GetFileNameWithoutExtension(b));
            var d=op=="read"?(File.Exists(cfg)?FabData.Restore(cfg):live.Copy()):FabData.Restore(p+".snapshot");
            if(op=="review" || op=="read"){
                var old=FabData.Baseline(d);
                var current=FabData.Baseline(live);
                using(var w=new StreamWriter(p+".diff",false,Encoding.Default)){
                    for(int i=0;i<Math.Max(old.Length,current.Length);i++){
                        var saved=old.ElementAtOrDefault(i);
                        var bline=current.ElementAtOrDefault(i);
                        if(saved!=bline)w.WriteLine("Saved: "+saved+" | Board: "+bline);
                    }
                }
                if(op=="review")return 0;
            }
            var table=d.Tables[1];
            if(FabData.Baseline(d).SequenceEqual(FabData.Baseline(live)) && table.Rows.Count==live.Tables[1].Rows.Count)
                for(int i=0;i<table.Rows.Count;i++)
                    if(table.Rows[i].IsNull("Origin"))table.Rows[i]["Origin"]=i.ToString();
            if(op=="read") {
                WriteGrid(p,d);
                return 0;
            }

            int mask=ReadNotesAndRules(p,d);
            if(op=="refresh") {
                FabData.Refresh(d,live);
                WriteGrid(p,d);
                return 0;
            }
            bool output=op=="place" || op=="excel";
            if(output && mask==0) throw new InvalidDataException("Select at least one output.");
            int block=ReadStack(p,table,op=="apply" || (output && (mask&2)!=0));
            if(op=="apply"){
                MokaStackupBridge.PatchDielectrics(p+".tcf",p+".apply.tcf",d,live);
                File.Copy(p+".tcf",b+"."+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".before-fab.tcf");
                return 0;
            }
            if(output){
                var sheets=FabData.Sheets(d,mask);
                FabOutput.Plan(sheets,p+".plan",block);
                if(op=="excel")FabOutput.WriteBook(sheets,p+".xlsx");
            } else if(op!="save")return 2;
            FabData.Atomic(cfg,tmp=>d.WriteXml(tmp,XmlWriteMode.IgnoreSchema));
            return 0;
        } catch(Exception ex){
            File.WriteAllText(p+".err",ex.Message,Encoding.Default);
            return 1;
        }
    }

    // A prefix preserves empty cells and leading spaces in the SKILL reader.
    static void Cell(TextWriter writer, object value) {
        string text=value.ToString();
        if(text.Any(Char.IsControl)||text.Length>200 || Encoding.Default.GetString(Encoding.Default.GetBytes(text))!=text)
            throw new InvalidDataException("Use plain text in the system encoding, max 200 characters: "+text);
        writer.WriteLine(":"+text);
    }

    static void WriteGrid(string path, DataSet d) {
        using(var w=new StreamWriter(path+".other",false,Encoding.Default)){
            for(int i=0;i<FabData.Items.Length;i++){
                Cell(w,FabData.Items[i]);
                Cell(w,d.Tables[0].Rows[i][1]);
            }
            foreach(DataRow r in d.Tables[2].Rows){
                Cell(w,true.Equals(r[0])?"Y":"N");
                for(int j=1;j<10;j++) Cell(w,r[j]);
            }
        }
        using(var w=new StreamWriter(path+".rows",false,Encoding.Default)){
            foreach(DataRow r in d.Tables[1].Rows)
                foreach(object value in r.ItemArray) Cell(w,value);
        }
        FabData.Atomic(path+".snapshot",tmp=>d.WriteXml(tmp,XmlWriteMode.IgnoreSchema));
    }

    static int ReadNotesAndRules(string path, DataSet d) {
        var fields=File.ReadAllLines(path+".more",Encoding.Default);
        int first=1+FabData.Items.Length;
        if(fields.Length<first || (fields.Length-first)%10!=0 || !fields.All(FabData.Printable))
            throw new InvalidDataException("Check notes and rules. Use English text.");
        int mask=Int32.Parse(fields[0]);
        if(mask<0 || mask>7) throw new InvalidDataException("Invalid output selection.");
        for(int i=1;i<first;i++) d.Tables[0].Rows[i-1][1]=fields[i].Trim();
        var rules=d.Tables[2];
        rules.Clear();
        for(int i=first;i<fields.Length;i+=10){
            object[] vals=fields.Skip(i).Take(10).Select(x=>x.Trim()).Cast<object>().ToArray();
            var use=vals[0].ToString().ToUpperInvariant();
            if(use!="Y"&&use!="N")throw new InvalidDataException("Use Y or N in the first column.");
            vals[0]=use=="Y";
            rules.Rows.Add(vals);
        }
        return mask;
    }

    static int ReadStack(string path, DataTable table, bool checkDimensions) {
        var cells=File.ReadAllLines(path+".edit",Encoding.Default);
        int block;
        if(cells.Length<8 || (cells.Length-1)%7!=0 || !Int32.TryParse(cells[0],out block) || block<1 || block>999)
            throw new InvalidDataException("Invalid text block or grid size.");
        table.Clear();
        for(int i=1;i<cells.Length;i+=7){
            var row=cells.Skip(i).Take(7).Select(x=>x.Trim()).ToArray();
            if(!row.All(FabData.Printable) || (checkDimensions &&
               (!FabData.Positive(row[4]) || (row[5]!="" && !FabData.Positive(row[5])))))
                throw new InvalidDataException("Check English text, thickness and Dk on row "+(1+i/7));
            table.Rows.Add(row);
        }
        return block;
    }
}
