; Moka Skill fabrication instructions. Native Allegro text and grid lines.
defvar(_mfab_version "1.3.6.1")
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

; Plan data is never evaluated. Each X record holds one plain text cell.
defun(mfab_metrics (block)
    let((spec)
        spec = axlGetParam(strcat("paramTextBlock:" block))
        unless(spec && spec->width>0 && spec->height>0
            error("Moka: invalid Text Block %s. Try block 1.\n" block))
        list(spec->width+max(0.0 spec->charSpace) spec->height)
    )
)

defun(mfab_parse (port factor)
    let((line words tables current paths block size dx dy value)
        while(gets(line port)
            words = parseString(line " \t\r\n")
            cond(
                (equal(car(words) "T") && length(words)==5
                    when(current tables = cons(append1(current reverse(paths)) tables))
                    paths = nil
                    block = nth(4 words)
                    size = mfab_metrics(block)
                    dx = car(size)
                    dy = cadr(size)
                    current = list(atoi(cadr(words)) dx*atof(nth(2 words)) dy*atof(nth(3 words))))
                (equal(car(words) "L") && current && length(words)==6
                    paths = cons(list(factor*atof(cadr(words))
                        list(dx*atof(nth(2 words)) dy*atof(nth(3 words)))
                        list(dx*atof(nth(4 words)) dy*atof(nth(5 words)))) paths))
                (equal(car(words) "X") && current && length(words)>=4
                    value = car(parseString(substring(line 5+strlen(cadr(words))+strlen(nth(2 words))) "\r\n"))
                    paths = cons(list('label list(dx*atof(cadr(words)) dy*atof(nth(2 words))) block value) paths))
                (t error("Bad fabrication plan. Use the matching MokaFab.exe and SKILL file.\n"))
            )
        )
        when(current && paths tables = cons(append1(current reverse(paths)) tables))
        reverse(tables)
    )
)

; The grid stroke is in mm. The database API returns (unitName accuracy).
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

defun(mfab_draw (instances)
    let((anchor points result count xy orientation)
        count = 0
        foreach(instance instances
            anchor = car(instance)
            foreach(segment cdr(instance)
                if(car(segment)=='label then
                    xy = cadr(segment)
                    orientation = make_axlTextOrientation(?textBlock nth(2 segment)
                        ?rotation 0.0 ?mirrored nil ?justify "center")
                    result = axlDBCreateText(nth(3 segment)
                        list(car(anchor)+car(xy) cadr(anchor)+cadr(xy)) orientation _mfab_layer nil)
                    unless(result && car(result) error("Moka: could not create native text\n"))
                else
                    points = foreach(mapcar pt cdr(segment)
                        list(car(anchor)+car(pt) cadr(anchor)+cadr(pt)))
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
                    (!axlLayerGet(_mfab_layer) axlUIConfirm("Missing BOARD GEOMETRY/DIMENSION layer. No tables placed."))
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
