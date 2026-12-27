; Moka Skill fabrication instructions. Native Allegro text and grid lines.
defvar(_mfab_version "1.3.7")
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

; Some SKILL IPC versions strip quotes before forwarding arguments.
; Encode spaces in the one internal path argument, including consecutive spaces.
defun(mfab_arg (path)
 let((ch out)
  when(rexMatchp("__MOKA_SP__" path) error("Reserved temporary path\n"))
  out=""
  for(i 1 strlen(path)
   ch=substring(path i 1)
   out=strcat(out if(ch==" " then "__MOKA_SP__" else ch)))
  out))
defun(mfab_run (exe option base)
 let((cmd result port msg child)
  unless(member(option '("read" "save" "place" "excel" "finish" "review" "refresh" "apply" "preview"))
   error("Unknown bridge mode\n"))
  ; Only fixed verbs and internally generated paths, never board names or user input.
  when(rexMatchp("[%!\"&|<>^]" exe) || rexMatchp("[%!\"&|<>^]" base)
   error("Unsupported bridge or TEMP path\n"))
  cmd=sprintf(nil "\"%s\" %s \"%s\"" axlOSBackSlash(exe) option mfab_arg(axlOSBackSlash(base)))
  unless(isCallable('ipcBeginProcess) && isCallable('ipcWait) && isCallable('ipcGetExitStatus)
   error("Moka requires SKILL IPC support.\n"))
  result=errset(progn(
   child=ipcBeginProcess(cmd)
   ipcWait(child)
   ipcGetExitStatus(child)) t)
  if(result && car(result)==0 then t
   else
    when(isFile(strcat(base ".err")) port=infile(strcat(base ".err")))
    when(port unwindProtect(gets(msg port) close(port)))
    axlUIConfirm(if(msg then msg else "Moka: bridge failed. Check installation and TEMP."))
    nil)
 ))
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

defun(mnSafeOut (file)
 let((res)
  res=errset(outfile(file) nil)
  unless(res && car(res)
   axlUIConfirm("Moka: cannot create a file. Check TEMP permissions.")
   error("Cannot open temporary file.\n"))
  car(res)))
defun(mnSafeTemp ()
 let((res)
  res=errset(axlTempFile(t) nil)
  unless(res && car(res)
   axlUIConfirm("Moka: cannot create a temporary file. Check TEMP permissions.")
   error("TEMP unavailable.\n"))
  car(res)))
defvar(mnRoot nil)
defvar(mnForm nil)
defvar(mnBoard nil)
defvar(mnExe nil)
defvar(mnRows nil)
defvar(mnPos 0)
defvar(mnHistory nil)
defvar(mnAction nil)
defvar(mnBase nil)
; Modal board operations are posted separately. The panel owns these files until close.
defun(mnRead (file)
 let((p line rows vals)
  p=infile(file)
  unwindProtect(
   while(gets(line p)
    vals=cons(if(strlen(line)>2 then substring(line 2 strlen(line)-2) else "") vals)
    when(length(vals)==7 rows=cons(reverse(vals) rows) vals=nil)
   ) close(p))
  reverse(rows)
 ))
defvar(mnPage "stack")

defvar(mnStack nil)
defvar(mnNotes nil)
defvar(mnRules nil)
defvar(mnOpts nil)
defvar(mnCols nil)
defun(mnOther ()
 let((p line vals n)
  mnNotes=nil mnRules=nil n=0
  p=infile(strcat(mnBase ".other"))
  unwindProtect(while(gets(line p)
   vals=cons(if(strlen(line)>2 then substring(line 2 strlen(line)-2) else "") vals)
   if(n<10 then
    when(length(vals)==2 mnNotes=cons(reverse(vals) mnNotes) n=n+1 vals=nil)
   else
    when(length(vals)==10 mnRules=cons(reverse(vals) mnRules) vals=nil)))
   close(p))
  mnNotes=reverse(mnNotes)
  mnRules=reverse(mnRules)
 ))
defun(mnCapture (f)
 mnSync(f)
 case(mnPage ("notes" mnNotes=mnRows) ("stack" mnStack=mnRows) ("rules" mnRules=mnRows))
 mnOpts=foreach(mapcar key '("block" "outN" "outS" "outR") axlFormGetField(f key))
)
defun(mnMore ()
 let((p mask)
  mask=0
  when(nth(1 mnOpts) mask=mask+1)
  when(nth(2 mnOpts) mask=mask+2)
  when(nth(3 mnOpts) mask=mask+4)
  p=mnSafeOut(strcat(mnBase ".more"))
  unwindProtect(progn(
   fprintf(p "%d\n" mask)
   foreach(r mnNotes fprintf(p "%s\n" cadr(r)))
   foreach(r mnRules foreach(v r fprintf(p "%s\n" v)))) close(p))
 ))
defun(mnPaint (f old)
 let((cell i j)
  when(old>0 axlFormGridDeleteRows(f "grid" 1 old))
  when(mnRows axlFormGridInsertRows(f "grid" -1 length(mnRows)))
  i=0
  foreach(r mnRows
   i=i+1
   for(j 1 length(mnCols)
    cell=axlFormGridNewCell()
    cell->row=i
    cell->col=j
    cell->value=nth(j-1 r)
    when((mnPage!="rules" && j==1) || (mnPage=="stack" && j==3 && car(r)!="") || (mnPage=="rules" && j==10) cell->noEdit=t)
    axlFormSetField(f "grid" cell)
   ))
  axlFormGridUpdate(f "grid")
  mnPos=0
 ))
defun(mnSync (f)
 let((cell i j vals)
  i=0
  mnRows=foreach(mapcar r mnRows
   i=i+1
   vals=nil
   for(j 1 length(mnCols)
    cell=axlFormGridNewCell()
    cell->row=i
    cell->col=j
    cell=axlFormGridGetCell(f "grid" cell)
    unless(cell error("Cannot read grid cell.\n"))
    vals=cons(if(stringp(cell->value) then cell->value else "") vals)
   )
   if(mnPage=="stack" then reverse(cons(nth(6 r) vals)) else reverse(vals))
  )
 ))
defun(mnChange (op pos)
 let((r prev next cu newrow result i n)
  n=length(mnRows)
  r=nth(pos-1 mnRows)
  prev=when(pos>1 nth(pos-2 mnRows))
  next=nth(pos mnRows)
  cu=car(r)!=""
  cond(
   (op=="del" && (cu || (car(prev)!="" && car(next)!="")) nil)
   (op=="dup" && cu nil)
   (op!="del" && !next nil)
   (t
    newrow=if(op=="dup" then cons("" cons("" cddr(r)))
     else list("" "" upperCase(op) "" "" "" nth(6 if(cu then next else r))))
    i=0
    foreach(x mnRows
     i=i+1
     unless(i==pos && op=="del" result=cons(x result))
     when(i==pos && op!="del" result=cons(newrow result)))
    mnHistory=cons(mnRows mnHistory)
    mnRows=reverse(result)
   ))
 ))
defun(mnCB (f)
 let((op old p)
  op=f->curField
  old=length(mnRows)
  cond(
   (f!=mnForm nil)
   (f->doneState!=0 || op=="cancel" mnClose())
   (mnAction nil)
   (op=="grid" when(f->row>0 mnPos=f->row))
   (member(op '("notes" "stack" "rules"))
    mnCapture(f) mnForm=nil axlFormClose(f) mnShow(op))
   (member(op '("single" "diff"))
    mnSync(f)
    mnRows=append(mnRows list(list("Y" if(op=="single" then "Single" else "Differential") "" "" "" "" "" "" "" "Manual")))
    axlFormSetField(f "outR" t)
    mnPaint(f old))
   (op=="remove"
    mnSync(f)
    if(mnPos>0 && mnPos<=old && nth(9 nth(mnPos-1 mnRows))=="Manual" then
     mnRows=remq(nth(mnPos-1 mnRows) mnRows)
     mnPaint(f old)
    else axlUIConfirm("Select a manual row. Set Use to N for board rules.")))
   (op=="undo" when(mnHistory mnRows=car(mnHistory) mnHistory=cdr(mnHistory) mnPaint(f old)))
   (member(op list("pp" "core" "dup" "del"))
    mnSync(f)
    if(mnPos>0 && mnPos<=old && mnChange(op mnPos) then mnPaint(f old)
     else axlUIConfirm("Select a valid row. Keep all copper and at least one dielectric per gap.")))
   (member(op '("save" "place" "excel" "review" "refresh" "apply"))
    mnCapture(f)
    mnRequest(op))
  )))
defun(mnClose ()
 let((f)
  f=mnForm mnForm=nil
  when(f errset(axlFormClose(f) nil))
  when(mnBase
   foreach(s '("" ".board" ".tcf" ".log" ".snapshot" ".diff" ".rows" ".other" ".more" ".edit" ".dest" ".plan" ".xlsx" ".err" ".apply.tcf")
    when(isFile(strcat(mnBase s)) errset(axlTempFileRemove(strcat(mnBase s)) nil))))
  mnBase=nil mnBoard=nil mnHistory=nil mnAction=nil mnStack=nil mnRules=nil mnNotes=nil mnRows=nil
 ))
defun(mnLoadRows ()
 mnStack=mnRead(strcat(mnBase ".rows"))
 mnOther()
 mnHistory=nil)
defun(mnShow (page)
 mnPage=page
 mnRows=case(page ("notes" mnNotes) ("rules" mnRules) (t mnStack))
 unless(errset(mnDialog() t) mnClose() axlUIConfirm("Moka: cannot open form.")))
defun(mnReview ()
 let((p line msg count)
  p=infile(strcat(mnBase ".diff")) msg="" count=0
  when(p unwindProtect(while(gets(line p)
   count=count+1
   when(count<=6 msg=strcat(msg line))) close(p)))
  axlUIConfirm(if(count==0 then "Board matches the saved baseline."
   else sprintf(nil "%d different baseline rows (first 6 shown):\n%s" count msg)))
 ))
defun(mnRequest (op)
 prog((p dest)
  unless(mnBoard==mfab_normalize_board()
   axlUIConfirm("Return to the original BRD or close the panel.") return(nil))
  when(op=="refresh" && !axlUIYesNo("Replace stack and board rules? Manual rules and notes will be kept." "Moka" 'no) return(nil))
  when(op=="apply" && !axlUIYesNo("Write dielectric changes and reload the DB? Use a saved BRD copy only. A TCF backup will be created beside the BRD." "Moka" 'no) return(nil))
  when(op=="excel"
   dest=axlDMFileBrowse(nil t ?defaultName strcat(substring(mnBoard 1 strlen(mnBoard)-4) "_Fabrication.xlsx")
    ?title "Export fabrication workbook" ?optFilters "Excel (*.xlsx)|*.xlsx|")
   unless(dest return(nil))
   unless(rexMatchp("\\.xlsx$" lowerCase(dest)) dest=strcat(dest ".xlsx"))
   when(isFile(dest) && !axlUIYesNo("Replace existing Excel file?" "Moka" 'no) return(nil))
   p=mnSafeOut(strcat(mnBase ".dest"))
   unwindProtect(fprintf(p "%s\n" dest) close(p)))
  mnMore()
  p=mnSafeOut(strcat(mnBase ".edit"))
  unwindProtect(progn(
   fprintf(p "%s\n" car(mnOpts))
   foreach(r mnStack foreach(v r fprintf(p "%s\n" v)))) close(p))
  mnAction=op
  unless(axlShellPost("moka_fab_dispatch") mnClose())
 ))
; Run board operations only after returning to Allegro's command loop.
defun(mnDispatch ()
 let((tabs op f)
  op=mnAction
  when(op && mnBase
   unwindProtect(
    cond(
     (mnBoard!=mfab_normalize_board() axlUIConfirm("Board changed. Cancelled."))
     (member(op '("refresh" "review" "apply")) && !mfab_tech(strcat(mnBase ".tcf") strcat(mnBase ".log") nil)
       axlUIConfirm("Could not read current board."))
     (!mfab_run(mnExe op mnBase) nil)
     (op=="review" mnReview())
     (op=="refresh"
      mnLoadRows() f=mnForm mnForm=nil axlFormClose(f) mnShow(mnPage))
     (op=="save" axlMsgPut("Moka: settings saved."))
     (op=="apply"
      if(mfab_tech(strcat(mnBase ".apply.tcf") strcat(mnBase ".log") t) then
       axlUIConfirm("Imported. Check Cross-section and DRC before saving.")
      else axlUIConfirm("Import failed. Check backup TCF before saving."))
      mnClose())
     (t
      tabs=mfab_read(strcat(mnBase ".plan"))
      if(tabs && axlLayerGet(_mfab_layer) && mfab_place(tabs) then
       when(op=="excel" mfab_run(mnExe "finish" mnBase))
       axlMsgPut("Tables placed. Check and save BRD.")
      else axlMsgPut("No tables placed."))))
    mnAction=nil)
  )))
defun(mnDialog ()
 let((f col)
  f=axlFormCreate(gensym() strcat(mnRoot "/moka_" mnPage ".form") nil 'mnCB t)
  unless(f error("Missing fabrication form\n"))
  mnForm=f
  mnCols=case(mnPage
   ("notes" '(("Item" 27) ("Requirement" 50)))
   ("rules" '(("Use" 5) ("Type" 13) ("Rule" 13) ("Layer" 10) ("Ohm" 7) ("Width" 7) ("Gap" 6) ("Tol." 7) ("Ref" 10) ("Source" 9)))
   (t '(("No." 5) ("Layer Name" 14) ("Type" 12) ("Material" 28) ("Thickness" 12) ("Dk" 7))))
  foreach(spec mnCols
   col=make_formGridCol()
   col->fieldType='STRING
   col->fieldLength=200
   col->colWidth=cadr(spec)
   col->headText=car(spec)
   axlFormGridInsertCol(f "grid" col))
  axlFormSetField(f "block" nth(0 mnOpts))
  axlFormSetField(f "outN" nth(1 mnOpts))
  axlFormSetField(f "outS" nth(2 mnOpts))
  axlFormSetField(f "outR" nth(3 mnOpts))
  mnPaint(f 0)
  axlFormGridEvents(f "grid" '(rowselect cellselect change))
  axlFormDisplay(f)
 ))
defun(mfab_open (mode)
 let((p)
  unless(mnBase
   mnRoot=axlGetVariable("MOKA_INSTALL_DIR")
   when(!mnRoot && isCallable('msi_install_dir) mnRoot=msi_install_dir())
   mnExe=_mfab_helper
   when(!mnExe && stringp(mnRoot) mnExe=strcat(axlOSSlash(mnRoot) "/MokaFab.exe"))
   mnBoard=mfab_normalize_board()
   cond(
    (!stringp(mnRoot) || !stringp(mnExe) || !isFile(mnExe) axlUIConfirm("Check MOKA_INSTALL_DIR and MokaFab.exe."))
    (!isFile(mnBoard) axlUIConfirm("Save this BRD first."))
    (t
     mnRoot=axlOSSlash(mnRoot)
     mnBase=mnSafeTemp()
     unwindProtect(progn(
      p=mnSafeOut(strcat(mnBase ".board"))
      unwindProtect(fprintf(p "%s\n" mnBoard) close(p))
      if(mfab_tech(strcat(mnBase ".tcf") strcat(mnBase ".log") nil) then
       when(mfab_run(mnExe "read" mnBase)
        mnLoadRows()
        mnOpts=list("1" (mode==0 || mode==1) (mode==0 || mode==2) mode==3)
        mnShow(nth(mode '("notes" "notes" "stack" "rules")))
        when(mnForm && fileLength(strcat(mnBase ".diff"))>0 mnReview()))
      else axlUIConfirm("Cannot export Allegro TCF.")))
      unless(mnForm mnClose())))))))
defun(mfab_all () mfab_open(0))
defun(mfab_notes () mfab_open(1))
defun(mfab_stack () mfab_open(2))
defun(mfab_impedance () mfab_open(3))
when(isCallable('axlCmdRegister)
 axlCmdRegister("moka_fab_dispatch" 'mnDispatch ?cmdType "interactive")
 axlCmdRegister("moka_fabrication" 'mfab_all ?cmdType "general")
 axlCmdRegister("moka_fab_notes" 'mfab_notes ?cmdType "general")
 axlCmdRegister("moka_stackup_table" 'mfab_stack ?cmdType "general")
 axlCmdRegister("moka_impedance_table" 'mfab_impedance ?cmdType "general"))
