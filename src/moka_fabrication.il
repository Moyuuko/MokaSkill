; Moka Skill fabrication instructions. The companion sends numeric paths only.
defvar(_mfab_version "1.3.6")
defvar(_mfab_busy nil)
defvar(_mfab_layer "BOARD GEOMETRY/DIMENSION")
defvar(_mfab_helper nil)

defun(mfab_normalize_board ()
    let((name)
        name = axlOSSlash(axlCurrentDesign())
        unless(rexMatchp("\\.brd$" lowerCase(name)) name = strcat(name ".brd"))
        unless(rexMatchp("^/" name) || rexMatchp("^[A-Za-z]:" name)
            name = strcat(axlOSSlash(getWorkingDir()) "/" name))
        name
    )
)

defun(mfab_run (exe option base)
    let((cmd result)
        ; No design name, field content or chosen output path on the command line.
        unless(rexMatchp("[%\"]" exe) || rexMatchp("[%\"]" base)
            cmd = sprintf(nil "cmd /d /v:off /c \"\"%s\" %s \"%s\"\""
                axlOSBackSlash(exe) option axlOSBackSlash(base))
            result = errset(system(cmd) t)
            result && car(result)==0
        )
    )
)

; Each table is (id width height paths); paths are (stroke point ...) or (fill outer hole ...).
defun(mfab_parse (port factor)
    let((line words tables current paths points stroke kind)
        while(gets(line port)
            words = parseString(line " \t\r\n")
            cond(
                (equal(car(words) "T") && length(words)==4
                    when(current
                        tables = cons(append1(current reverse(paths)) tables))
                    paths = nil
                    current = list(atoi(cadr(words)) factor*atof(nth(2 words)) factor*atof(nth(3 words))))
                (member(car(words) '("L" "F" "H")) && current && length(words)>=6
                    kind = car(words)
                    stroke = factor*atof(cadr(words))
                    words = cddr(words)
                    points = nil
                    while(words
                        points = cons(list(factor*atof(car(words)) factor*atof(cadr(words))) points)
                        words = cddr(words))
                    points = reverse(points)
                    cond(
                        (equal(kind "L") paths = cons(cons(stroke points) paths))
                        (length(points)<4 || !equal(car(points) car(last(points)))
                            error("Open fabrication contour\n"))
                        (equal(kind "F") paths = cons(list('fill points) paths))
                        (caar(paths)=='fill paths = cons(append1(car(paths) points) cdr(paths)))
                        (t error("Orphan fabrication hole\n"))))
                (t error("Bad fabrication plan\n"))
            )
        )
        when(current && paths tables = cons(append1(current reverse(paths)) tables))
        reverse(tables)
    )
)

; Plans are always in mm. The database API returns (unitName accuracy).
; Do not rely on site-specific aliases in the MKS units environment.
defun(mfab_units_per_mm ()
    let((spec unit)
        spec = axlDBGetDesignUnits()
        unit = if(spec && stringp(car(spec)) then lowerCase(car(spec)) else "")
        cond(
            (member(unit '("mm" "millimeter" "millimeters" "millimetre" "millimetres")) 1.0)
            (member(unit '("mil" "mils" "thou")) 1.0/0.0254)
            (member(unit '("in" "inch" "inches")) 1.0/25.4)
            (member(unit '("um" "micron" "microns" "micrometer" "micrometers")) 1000.0)
            (member(unit '("cm" "centimeter" "centimeters")) 0.1)
            (t nil)
        )
    )
)

defun(mfab_read (fileName)
    let((port factor)
        factor = mfab_units_per_mm()
        unless(factor
            error("Moka: cannot determine drawing units (%L). Placement stopped.\n" axlDBGetDesignUnits()))
        when(numberp(factor) && factor>0 && isFile(fileName)
            port = infile(fileName)
            when(port unwindProtect(mfab_parse(port factor) close(port))))
    )
)

defun(mfab_pick (tab)
    let((w h outline prompt)
        w = cadr(tab)
        h = nth(2 tab)
        prompt = sprintf(nil "Moka | Pick lower left: %s (Cancel stops all)"
            nth(car(tab) list("" "Fabrication notes" "Layer stackup" "Impedance")))
        outline = axlPathStart(list(0:0 list(w 0) list(w h) list(0 h) 0:0))
        axlClearDynamics()
        unwindProtect(
            progn(
                axlAddSimpleMoveDynamics(0:0 outline "path" ?ref_point 0:0)
                axlEnterPoint(?prompts list(prompt))
            )
            axlClearDynamics()
        )
    )
)

defun(mfab_offset (anchor points)
    foreach(mapcar xy points
        list(car(anchor)+car(xy) cadr(anchor)+cadr(xy)))
)

defun(mfab_fill (anchor rings)
    let((shape closed)
        shape = axlDBCreateOpenShape(axlPathStart(mfab_offset(anchor car(rings)) 0.0) t _mfab_layer)
        unless(shape error("Moka: shape failed, try outline mode.\n"))
        unwindProtect(
            foreach(hole cdr(rings)
                unless(axlDBCreateVoid(shape axlPathStart(mfab_offset(anchor hole) 0.0))
                    error("Moka: void failed, try outline mode.\n")))
            closed = axlDBCreateCloseShape(shape))
        unless(closed error("Moka: close failed, try outline mode.\n"))
    )
)

defun(mfab_draw (instances)
    let((anchor points result count)
        count = 0
        foreach(instance instances
            anchor = car(instance)
            foreach(segment cdr(instance)
                if(car(segment)=='fill then
                    mfab_fill(anchor cdr(segment))
                else
                    points = mfab_offset(anchor cdr(segment))
                    result = axlDBCreateLine(points car(segment) _mfab_layer nil nil)
                    unless(result && car(result) error("Moka: could not create line\n")))
                count = count+1
            )
        )
        count>0
    )
)

; Gather all anchors first. Cancellation cannot leave a partially drawn set.
defun(mfab_place (tables)
    let((remaining point instances mark success)
        remaining = tables
        while(remaining && (point = mfab_pick(car(remaining)))
            instances = cons(cons(point nth(3 car(remaining))) instances)
            remaining = cdr(remaining))
        when(instances && !remaining
            mark = axlDBTransactionStart()
            when(mark
                unwindProtect(
                    when(mfab_draw(reverse(instances))
                        success = axlDBTransactionCommit(mark))
                    unless(success axlDBTransactionRollback(mark)))
                when(success
                    errset(axlVisibleLayer(_mfab_layer t) nil)
                    errset(axlVisibleUpdate(nil) nil)
                    errset(axlFlushDisplay() nil))
            )
        )
        success
    )
)

; Standalone path for older PCB Editor installs without the Moka loader.
defun(mfab_tech (fileName logFile writing)
    let((fmt result)
        cond(
            (writing && isCallable('msi_import_native_tcf)
                msi_import_native_tcf(fileName logFile))
            (!writing && isCallable('msi_export_native_tcf)
                msi_export_native_tcf(fileName logFile))
            (t
                fmt = if(writing then
                    sprintf(nil "techfile -r -q -d \"%s\" %%s" axlOSBackSlash(fileName))
                else
                    sprintf(nil "techfile -w -i xpe %%s \"%s\"" axlOSBackSlash(fileName)))
                result = if(writing then
                    axlRunBatchDBProgram("techfile" fmt ?logfile logFile ?reloadDB t)
                else
                    axlRunBatchDBProgram("techfile" fmt ?logfile logFile))
                result==t && isFile(fileName))
        )
    )
)

defun(mfab_execute (mode base)
    let((exe board port tables)
        exe = if(_mfab_helper then _mfab_helper else strcat(msi_install_dir() "/MokaFab.exe"))
        board = mfab_normalize_board()
        cond(
            (!isFile(exe) axlUIConfirm("MokaFab.exe missing. Build/install the fabrication module."))
            (!isFile(board) axlUIConfirm("Save this BRD first, then reopen Fabrication Instructions."))
            (!axlLayerGet(_mfab_layer) axlUIConfirm("Missing BOARD GEOMETRY/DIMENSION layer."))
            (!mfab_tech(strcat(base ".tcf") strcat(base ".log") nil)
                axlUIConfirm("Cannot export Allegro technology file. No changes."))
            (t
                port = outfile(strcat(base ".board"))
                unwindProtect(fprintf(port "%s\n" board) close(port))
                cond(
                    (!mfab_run(exe mode base) axlMsgPut("Moka: fabrication helper failed."))
                    (isFile(strcat(base ".apply.tcf"))
                        if(mfab_tech(strcat(base ".apply.tcf") strcat(base ".log") t) then
                            axlUIConfirm("Imported. Check Cross-section and DRC before saving. Reopen and read Allegro settings.")
                        else
                            axlUIConfirm("Import failed. Check the board and the backup TCF before saving.")))
                    (!isFile(strcat(base ".plan")) axlMsgPut("Moka: cancelled."))
                    (!(tables = mfab_read(strcat(base ".plan"))) axlUIConfirm("Cannot read drawing plan."))
                    (!mfab_place(tables) axlMsgPut("Moka: cancelled. No tables placed."))
                    (isFile(strcat(base ".dest")) && !mfab_run(exe "finish" base)
                        axlUIConfirm("Tables placed. Excel export failed. Check write access or close the workbook."))
                    (t axlUIConfirm("Moka: complete. Check the tables and save the BRD."))
                )
            )
        )
    )
)

defun(mfab_open (mode)
    let((base paths)
        unless(_mfab_busy
            base = axlTempFile(t)
            paths = foreach(mapcar suffix list("" ".board" ".tcf" ".log" ".plan" ".dest" ".xlsx" ".pending" ".apply.tcf")
                strcat(base suffix))
            _mfab_busy = t
            unwindProtect(
                unless(errset(mfab_execute(mode base) t)
                    axlUIConfirm("Moka: fabrication error. Check the command window."))
                progn(_mfab_busy=nil
                    foreach(tmp paths when(isFile(tmp) errset(axlTempFileRemove(tmp) nil)))))
        )
    )
)
defun(mfab_all () mfab_open("0"))
defun(mfab_notes () mfab_open("1"))
defun(mfab_stack () mfab_open("2"))
defun(mfab_impedance () mfab_open("3"))
when(isCallable('axlCmdRegister)
    axlCmdRegister("moka_fabrication" 'mfab_all ?cmdType "interactive")
    axlCmdRegister("moka_fab_notes" 'mfab_notes ?cmdType "interactive")
    axlCmdRegister("moka_stackup_table" 'mfab_stack ?cmdType "interactive")
    axlCmdRegister("moka_impedance_table" 'mfab_impedance ?cmdType "interactive")
)
