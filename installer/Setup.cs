using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.IO.Compression;
[assembly:AssemblyVersion("1.3.6.1")]
[assembly:AssemblyFileVersion("1.3.6.1")]
[assembly:AssemblyProduct("Moka Skill")]
[assembly:AssemblyTitle("Moka Skill Setup")]
class Setup {
 static string app=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Moka Skill 1.3.6.1");
 static void Apply(string home,string lang,bool remove){
  string state=Path.Combine(app,"install-state.txt");
  if(remove && !File.Exists(state))throw new Exception("未找到此版本的安装记录。");
  if(!remove && (!Path.IsPathRooted(home)||!Directory.Exists(home)||new DirectoryInfo(home).Parent==null||home.Contains("\"")||home.Contains("\n")))throw new Exception("请选择已存在的 Allegro HOME 目录。");
  using(var z=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload"))){
   foreach(var e in z.Entries){
    string f=Path.GetFullPath(Path.Combine(app,e.FullName));
    if(!f.StartsWith(app+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException();
    if(!remove){
     Directory.CreateDirectory(Path.GetDirectoryName(f));
     using(var src=e.Open())using(var dst=File.Create(f))src.CopyTo(dst);
    }
   }
   var pi=new ProcessStartInfo(Path.Combine(app,"MokaSkillConfig.exe"),remove?"uninstall \""+app+"\"":"install \""+app+"\" \""+new DirectoryInfo(home).FullName.TrimEnd('\\')+"\" "+lang);
   pi.UseShellExecute=false;pi.CreateNoWindow=true;pi.RedirectStandardError=true;
   using(var p=Process.Start(pi)){string error=p.StandardError.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0)throw new Exception(error);}
   if(remove){foreach(var e in z.Entries)File.Delete(Path.Combine(app,e.FullName));File.Delete(state);}
  }
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  if(args.Length==1 && args[0]=="--self-test"){
   app=Path.Combine(Path.GetTempPath(),"MokaCheck-"+Guid.NewGuid().ToString("N"));
   string test=Path.Combine(app,"TestHome");Directory.CreateDirectory(test);
   Apply(test,"ZH_CN",false);Apply(test,"EN",false);
   string init=Path.Combine(test,"pcbenv","allegro.ilinit");
   if(!File.ReadAllText(init).Contains("moka_loader.il")||!File.Exists(Path.Combine(app,"MokaMark.exe"))||!File.Exists(Path.Combine(app,"MokaFab.exe")))return 2;
   Apply(test,"EN",true);
   return File.Exists(init)&&File.ReadAllText(init).Contains("moka_loader.il")?3:0;
  }
  var f=new Form{Text="Moka Skill  1.3.6.1",Font=new Font("Microsoft YaHei UI",10),ClientSize=new Size(590,322),StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,BackColor=Color.White};
  var home=new TextBox{Left=24,Top=107,Width=448,Text=Environment.GetEnvironmentVariable("HOME")??@"D:\Cadence\SPB_Data"};
  var browse=new Button{Text="浏览…",Left=480,Top=105,Width=82,Height=30};
  browse.Click+=delegate{using(var d=new FolderBrowserDialog()){d.SelectedPath=home.Text;if(d.ShowDialog()==DialogResult.OK)home.Text=d.SelectedPath;}};
  var lang=new CheckBox{Text="使用英文菜单（默认中文）",Left=24,Top=150,AutoSize=true};
  var install=new Button{Text="安装 / 修复",Left=430,Top=255,Width=132,Height=40,BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
  var remove=new Button{Text="卸载此版本",Left=24,Top=255,Width=122,Height=40,Enabled=File.Exists(Path.Combine(app,"install-state.txt"))};
  Action<bool> run=un=>{
   if(MessageBox.Show(f,un?"移除此版本和对应的加载配置？用户数据保留。":"将更新所选 HOME 下的 pcbenv 配置。请先关闭 Allegro。继续安装？","Moka Skill",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
   try{Apply(home.Text.Trim(),lang.Checked?"EN":"ZH_CN",un);MessageBox.Show(un?"卸载完成。":"安装完成，请重新打开 Allegro。");f.Close();}
   catch(Exception e){MessageBox.Show(f,e.Message,"操作未完成");}
  };
  install.Click+=delegate{run(false);};remove.Click+=delegate{run(true);};
  f.Controls.AddRange(new Control[]{new Label{Text="Moka Skill   1.3.6.1",Left=21,Top=18,AutoSize=true,Font=new Font(f.Font.FontFamily,18,FontStyle.Bold)},new Label{Text="选择 Allegro HOME 文件夹（通常是 SPB_Data，里面有 pcbenv）",Left=21,Top=73,AutoSize=true},home,browse,lang,new Label{Text="安装到 "+app,Left=21,Top=192,Width=545,Height=52},install,remove});
  Application.Run(f);return 0;
 }
}