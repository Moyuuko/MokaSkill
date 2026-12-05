/* Parse/load smoke test for a generic SKILL interpreter. */

defun( axlGetVariable (name)
    if(equal(name "MTS_INSTALL_DIR") then getWorkingDir() else nil)
)

defun( axlOSSlash (path) path)
defun( axlMsgPut (message) printf("%s\n" message))
defvar(_mts_test_bitmap_path list("existing/bitmaps"))
defun( axlGetVariableList (name)
    if(equal(lowerCase(name) "bmppath") then _mts_test_bitmap_path else nil)
)
defun( axlSetVariable (name value)
    when(equal(lowerCase(name) "bmppath")
        _mts_test_bitmap_path = value
    )
    t
)
defun( axlDBGetDesignUnits () list("MILS"))
defun( axlPathStart (points width_value) points)
defun( axlDBCreateOpenShape (path dynamic_value layer_name) 'mts_test_shape)
defun( axlDBCreateVoid (shape path) t)
defun( axlDBCreateCloseShape (shape) t)
defvar(_mts_test_finish_count 0)
defvar(_mts_test_cancel_count 0)
defun( axlFinishEnterFun ()
    _mts_test_finish_count = _mts_test_finish_count + 1
    t
)
defun( axlCancelEnterFun ()
    _mts_test_cancel_count = _mts_test_cancel_count + 1
    t
)

/* Form layout is Allegro-version dependent (mts_use_hi_icons reads
   axlVersion). Mock the version so the test drives both the legacy and
   the 17.4+ HiDPI branch deterministically regardless of the host build. */
defvar(_mts_test_version 16.6)
defun( axlVersion (key) _mts_test_version)

load("mooretronics_symbols.il")

unless(boundp('_mts_glyph_data) && length(_mts_glyph_data) == 26
    error("Mooretronics glyph data did not load correctly.")
)

unless(strlen(mts_ui_text("panel_title")) == 25
    error("CP936 Chinese UI text was not constructed correctly.")
)

unless(length(mts_icon_labels()) == 26
    error("Localized icon label list is incomplete.")
)

let((point transformed contours contour closed_points bounds normal_count inverse_count
     form_file form_port form_line bitmap_line_count outer_polygon inner_polygon
     crossing_polygon csa_contours hi_bitmap_count hi_cell_count port_line)
    contours = nth(2 mts_glyph_find("F"))
    contour = car(contours)
    point = car(nth(2 contour))
    transformed = mts_transform_point(point list(100.0 200.0) 40.0 1.0 0.0 nil)
    unless(numberp(car(transformed)) && numberp(cadr(transformed))
        error("Glyph coordinate transform did not return numeric X/Y values.")
    )
    closed_points = mts_transform_contour(
        nth(2 contour) list(100.0 200.0) 40.0 1.0 0.0 nil)
    unless(length(closed_points) > 3 && equal(car(closed_points) car(reverse(closed_points)))
        error("Font outline contour is not closed.")
    )
    bounds = mts_outline_bounds(list(contour))
    unless(bounds && nth(2 bounds) > car(bounds) && nth(3 bounds) > cadr(bounds)
        error("Outline bounds are invalid.")
    )
    normal_count = mts_outline_shape_count(contours nil)
    inverse_count = mts_outline_shape_count(contours t)
    unless(normal_count > 0 && inverse_count > 0
        error("Normal/inverse outline counts are invalid.")
    )
    unless(mts_create_inverse_background(
        contours list(0.0 0.0) 40.0 1.0 0.0 nil "TEST/LAYER")
        error("Inverse background/void construction failed.")
    )
    unless(equal(mts_symbol_for_field("sym_08") "F")
        error("Icon button did not map to the FCC glyph.")
    )
    outer_polygon = list(list(0.0 0.0) list(10.0 0.0)
        list(10.0 10.0) list(0.0 10.0))
    inner_polygon = list(list(2.0 2.0) list(8.0 2.0)
        list(8.0 8.0) list(2.0 8.0))
    crossing_polygon = list(list(9.0 2.0) list(11.0 2.0)
        list(11.0 8.0) list(9.0 8.0))
    unless(mts_contour_strictly_inside(inner_polygon outer_polygon)
        error("Valid inner contour was rejected.")
    )
    when(mts_contour_strictly_inside(crossing_polygon outer_polygon)
        error("Crossing contour was accepted as a void.")
    )
    csa_contours = nth(2 mts_glyph_find("c"))
    when(mts_contour_strictly_inside(
            nth(2 nth(3 csa_contours)) nth(2 nth(1 csa_contours)))
        error("CSA crossing fragment was accepted as a void.")
    )
    unless(mts_contour_strictly_inside(
            nth(2 nth(29 csa_contours)) nth(2 nth(1 csa_contours)))
        error("CSA valid counter was rejected as a void.")
    )
    unless(mts_polygon_area(nth(2 nth(25 csa_contours))) <
            _mts_min_contour_area
        error("CSA microscopic fragment guard is no longer effective.")
    )
    _mts_place_active = t
    mts_place_done()
    unless(!_mts_place_active && _mts_test_finish_count == 1
        error("Done did not terminate the active enter function.")
    )
    _mts_place_active = t
    mts_place_cancel()
    unless(!_mts_place_active && _mts_test_cancel_count == 1
        error("Cancel did not terminate the active enter function.")
    )
    form_file = "mts_form_smoke.form"
    unless(mts_register_bitmap_path() &&
           member(strcat(getWorkingDir() "/icons") _mts_test_bitmap_path)
        error("Mooretronics icon directory was not registered in BMPPATH.")
    )

    /* Regression guard: install-dir concatenations must carry a separator.
       A missing "/" glues the directory name to the file name and the
       bridge exe / user_symbols.il silently fail to resolve at runtime. */
    unless(mts_bridge_file() && rexMatchp("/MokaImageBridge\\.exe$" mts_bridge_file())
        error("mts_bridge_file() must join the install dir and file with a '/' separator.")
    )
    unless(mts_icon_dir() && rexMatchp("/icons$" mts_icon_dir())
        error("mts_icon_dir() must join the install dir and 'icons' with a '/' separator.")
    )
    unless(mts_write_form(form_file)
        error("Icon form definition could not be generated.")
    )
    form_port = infile(form_file)
    bitmap_line_count = 0
    while(gets(form_line form_port)
        when(rexMatchp("^BITMAP mts_symbol_[0-9][0-9]\\.bmp" form_line)
            bitmap_line_count = bitmap_line_count + 1
        )
        when(rexMatchp("^PORT 85 51" form_line) port_line = form_line)
    )
    close(form_port)
    unless(bitmap_line_count == 26
        error("Legacy form BITMAP entries must use 26 BMPPATH-resolved file names.")
    )
    unless(strlen(port_line) > 0
        error("Legacy form must keep PORT 85 51 unchanged on Allegro < 17.4.")
    )
    deleteFile(form_file)

    /* HiDPI branch (Allegro 17.4+): compact 72x36 THUMBNAIL + clickable MENUBUTTON cards. */
    _mts_test_version = 17.4
    form_file = "mts_form_smoke_hi.form"
    unless(mts_write_form(form_file)
        error("HiDPI icon form definition could not be generated.")
    )
    form_port = infile(form_file)
    hi_bitmap_count = 0
    hi_cell_count = 0
    port_line = ""
    while(gets(form_line form_port)
        when(rexMatchp("^THUMBNAIL mts_symbol_[0-9][0-9]\\.bmp" form_line)
            hi_bitmap_count = hi_bitmap_count + 1
        )
        when(rexMatchp("^FSIZE 11 5" form_line)
            hi_cell_count = hi_cell_count + 1
        )
        when(rexMatchp("^PORT 87 " form_line) port_line = form_line)
    )
    close(form_port)
    unless(hi_bitmap_count == 26
        error("HiDPI form must render 26 compact THUMBNAIL previews.")
    )
    unless(hi_cell_count == 26
        error("HiDPI form must size all 26 THUMBNAIL cells to FSIZE 11 5.")
    )
    unless(strlen(port_line) > 0
        error("HiDPI form must use PORT 87 layout.")
    )
    deleteFile(form_file)
    _mts_test_version = 16.6

    /* Regression: wrap-around self-crossing, figure-8 pinch, T-touch, and hairpin cleanup. */
    when(mts_contour_self_crosses(list(0.0:0.0 10.0:0.0 10.0:10.0 0.0:10.0 0.0:0.0))
        error("Clean closed square was falsely flagged as self-crossing.")
    )
    unless(mts_contour_self_crosses(list(0.0:0.0 10.0:0.0 0.0:10.0 10.0:10.0 0.0:0.0))
        error("Wrap-around bow-tie self-crossing across closing segment was missed.")
    )
    unless(mts_contour_self_crosses(list(0.0:0.0 5.0:0.0 5.0:5.0 10.0:5.0 10.0:10.0 5.0:5.0 0.0:5.0 0.0:0.0))
        error("Figure-8 pinch (repeated vertex) was not caught by mts_contour_self_crosses.")
    )
    unless(mts_contour_self_crosses(list(0.0:0.0 10.0:0.0 10.0:10.0 5.0:0.0 0.0:10.0 0.0:0.0))
        error("Vertex touching non-adjacent edge was not caught by mts_contour_self_crosses.")
    )
    let((spiked cleaned)
        spiked = list(0.0:0.0 10.0:0.0 15.0:0.0 10.0:0.0 10.0:10.0 0.0:10.0)
        cleaned = mts_clean_board_ring(spiked nil)
        unless(length(cleaned) == 4 && !mts_contour_self_crosses(append1(cleaned car(cleaned)))
            error("mts_clean_board_ring failed to strip 180-degree hairpin spike.")
        )
    )
    let((saved_tmp)
        saved_tmp = _mts_temp_glyph
        _mts_temp_glyph = list("__tmp_import__" "demo_logo" list(list(-1 0 list(0.0:0.0 1.0:0.0 1.0:1.0 0.0:1.0))))
        unless(mts_glyph_find("__tmp_import__") && equal(cadr(mts_glyph_find("__tmp_import__")) "demo_logo")
            error("mts_glyph_find did not resolve transient direct-place glyph.")
        )
        _mts_temp_glyph = saved_tmp
    )

    /* Regression: concave U-shaped hole must not have its concave wall pushed
       outside the original hole by centroid-based mts_inset_contour. */
    let((u_hole inset_u)
        u_hole = list(0.0:0.0 10.0:0.0 10.0:10.0 8.0:10.0 8.0:2.0 2.0:2.0 2.0:10.0 0.0:10.0)
        inset_u = mts_inset_contour(u_hole 0.99)
        unless(equal(inset_u u_hole) || mts_contour_strictly_inside(inset_u u_hole)
            error("mts_inset_contour pushed a concave U-hole outside its own boundary.")
        )
    )

    /* Regression: streaming mts_persist_user_symbols must survive '%' and quotes. */
    let((saved_user persisted_file)
        saved_user = _mts_user_glyph_data
        persisted_file = strcat(_mts_install_dir "/user_symbols.il")
        _mts_user_glyph_data = list(
            list("imp_testpct" "100% \"Logo\"" list(list(-1 0 list(0.0:0.0 1.0:0.0 1.0:1.0 0.0:1.0)))))
        unless(mts_persist_user_symbols() && isFile(persisted_file)
            error("mts_persist_user_symbols failed on '%' / quote label.")
        )
        _mts_user_glyph_data = nil
        load(persisted_file)
        unless(length(_mts_user_glyph_data) == 1 && equal(cadr(car(_mts_user_glyph_data)) "100% \"Logo\"")
            error("Reloaded user_symbols.il did not preserve '%' / quote label.")
        )
        deleteFile(persisted_file)
        _mts_user_glyph_data = saved_user
    )
)

printf("MTS_SKILL_SYNTAX_OK glyphs=%d\n" length(_mts_glyph_data))
exit()
