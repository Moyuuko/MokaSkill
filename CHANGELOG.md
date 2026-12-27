# 变更记录

## v1.3.7 — 2026-12-27

- PCB 标识新增“中文字符”，支持字体、字高、镜像和旋转，在 Allegro 原生表单预览并放置带字孔的 Shape（by `@IMFatCatFat`，PR #1）。
- 新增制板说明菜单，支持单独放置叠层表、三表联合输出、同板设置恢复、差异查看与 XLSX 导出（by `@IMFatCatFat`，PR #1）。

## v1.3.6 — 2026-12-05

- 修复 Allegro 17.4+ 下 PCB 标识面板与导入预览图标过小的问题：一方面修正 `mts_use_hi_icons()` 对 `errset(axlVersion('version) nil)` 返回列表的 `car(ver)` 解包判断；另一方面针对 Allegro 17.4 Qt 引擎将 `MENUBUTTON + BITMAP` 强制限制为 `16×16` 像素的底层行为，改用紧凑型 `THUMBNAIL`（`72×36` 原比例居中，`FSIZE 11 5`）配以下方 11 列可点击名称按钮（`PORT 87 50`）；16.6 及以下保持原有布局不变。
- 修复 `MokaImageBridge` 轮廓层级构建与平滑精度问题：
  - 将归一化面积微噪点过滤调整到 `BuildHierarchy` 之前执行，消除后置删除导致的 `parent` 下标偏移错位；
  - `BuildHierarchy` 增加 AABB 包围盒预筛、父轮廓面积严格大于子轮廓约束并改为按面积降序结算 `depth`，同时将 `InteriorSample` 升级为沿外边界中点法向内移采样，修复细框外环误认内孔为父节点及三层及以上嵌套图形（如 `®`、同心环标）内岛丢失的问题；
  - 补全 SVG `<rect rx ry>` 圆角矩形解析与采样；
  - 保持高精度矢量光栅（`VectorWork = 2000`、`VectorRdpEps = 0.35`）与位图自适应超采样（`MinWork = 768`、`MaxWork = 1024`），并引入**保角限距 Chaikin 曲线平滑**（自动平滑弧线像素阶梯，同时锁定直边直角、防止竖直/水平线条变弯）。
- 优化 PCB 标识模块性能、交互与界面：
  - **彻底消除导入/预览/放置/保存卡顿**：新增 `MokaImageBridge.exe daemon` 后台常驻文件信箱模式（兼容 Allegro 16.6–24.1 全版本、同时兼容 GBK/UTF-8 中文路径），打开导入窗口时预热常驻，图片灰度与 `480×240` 预览缓冲常驻内存，滑条预览约 15 ms、直接放置/保存约 40 ms；关闭窗口自动退出，无残留进程；
  - 重构「导入图片标识」界面：阈值改为 **0–255 比例映射滑条（`TRACKBAR`）+ 同步数字输入框**，支持原地无闪烁实时预览；新增 **「直接放置」**（`moka_imp_place`）且放置时不自动关闭导入窗口，方便反复微调；
  - 重构「管理导入符号」界面：改为左侧可滚动多选列表（`LIST` + `OPTIONS multiselect`）+ 右侧 2× 高清图标原比例预览 + 底部齐平「全选 / 确认删除 / 取消」按钮；
  - 彻底消除自定义图标放置时的 `(SPMHDB-187): SHAPE boundary may not cross itself` 与 `dbdoctor` 告警：`MokaImageBridge` 改用贴边右转拆分对角像素触点并清理 180° 尖刺；SKILL 侧在板级 DB 网格对齐后清理回折尖刺，`mts_contour_self_crosses` 升级为全段 AABB 预筛检测；`mts_inset_contour` 增加凹孔内嵌自检；`mts_persist_user_symbols` 改为流式转义临时文件原子替换 `user_symbols.il`。
- 修复走线分析器（`moka_ta`）、设计状态统计（`moka_info`）与日志清理（`moka_clean_logs`）的环境副作用：
  - `moka_ta` 表单改用 `axlTempFile` 创建；切换列表或清除高亮时自动备份并精确还原用户原有的 Allegro Color192 网络颜色；
  - `moka_info` 统计飞线前后自动通过 `unwindProtect` 保存并恢复用户的 Find 面板勾选状态；
  - `moka_clean_logs` 优先定位当前 `.brd` 所在工程目录，增加盘符根目录与用户主目录拒止保护及递归深度上限。
