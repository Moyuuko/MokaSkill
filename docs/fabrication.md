# 制板说明

通过主仓库的 Inno Setup 构建安装。面板使用 Allegro 非模态表单，点击页名切换原生 Grid。操作期间请保持原 BRD 打开。生成文件、读取板内数据和放置图形时，命令会等待操作完成。

## 放置叠层表

1. 在已保存的 BRD 副本中，选择 **Moka skill → 制板说明 → 叠层表**，或在命令窗口输入 `moka_stackup_table`。
2. 从 TOP 到 BOTTOM 核对铜层、介质、材料、厚度和 Dk。在 Fabrication Notes 中填写 Finished Thickness，叠层表标题会使用该值。请按板厂资料确认 PP 和 CORE，只有 FR-4 等通用材料名时，工具标记为 DIELECTRIC。
3. 选择“Place”，或选“Place + Excel”并指定目标路径。移动外框，在 `BOARD GEOMETRY/DIMENSION` 层点选表格左下角。核对后自行保存 BRD。

| 命令 | 打开的页面和默认输出 |
|---|---|
| `moka_fabrication` | 完整制板说明，预选加工要求和层压结构 |
| `moka_fab_notes` | 加工要求 |
| `moka_stackup_table` | 叠层表 |
| `moka_impedance_table` | 阻抗要求 |

## 增删介质与写回

选中第一片 PP，点击“Duplicate”，即可在两片 PP 间新增一片。也可在任意内侧位置选中上一行，用“Insert PP”或“Insert CORE”在其下方插入一片介质。双击修改类型、材料、厚度和 Dk。复制时不复制层名。“Delete”支持删除原有或新增的介质，每对相邻铜层至少保留一片。“Undo”恢复上一次增删前的整个叠层，包含其后发生的单元格修改。

**Write Dielectrics（写回介质）**为单独的实验功能，仅在已保存的 BRD 副本中测试。确认后备份当前技术文件到 BRD 旁，调用原有导入并重新载入设计。此备份不包含走线等完整板数据。仅支持普通介质，不调整铜层数量、顺序或参数。PP 和 CORE 是说明标签，实际层类型仍为 Dielectric。未展示的属性（包括 Df）继承自复制行或插入时相邻的介质模板，材料名不会自动更新这些参数。写回后请在 Cross-section 核对并运行 DRC，重新打开面板并选择“Read Board”同步新结构。

## 核对和更新

- 常规放置和 Excel 导出只生成图纸和工作簿。在窗口中编辑数值不会修改 Allegro Cross-section 或 Constraint Manager。
- 每次打开窗口读取当前技术文件。保存设置或确认输出时在板文件旁写入 `<设计名>.brd.moka-fab.xml`。移动设计时请一起移动。取消点选会保留已保存的设置。
- “Review Changes”比较保存的基线和当前板内数据，最多展示前六条差异。“Read Board”经确认后重新读取当前板内数据，保留加工要求和手工阻抗行，重新核对并勾选板内规则。
- 厚度用 mm，线宽与线距用 mil。成品板厚取自填写值，不能用介质和铜厚的总和代替。叠层行来自 TOP 至 BOTTOM 之间的技术文件数据，不合并相邻介质。
- 阻抗候选按 Physical CSet 和铜层列出。宽度来自 MIN_LINE_WIDTH，间距来自 DIFFP_PRIMARY_GAP，正间距仅提示差分。目标优先读取可解析的 TARGET_IMPEDANCE，或识别名称中的 50ohm 等标记。公差识别 IMPEDANCE_TOLERANCE 或名称中的百分比。REFERENCE_LAYER 只有与实际铜层名称匹配时才填入。各版本技术文件的字段可能不同，未能确定的项需手动核对。该功能不计算阻抗，也不推定实际回流面。
- 阻抗行默认不选。在 Use 列输入 Y 选用，N 排除。Add Single 和 Add Differential 可补充手工行。勾选前确认类型、走线层、目标、线宽、差分线距、公差和参考层，可添加或删除手工行。单线和差分在同一张表中分组。
- 按加工要求、层压结构、阻抗要求顺序为所选表格点选位置。收齐所有锚点后一次写入。取消选点不会写入表格或替换 Excel 文件。三张表的标题、表头和单元格均使用英文及可打印 ASCII 字符，输入公差请用 +/-10%。遇到旧配置中的自定义中文材料名，请自行核对并改为英文。选择当前板中已定义的 Allegro Text Block 编号（默认 1），字宽、字符间隔与字高决定网格大小。所有表格文字均为原生 Text，边框为 Line，统一放在 BOARD GEOMETRY/DIMENSION。不会修改全板字体设置。再次放置会新增图形，请自行处理旧表。布置完成后检查图形和出图比例，再保存 BRD。
- Excel 默认保存在板文件旁，名称为“BRD 文件名_Fabrication.xlsx”。若最终写入失败，已放置的图形仍保留。

## 中文字符

在 PCB 标识中点“中文字符”或输入 `moka_cn_text`。选择本机已安装的中文字体、字高（0.1 至 100 mm）、图层和角度。底层默认勾选镜像，可手动更改。点击 Preview 核对字形，修改后再次预览。点击 Place Shape 后在板上选择文字中心。文字会转为带字孔的静态 Shape。制板说明表仍使用原生 Text。

## 构建与验证

运行 `installer/Build-Installer.ps1`。MokaFab 和 MokaMark 由脚本编译为无界面程序，与四个原生表单一起安装。需要 SKILL IPC 支持。请勿在 PCB Editor 中运行 tests 下的模拟脚本。

在独立临时目录准备样例板导出的 test.tcf。以下命令从仓库根目录执行，先将 $testDir 指向该目录。测试会写入临时文件。

```powershell
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$files = @("MokaStackupBridge.cs","FabData.cs","FabOutput.cs","MokaFab.cs") | ForEach-Object { Join-Path 'src\runtime' $_ }
& $csc /nologo /target:exe /main:FabSmoke /codepage:65001 /r:System.IO.Compression.dll "/out:$testDir\FabSmoke.exe" @files tests\FabSmoke.cs
$root = (Get-Location).Path
Copy-Item src\moka_*.form,src\moka_fabrication.il,src\moka_cn_text.il $testDir
New-Item -Type Directory "$testDir\runtime" -Force
Copy-Item src\runtime\MokaFab.exe,src\runtime\MokaMark.exe "$testDir\runtime"
Push-Location $testDir
.\FabSmoke.exe test
.\runtime\MokaMark.exe test mark.plan | Out-Null
foreach ($test in 'fabrication_mock','mark_mock','fab_guard_mock','native_form_mock') {
    cnskill -nongraph "$root\tests\$test.il"
}
Pop-Location
```

合并前请在各目标版本的 PCB Editor 内实测面板打开时平移和缩放、中文输入、预览、点选与取消、保存重开及真实出图。写回测试只用 BRD 副本。

## 试用结果

- 原生 GUI 联合测试安装包已由用户实机试用，反馈测试通过。
- 对应功能代码提交：`e30ed4dc62fad456ee1b508f839766e5bb6e88a1`。已通过边界条件回归、17.4 cnskill 模拟测试和 Inno Setup 编译。
- 未逐一确认 Windows 7、Allegro 16.6、17.2、17.4 的完整兼容性。正式安装包由主仓库维护者按原有流程构建和发布。
