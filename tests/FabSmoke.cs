using System;
using System.IO;

using System.Data;
using System.Linq;
using System.Globalization;
using System.Drawing;

class FabSmoke {
    static void Check(bool ok, string what) { if(!ok) throw new Exception(what);Console.WriteLine("PASS "+what); }
    [STAThread] static int Main(string[] args) {
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;

            var d=MokaStackupBridge.ReadFab(args[0]+".tcf","Demo");
            var layers=d.Tables[1];var rules=d.Tables[2];
            Check(layers.Rows.Count>=3 && layers.Rows[0][1].ToString()=="TOP" && layers.Rows[layers.Rows.Count-1][1].ToString()=="BOTTOM","stack order");
            Console.WriteLine("stack rows: "+layers.Rows.Count+", physical rows: "+rules.Rows.Count+", top (mm): "+layers.Rows[0][4]);
            bool emptyRejected=false;
            try{FabData.Sheets(d,4);}catch(InvalidDataException){emptyRejected=true;}
            Check(emptyRejected,"reject empty impedance selection before output");
            var noCu=args[0]+".nocu.tcf";
            var noOut=noCu+".out";
            var xml=new System.Xml.XmlDocument();
            xml.Load(args[0]+".tcf");
            foreach(System.Xml.XmlAttribute a in xml.SelectNodes("//@*"))
                if(new[]{"CONDUCTOR","PLANE"}.Contains(a.Value.ToUpperInvariant())) a.Value="DIELECTRIC";
            xml.Save(noCu);
            bool rejectedCu=false;
            try{MokaStackupBridge.PatchDielectrics(noCu,noOut,d,d);}
            catch(InvalidDataException e){rejectedCu=e.Message.Contains("TCF");}
            Check(rejectedCu && !File.Exists(noOut),"reject no copper before patching");
            var live=d.Copy();
            var edit=live.Copy();
            var stack=edit.Tables[1];
            int pos=stack.Rows.Count-2;
            var added=stack.NewRow(); added.ItemArray=stack.Rows[pos].ItemArray;
            added[1]=""; added[4]="0.0485";added[5]="3.25";
            stack.Rows.InsertAt(added,pos);
            string patch=args[0]+".edited.tcf";
            MokaStackupBridge.PatchDielectrics(args[0]+".tcf",patch,edit,live);
            var expanded=MokaStackupBridge.ReadFab(patch,"Demo");
            Check(expanded.Tables[1].Rows.Count==layers.Rows.Count+1,"dielectric inserted");
            var reduced=expanded.Copy();
            reduced.Tables[1].Rows.RemoveAt(pos);
            MokaStackupBridge.PatchDielectrics(patch,args[0]+".reduced.tcf",reduced,expanded);
            Check(FabData.Baseline(live).SequenceEqual(FabData.Baseline(MokaStackupBridge.ReadFab(args[0]+".reduced.tcf","Demo"))),"remove one dielectric");
            d.Tables[0].Rows[2][1]="1.60";d.Tables[0].Rows[3][1]="+/-10%";
            d.Tables[0].Rows[9][1]="=1+1 & <demo>";
            rules.Rows.Add(true,"Single","SE","TOP","50","5.2","","+/-8%","GND","Manual");
            rules.Rows.Add(true,"Differential","DIFF","BOTTOM","100","4.2","6","+/-10%","VCC","Manual");
            var sheets=FabData.Sheets(d,7);
            Check(sheets.Count==3 && sheets[2].Heads.Count==2 && sheets[2].Rows.Count==5,"selected single and differential");
            Check(FabData.Sheets(d,2).Single().Rows[0][0].Contains("1.60"),"finished thickness");
            FabOutput.WriteBook(sheets,args[0]+".xlsx");
            FabOutput.Plan(sheets,args[0]+".plan");
            Check(sheets.SelectMany(x=>x.Rows).SelectMany(x=>x).All(FabData.Printable),"English ASCII sheets");
            var plan=File.ReadAllLines(args[0]+".plan");
            Check(plan.All(x=>"TLX".Contains(x[0])) && plan.Any(x=>x.EndsWith(" Layer Name")),"native labels only");
            var legacy=d.Copy();
            legacy.Tables[1].Rows[0][2]="信号铜";
            legacy.Tables[1].Rows[1][2]="介质";
            legacy.Tables[0].Rows[3][1]="±10%";
            legacy.Tables[1].Rows[1][3]="中文板材";
            FabData.Normalize(legacy);
            Check(legacy.Tables[1].Rows[0][2].ToString()=="SIGNAL" && legacy.Tables[1].Rows[1][2].ToString()=="DIELECTRIC" && legacy.Tables[0].Rows[3][1].ToString()=="+/-10%","legacy labels");
            bool blocked=false;
            try{FabData.Sheets(legacy,2);}catch(InvalidDataException){blocked=true;}
            Check(blocked && legacy.Tables[1].Rows[1][3].ToString()=="中文板材","reject non-ASCII without data loss");
            string config=args[0]+".xml";
            d.WriteXml(config); d=FabData.Restore(config);
            Check(FabData.Baseline(live).SequenceEqual(FabData.Baseline(d)),"persistence");
            FabData.Refresh(d,live);
            Check(FabData.Sheets(d,4)[0].Rows.Count==5,"retain manual entries");
            rules.Rows[rules.Rows.Count-1][6]="";
            bool rejected=false;
            try{FabData.Sheets(rules.DataSet,4);}catch{rejected=true;}
            Check(rejected,"reject missing differential gap");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