- 统一中英文菜单加载器与全链路构建流水线：
  - 合并中英文加载逻辑至 `moka_loader.il`（通过 `MOKA_MENU_LANG` 切换，保留 `moka_loader_en.il` 兼容入口），并在顶层菜单补齐「一键覆铜」与「位号工具」入口；
  - `MokaSkillConfig.exe` 修复首次安装或新建 `pcbenv/env` 时缺少首行 `source $TELENV` 导致 Allegro 启动报 `Unable to find the messaging system module definitions file 'allegro_smi_modules.txt'` 的问题（覆盖安装自动补齐、剥离 UTF-8 BOM、卸载为空时自动清理空文件，并支持重装切换 `SPB_Data` 目录时自动清理旧目录配置块）；
  - `Build-Installer.ps1` 纳入全局版本号一致性校验、`MokaStackupBridge.exe` / `MokaImageBridge.exe` 自动编译与自检；卸载脚本同步清理 `_moka_ipc` 临时通信目录。

## v1.3.5 — 2026-12-04

- 修复导入图形放置时的数据库几何报错：轮廓自身相交：`E- (SPMHA1-273): Shape intersects with itself.`，以及 VOID 边界相交：`E- (SPMHDB-187): VOID boundary may not cross itself.`。新增 `mts_contour_self_crosses` 自交检测与 `mts_contour_strictly_inside` 严格内嵌校验，未通过校验的轮廓在送往 Allegro 数据库前自动跳过，不再产生报错；反色（inverse）模式同样受保护。
- 修复 `*Error* fprintf/sprintf: format spec. incompatible with data - "Format is '%g:%g ', argument #2 is 0"`：图像桥输出的坐标可能是整数，而 `%g` 只接收实数，导致 `mts_persist_user_symbols` 持久化时抛错；现统一用 `float()` 转换。
- 修复 `*Error* eval: not a function - if((skipped > 0) then ...)`：“N skipped” 提示改用标准 `when()` 形式构建。
- 修复保存导入图片后主面板不刷新、需重新打开功能才能看到新符号的问题：上述 sprintf 错误会中断 `mts_imp_save` 导致面板重建被跳过；现将三处 `mts_persist_user_symbols()`（保存、删除确认、启动自愈）全部用 `errset` 包裹，持久化失败不再阻塞面板刷新。
- 修复「管理导入图形」点击确认删除后报错 `*Error* strcat: argument #3 should be either a string or a symbol (type template = "S") - 4`：完成提示把选中数量 `cnt`（整数）直接交给 `strcat` 拼接，而 SKILL 的 `strcat` 只接收字符串/符号；现改为 `sprintf(nil "%d" cnt)` 转字符串后再拼。删除动作本身（图标清理、列表过滤、持久化、面板重建）都在报错点之前、一直正常执行，此问题自导入图形管理功能上线即存在。
- 修复压缩/优化过的 SVG（如网站 logo）导入后一片空白、任何阈值都调不出图形的问题：此类 SVG 的路径数据用「第二个点」直接分隔两个数字（如 `50.466.01728` = `50.466` 与 `.01728`），并省略重复的命令字母（一个 `c` 后跟 12 个数字 = 两段三次贝塞尔曲线）。旧解析器把 `50.466.01728` 当成单个数字导致格式异常、整个 SVG 渲染中止（输出全白）；也不展开隐式命令重复，导致首个重复组之后的所有命令参数错位。现 `MokaImageBridge` 支持点分隔数字与隐式命令重复，NVIDIA 官方 logo SVG 实测 11 个轮廓、9641 个点全部正常提取。
- 版本号统一升级为 v1.3.5（各模块 `_version`、安装器 `AppVersion`/`AppDisplayVersion`、面板标题与文档同步）。

## v1.3.4 — 2026-12-03

- 修复提示“找不到 MokaImageBridge.exe，无法导入图片”：新代码拼接桥接器/图标/`user_symbols.il` 路径时漏写了目录分隔符（与本工程既有 `strcat(dir "/name")` 约定不一致，导致 `mooretronics-symbols` 目录名与文件名粘连）。现统一为 `_mts_install_dir "/MokaImageBridge.exe"`、`"/icons"`、`"/user_symbols.il"`。
- 修复点击“导入图片”后报 `*Error* eval: undefined function - tostring`：SKILL 无 `tostring`，数字转字符串改用 `sprintf(nil "%d" n)`。
- 增强导入“实时预览”：修改阈值（离开输入框时提交）或切换反色后，预览图自动重绘，无需再点“预览”；每次预览清理上一张临时预览图，避免 `icons` 目录堆积。
- 修复 v1.3.3「导入图片」对话框无法创建的问题（点击“导入图片”提示 `Unable to create the import dialog`）：对话框表单原来使用了 Allegro SKILLGUI 不识别的字段关键字（`STRINGFILLIN`）并把 `BITMAP` 当作独立字段类型，导致 `axlFormCreate` 返回 nil。改为经本工程其它面板验证过的写法——文件路径 `STRFILLIN`、阈值 `INTFILLIN 4 3` + `MIN 0 / MAX 255`、预览图 `MENUBUTTON ... BITMAP`（随 17.4 HiDPI 自动选择 10×5 / 20×10 单元格）。阈值解析同时兼容数字与字符串返回值。功能、阈值/反色实时预览与持久化行为不变。
- 版本号统一升级为 v1.3.4（各模块 `_version`、安装器 `AppVersion`/`AppDisplayVersion`、面板标题与文档同步）。

