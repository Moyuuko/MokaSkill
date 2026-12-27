; Run ONLY with standalone cnskill -nongraph, in the directory with test.plan.
; Never redefine Allegro functions inside PCB Editor.
when(isCallable('axlDBCreateLine) error("Use standalone cnskill only!\n"))
load("moka_fabrication.il")
defun(axlMKSConvert (value src dst) value/0.0254)
defun(axlPathStart (pts) pts)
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
        picks=0 limit=1 begun=0 committed=0 rolled=0 draws=0 failAt=0
        when(mfab_place(tabs) || begun!=0 error("cancel wrote to DB\n"))
        picks=0 limit=3
        unless(mfab_place(tabs) && committed==1 && draws==expected error("placement failed\n"))
        picks=0 draws=0 failAt=4
        when(errset(mfab_place(tabs) nil) || rolled!=1 || committed!=1 error("rollback failed\n"))
        printf("PASS: %d paths, anchors, cancellation, commit, rollback\n" expected)
    )
)
mfab_test()
exit()
