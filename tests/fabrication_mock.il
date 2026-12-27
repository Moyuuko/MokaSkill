; Run ONLY with standalone cnskill -nongraph, in the directory with test.plan.
; Never redefine Allegro functions inside PCB Editor.
when(isCallable('axlDBCreateLine) error("Use standalone cnskill only!\n"))
load("moka_fabrication.il")
defun(axlDBGetDesignUnits () mockUnits)
defstruct(mfabSpec width height charSpace)
defun(axlGetParam (key)
    unless(equal(key "paramTextBlock:1") error("wrong block\n"))
    make_mfabSpec(?width 0.75*mfab_units_per_mm() ?height 1.5*mfab_units_per_mm() ?charSpace 0.15*mfab_units_per_mm()))
defun(mfab_check_units ()
    let((ref row frame k path source)
        mockUnits=list("millimeters" 3)
        ref=car(mfab_read("test.plan"))
        foreach(row list(list("MM" 1.0) list("millimeters" 1.0) list("MILS" 1000.0/25.4)
                         list("mil" 1000.0/25.4) list("inches" 1.0/25.4)
                         list("microns" 1000.0) list("centimeters" 0.1))
            mockUnits=list(car(row) 4)
            k=cadr(row)
            frame=car(mfab_read("test.plan"))
            path=car(nth(3 frame))
            source=car(nth(3 ref))
            unless(abs(cadr(frame)/k-cadr(ref))<0.000001 &&
                   abs(nth(2 frame)/k-nth(2 ref))<0.000001 &&
                   abs(car(path)/k-car(source))<0.000001 &&
                   abs(car(nth(2 path))/k-car(nth(2 source)))<0.000001
                   error("bad drawing scale: %L\n" row))
            printf("PASS %s width=%L stroke=%L\n" car(row) cadr(frame) car(path)))
        mockUnits=list("unknown" 2)
        when(errset(mfab_read("test.plan") nil) error("unknown units allowed\n"))
        mockUnits=nil
        when(errset(mfab_read("test.plan") nil) error("missing units allowed\n"))
        mockUnits=list("mils" 2)
    )
)
mfab_check_units()
defun(axlPathStart (pts @optional width) pts)
defun(make_axlTextOrientation (@key textBlock rotation mirrored justify)
    unless(equal(justify "center") && equal(textBlock "1") && !mirrored error("bad orientation\n"))
    t)
defun(axlDBCreateText (value pt orient layer parent)
    unless(equal(layer "BOARD GEOMETRY/DIMENSION") && strlen(value)>0 && orient error("bad text\n"))
    when(equal(value "Layer Name") && equal(layer "BOARD GEOMETRY/DIMENSION") foundHeader=t)
    draws=draws+1
    unless(failText list(list(t) nil)))
defun(axlClearDynamics () t)
defun(axlAddSimpleMoveDynamics (pt outline kind @key ref_point)
    unless(equal(car(outline) 0:0) && equal(car(last(outline)) 0:0) error("outline\n"))
    t)
defun(axlEnterPoint (@key prompts)
    picks = picks+1
    when(picks<=limit list(100.0*picks 200.0*picks)))
defun(axlDBTransactionStart () begun=begun+1 t)
defun(axlDBTransactionCommit (mark) committed=committed+1 t)
defun(axlDBTransactionRollback (mark) rolled=rolled+1 t)
defun(axlDBCreateLine (pts stroke layer net parent)
    unless(equal(layer "BOARD GEOMETRY/DIMENSION") && length(pts)>1 && stroke>0 error("invalid path\n"))
    when(draws==0 && !equal(car(pts) 100.0:200.0) error("wrong anchor\n"))
    draws=draws+1
    unless(draws==failAt list(list(t) nil)))
defun(mfab_test ()
    let((tabs expected)
        tabs=mfab_read("test.plan")
        unless(length(tabs)==3 error("missing table\n"))
        expected=0
        foreach(tab tabs expected=expected+length(nth(3 tab)))
        foundHeader=nil failText=nil
        picks=0 limit=1 begun=0 committed=0 rolled=0 draws=0 failAt=0
        when(mfab_place(tabs) || begun!=0 error("cancel wrote to DB\n"))
        picks=0 limit=3
        unless(mfab_place(tabs) && committed==1 && draws==expected error("placement failed\n"))
        picks=0 draws=0 failAt=4
        when(errset(mfab_place(tabs) nil) || rolled!=1 || committed!=1 error("rollback failed\n"))
        unless(foundHeader error("missing native label\n"))
        picks=0 draws=0 failAt=0 failText=t
        when(errset(mfab_place(tabs) nil) || rolled!=2 error("text rollback failed\n"))
        printf("PASS: %d paths, anchors, cancellation, commit, rollback\n" expected)
    )
)
mfab_test()
exit()
