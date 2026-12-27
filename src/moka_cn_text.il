; Convert only numeric paths. No text data is evaluated as SKILL.
defvar(_mcn_helper nil)
defvar(_mcn_busy nil)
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
defun(mcn_run (exe path)
    let((port factor data)
        factor=mfab_units_per_mm()
        unless(factor error("Unknown design units\n"))
        unless(isFile(exe) error("Missing MokaMark.exe\n"))
        when(mfab_run(exe "place" path)
            port=infile(path)
            unless(port error("Missing text data\n"))
            data=unwindProtect(mcn_read(port factor) close(port))
            mcn_place(data))
    )
)
defun(mcn_open ()
    let((exe base path)
        unless(_mcn_busy
            exe=if(_mcn_helper then _mcn_helper else strcat(axlOSSlash(axlGetVariable("MOKA_INSTALL_DIR")) "/MokaMark.exe"))
            base=axlTempFile(t)
            path=strcat(base ".mark")
            _mcn_busy=t
            unwindProtect(
                unless(errset(mcn_run(exe path) t) axlUIConfirm("Moka: text placement failed. Check the command window."))
                progn(_mcn_busy=nil
                    foreach(tmp list(base path) when(isFile(tmp) errset(axlTempFileRemove(tmp) nil)))))
        )
    )
)
when(isCallable('axlCmdRegister)
    axlCmdRegister("moka_cn_text" 'mcn_open ?cmdType "interactive"))