## v1.3.3 — 2026-12-03

- PCB 标识放置新增“导入图片”功能：面板底部新增“导入图片”按钮，弹出导入对话框，支持 PNG、JPG、BMP、GIF、TIFF、SVG 等常见格式。位图提供阈值(0-255)输入与“反色(白底黑字/黑底白字)”开关并支持实时预览；SVG 解析 path/rect/circle/ellipse/line/polygon/polyline 及变换（不支持文字与渐变）。保存后按轮廓拓扑（外轮廓实心、内孔镂空）转换为与内置字形相同的 OUTLINE_V1 轮廓，即时显示在标识放置列表内，可直接放置到板框；导入结果持久化到 `mooretronics-symbols/user_symbols.il`，重启 Allegro 后仍显示在列表中。图片→轮廓转换由随包分发的 `mooretronics-symbols/MokaImageBridge.exe` 完成，调用方式与 `MokaStackupBridge.exe` 一致，安装目录按用户可写位置放置以便保存导入数据。
- 版本号统一升级为 v1.3.3（各模块 `_version`、安装器 `AppVersion`/`AppDisplayVersion`、菜单与面板标题、文档同步）。

## v1.3.2 — 2026-12-03

- 修复保存 Setup→User Preferences 后 MokaSkill 快捷键失效：安装器 `MokaSkillConfig.exe` 以前把 `source moka.env` 配置块追加到 `pcbenv/env` 末尾（位于 `### User Preferences section` 之后），而 Allegro 每次保存用户偏好都会重写该标记到文件末尾的内容，导致配置块被清除、`moka.env` 里的 alias/funckey 全部失效。现在配置块写入用户自定义区（标记之前），重新安装会自动迁移旧位置，安装器自检已覆盖此场景。
- 修复 PCB 标识放置面板在 Allegro 17.4 下图标显示过小：17.4 重做了 SKILLGUI 的高分辨率（HiDPI）支持，按设备像素绘制按钮位图，使原 72×36 图标相对放大的界面偏小。现针对 `axlVersion('version) >= 17.4` 提供 2x（144×72）高分辨率图标（`icons/mts_symbol_NN_h.bmp`）并放大按钮网格与面板尺寸；16.6 及以下的表单输出逐字节保持不变。
- 版本号统一升级为 v1.3.2（各模块 `_version`、安装器 `AppVersion`/`AppDisplayVersion`、菜单与面板标题、文档同步）。

## v1.3.1 — 2026-11-05

- 新增 Interactive BOM：从 Allegro 板数据生成独立 HTML，支持 BOM 搜索、分组、正反面查看及配置选项；可从菜单、层设置面板或 `moka_ibom` / `moka_ibom_config` 命令使用。
- 将 InteractiveHtmlBom 查看器与 Allegro 数据采集器集成进安装包，导出不需要 Python、外部 InteractiveHtmlBom 安装或中间 JSON 文件。
- Anti-Pad 新增全板差分过孔批量设置，并修正圆形过孔反焊盘外扩按铜 pad 外径计算。
- Anti-Pad 批量完成后安全结束交互状态，避免切层命令与数据库事务同时运行。
- 不再用 Moka 图标目录覆盖 Allegro 全局 BMPPATH，保留原生功能栏图标和间距。
- 层设置新增独立 `DRC ALL` 选项，用于显示 `DRC ERROR CLASS/ALL`，不再把全局 DRC 误认为各层 DRC 的简单汇总。
- 修复 `DRC ALL` 开启时未按 `DRC ERROR CLASS/ALL` 子类颜色显示、关闭后不清除颜色的问题。

## v1.2（待测试，未发布）

- Anti-Pad 增加“全板差分过孔”按钮，以及 `moka_dp_antipad_all` 命令。
- 按 Allegro `DIFF_PAIR` 约束识别全板过孔，在差分对过孔间距(Max)内按距离优先进行一对一匹配，只处理过孔，不凭网络名称猜测差分关系。
- 沿用面板中的几何、外扩、尺寸、放置层（含 `All`）和替换设置；显示匹配、未配对、成功、跳过及失败统计。
- 生成后可检查结果，Done 提交、Oops 撤销上一组、Cancel 回滚整批；单组失败会回滚该组，其他组可继续处理。

## v1.1 — 2026-10-15

- Anti-Pad 工具的“放置层”新增 `All`，将图形放置在 `ROUTE KEEPOUT/ALL`，对所有走线层生效。
- 选择 `All` 时，Via/Pin 的 Padstack 轮廓取自开始选择时的活动 ETCH 层；无活动 ETCH 层时使用叠层中的首个 ETCH 层。整个操作使用同一参考层，不逐层合并不同 Padstack 轮廓。
- 统一更新功能面板与安装程序版本号为 v1.1。

## v1.0

- 首个正式发布版本。
