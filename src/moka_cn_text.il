; Convert only numeric paths. No text data is evaluated as SKILL.
defvar(_mcn_helper nil)
defvar(_mcn_version "1.3.7")
defun(mcn_read (port factor)
    let((line words layer w h parts ring tag)
        while(gets(line port)
            words=parseString(line " \r\n\t")
            tag=car(words)
            cond(
                (equal(tag "M") && !layer && length(words)==4 &&
                    member(cadr(words) '("SILKSCREEN_TOP" "SILKSCREEN_BOTTOM" "ASSEMBLY_TOP" "ASSEMBLY_BOTTOM" "DIMENSION"))
                    layer=strcat("BOARD GEOMETRY/" cadr(words))
                    w=factor*atof(nth(2 words))
                    h=factor*atof(nth(3 words)))
                (layer && member(tag '("F" "H"))
                    words=cddr(words)
                    ring=nil
                    while(words
                        unless(cdr(words) error("Incomplete contour\n"))
                        ring=cons(list(factor*atof(car(words)) factor*atof(cadr(words))) ring)
                        words=cddr(words))
                    unless(length(ring)>=4 && equal(car(ring) car(last(ring))) error("Open contour\n"))
                    if(equal(tag "F") then parts=cons(list(ring) parts)
                    else
                        unless(parts error("Missing outer contour\n"))
                        parts=cons(append1(car(parts) ring) cdr(parts))))
                (t error("Invalid Chinese text data\n"))))
        unless(parts && w>0 && h>0 error("No printable outlines\n"))
        list(layer w h reverse(parts))
    )
)
defun(mcn_path (anchor ring)
    axlPathStart(foreach(mapcar xy ring
        list(car(anchor)+car(xy) cadr(anchor)+cadr(xy))) 0.0)
)
defun(mcn_draw (data anchor)
    let((layer mark ok shape closed)
        layer=car(data)
        mark=axlDBTransactionStart()
        unless(mark error("Cannot start transaction\n"))
        unwindProtect(
            progn(
                foreach(island nth(3 data)
                    shape=axlDBCreateOpenShape(mcn_path(anchor car(island)) t layer)
                    unless(shape error("Cannot create glyph. Try increasing the height.\n"))
                    unwindProtect(
                        foreach(hole cdr(island)
                            unless(axlDBCreateVoid(shape mcn_path(anchor hole))
                                error("Cannot create glyph hole. Try increasing the height.\n")))
                        closed=axlDBCreateCloseShape(shape))
                    unless(closed error("Cannot close glyph\n")))
                ok=axlDBTransactionCommit(mark))
            unless(ok axlDBTransactionRollback(mark)))
        unless(ok error("Cannot commit glyphs\n"))
        errset(axlVisibleLayer(layer t) nil)
        errset(axlVisibleUpdate(nil) nil)
        errset(axlFlushDisplay() nil)
        t
    )
)
defun(mcn_place (data)
    let((x y nx ny outline point)
        unless(axlLayerGet(car(data)) error("Missing layer %s\n" car(data)))
        x=cadr(data)/2.0
        y=nth(2 data)/2.0
        nx=0.0-x
        ny=0.0-y
        outline=axlPathStart(list(list(nx ny) list(x ny) list(x y) list(nx y) list(nx ny)))
        axlClearDynamics()
        unwindProtect(
            progn(
                axlAddSimpleMoveDynamics(0:0 outline "path" ?ref_point 0:0)
                point=axlEnterPoint(?prompts list(strcat("Moka | Pick text center: " car(data)))))
            axlClearDynamics())
        when(point mcn_draw(data point))
    )
)
defvar(mcnForm nil)
defvar(mcnBoard nil)
defvar(mcnExe nil)
defvar(mcnBase nil)
defvar(mcnPreview nil)
defvar(mcnPending nil)
defun(mcnClean (base)
 when(base
  foreach(s '("" ".in" ".bmp" ".err")
   when(isFile(strcat(base s)) errset(axlTempFileRemove(strcat(base s)) nil)))))
defun(mcnClose ()
 let((f)
  f=mcnForm mcnForm=nil
  when(f errset(axlFormClose(f) nil))
  mcnClean(mcnPreview) mcnClean(mcnBase)
  mcnPreview=nil mcnBase=nil mcnBoard=nil mcnPending=nil))
defun(mcnWrite (f base)
 let((p)
  p=mnSafeOut(strcat(base ".in"))
  unwindProtect(progn(
   foreach(k '("input" "face" "layer" "angle" "height")
    fprintf(p "%s\n" axlFormGetField(f k)))
   foreach(k '("bold" "mirror") fprintf(p "%d\n" if(axlFormGetField(f k) then 1 else 0))))
   close(p))))
defun(mcnCB (f)
 let((op base)
  op=f->curField
  cond(
   (f!=mcnForm nil)
   (f->doneState!=0 || op=="cancel" mcnClose())
   (mcnPending nil)
   (op=="layer" axlFormSetField(f "mirror" if(rexMatchp("_BOTTOM$" axlFormGetField(f "layer")) then t else nil)))
   (op=="preview"
    base=mnSafeTemp()
    unwindProtect(progn(
     mcnWrite(f base)
     when(mfab_run(mcnExe "preview" base)
      axlFormSetField(f "previewBmp" strcat(base ".bmp"))
      mcnClean(mcnPreview)
      mcnPreview=base base=nil))
     mcnClean(base)))
   (op=="native"
    if(mcnBoard!=mfab_normalize_board() then axlUIConfirm("Return to the original board.")
     else
      mcnWrite(f mcnBase)
      mcnPending=t
      unless(axlShellPost("moka_mark_dispatch") mcnPending=nil)))
  )))
defun(mcnDispatch ()
 let((p data factor)
  when(mcnPending && mcnBase
   unwindProtect(
    when(mcnBoard==mfab_normalize_board() && mfab_run(mcnExe "place" mcnBase)
     factor=mfab_units_per_mm()
     unless(factor error("Unknown board units\n"))
     p=infile(mcnBase)
     unless(p error("Missing glyph plan\n"))
     data=unwindProtect(mcn_read(p factor) close(p))
     mcnClose()
     mcn_place(data))
    mcnPending=nil))))
defun(mcn_open ()
 let((dir f)
  unless(mcnForm
   dir=axlGetVariable("MOKA_INSTALL_DIR")
   mcnExe=_mcn_helper
   when(stringp(dir) && strlen(dir)>0
    dir=axlOSSlash(dir)
    unless(mcnExe mcnExe=strcat(dir "/MokaMark.exe")))
   cond(
    (!isCallable('mfab_units_per_mm) || !isCallable('mfab_run) || !isCallable('mfab_normalize_board) ||
     !isCallable('mnSafeOut) || !isCallable('mnSafeTemp)
      axlUIConfirm("Load moka_fabrication.il before Chinese text."))
    (!stringp(dir) || !stringp(mcnExe) || !isFile(mcnExe)
      axlUIConfirm("Check MOKA_INSTALL_DIR and MokaMark.exe."))
    (t
     mcnBoard=mfab_normalize_board()
     mcnBase=mnSafeTemp()
     unless(errset(progn(
      f=axlFormCreate(gensym() strcat(dir "/moka_mark.form") nil 'mcnCB t)
      unless(f error("Missing mark form\n"))
      mcnForm=f
      axlFormSetField(f "face" "Microsoft YaHei")
      axlFormSetField(f "height" "1.5")
      axlFormSetField(f "layer" "SILKSCREEN_TOP")
      axlFormSetField(f "angle" "0")
      axlFormDisplay(f)) t)
       mcnClose() axlUIConfirm("Cannot open mark form.")))))))
when(isCallable('axlCmdRegister)
 axlCmdRegister("moka_cn_text" 'mcn_open ?cmdType "general")
 axlCmdRegister("moka_mark_dispatch" 'mcnDispatch ?cmdType "interactive"))
