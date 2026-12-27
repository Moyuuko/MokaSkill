# 制板说明

## 旧版兼容试用

Windows 7 SP1 请先安装 .NET Framework 4.6.2 或更高的兼容版本。辅助程序以 AnyCPU 构建，不调用本机 Office。独立加载脚本和程序放在同一目录，保留 try.il 原名。Allegro 命令行执行 `skill load("D:/MokaFab/try.il")` 后输入 `moka_stackup_table`。不要求安装整套 MokaSkill。旧格式 TCF 中无名的新增介质写回时自动分配唯一名称。

兼容目标为 Allegro 16.6、17.2 和 17.4。已验证旧式 crossSection 与新版 x-section 两类数据和 17.4 命令行示例板写回。Windows 7、16.6 和 17.2 仍需在相应环境实测。

## 放置叠层表

1. 在已保存的 BRD 副本中，选择 **Moka skill → 制板说明 → 叠层表**，或在命令窗口输入 `moka_stackup_table`。
2. 从 TOP 到 BOTTOM 核对铜层、介质、材料、厚度和 Dk。成品板厚可单独填写，与加工要求页同步。请按板厂资料确认 PP 和 CORE，只有 FR-4 等通用材料名时，工具标记为 DIELECTRIC。
3. 选择“Place on Board”，或选“Place + Excel”并指定目标路径。移动外框，在 `BOARD GEOMETRY/DIMENSION` 层点选表格左下角。核对后自行保存 BRD。

| 命令 | 打开的页面和默认输出 |
|---|---|
| `moka_fabrication` | 完整制板说明，预选加工要求和层压结构 |
| `moka_fab_notes` | 加工要求 |
| `moka_stackup_table` | 叠层表 |
| `moka_impedance_table` | 阻抗要求 |

## 增删介质与写回

选中第一片 PP，点击“Copy Below”，即可在两片 PP 间新增一片。也可在任意内侧位置用“Insert Above”或“Insert Below”增加空白 PP。双击修改类型、材料、厚度和 Dk。复制时不复制层名。“Delete”支持删除原有或新增的介质，每对相邻铜层至少保留一片。“Undo”恢复上一次增删前的整个叠层，包含其后发生的单元格修改。

**写回介质**为单独的实验功能，仅在已保存的 BRD 副本中测试。确认后备份当前技术文件到 BRD 旁，调用原有导入并重新载入设计。此备份不包含走线等完整板数据。仅支持普通介质，不调整铜层数量、顺序或参数。PP 和 CORE 是说明标签，实际层类型仍为 Dielectric。未展示的属性（包括 Df）继承自复制行或插入时相邻的介质模板，材料名不会自动更新这些参数。写回后请在 Cross-section 核对并运行 DRC，重新打开面板并选择“Read Allegro Settings”同步新结构。

## 核对和更新

- 常规放置和 Excel 导出只生成图纸和工作簿。在窗口中编辑数值不会修改 Allegro Cross-section 或 Constraint Manager。
- 每次打开窗口读取当前技术文件。保存设置或确认输出时在板文件旁写入 `<设计名>.brd.moka-fab.xml`。移动设计时请一起移动。取消点选会保留已保存的设置。
- “Review Changes”比较上次读取和本次打开时的板内数据。“Read Allegro Settings”经确认后恢复本次板内快照，保留加工要求和手工阻抗行，重新核对并勾选板内规则。
- 厚度用 mm，线宽与线距用 mil。成品板厚取自填写值，不能用介质和铜厚的总和代替。叠层行来自 TOP 至 BOTTOM 之间的技术文件数据，不合并相邻介质。
- 阻抗候选按 Physical CSet 和铜层列出。宽度来自 MIN_LINE_WIDTH，间距来自 DIFFP_PRIMARY_GAP，正间距仅提示差分。目标优先读取可解析的 TARGET_IMPEDANCE，或识别名称中的 50ohm 等标记。公差识别 IMPEDANCE_TOLERANCE 或名称中的百分比。REFERENCE_LAYER 只有与实际铜层名称匹配时才填入。各版本技术文件的字段可能不同，未能确定的项需手动核对。该功能不计算阻抗，也不推定实际回流面。
- 阻抗行默认不选。勾选前确认类型、走线层、目标、线宽、差分线距、公差和参考层，可添加或删除手工行。单线和差分在同一张表中分组。
- 按加工要求、层压结构、阻抗要求顺序为所选表格点选位置。收齐所有锚点后一次写入。取消选点不会写入表格或替换 Excel 文件。三张表的标题、表头和单元格均使用英文及可打印 ASCII 字符，输入公差请用 +/-10%。遇到旧配置中的自定义中文材料名，请自行核对并改为英文。选择当前板中已定义的 Allegro Text Block 编号（默认 1），字宽、字符间隔与字高决定网格大小。所有表格文字均为原生 Text，边框为 Line，统一放在 BOARD GEOMETRY/DIMENSION。不会修改全板字体设置。再次放置会新增图形，请自行处理旧表。布置完成后检查图形和出图比例，再保存 BRD。
- Excel 默认保存在板文件旁，名称为“印制板名称_制板说明.xlsx”。若最终写入失败，已放置的图形仍保留。

## 构建与验证

现有安装包不含本分支的新增命令。按仓库说明运行 `installer/Build-Installer.ps1` 构建新版安装包。也可在仓库根目录通过 Windows PowerShell 编译独立模块，配合已安装的 1.3.6 测试。

```powershell
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$files = @("MokaStackupBridge.cs","FabData.cs","FabOutput.cs","MokaFab.cs") | ForEach-Object { Join-Path 'src\runtime' $_ }
& $csc /nologo /target:winexe /main:MokaFab /codepage:65001 /r:System.IO.Compression.dll /out:MokaFab.exe @files
```

在已加载 MokaSkill 的 Allegro 命令窗口依次运行下列命令，路径替换为实际仓库目录。临时加载仅注册命令，重启后失效。

```lisp
skill load("D:/GitHub/MokaSkill/src/moka_fabrication.il")
skill _mfab_helper="D:/GitHub/MokaSkill/MokaFab.exe"
moka_stackup_table
```

在独立的临时测试目录中放入从 Cadence 示例板导出的 test.tcf。以下示例从仓库根目录运行编译命令，然后进入临时目录执行测试。测试会写入 test.xlsx、test.plan 和 test.xml，勿使用生产文件。模拟测试仅限独立的 cnskill 进程。

```powershell
& $csc /nologo /target:exe /main:FabSmoke /codepage:65001 /r:System.IO.Compression.dll /out:FabSmoke.exe @files tests\FabSmoke.cs
$root = (Get-Location).Path
Set-Location $testDir  # 预先将 $testDir 设为独立测试目录
& "$root\FabSmoke.exe" test
Copy-Item "$root\src\moka_fabrication.il" .
cnskill -nongraph "$root\tests\fabrication_mock.il"
```

发布前在有许可证的 PCB Editor 中用测试板验证两种设计单位、左下角跟随、取消、保存重开、规则变化以及真实出图结果。
