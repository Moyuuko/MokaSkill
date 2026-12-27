using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Data;
using System.Collections.Generic;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.6.2")]

internal class MokaFab : Form
{
    readonly DataSet live, doc;
    readonly string board, config, prefix;
    readonly DataGridView[] grids=new DataGridView[3];
    readonly CheckBox[] use=new CheckBox[3];
    readonly NumericUpDown textBlock=new NumericUpDown{Minimum=1,Maximum=999,Value=1,Width=65,Margin=new Padding(4,7,12,0)};
    readonly TabControl tabs=new TabControl {Dock=DockStyle.Fill};
    readonly TextBox finished=new TextBox{Width=85};
    readonly Label info=new Label{AutoSize=true,Padding=new Padding(6,8,0,0)};
    readonly Color navy=Color.FromArgb(24,53,76),teal=Color.FromArgb(0,111,115);

    [STAThread]
    static int Main(string[] args)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(args.Length==2 && args[0]=="finish") {
                string path=args[1];
                if(File.Exists(path+".dest")) {
                    string dest=File.ReadAllText(path+".dest");
                    if(!String.Equals(Path.GetExtension(dest),".xlsx",StringComparison.OrdinalIgnoreCase))
                        throw new Exception("仅支持 .xlsx 文件");
                    FabData.Atomic(dest,tmp=>File.Copy(path+".xlsx",tmp));
                }
                return 0;
            }
            if(args.Length==0) {
                MessageBox.Show("请在 Allegro 中加载试用脚本或使用 Moka skill → 制板说明。\n单独打开叠层表可输入 moka_stackup_table。","Moka Skill");
                return 0;
            }
            if(args.Length!=2) return 2;
            string root=args[1];
            string brd=File.ReadAllText(root+".board",Encoding.Default).Trim();
            using(var win=new MokaFab(root,brd,Int32.Parse(args[0]))) win.ShowDialog();
            return 0;
        } catch(Exception e) { MessageBox.Show(e.Message,"Moka • 制板说明",MessageBoxButtons.OK,MessageBoxIcon.Error); return 1; }
    }
    FlowLayoutPanel Bar() { return new FlowLayoutPanel{Dock=DockStyle.Top,Height=48,WrapContents=false,Padding=new Padding(5)}; }
    Button Btn(string title,Action click,bool primary=false) {
        var b=new Button{Text=title,AutoSize=true,Height=32,Padding=new Padding(6,1,6,1),FlatStyle=FlatStyle.Flat,
            ForeColor=primary?Color.White:navy,BackColor=primary?teal:Color.White};
        b.FlatAppearance.BorderColor=primary?teal:Color.LightGray;
        b.Click+=delegate{try{Commit();click();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Moka • 请核对",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        return b;
    }
    void Commit() {
        for(int i=0;i<3;i++){
            if(!grids[i].EndEdit()) throw new Exception("当前单元格输入无效");
            grids[i].BindingContext[doc.Tables[i]].EndCurrentEdit();
        }
    }
    static Label Caption(string s) {return new Label{Text=s,AutoSize=true,Padding=new Padding(5,7,2,0)};}
    internal MokaFab(string root,string path,int mode)
    {
        prefix=root;
        board=Path.GetFullPath(path);
        string name=Path.GetFileNameWithoutExtension(board);
        if(name=="" || name.ToLowerInvariant()=="unnamed") throw new Exception("请先将设计另存为有名称的 BRD。");
        config=board+".moka-fab.xml";
        live=MokaStackupBridge.ReadFab(prefix+".tcf",name);
        bool restored=File.Exists(config);
        doc=restored?FabData.Restore(config):live.Copy();
        var layers=doc.Tables[1];
        if(!Changed() && layers.Rows.Count==live.Tables[1].Rows.Count)
            for(int j=0;j<layers.Rows.Count;j++)
                if(layers.Rows[j].IsNull("Origin")) layers.Rows[j]["Origin"]=j.ToString();
        Font=new Font("Microsoft YaHei UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        Text="Moka Skill   /   Fabrication  v2.3     •     "+name;
        BackColor=Color.White; ForeColor=navy;
        ClientSize=new Size(1110,670); MinimumSize=new Size(970,540); StartPosition=FormStartPosition.CenterScreen;
        var head=Bar(); head.BackColor=navy;
        head.Controls.Add(Btn("Review Changes",Review));
        head.Controls.Add(Btn("Read Allegro Settings",RefreshLive));
        head.Controls.Add(Btn("Save Settings",delegate{SaveSettings();info.Text="Settings saved.";}));
        info.ForeColor=Color.White;
        info.Text=restored ? (Changed()?"Board changed. Review changes first.":"Restored board settings.") : "Check materials and impedance.";
        head.Controls.Add(info);
        var foot=Bar(); foot.Dock=DockStyle.Bottom;foot.Height=55;foot.BackColor=Color.FromArgb(237,244,246);
        foot.Controls.Add(Caption("Output"));
        for(int i=0;i<3;i++){
            var page=new TabPage("   "+FabData.Names[i]+"   "){BackColor=Color.White,Padding=new Padding(8)};
            tabs.TabPages.Add(page);
            var g=grids[i]=new DataGridView {Dock=DockStyle.Fill,DataSource=doc.Tables[i],RowHeadersVisible=true,
                AllowUserToAddRows=false,AllowUserToDeleteRows=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,
                AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None,ColumnHeadersHeight=45,
                EnableHeadersVisualStyles=false,GridColor=Color.Gainsboro,SelectionMode=DataGridViewSelectionMode.CellSelect};
            g.RowTemplate.Height=32;
            g.ColumnHeadersDefaultCellStyle.BackColor=teal;g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
            g.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(241,247,249);
            g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(190,228,228);g.DefaultCellStyle.SelectionForeColor=navy;
            page.Controls.Add(g);
            g.BindingContext=new BindingContext();
            foreach(DataGridViewColumn col in g.Columns) {col.SortMode=DataGridViewColumnSortMode.NotSortable;col.MinimumWidth=65;}
            var line=Bar();page.Controls.Add(line);
            if(i==0){
                g.Columns[0].ReadOnly=true;
                line.Controls.Add(Caption("Finished thickness is shared with Layer Stackup. Use ASCII text only."));
            } else if(i==1) {
                g.Columns[0].ReadOnly=true;
                g.CellFormatting+=delegate(object sender,DataGridViewCellFormattingEventArgs e){
                    if(e.RowIndex>=0 && !String.IsNullOrEmpty(g.Rows[e.RowIndex].Cells[0].Value as string))
                        e.CellStyle.BackColor=Color.FromArgb(255,241,218);
                };
                line.Controls.Add(Caption("Finished Thickness (mm)"));line.Controls.Add(finished);
                finished.Text=doc.Tables[0].Rows[2][1].ToString();
                finished.ImeMode=ImeMode.Disable;
                finished.TextChanged+=delegate{
                    if(!FabData.Printable(finished.Text)) {
                        finished.Text=doc.Tables[0].Rows[2][1].ToString();
                        info.Text="Use ASCII digits for thickness.";return;
                    }
                    doc.Tables[0].Rows[2][1]=finished.Text;
                };
                grids[0].CellValueChanged+=delegate(object sender,DataGridViewCellEventArgs e){
                    if(e.RowIndex==2 && e.ColumnIndex==1 && FabData.Printable(doc.Tables[0].Rows[2][1].ToString())) finished.Text=doc.Tables[0].Rows[2][1].ToString();
                };
                g.Columns["Origin"].Visible=false;
                g.MultiSelect=false;
                line.Controls.Add(Btn("Insert Above",()=>EditLayer(-1)));
                line.Controls.Add(Btn("Insert Below",()=>EditLayer(1)));
                line.Controls.Add(Btn("Copy Below",()=>EditLayer(2),true));
                line.Controls.Add(Btn("Delete",()=>EditLayer(0)));
                line.Controls.Add(Btn("Undo",UndoLayer));
                line.Controls.Add(Btn("Write Dielectrics...",ImportLayers));
                line.AutoScroll=true; line.Height=64;
                var summary=Caption(""); summary.Dock=DockStyle.Bottom;summary.Padding=new Padding(4,8,2,8);
                page.Controls.Add(summary);
                Action update=delegate{
                    var rows=layers.Rows.Cast<DataRow>().Where(r=>r.RowState!=DataRowState.Deleted).ToList();
                    bool ok=rows.All(r=>FabData.Positive(r[4]));
                    summary.Text="Dielectrics: "+rows.Count(r=>r[0].ToString()=="")+"      Layer sum: "+
                        (ok?FabData.Fmt(rows.Sum(r=>Double.Parse(r[4].ToString(),CultureInfo.InvariantCulture)))+" mm":"Incomplete")+
                        "     Layer sum is not the finished thickness. Use English letters, numbers and ASCII symbols.";
                };
                layers.RowChanged+=delegate{update();}; layers.RowDeleted+=delegate{update();};update();
                g.Columns[3].DefaultCellStyle.WrapMode=DataGridViewTriState.True;
                g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.AllCells;
                g.RowTemplate.MinimumHeight=32;
            } else {
                g.Columns[9].ReadOnly=true;
                var combo=new DataGridViewComboBoxColumn{DataPropertyName="类型",HeaderText="Type",DisplayStyle=DataGridViewComboBoxDisplayStyle.Nothing};
                combo.Items.AddRange("Single","Differential");g.AutoGenerateColumns=false;
                var cols=g.Columns.Cast<DataGridViewColumn>().ToArray();
                g.DataSource=null;
                g.Columns.Clear();
                cols[1]=combo;
                foreach(var column in cols) {column.DisplayIndex=-1; g.Columns.Add(column);}
                g.DataSource=doc.Tables[i];
                line.Controls.Add(Btn("Add Manual Row",delegate{
                    doc.Tables[2].Rows.Add(true,"Single","Manual","","","","","","","Manual");
                    g.CurrentCell=g.Rows[g.Rows.Count-1].Cells[3];
                }));
                line.Controls.Add(Btn("Delete Manual Row",delegate{
                    if(g.CurrentRow!=null && g.CurrentRow.Cells[9].Value.ToString()=="Manual") g.Rows.Remove(g.CurrentRow);
                }));
                line.Controls.Add(Caption("Check targets, reference layers and tolerances before selecting rows."));
            }
            foreach(DataGridViewColumn col in g.Columns) col.HeaderText=FabData.Headers[i][col.Index];
            if(i==0) g.CellFormatting+=delegate(object sender,DataGridViewCellFormattingEventArgs e){
                if(e.RowIndex>=0 && e.ColumnIndex==0){e.Value=FabData.Items[e.RowIndex];e.FormattingApplied=true;}
            };
            g.ImeMode=ImeMode.Disable;
            g.CellValidating+=delegate(object sender,DataGridViewCellValidatingEventArgs e){
                if(!g.IsCurrentCellInEditMode || e.RowIndex<0) return;
                var cell=g.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if(!FabData.Printable(Convert.ToString(e.FormattedValue)) && Convert.ToString(e.FormattedValue)!=Convert.ToString(cell.Value)){
                    e.Cancel=true; info.Text="English ASCII only. Press Esc to undo.";
                }
            };
            int[] weights=i==0?new[]{26,74}:i==1?new[]{11,17,15,31,18,8,1}:new[]{6,12,14,9,12,11,10,10,10,8};
            foreach(DataGridViewColumn c in g.Columns) {
                c.FillWeight=weights[c.Index];
                c.MinimumWidth=i==0?120:Math.Max(58,weights[c.Index]*7);
                c.DefaultCellStyle.Padding=new Padding(4,0,2,0);
            }
            g.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
            var cb=use[i]=new CheckBox{Text=FabData.Names[i],Checked=mode==0?i!=2:mode==i+1,AutoSize=true,Margin=new Padding(7,10,10,0)};
            foot.Controls.Add(cb);
        }
        tabs.SelectedIndex=Math.Max(0,mode-1);
        foot.Controls.Add(Btn("Place on Board",()=>Output(false),true));
        foot.Controls.Add(Btn("Place + Excel",()=>Output(true),true));
        foot.Controls.Add(Btn("Cancel",Close));
        var style=Bar(); style.Dock=DockStyle.Bottom; style.Height=47;
        style.Controls.AddRange(new Control[]{Caption("Allegro Text Block"),textBlock,Caption("Native Text     |     Layer Stackup    /    BOARD GEOMETRY / DIMENSION")});
        Controls.Add(tabs);Controls.Add(style);Controls.Add(foot);Controls.Add(head);
        Shown+=delegate{Activate();};
    }
    readonly Stack<Tuple<int,object[][]>> history=new Stack<Tuple<int,object[][]>>();
    void FocusRow(int pos) {
        var g=grids[1]; g.ClearSelection();
        g.CurrentCell=g.Rows[Math.Min(pos,g.Rows.Count-1)].Cells[3];
        g.Focus();
    }
    void UndoLayer() {
        if(history.Count==0) {info.Text="没有可撤销的增删操作";return;}
        var snap=history.Pop();var t=doc.Tables[1];t.Clear();
        foreach(var row in snap.Item2)t.Rows.Add(row);
        FocusRow(snap.Item1);info.Text="Stackup restored.";
    }
    void EditLayer(int op) {
        var t=doc.Tables[1]; var g=grids[1];
        if(g.CurrentRow==null) throw new Exception("请先选中一行。");
        int pos=g.CurrentRow.Index;
        int at=pos+(op>0?1:0);
        var src=t.Rows[pos]; bool copper=src[0].ToString()!="";
        if((op==0 || op==2) && copper) throw new Exception("铜层不能复制或删除。请选择介质行。");
        if(op!=0 && (at==0 || at>=t.Rows.Count)) throw new Exception("请在 TOP 和 BOTTOM 之间插入。");
        if(op==0 && t.Rows[pos-1][0].ToString()!="" && t.Rows[pos+1][0].ToString()!="")
            throw new Exception("两层铜之间至少保留一片介质。");
        history.Push(Tuple.Create(pos,t.Rows.Cast<DataRow>().Select(r=>r.ItemArray).ToArray()));
        if(op==0) t.Rows.RemoveAt(pos);
        else {
            var next=t.NewRow();
            if(op==2) {
                next.ItemArray=src.ItemArray;
                next[1]="";
            } else {
                var template=copper?t.Rows[pos+op]:src;
                next.ItemArray=new object[]{"","","PP","","","",template[6]};
            }
            t.Rows.InsertAt(next,at);
        }
        FocusRow(at);use[1].Checked=true;
        info.Text="Table edited. Board stackup unchanged.";
    }
    void ImportLayers() {
        if(Changed()) throw new Exception("板内数据已有变化，请查看差异并重新读取后再编辑。");
        string pending=prefix+".pending";
        MokaStackupBridge.PatchDielectrics(prefix+".tcf",pending,doc,live);
        string backup=board+"."+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".before-fab.tcf";
        if(!Ask("将原板的 "+live.Tables[1].Rows.Count+" 行改为 "+doc.Tables[1].Rows.Count+" 行，并重新加载当前设计。仅更新铜层之间的介质，PP/CORE 为说明标签。未列出的属性（含 Df）继承原介质。\n\n请仅在已保存的 BRD 副本试用。原技术文件会备份到板文件旁。确认写回？")) return;
        File.Copy(prefix+".tcf",backup);
        SaveSettings();
        File.Move(pending,prefix+".apply.tcf");
        Close();
    }
    // Old WinForms can try to size already removed columns on an empty grid.
    protected override void Dispose(bool disposing) {
        if(disposing && grids!=null) foreach(var g in grids) {
            if(g==null || g.IsDisposed) continue;
            g.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;
            g.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
        }
        base.Dispose(disposing);
    }
    bool Changed() { return !FabData.Baseline(doc).SequenceEqual(FabData.Baseline(live)); }
    void Review() {
        var a=FabData.Baseline(doc);var b=FabData.Baseline(live);
        var lines=new List<string>();
        for(int i=0;i<Math.Max(a.Length,b.Length);i++){
            if(a.ElementAtOrDefault(i)==b.ElementAtOrDefault(i)) continue;
            lines.Add("上次读取    "+a.ElementAtOrDefault(i));lines.Add("本次板内    "+b.ElementAtOrDefault(i));lines.Add("");
        }
        if(lines.Count==0) lines.Add("两次读取的板内数据一致。手工修改不参与对比。");
        using(var f=new Form{Text="查看差异  /  上次读取与本次打开时的板内数据",Width=960,Height=520,StartPosition=FormStartPosition.CenterParent,Font=Font}) {
            f.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,WordWrap=false,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,Lines=lines.ToArray()});
            f.ShowDialog(this);
        }
    }
    bool Ask(string s) {return MessageBox.Show(this,s,"制板说明",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
    void RefreshLive() {
        if(!Ask("用本次打开时的板内数据替换叠层和板内阻抗行？加工要求和手工阻抗行将保留。")) return;
        history.Clear();FabData.Refresh(doc,live); info.Text="Refreshed. Review impedance rows.";
    }
    void SaveSettings(){ FabData.Atomic(config,tmp=>doc.WriteXml(tmp,XmlWriteMode.IgnoreSchema)); }
    void Output(bool excel) {
        if(Changed()&&!Ask("板内设置有变化。仍使用当前表格内容输出？"))return;
        int mask=0; for(int i=0;i<3;i++) if(use[i].Checked) mask|=1<<i;
        var sheets=FabData.Sheets(doc,mask);
        string dest=null;
        if(excel) using(var dlg=new SaveFileDialog{Filter="Excel 工作簿|*.xlsx",DefaultExt="xlsx",
            InitialDirectory=Path.GetDirectoryName(board),FileName=String.Join("_",doc.Tables[0].Rows[0][1].ToString().Split(Path.GetInvalidFileNameChars()))+"_Fabrication.xlsx"}) {
            if(dlg.ShowDialog(this)!=DialogResult.OK) return;
            dest=dlg.FileName;
            if(!String.Equals(Path.GetExtension(dest),".xlsx",StringComparison.OrdinalIgnoreCase)) throw new Exception("请使用 .xlsx 后缀");
        }
        SaveSettings();
        if(File.Exists(prefix+".dest")) File.Delete(prefix+".dest");
        if(excel) {
            FabOutput.WriteBook(sheets,prefix+".xlsx");
            File.WriteAllText(prefix+".dest",dest);
        }
        FabData.Atomic(prefix+".plan",tmp=>FabOutput.Plan(sheets,tmp,(int)textBlock.Value));
        Close();
    }
}
