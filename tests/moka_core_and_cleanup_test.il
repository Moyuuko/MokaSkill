/* Headless regression tests for moka_core.il and allegro_cleanup.il. */

defvar(_test_vars makeTable("vars" nil))
_test_vars["MOKA_INSTALL_DIR"] = if(isDir("src") then strcat(getWorkingDir() "/src") else getWorkingDir())
_test_vars["HOME"] = "C:/SPB_Data"

defun( axlGetVariable (k) _test_vars[k])
defun( axlSetVariable (k v) _test_vars[k] = v)
defun( axlOSSlash (p) if(stringp(p) then buildString(parseString(p "\\") "/") else ""))
defun( axlOSBackSlash (p) if(stringp(p) then buildString(parseString(p "/") "\\") else ""))
defun( axlCmdRegister (@rest _args) t)
defun( axlMsgPut (fmt @rest _args) t)
defun( axlUIConfirm (msg @optional _kind) t)
defun( axlTempFile (@optional _flag)
    strcat(axlOSSlash(getShellEnvVar("TEMP") || getWorkingDir()) "/moka_mock_" sprintf(nil "%d" random(1000000)) ".form")
)
defun( axlTempFileRemove (p) when(isFile(p) deleteFile(p)))

defvar(_test_find_enabled list("noall" "clines" "vias" "pins"))
defvar(_test_find_on list("noall" "clines" "vias"))
defun( axlGetFindFilter (@optional on_only)
    if(on_only then _test_find_on else _test_find_enabled)
)
defun( axlSetFindFilter (@key enabled onButtons)
    _test_find_enabled = enabled
    _test_find_on = onButtons
    t
)
defun( axlClearSelSet () t)
defun( axlAddSelectAll () t)
defun( axlGetSelSet () list('rat1 'rat2 'rat3))

defvar(_mock_seg1 list(nil 'layer "ETCH/TOP" 'width 5.0 'bBox list(list(0.0 0.0) list(10.0 2.0))))
defvar(_mock_path1 list(nil 'objType "path" 'segments list(_mock_seg1)))
defvar(_mock_branch1 list(nil 'children list(_mock_path1)))
defvar(_mock_net_colored list(nil 'name "VDD_3V3" 'branches list(_mock_branch1) 'customColor 42))
defvar(_mock_net_plain list(nil 'name "CLK_100M" 'branches list(_mock_branch1) 'customColor nil))
defvar(_mock_design list(nil 'symbols nil 'nets list(_mock_net_colored _mock_net_plain)))

defun( axlDBGetDesign () _mock_design)
defun( axlDBFindByName (_type name)
    cond(
        (equal(name "VDD_3V3") _mock_net_colored)
        (equal(name "CLK_100M") _mock_net_plain)
        (t nil)
    )
)
defvar(_clear_color_calls 0)
defun( axlIsCustomColored (obj) obj->customColor)
defun( axlCustomColorObject (obj c) obj->customColor = c)
defun( axlClearObjectCustomColor (obj)
    _clear_color_calls = _clear_color_calls + 1
    obj->customColor = nil
)
defun( axlHighlightObject (_obj) t)
defun( axlDehighlightObject (_obj) t)

if(isFile("src/moka_core.il") then
    load("src/moka_core.il")
    load("src/allegro_cleanup.il")
else
    load("moka_core.il")
    load("allegro_cleanup.il")
)

/* 1. moka_info preserves Find Filter */
moka_cmd_get_status()
let((daily_log)
    daily_log = strcat(axlOSSlash(_test_vars["MOKA_INSTALL_DIR"]) "/moka_daily_time.log")
    when(isFile(daily_log) deleteFile(daily_log))
)
unless(equal(_test_find_enabled list("noall" "clines" "vias" "pins")) &&
       equal(_test_find_on list("noall" "clines" "vias"))
    error("moka_cmd_get_status clobbered user's Find Filter!")
)

/* 2. Trace Analyzer preserves existing user Color192 net colors */
ta_dbTable = makeTable("taTest" nil)
ta_dbTable["item1"] = list(5.0 "VDD_3V3" "TOP")
ta_dbTable["item2"] = list(5.0 "CLK_100M" "TOP")

TA_Process_Net_Segments("VDD_3V3" 5.0 "TOP" "highlight" nil)
ta_lastKeys = list("item1")
TA_Clear_All()
unless(equal(_mock_net_colored->customColor 42) && _clear_color_calls == 0
    error("Trace Analyzer wiped existing net custom color on plain highlight/clear!")
)

TA_Process_Net_Segments("VDD_3V3" 5.0 "TOP" "highlight" 88)
TA_Process_Net_Segments("CLK_100M" 5.0 "TOP" "highlight" 77)
ta_lastKeys = list("item1" "item2")
TA_Clear_All()
unless(equal(_mock_net_colored->customColor 42) && _mock_net_plain->customColor == nil
    error("Trace Analyzer did not properly restore prior net custom colors!")
)

/* 3. Trace Analyzer temp form creation */
let((tf)
    tf = Create_TA_Main_Form()
    unless(tf && isFile(tf) error("Create_TA_Main_Form failed to write temp form!"))
    deleteFile(tf)
    tf = Create_TA_Palette_Form()
    unless(tf && isFile(tf) error("Create_TA_Palette_Form failed to write temp form!"))
    deleteFile(tf)
)

/* 4. allegro_cleanup root safety guards */
unless(allegro_cleanup_unsafe_root_p("D:/") &&
       allegro_cleanup_unsafe_root_p("c:") &&
       allegro_cleanup_unsafe_root_p("C:/SPB_Data") &&
       allegro_cleanup_unsafe_root_p("C:/Windows/System32")
    error("allegro_cleanup_unsafe_root_p failed to block unsafe root!")
)
when(allegro_cleanup_unsafe_root_p("D:/PCB_Projects/DemoBoard")
    error("allegro_cleanup_unsafe_root_p falsely blocked a normal project directory!")
)

printf("PASS: Core and cleanup regression suite (v%s).\n" moka_core_version)
exit()
