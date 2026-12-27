/*
 * Moka skill - PCB symbol placement v1.3.6.1
 *
 * Places PCB marking glyphs generated from Mooretronics.ttf as ordinary
 * filled Allegro geometry.  Commands:
 *   moka_symbols       - open the control panel
 *   moka_symbols_place - place the symbol using the current panel settings
 */

defvar(_mts_version "1.3.6.1")
_mts_version = if(boundp('MOKA_SKILL_VERSION) && stringp(MOKA_SKILL_VERSION) then MOKA_SKILL_VERSION else "1.3.6.1")
defvar(_mts_install_dir "")
defvar(_mts_form nil)
defvar(_mts_symbol "p")
defvar(_mts_layer_class "BOARD GEOMETRY")
defvar(_mts_layer_subclass "SILKSCREEN_TOP")
defvar(_mts_height 160.0)
defvar(_mts_rotation 0.0)
defvar(_mts_mirror nil)
defvar(_mts_inverse nil)
defvar(_mts_min_contour_area 0.00002)
defvar(_mts_defaults_initialized nil)
defvar(_mts_place_active nil)
defvar(_mts_user_glyph_data nil)
defvar(_mts_import_rev 0)
defvar(_mts_imp_file "")
defvar(_mts_imp_name "")
defvar(_mts_imp_threshold 128)
defvar(_mts_imp_invert nil)
defvar(_mts_imp_auto_thr nil)
defvar(_mts_imp_form nil)
defvar(_mts_imp_prev_bmp nil)
defvar(_mts_temp_glyph nil)
/* Declared here (not just assigned inside mts_imp_save) so that `load` of the
   bridge-written temp file can set it as a global in every Allegro config;
   an undeclared symbol can make the load assignment fail silently, leaving
   the import "valid entry" check to fail with the generic import-failed message. */
defvar(_mts_import_entry nil)
/* t when a user_symbols.il sidecar existed at load time; drives the startup
   self-heal that rewrites a possibly-corrupt sidecar canonically. */
defvar(_mts_user_file_present nil)

/* Build GBK/CP936 UI strings without putting non-ASCII source text into a
 * SKILL file. Allegro 16.6 on Simplified Chinese Windows uses the ANSI code
 * page for form and menu labels; this also remains compatible with 17.4. */
defun( mts_text (byte_values)
    let((result)
        result = ""
        foreach(byte_value byte_values
            result = strcat(result sprintf(nil "%c" intToChar(byte_value)))
        )
        result
    )
)

defun( mts_ui_text (key)
    case(key
        ("panel_title" mts_text(list(77 111 107 97 32 115 107 105 108 108 32 45 32 80 67 66 32 177 234 202 182 183 197 214 195)))
        ("layer_class" "Layer Class:")
        ("layer_subclass" "Layer Subclass:")
        ("height" mts_text(list(184 223 182 200 163 186)))
        ("rotation" mts_text(list(208 253 215 170 163 186)))
        ("mirror" mts_text(list(190 181 207 241)))
        ("inverse" mts_text(list(183 180 207 224)))
        ("unit" mts_text(list(181 165 206 187 163 186)))
        ("hint" mts_text(list(181 227 187 247 205 188 177 234 183 197 214 195 163 187 211 210 188 252 205 234 179 201 189 225 202 248 161 163)))
        ("hint_hi" mts_text(list(181 227 187 247 177 234 202 182 207 194 183 189 176 180 197 165 183 197 214 195 163 187 211 210 188 252 205 234 179 201 189 225 202 248 161 163)))
        ("close" mts_text(list(185 216 177 213)))
        ("attention_plus" mts_text(list(215 162 210 226 43)))
        ("attention" mts_text(list(215 162 210 226)))
        ("earth_ground" mts_text(list(189 211 181 216)))
        ("frame_ground" mts_text(list(187 250 191 199 181 216)))
        ("high_voltage" mts_text(list(184 223 209 185)))
        ("noiseless_ground" mts_text(list(206 222 212 235 201 249 181 216)))
        ("open_hw_plus" mts_text(list(191 170 212 180 211 178 188 254 43)))
        ("open_hw" mts_text(list(191 170 212 180 211 178 188 254)))
        ("pb_free_plus" mts_text(list(206 222 199 166 43)))
        ("pb_free" mts_text(list(206 222 199 166)))
        ("protective_ground" mts_text(list(177 163 187 164 189 211 181 216)))
        ("recycling" mts_text(list(187 216 202 213)))
        ("cn_btn" mts_text(list(214 208 206 196 215 214 183 251)))
        ("import_btn" mts_text(list(181 188 200 235 205 188 198 172)))
        ("manage_btn" mts_text(list(185 220 192 237)))
        ("imp_title" mts_text(list(181 188 200 235 205 188 198 172 177 234 202 182)))
        ("imp_file" mts_text(list(205 188 198 172 206 196 188 254)))
        ("imp_name" mts_text(list(177 234 202 182 195 251 179 198)))
        ("imp_browse" mts_text(list(209 161 212 241 206 196 188 254)))
        ("imp_threshold" mts_text(list(227 208 214 181 40 48 45 50 53 53 41)))
        ("imp_invert" mts_text(list(183 180 201 171 40 176 215 181 215 186 218 215 214 47 186 218 181 215 176 215 215 214 41)))
        ("imp_invert_short" mts_text(list(183 180 201 171)))
        ("imp_preview" mts_text(list(212 164 192 192)))
        ("imp_place_now" mts_text(list(214 177 189 211 183 197 214 195)))
        ("imp_save" mts_text(list(177 163 180 230 181 189 177 234 202 182 193 208 177 237)))
        ("imp_cancel" mts_text(list(200 161 207 251)))
        ("imp_note" mts_text(list(214 167 179 214 32 80 78 71 47 74 80 71 47 66 77 80 47 71 73 70 47 84 73 70 70 47 83 86 71 163 187 83 86 71 32 178 187 214 167 179 214 206 196 215 214 211 235 189 165 177 228)))
        ("no_bridge" mts_text(list(213 210 178 187 181 189 32 77 111 107 97 73 109 97 103 101 66 114 105 100 103 101 46 101 120 101 163 172 206 222 183 168 181 188 200 235 205 188 198 172)))
        ("empty_ink" mts_text(list(205 188 198 172 212 218 203 249 209 161 227 208 214 181 207 194 195 187 211 208 202 182 177 240 181 189 200 206 186 206 205 188 176 184 163 172 199 235 181 184 213 251 227 208 214 181 187 242 185 180 209 161 183 180 201 171)))
        ("pick_file_first" mts_text(list(199 235 207 200 209 161 212 241 205 188 198 172 206 196 188 254)))
        ("committed" mts_text(list(181 188 200 235 202 167 176 220)))
        ("saved" mts_text(list(210 209 177 163 180 230 181 189 177 234 202 182 193 208 177 237)))
        ("del_title" mts_text(list(185 220 192 237 181 188 200 235 183 251 186 197)))
        ("del_list" mts_text(list(181 188 200 235 181 196 183 251 186 197 193 208 177 237)))
        ("del_hint" mts_text(list(163 168 185 180 209 161 186 243 181 227 187 247 201 190 179 253 203 249 209 161 163 169)))
        ("del_confirm" mts_text(list(200 183 200 207 201 190 179 253)))
        ("del_cancel" mts_text(list(200 161 207 251)))
        ("del_done" mts_text(list(210 209 201 190 179 253)))
        ("del_none" mts_text(list(195 187 211 208 215 212 182 168 210 229 181 188 200 235 181 196 183 251 186 197)))
        ("del_sel_all" mts_text(list(200 171 209 161)))
        ("del_sel_none" mts_text(list(200 161 207 251 200 171 209 161)))
        ("del_hint_ms" mts_text(list(209 161 212 241 210 170 201 190 179 253 181 196 177 234 202 182 163 168 214 167 179 214 32 67 116 114 108 47 83 104 105 102 116 32 182 224 209 161 163 169)))
        ("del_preview" mts_text(list(212 164 192 192)))
        ("del_pick_one" mts_text(list(199 235 207 200 209 161 212 241 210 170 201 190 179 253 181 196 177 234 202 182)))
        (t "")
    )
)

/* Close an older panel when this file is reloaded during development. */
when(_mts_form
    errset(axlFormClose(_mts_form) nil)
    _mts_form = nil
)
let((install_dir glyph_file user_file existing_keys)
    install_dir = axlGetVariable("MTS_INSTALL_DIR")
    unless(stringp(install_dir) && strlen(install_dir) > 0
        install_dir = getWorkingDir()
    )
    _mts_install_dir = axlOSSlash(install_dir)
    glyph_file = strcat(_mts_install_dir "/mooretronics_glyphs.il")
    if(isFile(glyph_file) then
        load(glyph_file)
    else
        axlMsgPut(sprintf(nil "Mooretronics Symbols: glyph data not found: %s" glyph_file))
    )
    /* Imported-image glyphs live in a writable sidecar next to the panel so
       they survive installer upgrades. Reloaded fresh each start and appended
       to the built-in set (deduplicated by key). */
    _mts_user_glyph_data = nil
    user_file = strcat(_mts_install_dir "/user_symbols.il")
    when(isFile(user_file)
        _mts_user_file_present = t
        errset(load(user_file) nil)
        let((loaded existing_keys)
            loaded = if(boundp('_mts_user_glyph_data) && listp(_mts_user_glyph_data)
                        then _mts_user_glyph_data else nil)
            /* Rebuild the user list from only well-formed entries (builtins-only
               checks; mts_glyph_entry_valid is not defined yet at load time) and
               append them to the master set, deduplicated by key. */
            _mts_user_glyph_data = nil
            existing_keys = nil
            foreach(e _mts_glyph_data
                when(listp(e) existing_keys = append1(existing_keys car(e)))
            )
            foreach(entry loaded
                when(entry && listp(entry) && length(entry) >= 3 &&
                     stringp(car(entry)) && stringp(cadr(entry)) &&
                     listp(caddr(entry)) && !null(caddr(entry)) &&
                     !member(car(entry) existing_keys)
                    _mts_glyph_data = append1(_mts_glyph_data entry)
                    _mts_user_glyph_data = append1(_mts_user_glyph_data entry)
                    existing_keys = append1(existing_keys car(entry))
                )
            )
        )
    )
)

defun( mts_put_msg (message)
    axlMsgPut(sprintf(nil "Mooretronics Symbols: %s" message))
)

defun( mts_parse_real (value default_value)
    cond(
        (numberp(value) value)
        (stringp(value) && strlen(value) > 0 atof(value))
        (t default_value)
    )
)

defun( mts_design_units ()
    let((result units)
        units = "design units"
        result = errset(axlDBGetDesignUnits() nil)
        when(result && car(result) && stringp(car(car(result)))
            units = car(car(result))
        )
        units
    )
)

defun( mts_init_defaults ()
    let((units)
        unless(_mts_defaults_initialized
            units = lowerCase(mts_design_units())
            cond(
                (rexMatchp("millimeter" units) _mts_height = 4.0)
                (rexMatchp("micron" units) _mts_height = 4000.0)
                (rexMatchp("inch" units) _mts_height = 0.160)
                (t _mts_height = 160.0)
            )
            _mts_defaults_initialized = t
        )
    )
)

defun( mts_layer_name ()
    if(stringp(_mts_layer_class) && strlen(_mts_layer_class) > 0 &&
       stringp(_mts_layer_subclass) && strlen(_mts_layer_subclass) > 0 then
        strcat(upperCase(_mts_layer_class) "/" upperCase(_mts_layer_subclass))
    else
        ""
    )
)

defun( mts_layer_exists (layer_name)
    let((result)
        result = nil
        when(stringp(layer_name) && strlen(layer_name) > 0
            result = errset(axlIsLayer(layer_name) nil)
        )
        result && car(result)
    )
)

defun( mts_class_param (class_name)
    let((result)
        result = nil
        when(stringp(class_name) && strlen(class_name) > 0
            result = errset(
                axlGetParam(sprintf(nil "paramLayerGroup:%s" class_name))
                nil)
        )
        if(result then car(result) else nil)
    )
)

defun( mts_subclass_popup (class_name)
    let((group_param popup layer_name)
        popup = nil
        group_param = mts_class_param(class_name)
        when(group_param && group_param->groupMembers
            foreach(subclass_name group_param->groupMembers
                layer_name = strcat(upperCase(class_name) "/" upperCase(subclass_name))
                when(mts_layer_exists(layer_name)
                    popup = append(
                        popup
                        list(list(upperCase(subclass_name) upperCase(subclass_name))))
                )
            )
        )
        popup
    )
)

defun( mts_class_popup ()
    let((result root popup subclasses)
        popup = nil
        result = errset(axlGetParam("paramLayerGroup") nil)
        root = if(result then car(result) else nil)
        when(root && root->groupMembers
            foreach(class_name root->groupMembers
                subclasses = mts_subclass_popup(class_name)
                when(subclasses
                    popup = append(
                        popup
                        list(list(upperCase(class_name) upperCase(class_name))))
                )
            )
        )
        popup
    )
)

defun( mts_popup_first_value (popup)
    if(popup && car(popup) && cadr(car(popup)) then
        cadr(car(popup))
    else
        ""
    )
)

defun( mts_popup_has_value (popup value)
    let((found)
        found = nil
        foreach(row popup
            when(equal(cadr(row) value) found = t)
        )
        found
    )
)

defun( mts_glyph_find (key)
    let((found)
        found = nil
        when(boundp('_mts_temp_glyph) && _mts_temp_glyph && equal(car(_mts_temp_glyph) key)
            found = _mts_temp_glyph
        )
        when(!found && boundp('_mts_glyph_data)
            foreach(entry _mts_glyph_data
                when(equal(car(entry) key) found = entry)
            )
        )
        found
    )
)

defun( mts_icon_labels ()
    list(
        "Attention+" "Attention" "Recycle O" "Recycle"
        "CE" "CSA" "ESD+" "ESD" "FCC"
        "Earth GND" "Frame GND" "High Volt" "Quiet GND"
        "Open HW+" "Open HW" "Pb Free+" "Pb Free"
        "RoHS" "RCM" "PE Ground" "C-Tick" "UL" "WEEE"
        "Attn solid" "Hot Surf+" "Hot Surf")
)

/* Allegro 17.4 reworked SKILLGUI for high-resolution (HiDPI) displays:
   form bitmaps are now drawn at native pixel density, which made the
   72x36 icon set render too small beside the enlarged UI. On 17.4+ we
   serve a 2x set (mts_symbol_NN_h.bmp, 144x72) inside a larger grid;
   on 16.6 and older the original layout is emitted byte-for-byte.
   axlVersion('version) returns the major version as a float (16.6,
   17.4, 22.0...). Guarded with errset so an unknown build keeps the
   legacy icons rather than failing. */
defun( mts_use_hi_icons ()
    let((ver)
        ver = errset(axlVersion('version) nil)
        ver && numberp(car(ver)) && car(ver) >= 17.4
    )
)

/* Filename suffix for the version-appropriate icon set.
   Both 16.6 (MENUBUTTON BITMAP) and 17.4+ (THUMBNAIL) use the 72x36 1x set
   so icons render at a compact, crisp 72x36 px rather than oversized 144x72. */
defun( mts_icon_suffix ()
    ""
)

defun( mts_missing_icon ()
    let((missing index icon_file sfx builtin_count user_count)
        missing = nil
        index = 0
        sfx = mts_icon_suffix()
        when(boundp('_mts_glyph_data)
            user_count = if(boundp('_mts_user_glyph_data) then length(_mts_user_glyph_data) else 0)
            builtin_count = length(_mts_glyph_data) - user_count
            foreach(entry _mts_glyph_data
                /* Only built-in icons are mandatory; missing custom icons fall back
                   to a placeholder so the panel and Manage dialog remain reachable. */
                when(index < builtin_count
                    icon_file = strcat(
                        _mts_install_dir
                        sprintf(nil "/icons/mts_symbol_%02d%s.bmp" index sfx))
                    when(!missing && !isFile(icon_file) missing = icon_file)
                )
                index = index + 1
            )
        )
        missing
    )
)

/* Preserve Allegro's toolbar/search paths, including paths containing spaces.
   Never substitute our directory when the original value cannot be read. */
defun( mts_register_bitmap_path ()
    let((icon_dir get_result bitmap_paths set_result)
        icon_dir = strcat(_mts_install_dir "/icons")
        get_result = errset(axlGetVariableList("bmppath") nil)
        bitmap_paths = when(get_result car(get_result))
        when(stringp(bitmap_paths) bitmap_paths = list(bitmap_paths))
        if(!bitmap_paths || !listp(bitmap_paths) ||
           exists(path bitmap_paths !stringp(path)) then
            nil
        else
            if(member(icon_dir bitmap_paths) then
                t
            else
                set_result = errset(
                    axlSetVariable("bmppath" append(bitmap_paths list(icon_dir)))
                    nil)
                set_result && car(set_result)
            )
        )
    )
)

defun( mts_snap_index (v gs)
    /* integer grid-cell index of coordinate v for grid step gs (sign-safe). */
    if(v < 0 then -(int(-v / gs + 0.5)) else int(v / gs + 0.5))
)

defun( mts_transform_point (point anchor height_value angle_cos angle_sin mirror_value)
    let((x_value y_value rotated_x rotated_y)
        x_value = car(point) * height_value
        y_value = cadr(point) * height_value
        when(mirror_value x_value = -x_value)
        rotated_x = x_value * angle_cos - y_value * angle_sin
        rotated_y = x_value * angle_sin + y_value * angle_cos
        list(car(anchor) + rotated_x cadr(anchor) + rotated_y)
    )
)

defun( mts_design_grid_step ()
    /* Smallest board coordinate increment (design units), or nil. */
    let((res dunits ddb step)
        step = nil
        res = errset(
                progn(
                    dunits = lowerCase(sprintf(nil "%s" (axlDBGetDesign())->units))
                    ddb = float((axlDBGetDesign())->db)
                    when(ddb > 0
                        step = if(member(dunits list("millimeter" "mm" "millimeters"))
                                   then 25.4 / ddb else 1.0 / ddb))
                    nil)
                nil)
        if(step && numberp(step) && step > 0 then step else nil)
    )
)

defun( mts_clean_board_ring (ring gs)
    /* Iteratively strip zero-length edges and 180-degree collinear backtrack
       spikes (A -> B -> A) that grid snapping can introduce on sharp tips. */
    let((cur pass changed n vec keep i prev_i next_i a b c dx1 dy1 dx2 dy2 l1 l2 cross dot eps)
        cur = ring
        eps = if(gs && gs > 0 then gs * 1.0e-4 else 1.0e-9)
        pass = 0
        changed = t
        while(changed && length(cur) >= 3 && pass < 6
            changed = nil
            pass = pass + 1
            n = length(cur)
            vec = listToVector(cur)
            keep = nil
            for(i 0 n - 1
                prev_i = mod(i - 1 + n n)
                next_i = mod(i + 1 n)
                a = vec[prev_i]
                b = vec[i]
                c = vec[next_i]
                dx1 = car(b) - car(a)
                dy1 = cadr(b) - cadr(a)
                dx2 = car(c) - car(b)
                dy2 = cadr(c) - cadr(b)
                l1 = dx1 * dx1 + dy1 * dy1
                l2 = dx2 * dx2 + dy2 * dy2
                if(l1 <= eps * eps then
                    changed = t
                else
                    if(l2 <= eps * eps then
                        /* Keep the first copy; the second copy will be dropped by l1 == 0. */
                        keep = cons(b keep)
                    else
                        cross = abs(dx1 * dy2 - dy1 * dx2)
                        dot = dx1 * dx2 + dy1 * dy2
                        if(cross <= eps * sqrt(l1 * l2) && dot <= 0.0 then
                            changed = t
                        else
                            keep = cons(b keep)
                        )
                    )
                )
            )
            cur = reverse(keep)
        )
        cur
    )
)

defun( mts_transform_contour (points anchor height_value angle_cos angle_sin mirror_value)
    let((gs tol transformed prevp px py gx gy tp snapped dx dy rev lst)
        /* Snap onto the Allegro DB grid when known so our self-crossing check
           evaluates the EXACT coordinates Allegro receives, and collapse
           zero-length / hairpin edges before building the closed ring. */
        gs = mts_design_grid_step()
        tol = height_value * 0.008
        transformed = nil
        prevp = nil
        px = nil
        py = nil
        foreach(point points
            tp = mts_transform_point(point anchor height_value angle_cos angle_sin mirror_value)
            if(gs
                then progn(
                         gx = mts_snap_index(car(tp) gs)
                         gy = mts_snap_index(cadr(tp) gs)
                         if(!transformed || !equal(gx px) || !equal(gy py)
                             then progn(
                                      snapped = list(gx * gs gy * gs)
                                      transformed = cons(snapped transformed)
                                      px = gx
                                      py = gy))
                     )
                else progn(
                         if(!transformed
                             then progn(
                                      transformed = cons(tp transformed)
                                      prevp = tp)
                             else progn(
                                      dx = car(tp) - car(prevp)
                                      dy = cadr(tp) - cadr(prevp)
                                      if(dx * dx + dy * dy > tol * tol
                                          then progn(
                                                   transformed = cons(tp transformed)
                                                   prevp = tp))
                                  )
                             )
                     )
                )
            )
        transformed = reverse(transformed)
        when(length(transformed) >= 3
            transformed = mts_clean_board_ring(transformed gs)
        )
        if(length(transformed) < 3
            then progn(
                     transformed = nil
                     foreach(point points
                         transformed = cons(
                             mts_transform_point(point anchor height_value
                                  angle_cos angle_sin mirror_value)
                             transformed))
                     transformed = reverse(transformed)
                     if(transformed
                         then transformed = append1(transformed car(transformed))
                         )
                 )
            else progn(
                     if(gs && length(transformed) >= 3
                         then progn(
                                  rev = reverse(transformed)
                                  lst = car(rev)
                                  if(equal(mts_snap_index(car(lst) gs)
                                           mts_snap_index(car(car(transformed)) gs)) &&
                                     equal(mts_snap_index(cadr(lst) gs)
                                           mts_snap_index(cadr(car(transformed)) gs))
                                      then transformed = reverse(cdr(rev))
                                     )
                              )
                         )
                     transformed = append1(transformed car(transformed))
                 )
            )
        transformed
    )
)

defun( mts_outline_bounds (contours)
    let((initialized min_x min_y max_x max_y)
        initialized = nil
        foreach(contour contours
            foreach(point nth(2 contour)
                if(initialized then
                    progn(
                        when(car(point) < min_x min_x = car(point))
                        when(car(point) > max_x max_x = car(point))
                        when(cadr(point) < min_y min_y = cadr(point))
                        when(cadr(point) > max_y max_y = cadr(point))
                    )
                else
                    progn(
                        min_x = car(point)
                        max_x = car(point)
                        min_y = cadr(point)
                        max_y = cadr(point)
                        initialized = t
                    )
                )
            )
        )
        if(initialized then list(min_x min_y max_x max_y) else nil)
    )
)

defun( mts_contour_is_solid (contour)
    mod(cadr(contour) 2) == 0
)

defun( mts_contour_children (contours parent_index)
    let((children index contour)
        children = nil
        for(index 0 length(contours) - 1
            contour = nth(index contours)
            when(car(contour) == parent_index
                children = append(children list(contour))
            )
        )
        children
    )
)

defun( mts_polygon_area (points)
    let((area_value previous current)
        area_value = 0.0
        when(points
            previous = nth(length(points) - 1 points)
            foreach(current points
                area_value = area_value +
                    car(previous) * cadr(current) - car(current) * cadr(previous)
                previous = current
            )
        )
        abs(area_value / 2.0)
    )
)

defun( mts_inset_contour (points factor_value)
    let((center_x center_y count_value inset_points)
        count_value = length(points)
        if(count_value < 3 then
            points
        else
            progn(
                center_x = 0.0
                center_y = 0.0
                foreach(point points
                    center_x = center_x + car(point)
                    center_y = center_y + cadr(point)
                )
                center_x = center_x / count_value
                center_y = center_y / count_value
                inset_points = nil
                foreach(point points
                    inset_points = cons(
                        list(
                            center_x + (car(point) - center_x) * factor_value
                            center_y + (cadr(point) - center_y) * factor_value)
                        inset_points)
                )
                inset_points = reverse(inset_points)
                /* For non-convex holes (e.g. 'S', '@', crescent arcs), centroid
                   scaling can push concave edges outward outside the original hole;
                   keep the inset only when it stays strictly inside the hole. */
                if(mts_contour_strictly_inside(inset_points points) then
                    inset_points
                else
                    points
                )
            )
        )
    )
)

/* Return t only when the complete candidate void is strictly inside its
 * owner. Checking vertices and segment midpoints rejects the thin crossing
 * contours present in the CSA font glyph that a single-point hierarchy test
 * can incorrectly classify as holes. */
defun( mts_point_in_polygon (point polygon)
    let((x_value y_value inside previous current x1 y1 x2 y2 crossing_x)
        x_value = car(point)
        y_value = cadr(point)
        inside = nil
        when(polygon
            previous = nth(length(polygon) - 1 polygon)
            foreach(current polygon
                x1 = car(previous)
                y1 = cadr(previous)
                x2 = car(current)
                y2 = cadr(current)
                when(
                    ((y1 > y_value) && (y2 <= y_value)) ||
                    ((y1 <= y_value) && (y2 > y_value))
                    crossing_x =
                        (x2 - x1) * (y_value - y1) / (y2 - y1) + x1
                    when(x_value < crossing_x inside = !inside)
                )
                previous = current
            )
        )
        inside
    )
)

defun( mts_contour_strictly_inside (inner_points outer_points)
    let((inside previous current midpoint)
        inside = inner_points && outer_points
        when(inside
            previous = nth(length(inner_points) - 1 inner_points)
            foreach(current inner_points
                when(inside
                    midpoint = list(
                        (car(previous) + car(current)) / 2.0
                        (cadr(previous) + cadr(current)) / 2.0)
                    unless(
                        mts_point_in_polygon(current outer_points) &&
                        mts_point_in_polygon(midpoint outer_points)
                        inside = nil
                    )
                )
                previous = current
            )
        )
        inside
    )
)

/* Signed cross product (q-p) x (r-p) for the directed line p->q and point r.
 * The sign tells which side of the line r falls on. Plain infix arithmetic,
 * matching the notation used throughout this file. */
defun( mts_cross_val (px py qx qy rx ry)
    (qx - px) * (ry - py) - (qy - py) * (rx - px)
)

defun( mts_point_on_seg_bbox (px py ax ay bx by eps)
    px >= min(ax bx) - eps && px <= max(ax bx) + eps &&
    py >= min(ay by) - eps && py <= max(ay by) + eps
)

/* t when two non-adjacent closed segments a-b and c-d either properly cross
 * OR touch / overlap collinearly. Allegro's SPMHDB-187 rejects both crossings
 * and self-touching pinch contacts on a shape boundary. */
defun( mts_segments_intersect_or_touch (ax ay bx by cx cy dx dy eps)
    let((v1 v2 v3 v4)
        v1 = mts_cross_val(ax ay bx by cx cy)
        v2 = mts_cross_val(ax ay bx by dx dy)
        v3 = mts_cross_val(cx cy dx dy ax ay)
        v4 = mts_cross_val(cx cy dx dy bx by)
        (((v1 > eps && v2 < -eps) || (v1 < -eps && v2 > eps)) &&
         ((v3 > eps && v4 < -eps) || (v3 < -eps && v4 > eps))) ||
        (abs(v1) <= eps && mts_point_on_seg_bbox(cx cy ax ay bx by eps)) ||
        (abs(v2) <= eps && mts_point_on_seg_bbox(dx dy ax ay bx by eps)) ||
        (abs(v3) <= eps && mts_point_on_seg_bbox(ax ay cx cy dx dy eps)) ||
        (abs(v4) <= eps && mts_point_on_seg_bbox(bx by cx cy dx dy eps))
    )
)

/* Full AABB-pruned self-intersection & self-touching (pinch) detector for a
 * closed ring. Checks ALL non-adjacent segment pairs (no fixed window blind
 * spot) plus repeated vertices, preventing SPMHDB-187 / dbdoctor warnings. */
defun( mts_contour_self_crosses (points)
    let((raw_len m vec sminx smaxx sminy smaxy seen pkey
         seg_i next_i seg_j next_j found pa pb pc pd
         ax ay bx by eps)
        found = nil
        raw_len = length(points)
        eps = 1.0e-9
        when(raw_len >= 4
            vec = listToVector(points)
            m = if(equal(vec[0] vec[raw_len - 1]) then raw_len - 1 else raw_len)
            when(m >= 4
                seen = makeTable("mtsRingVerts" nil)
                sminx = makeVector(m 0.0)
                smaxx = makeVector(m 0.0)
                sminy = makeVector(m 0.0)
                smaxy = makeVector(m 0.0)
                for(seg_i 0 m - 1
                    pa = vec[seg_i]
                    ax = float(car(pa))
                    ay = float(cadr(pa))
                    pkey = sprintf(nil "%.6f:%.6f" ax ay)
                    if(seen[pkey] then
                        found = t
                    else
                        seen[pkey] = t
                    )
                    next_i = mod(seg_i + 1 m)
                    pb = vec[next_i]
                    bx = float(car(pb))
                    by = float(cadr(pb))
                    sminx[seg_i] = min(ax bx)
                    smaxx[seg_i] = max(ax bx)
                    sminy[seg_i] = min(ay by)
                    smaxy[seg_i] = max(ay by)
                )
                when(!found
                    for(seg_i 0 m - 3
                        when(!found
                            pa = vec[seg_i]
                            pb = vec[seg_i + 1]
                            ax = float(car(pa))
                            ay = float(cadr(pa))
                            bx = float(car(pb))
                            by = float(cadr(pb))
                            for(seg_j seg_i + 2 m - 1
                                when(!found && !(seg_i == 0 && seg_j == m - 1)
                                    unless(smaxx[seg_i] + eps < sminx[seg_j] ||
                                           smaxx[seg_j] + eps < sminx[seg_i] ||
                                           smaxy[seg_i] + eps < sminy[seg_j] ||
                                           smaxy[seg_j] + eps < sminy[seg_i]
                                        next_j = mod(seg_j + 1 m)
                                        pc = vec[seg_j]
                                        pd = vec[next_j]
                                        when(mts_segments_intersect_or_touch(
                                                ax ay bx by
                                                float(car(pc)) float(cadr(pc))
                                                float(car(pd)) float(cadr(pd))
                                                eps)
                                            found = t
                                        )
                                    )
                                )
                            )
                        )
                    )
                )
            )
        )
        found
    )
)

/*
 * Create one solid TrueType outline island. Quadratic Bezier curves have
 * already been adaptively flattened by the generator. Direct child contours
 * are created as real voids, so letters and certification marks stay hollow
 * without being decomposed into scanline cells.
 *
 * Every database call is guarded: an outline that grid snapping folds into a
 * self-crossing (SPMHA1-273) or a counter that no longer sits strictly inside
 * its owner (SPMHDB-186) is skipped BEFORE it reaches Allegro, so the glyph
 * places cleanly and nothing is logged. A rejected island never aborts the
 * rest of the symbol.
 */
defun( mts_create_outline_island
        (contours contour_index anchor height_value angle_cos angle_sin mirror_value
         layer_name inset_holes)
    let((contour boundary_points boundary_path holes open_shape
         hole hole_source hole_points hole_path close_result result skip_hole)
        contour = nth(contour_index contours)
        boundary_points = mts_transform_contour(
            nth(2 contour) anchor height_value angle_cos angle_sin mirror_value)

        if(mts_contour_self_crosses(boundary_points)
            then nil
            else
                progn(
                    boundary_path = axlPathStart(boundary_points 0.0)
                    holes = mts_contour_children(contours contour_index)

                    if(holes then
                        progn(
                            result = errset(axlDBCreateOpenShape(boundary_path t layer_name) nil)
                            open_shape = if(result then car(result) else nil)
                            if(!open_shape then
                                nil
                            else
                                progn(
                                    foreach(hole holes
                                        hole_source = nth(2 hole)
                                        if(!mts_contour_strictly_inside(
                                                hole_source nth(2 contour)) then
                                            nil
                                        else if(mts_polygon_area(hole_source) <
                                                _mts_min_contour_area then
                                            nil
                                        else
                                            progn(
                                                hole_source = mts_inset_contour(
                                                    hole_source
                                                    if(inset_holes then 0.998 else 0.9995))
                                                hole_points = mts_transform_contour(
                                                    hole_source anchor height_value angle_cos
                                                    angle_sin mirror_value)
                                                /* Re-verify the counter in BOARD space:
                                                   snapping can fold it into itself or move
                                                   it onto/across its owner (SPMHDB-186) even
                                                   when the source contour was clean. Skip
                                                   such a void; it must not abort the island. */
                                                skip_hole =
                                                    mts_contour_self_crosses(hole_points) ||
                                                    !mts_contour_strictly_inside(
                                                        hole_points boundary_points)
                                                if(skip_hole then
                                                    nil
                                                else
                                                    progn(
                                                        hole_path = axlPathStart(hole_points 0.0)
                                                        errset(
                                                            axlDBCreateVoid(open_shape hole_path) nil)
                                                    )
                                                )
                                            )
                                        )
                                    )
                                    )
                                    close_result = errset(
                                        axlDBCreateCloseShape(open_shape) nil)
                                    close_result && car(close_result)
                                )
                            )
                        )
                    else
                        progn(
                            result = errset(axlDBCreateShape(boundary_path t layer_name) nil)
                            result && car(result)
                        )
                    )
                )
        )
    )
)

defun( mts_create_inverse_background
        (contours anchor height_value angle_cos angle_sin mirror_value layer_name)
    let((bounds margin rectangle boundary_points boundary_path result open_shape
         ok contour hole_points hole_path void_result close_result skip_hole)
        bounds = mts_outline_bounds(contours)
        margin = 0.08
        rectangle = list(
            list(car(bounds) - margin cadr(bounds) - margin)
            list(nth(2 bounds) + margin cadr(bounds) - margin)
            list(nth(2 bounds) + margin nth(3 bounds) + margin)
            list(car(bounds) - margin nth(3 bounds) + margin))
        boundary_points = mts_transform_contour(
            rectangle anchor height_value angle_cos angle_sin mirror_value)
        ok = !mts_contour_self_crosses(boundary_points)
        when(ok
            boundary_path = axlPathStart(boundary_points 0.0)
            result = errset(axlDBCreateOpenShape(boundary_path t layer_name) nil)
            open_shape = if(result then car(result) else nil)
        )
        ok = open_shape

        foreach(contour contours
            when(ok && cadr(contour) == 0 &&
                    mts_polygon_area(nth(2 contour)) >= _mts_min_contour_area
                hole_points = mts_transform_contour(
                    nth(2 contour) anchor height_value angle_cos angle_sin mirror_value)
                skip_hole =
                    mts_contour_self_crosses(hole_points) ||
                    !mts_contour_strictly_inside(hole_points boundary_points)
                if(skip_hole then
                    nil
                else
                    progn(
                        hole_path = axlPathStart(hole_points 0.0)
                        void_result = errset(axlDBCreateVoid(open_shape hole_path) nil)
                        unless(void_result && car(void_result) ok = nil)
                    )
                )
            )
        )
        when(ok
            close_result = errset(axlDBCreateCloseShape(open_shape) nil)
            ok = close_result && car(close_result)
        )
        ok
    )
)

defun( mts_contour_should_place (contour inverse_value)
    mts_polygon_area(nth(2 contour)) >= _mts_min_contour_area &&
        if(inverse_value then
            !mts_contour_is_solid(contour)
        else
            mts_contour_is_solid(contour)
        )
)

defun( mts_outline_shape_count (contours inverse_value)
    let((count_value)
        count_value = if(inverse_value then 1 else 0)
        foreach(contour contours
            when(mts_contour_should_place(contour inverse_value)
                count_value = count_value + 1
            )
        )
        count_value
    )
)

defun( mts_validate_settings ()
    let((layer_name)
        layer_name = mts_layer_name()
        cond(
            (!boundp('_mts_glyph_data) || !_mts_glyph_data
                "Glyph data is not loaded. Reload the plugin from its loader.")
            (!boundp('_mts_glyph_format) || !equal(_mts_glyph_format "OUTLINE_V1")
                "Outline glyph data is not loaded. Reload mooretronics_symbols.il.")
            (!mts_glyph_find(_mts_symbol)
                "The selected symbol is not present in the glyph data.")
            (_mts_height <= 0.0
                "Symbol height must be greater than zero.")
            (!mts_layer_exists(layer_name)
                sprintf(nil "Layer does not exist: %s" layer_name))
            (t nil)
        )
    )
)

defun( mts_place_at (anchor)
    let((glyph contours layer_name radians angle_cos angle_sin mark ok created
         skipped expected contour index create_result commit_result mode_text skip_text)
        glyph = mts_glyph_find(_mts_symbol)
        contours = if(glyph then nth(2 glyph) else nil)
        layer_name = mts_layer_name()
        radians = _mts_rotation * 0.0174532925199433
        angle_cos = cos(radians)
        angle_sin = sin(radians)
        mark = axlDBTransactionStart()
        ok = mark && contours
        created = 0
        skipped = 0
        expected = mts_outline_shape_count(contours _mts_inverse)

        when(ok && _mts_inverse
            create_result = mts_create_inverse_background(
                contours anchor _mts_height angle_cos angle_sin
                _mts_mirror layer_name)
            if(create_result then created = created + 1 else skipped = skipped + 1)
        )

        /* Place each island independently. A shape Allegro rejects (self-crossing
           at the chosen scale) is SKIPPED, not fatal: we still commit every other
           glyph so the logo renders with at worst one missing detail instead of
           vanishing entirely. The transaction is rolled back only if NOTHING
           placed at all. */
        for(index 0 length(contours) - 1
            contour = nth(index contours)
            when(ok && mts_contour_should_place(contour _mts_inverse)
                create_result = mts_create_outline_island(
                    contours index anchor _mts_height angle_cos angle_sin
                    _mts_mirror layer_name _mts_inverse)
                if(create_result
                    then created = created + 1
                    else skipped = skipped + 1)
            )
        )

        if(ok && created > 0 then
            progn(
                commit_result = axlDBTransactionCommit(mark)
                if(commit_result then
                    progn(
                        axlFlushDisplay()
                        mode_text = if(_mts_inverse then "inverse " else "")
                        skip_text = ""
                        when(skipped > 0
                            skip_text = sprintf(nil
                                ", %d skipped - increase height for finer holes" skipped))
                        mts_put_msg(sprintf(nil
                            "Placed %s%s on %s at %.4f:%.4f (%d/%d outline shapes%s)."
                            mode_text cadr(glyph) layer_name
                            car(anchor) cadr(anchor) created expected skip_text))
                        t
                    )
                else
                    progn(
                        errset(axlDBTransactionRollback(mark) nil)
                        mts_put_msg("Commit failed; the symbol was rolled back.")
                        nil
                    )
                )
            )
        else
            progn(
                when(mark errset(axlDBTransactionRollback(mark) nil))
                mts_put_msg(sprintf(nil
                    "Outline placement failed on %s: no placeable shape survived (0/%d). The features may be smaller than the board grid - try a larger height or a finer design grid."
                    layer_name expected))
                nil
            )
        )
    )
)

defun( mts_place_done ()
    _mts_place_active = nil
    when(isCallable('axlFinishEnterFun)
        errset(axlFinishEnterFun() nil)
    )
    t
)

defun( mts_place_cancel ()
    _mts_place_active = nil
    when(isCallable('axlCancelEnterFun)
        errset(axlCancelEnterFun() nil)
    )
    mts_put_msg("Placement command cancelled.")
    t
)

defun( mts_place_cmd ()
    let((error_message point glyph)
        if(_mts_place_active then
            mts_put_msg("A placement command is already active.")
        else
            error_message = mts_validate_settings()
            if(error_message then
                mts_put_msg(error_message)
            else
                progn(
                    glyph = mts_glyph_find(_mts_symbol)
                    _mts_place_active = t
                    mts_put_msg(sprintf(nil
                        "Click to place %s; right-click Done to finish."
                        cadr(glyph)))
                    unwindProtect(
                        while(_mts_place_active
                            point = axlEnterPoint(
                                ?prompts list(sprintf(nil
                                    "Place %s on %s; right-click Done to finish."
                                    cadr(glyph) mts_layer_name())))
                            if(point then
                                mts_place_at(point)
                            else
                                _mts_place_active = nil
                            )
                        )
                        _mts_place_active = nil
                    )
                )
            )
        )
        t
    )
)

defun( mts_form_store (form)
    let((value)
        value = axlFormGetField(form "layer_class")
        when(stringp(value) _mts_layer_class = upperCase(value))
        value = axlFormGetField(form "layer_subclass")
        when(stringp(value) _mts_layer_subclass = upperCase(value))
        _mts_height = mts_parse_real(axlFormGetField(form "height") _mts_height)
        _mts_rotation = mts_parse_real(axlFormGetField(form "rotation") _mts_rotation)
        _mts_mirror = if(axlFormGetField(form "mirror") then t else nil)
        _mts_inverse = if(axlFormGetField(form "inverse") then t else nil)
    )
)

defun( mts_symbol_for_field (field_name)
    let((found index)
        found = nil
        index = 0
        when(stringp(field_name) && boundp('_mts_glyph_data)
            foreach(entry _mts_glyph_data
                when(equal(field_name sprintf(nil "sym_%02d" index))
                    found = car(entry)
                )
                index = index + 1
            )
        )
        found
    )
)

defun( mts_form_close (form)
    _mts_form = nil
    errset(axlFormClose(form) nil)
)

defun( mts_form_callback (form)
    let((value popup error_message symbol_key)
        if(form->doneState > 0 then
            mts_form_close(form)
        else
            symbol_key = mts_symbol_for_field(form->curField)
            if(symbol_key then
                progn(
                    mts_form_store(form)
                    _mts_symbol = symbol_key
                    error_message = mts_validate_settings()
                    if(error_message then
                        mts_put_msg(error_message)
                    else
                        axlShellPost("mts_place")
                    )
                )
            else
                case(form->curField
                    ("layer_class"
                        value = form->curValue
                        when(stringp(value) _mts_layer_class = upperCase(value))
                        popup = mts_subclass_popup(_mts_layer_class)
                        if(mts_popup_has_value(popup _mts_layer_subclass) then
                            nil
                        else
                            _mts_layer_subclass = mts_popup_first_value(popup)
                        )
                        axlFormBuildPopup(form "layer_subclass" popup)
                        axlFormSetField(form "layer_subclass" _mts_layer_subclass)
                    )
                    ("btn_cn" axlShellPost("moka_cn_text"))
                    ("btn_import" axlShellPost("moka_imp_open"))
                    ("btn_manage" axlShellPost("moka_imp_del"))
                    ("btn_close" mts_form_close(form))
                    (t mts_form_store(form))
                )
            )
        )
        t
    )
)

defun( mts_sanitize_form_label (text)
    let((clean)
        clean = if(stringp(text) then text else "")
        clean = buildString(parseString(clean "\"\\\r\n\t") " ")
        if(strlen(clean) == 0 then "symbol" else clean)
    )
)

defun( mts_write_form (form_file)
    let((port index column row x_pos y_pos icon_file cand_icon short_labels label_str
         hi sfx port_w port_h cell_w cell_h step_x step_y label_fsize label_off
         cls_lab_y cls_y sub_x sub_lab_y sub_y
         hgt_x hgt_lab_y hgt_y rot_lab_y rot_y
         mirror_x inverse_x unit_x unit_y hint_y close_x close_y
         num_entries builtin_count rows_after delta)
        hi = mts_use_hi_icons()
        if(hi then
            /* Allegro 17.4+ Qt UI caps MENUBUTTON BITMAP icons at 16x16 px regardless
               of bitmap or button size. Render each symbol using a centered 72x36
               THUMBNAIL paired with a compact clickable MENUBUTTON label underneath. */
            sfx = ""
            port_w = 87   port_h = 50
            cell_w = 11   cell_h = 5
            step_x = 12   step_y = 8
            label_fsize = "11 2"  label_off = 5
            cls_lab_y = 34  cls_y = 36
            sub_x = 29  sub_lab_y = 34  sub_y = 36
            hgt_x = 57  hgt_lab_y = 34  hgt_y = 36
            rot_lab_y = 40  rot_y = 42
            mirror_x = 15  inverse_x = 27
            unit_x = 39  unit_y = 42
            hint_y = 47
            close_x = 75  close_y = 46
        else
            /* 16.6 and older: byte-identical legacy layout. */
            sfx = ""
            port_w = 85   port_h = 51
            cell_w = 10   cell_h = 5
            step_x = 12   step_y = 8
            label_fsize = "10 2"  label_off = 5
            cls_lab_y = 33  cls_y = 35
            sub_x = 29  sub_lab_y = 33  sub_y = 35
            hgt_x = 57  hgt_lab_y = 33  hgt_y = 35
            rot_lab_y = 40  rot_y = 42
            mirror_x = 18  inverse_x = 33
            unit_x = 51  unit_y = 42
            hint_y = 48
            close_x = 72  close_y = 47
        )
        /* Imported glyphs extend the grid downward; push the fixed
           controls and enlarge the PORT so nothing overlaps. Zero for the
           26 built-in symbols, so the legacy form is emitted unchanged. */
        num_entries = length(_mts_glyph_data)
        /* Built-ins (mts_symbol_NN.bmp) are the head of the list; user imports
           are appended at the tail and use key-derived icon names, so a delete
           that shifts positions never makes a cell reuse a stale bitmap. */
        builtin_count = num_entries - length(_mts_user_glyph_data)
        when(num_entries > 0
            rows_after = 1 + (num_entries - 1) / 7
            delta = if(rows_after > 4 then (rows_after - 4) * step_y else 0)
            when(delta > 0
                progn(
                    port_h = port_h + delta
                    cls_lab_y = cls_lab_y + delta
                    cls_y = cls_y + delta
                    sub_lab_y = sub_lab_y + delta
                    sub_y = sub_y + delta
                    hgt_lab_y = hgt_lab_y + delta
                    hgt_y = hgt_y + delta
                    rot_lab_y = rot_lab_y + delta
                    rot_y = rot_y + delta
                    unit_y = unit_y + delta
                    hint_y = hint_y + delta
                    close_y = close_y + delta
                )
            )
        )
        port = outfile(form_file)
        if(port then
            progn(
                fprintf(port "FILE_TYPE=FORM_DEFN VERSION=2\n")
                fprintf(port "FORM\nFIXED\nPORT %d %d\n" port_w port_h+4)
                fprintf(port "HEADER \"%s v%s\"\n" mts_ui_text("panel_title") _mts_version)
                fprintf(port "POPUP <CLASSPOP> \"BOARD GEOMETRY\" \"BOARD GEOMETRY\".\n")
                fprintf(port "POPUP <SUBPOP> \"SILKSCREEN_TOP\" \"SILKSCREEN_TOP\".\n")
                fprintf(port "TILE\n")
                index = 0
                column = 0
                row = 0
                short_labels = mts_icon_labels()
                foreach(entry _mts_glyph_data
                    x_pos = 1 + column * step_x
                    y_pos = 1 + row * step_y
                    if(index >= builtin_count then
                        progn(
                            cand_icon = strcat("moka_i_" nth(0 entry) sfx ".bmp")
                            icon_file = if(isFile(strcat(_mts_install_dir "/icons/" cand_icon))
                                           then cand_icon
                                           else sprintf(nil "mts_symbol_00%s.bmp" sfx))
                        )
                    else
                        icon_file = sprintf(nil "mts_symbol_%02d%s.bmp" index sfx)
                    )
                    label_str = if(index < length(short_labels)
                                   then nth(index short_labels)
                                   else mts_sanitize_form_label(cadr(entry)))
                    if(hi then
                        progn(
                            fprintf(port "FIELD thumb_%02d\nTHUMBNAIL %s\nFLOC %d %d\nFSIZE %d %d\nENDFIELD\n"
                                index icon_file x_pos y_pos cell_w cell_h)
                            fprintf(port "FIELD sym_%02d\nFLOC %d %d\nMENUBUTTON \"%s\" %d 2\nENDFIELD\n"
                                index x_pos y_pos + label_off label_str cell_w)
                        )
                    else
                        progn(
                            fprintf(port "FIELD sym_%02d\nFLOC %d %d\n" index x_pos y_pos)
                            fprintf(port "MENUBUTTON \"\" %d %d\nBITMAP %s\nENDFIELD\n" cell_w cell_h icon_file)
                            fprintf(port "TEXT \"%s\"\nTLOC %d %d\nFSIZE %s\nOPTIONS center\nENDTEXT\n"
                                label_str x_pos y_pos + label_off label_fsize)
                        )
                    )
                    index = index + 1
                    column = column + 1
                    when(column == 7
                        column = 0
                        row = row + 1
                    )
                )
                fprintf(port "TEXT \"%s\"\nTLOC 1 %d\nENDTEXT\n" mts_ui_text("layer_class") cls_lab_y)
                fprintf(port "FIELD layer_class\nFLOC 1 %d\nENUMSET 24\nPOP \"CLASSPOP\"\nENDFIELD\n" cls_y)
                fprintf(port "TEXT \"%s\"\nTLOC %d %d\nENDTEXT\n" mts_ui_text("layer_subclass") sub_x sub_lab_y)
                fprintf(port "FIELD layer_subclass\nFLOC %d %d\nENUMSET 24\nPOP \"SUBPOP\"\nENDFIELD\n" sub_x sub_y)
                fprintf(port "TEXT \"%s\"\nTLOC %d %d\nENDTEXT\n" mts_ui_text("height") hgt_x hgt_lab_y)
                fprintf(port "FIELD height\nFLOC %d %d\nREALFILLIN 10 12\nDECIMAL 4\nENDFIELD\n" hgt_x hgt_y)
                fprintf(port "TEXT \"%s\"\nTLOC 1 %d\nENDTEXT\n" mts_ui_text("rotation") rot_lab_y)
                fprintf(port "FIELD rotation\nFLOC 1 %d\nREALFILLIN 10 12\nDECIMAL 2\nENDFIELD\n" rot_y)
                fprintf(port "FIELD mirror\nFLOC %d %d\nCHECKLIST \"%s\"\nENDFIELD\n" mirror_x rot_y mts_ui_text("mirror"))
                fprintf(port "FIELD inverse\nFLOC %d %d\nCHECKLIST \"%s\"\nENDFIELD\n" inverse_x rot_y mts_ui_text("inverse"))
                fprintf(port "TEXT \"%s %s\"\nTLOC %d %d\nENDTEXT\n" mts_ui_text("unit") mts_design_units() unit_x unit_y)
                fprintf(port "TEXT \"%s\"\nTLOC 1 %d\nENDTEXT\n" mts_ui_text(if(hi then "hint_hi" else "hint")) hint_y)
                fprintf(port "FIELD btn_cn\nFLOC %d %d\nMENUBUTTON \"%s\" 16 3\nENDFIELD\n" close_x - 30 close_y+4 mts_ui_text("cn_btn"))
                if(hi then
                    progn(
                        fprintf(port "FIELD btn_manage\nFLOC %d %d\nMENUBUTTON \"%s\" 12 3\nENDFIELD\n" close_x - 30 close_y mts_ui_text("manage_btn"))
                        fprintf(port "FIELD btn_import\nFLOC %d %d\nMENUBUTTON \"%s\" 14 3\nENDFIELD\n" close_x - 16 close_y mts_ui_text("import_btn"))
                        fprintf(port "FIELD btn_close\nFLOC %d %d\nMENUBUTTON \"%s\" 10 3\nENDFIELD\n" close_x close_y mts_ui_text("close"))
                    )
                else
                    progn(
                        fprintf(port "FIELD btn_manage\nFLOC %d %d\nMENUBUTTON \"%s\" 14 3\nENDFIELD\n" close_x - 30 close_y mts_ui_text("manage_btn"))
                        fprintf(port "FIELD btn_import\nFLOC %d %d\nMENUBUTTON \"%s\" 12 3\nENDFIELD\n" close_x - 15 close_y mts_ui_text("import_btn"))
                        fprintf(port "FIELD btn_close\nFLOC %d %d\nMENUBUTTON \"%s\" 10 3\nENDFIELD\n" close_x close_y mts_ui_text("close"))
                    )
                )
                fprintf(port "ENDTILE\nENDFORM\n")
                close(port)
                t
            )
        else
            nil
        )
    )
)

defun( mts_form_initialize (form)
    let((class_popup subclass_popup)
        class_popup = mts_class_popup()
        unless(mts_glyph_find(_mts_symbol)
            when(boundp('_mts_glyph_data) && _mts_glyph_data
                _mts_symbol = car(car(_mts_glyph_data))
            )
        )
        unless(mts_class_param(_mts_layer_class)
            _mts_layer_class = mts_popup_first_value(class_popup)
            _mts_layer_subclass = ""
        )
        subclass_popup = mts_subclass_popup(_mts_layer_class)
        unless(mts_layer_exists(mts_layer_name())
            _mts_layer_subclass = mts_popup_first_value(subclass_popup)
        )
        axlFormBuildPopup(form "layer_class" class_popup)
        axlFormBuildPopup(form "layer_subclass" subclass_popup)
        axlFormSetField(form "layer_class" _mts_layer_class)
        axlFormSetField(form "layer_subclass" _mts_layer_subclass)
        axlFormSetField(form "height" _mts_height)
        axlFormSetField(form "rotation" _mts_rotation)
        axlFormSetField(form "mirror" _mts_mirror)
        axlFormSetField(form "inverse" _mts_inverse)
    )
)

/* ------------------------------------------------------------------ *
 * Import image -> outline glyph. A C# helper (MokaImageBridge.exe,
 * shipped beside the panel) rasterizes PNG/JPG/BMP/GIF/TIFF/SVG to the
 * same OUTLINE_V1 contour format as mooretronics_glyphs.il, so the new
 * glyph is placed by the existing engine for free. The exe is invoked
 * the same way as the stack-up bridge: via cmd, exit code checked.
 * ------------------------------------------------------------------ */
defvar(_mts_bridge_daemon_ready nil)
defvar(_mts_imp_last_auto_thr nil)

defun( mts_bridge_file ()
    strcat(_mts_install_dir "/MokaImageBridge.exe")
)

defun( mts_icon_dir ()
    strcat(_mts_install_dir "/icons")
)

defun( mts_bridge_daemon_dir ()
    strcat(mts_icon_dir() "/_moka_ipc")
)

defun( mts_to_int (value default_value)
    let((parsed)
        if(numberp(value) then
            round(value)
        else
            if(stringp(value) && (parsed = errset(atoi(value) nil)) && numberp(car(parsed)) then
                car(parsed)
            else
                default_value
            )
        )
    )
)

/* Poll until path exists or wall-clock advances by max_sec seconds (uses
   getCurrentTime() ticks so polling detects 2ms daemon replies immediately
   without 1-second sleep() stalls). */
defun( mts_wait_for_file (path max_sec)
    let((found ticks last_t cur_t iters)
        found = isFile(path)
        ticks = 0
        iters = 0
        last_t = getCurrentTime()
        while(!found && ticks < max_sec && iters < 200000
            iters = iters + 1
            found = isFile(path)
            when(!found && mod(iters 250) == 0
                cur_t = getCurrentTime()
                when(!equal(cur_t last_t)
                    last_t = cur_t
                    ticks = ticks + 1
                )
            )
        )
        found
    )
)

defun( mts_bridge_stop ()
    let((dir req_tmp req_file ready_file resp_file port)
        dir = mts_bridge_daemon_dir()
        ready_file = strcat(dir "/ready.txt")
        req_tmp = strcat(dir "/req.tmp")
        req_file = strcat(dir "/req.txt")
        resp_file = strcat(dir "/resp.txt")
        when(_mts_bridge_daemon_ready || isFile(ready_file)
            when(port = outfile(req_tmp)
                fprintf(port "QUIT\n")
                close(port)
                when(isFile(req_file) errset(deleteFile(req_file) nil))
                unless(car(errset(renameFile(req_tmp req_file) nil))
                    when(port = outfile(req_file)
                        fprintf(port "QUIT\n")
                        close(port)
                    )
                    when(isFile(req_tmp) errset(deleteFile(req_tmp) nil))
                )
            )
        )
        when(isFile(resp_file) errset(deleteFile(resp_file) nil))
        _mts_bridge_daemon_ready = nil
        t
    )
)

defun( mts_bridge_start (@optional wait_ready)
    let((bridge dir ready_file req_file resp_file cmd)
        bridge = mts_bridge_file()
        dir = mts_bridge_daemon_dir()
        ready_file = strcat(dir "/ready.txt")
        if(_mts_bridge_daemon_ready && isFile(ready_file) then
            t
        else
            if(!isFile(bridge) then
                nil
            else
                progn(
                    unless(isDir(dir) errset(createDir(dir) nil))
                    when(isDir(dir)
                        req_file = strcat(dir "/req.txt")
                        resp_file = strcat(dir "/resp.txt")
                        when(isFile(ready_file) errset(deleteFile(ready_file) nil))
                        when(isFile(req_file) errset(deleteFile(req_file) nil))
                        when(isFile(resp_file) errset(deleteFile(resp_file) nil))
                        cmd = sprintf(nil
                            "cmd /d /c start \"\" /b \"%s\" daemon \"%s\" <NUL >NUL 2>&1"
                            axlOSBackSlash(bridge)
                            axlOSBackSlash(dir))
                        errset(system(cmd) nil)
                        if(wait_ready then
                            progn(
                                _mts_bridge_daemon_ready = mts_wait_for_file(ready_file 4)
                                _mts_bridge_daemon_ready
                            )
                        else
                            progn(
                                _mts_bridge_daemon_ready = t
                                t
                            )
                        )
                    )
                )
            )
        )
    )
)

defun( mts_bridge_ipc_request (req_line timeout_sec)
    let((dir ready_file req_tmp req_file resp_file port line lines)
        dir = mts_bridge_daemon_dir()
        ready_file = strcat(dir "/ready.txt")
        req_tmp = strcat(dir "/req.tmp")
        req_file = strcat(dir "/req.txt")
        resp_file = strcat(dir "/resp.txt")
        unless(isFile(ready_file)
            if(_mts_bridge_daemon_ready then
                unless(mts_wait_for_file(ready_file 2)
                    _mts_bridge_daemon_ready = nil
                    mts_bridge_start(t)
                )
            else
                mts_bridge_start(t)
            )
        )
        if(!isFile(ready_file) then
            nil
        else
            progn(
                when(isFile(resp_file) errset(deleteFile(resp_file) nil))
                when(isFile(req_file) errset(deleteFile(req_file) nil))
                when(isFile(req_tmp) errset(deleteFile(req_tmp) nil))
                port = outfile(req_tmp)
                if(!port then
                    nil
                else
                    progn(
                        fprintf(port "%s\n" req_line)
                        close(port)
                        unless(car(errset(renameFile(req_tmp req_file) nil))
                            when(port = outfile(req_file)
                                fprintf(port "%s\n" req_line)
                                close(port)
                            )
                            when(isFile(req_tmp) errset(deleteFile(req_tmp) nil))
                        )
                        if(mts_wait_for_file(resp_file timeout_sec) then
                            progn(
                                line = nil
                                when(port = infile(resp_file)
                                    gets(line port)
                                    close(port)
                                )
                                when(isFile(resp_file) errset(deleteFile(resp_file) nil))
                                if(stringp(line) then
                                    progn(
                                        lines = parseString(line "\r\n")
                                        if(lines then car(lines) else nil)
                                    )
                                else
                                    nil
                                )
                            )
                        else
                            progn(
                                _mts_bridge_daemon_ready = nil
                                nil
                            )
                        )
                    )
                )
            )
        )
    )
)

defun( mts_bridge_auto_threshold (image_file log_file)
    let((bridge command result tmp thr port line)
        bridge = mts_bridge_file()
        thr = nil
        when(isFile(bridge)
            tmp = strcat(log_file ".thr")
            when(isFile(tmp) errset(deleteFile(tmp) nil))
            command = sprintf(
                nil
                "cmd /d /c \"\"%s\" autothr \"%s\" \"%s\" \"%s\"\""
                axlOSBackSlash(bridge)
                axlOSBackSlash(image_file)
                axlOSBackSlash(tmp)
                axlOSBackSlash(log_file)
            )
            result = errset(system(command) nil)
            when(result && numberp(car(result)) && car(result) == 0 && isFile(tmp)
                when(port = infile(tmp)
                    when(gets(line port)
                        thr = mts_to_int(line nil)
                    )
                    close(port)
                )
                errset(deleteFile(tmp) nil)
            )
        )
        if(thr && numberp(thr) then
            if(thr < 0 then 0 else if(thr > 255 then 255 else thr))
        else
            nil
        )
    )
)

defun( mts_bridge_run_preview (image_file threshold invert out_bmp log_file)
    let((bridge req resp parts code command result)
        _mts_imp_last_auto_thr = nil
        bridge = mts_bridge_file()
        if(!isFile(bridge) then
            progn(
                mts_put_msg(mts_ui_text("no_bridge"))
                nil
            )
        else
            progn(
                req = sprintf(nil "PREVIEW\t%s\t%d\t%d\t%s"
                    axlOSBackSlash(image_file)
                    threshold
                    if(invert then 1 else 0)
                    axlOSBackSlash(out_bmp))
                resp = mts_bridge_ipc_request(req 15)
                if(stringp(resp) then
                    progn(
                        parts = parseString(resp "\t")
                        if(parts && equal(car(parts) "OK") then
                            progn(
                                when(length(parts) >= 2
                                    _mts_imp_last_auto_thr = mts_to_int(nth(1 parts) nil)
                                )
                                0
                            )
                        else
                            1
                        )
                    )
                else
                    progn(
                        command = sprintf(
                            nil
                            "cmd /d /c \"\"%s\" preview \"%s\" %d %d \"%s\" \"%s\"\""
                            axlOSBackSlash(bridge)
                            axlOSBackSlash(image_file)
                            threshold
                            if(invert then 1 else 0)
                            axlOSBackSlash(out_bmp)
                            axlOSBackSlash(log_file)
                        )
                        result = errset(system(command) nil)
                        if(result && numberp(car(result)) then car(result) else nil)
                    )
                )
            )
        )
    )
)

defun( mts_bridge_run_commit (image_file threshold invert entry_il icon_lo icon_hi key label log_file)
    let((bridge req resp parts command result)
        bridge = mts_bridge_file()
        if(!isFile(bridge) then
            progn(
                mts_put_msg(mts_ui_text("no_bridge"))
                nil
            )
        else
            progn(
                req = sprintf(nil "COMMIT\t%s\t%d\t%d\t%s\t%s\t%s\t%s\t%s"
                    axlOSBackSlash(image_file)
                    threshold
                    if(invert then 1 else 0)
                    axlOSBackSlash(entry_il)
                    if(equal(icon_lo "-") then "-" else axlOSBackSlash(icon_lo))
                    if(equal(icon_hi "-") then "-" else axlOSBackSlash(icon_hi))
                    key
                    label)
                resp = mts_bridge_ipc_request(req 30)
                if(stringp(resp) then
                    progn(
                        parts = parseString(resp "\t")
                        parts && equal(car(parts) "OK") && isFile(entry_il)
                    )
                else
                    progn(
                        command = sprintf(
                            nil
                            "cmd /d /c \"\"%s\" commit \"%s\" %d %d \"%s\" \"%s\" \"%s\" \"%s\" \"%s\" \"%s\"\""
                            axlOSBackSlash(bridge)
                            axlOSBackSlash(image_file)
                            threshold
                            if(invert then 1 else 0)
                            axlOSBackSlash(entry_il)
                            if(equal(icon_lo "-") then "-" else axlOSBackSlash(icon_lo))
                            if(equal(icon_hi "-") then "-" else axlOSBackSlash(icon_hi))
                            key
                            label
                            axlOSBackSlash(log_file)
                        )
                        result = errset(system(command) nil)
                        result && numberp(car(result)) && car(result) == 0 && isFile(entry_il)
                    )
                )
            )
        )
    )
)

/* Structural validator for one glyph entry. An entry is
   list(key label (contour ...)) where each contour is
   list(parent depth ((x:y) ...)). Returns t only when fully well formed. */
defun( mts_glyph_entry_valid (entry)
    let((ok)
        ok = entry && listp(entry) && length(entry) >= 3 &&
             stringp(car(entry)) && stringp(cadr(entry)) &&
             listp(caddr(entry)) && !null(caddr(entry))
        if(ok then
            foreach(c caddr(entry)
                when(!(c && listp(c) && length(c) >= 3 &&
                       listp(nth(2 c)) && !null(nth(2 c)))
                    ok = nil
                )
            )
        )
        ok
    )
)

defun( mts_escape_il_str (value)
    let((text len idx ch out)
        text = if(stringp(value) then value else "")
        len = strlen(text)
        out = ""
        for(idx 1 len
            ch = substring(text idx 1)
            when(equal(ch "\\") || equal(ch "\"")
                out = strcat(out "\\")
            )
            out = strcat(out ch)
        )
        out
    )
)

/* Return the SKILL source text for one small entry, or nil if invalid. */
defun( mts_il_entry_text (entry)
    if(!mts_glyph_entry_valid(entry) then
        nil
    else
        let((text)
            text = sprintf(nil "list(\"%s\" \"%s\" list("
                mts_escape_il_str(car(entry))
                mts_escape_il_str(cadr(entry)))
            foreach(c caddr(entry)
                text = strcat(text sprintf(nil "list(%d %d list(" car(c) cadr(c)))
                foreach(pt nth(2 c)
                    text = strcat(text sprintf(nil "%g:%g " float(car(pt)) float(cadr(pt))))
                )
                text = strcat(text ")) ")
            )
            strcat(text "))")
        )
    )
)

defun( mts_write_user_symbols_stream (port)
    let((ok)
        ok = t
        fprintf(port "%s" ";; Moka Skill imported image glyphs - auto-generated, do not edit by hand.\n_mts_user_glyph_data = nil\n")
        foreach(entry _mts_user_glyph_data
            when(mts_glyph_entry_valid(entry)
                fprintf(port "_mts_user_glyph_data = append1(_mts_user_glyph_data list(\"%s\" \"%s\" list("
                    mts_escape_il_str(car(entry))
                    mts_escape_il_str(cadr(entry)))
                foreach(c caddr(entry)
                    fprintf(port "list(%d %d list(" car(c) cadr(c))
                    foreach(pt nth(2 c)
                        fprintf(port "%g:%g " float(car(pt)) float(cadr(pt)))
                    )
                    fprintf(port "%s" ")) ")
                )
                fprintf(port "%s" ")))\n")
            )
        )
        ok
    )
)

defun( mts_persist_user_symbols ()
    /* Stream directly to a temporary sidecar using %s format specifiers (immune
       to '%' in custom symbol names and O(N) in vertex count), flush + close,
       and atomically replace user_symbols.il. */
    let((final_file tmp_file port wrote_ok renamed)
        final_file = strcat(_mts_install_dir "/user_symbols.il")
        tmp_file = strcat(final_file ".tmp")
        port = outfile(tmp_file)
        if(!port then
            progn(
                port = outfile(final_file)
                if(!port then
                    nil
                else
                    progn(
                        wrote_ok = errset(mts_write_user_symbols_stream(port) nil)
                        errset(flush(port) nil)
                        close(port)
                        wrote_ok && car(wrote_ok)
                    )
                )
            )
        else
            progn(
                wrote_ok = errset(mts_write_user_symbols_stream(port) nil)
                errset(flush(port) nil)
                close(port)
                if(!(wrote_ok && car(wrote_ok)) then
                    progn(
                        when(isFile(tmp_file) errset(deleteFile(tmp_file) nil))
                        nil
                    )
                else
                    progn(
                        when(isFile(final_file) errset(deleteFile(final_file) nil))
                        renamed = errset(renameFile(tmp_file final_file) nil)
                        if(renamed && car(renamed) then
                            t
                        else
                            progn(
                                when(isFile(tmp_file) errset(deleteFile(tmp_file) nil))
                                port = outfile(final_file)
                                if(!port then
                                    nil
                                else
                                    progn(
                                        wrote_ok = errset(mts_write_user_symbols_stream(port) nil)
                                        errset(flush(port) nil)
                                        close(port)
                                        wrote_ok && car(wrote_ok)
                                    )
                                )
                            )
                        )
                    )
                )
            )
        )
    )
)

defun( mts_import_new_key ()
    let((key found)
        found = t
        while(found
            key = sprintf(nil "imp_%d%d" length(_mts_user_glyph_data) random(1000000))
            found = mts_glyph_find(key)
        )
        key
    )
)

defun( mts_user_label_exists (label)
    let((found)
        found = nil
        foreach(entry _mts_user_glyph_data
            when(equal(cadr(entry) label) found = t)
        )
        found
    )
)

defun( mts_unique_import_label (preferred)
    let((base cand seq)
        base = if(stringp(preferred) then buildString(parseString(preferred "\"\\\r\n\t") " ") else "")
        when(strlen(base) > 24
            base = substring(base 1 24)
        )
        if(strlen(base) == 0 then
            progn(
                seq = 1
                cand = sprintf(nil "import %d" seq)
                while(mts_user_label_exists(cand)
                    seq = seq + 1
                    cand = sprintf(nil "import %d" seq)
                )
                cand
            )
        else
            if(!mts_user_label_exists(base) then
                base
            else
                progn(
                    seq = 2
                    cand = sprintf(nil "%s_%d" base seq)
                    while(mts_user_label_exists(cand)
                        seq = seq + 1
                        cand = sprintf(nil "%s_%d" base seq)
                    )
                    cand
                )
            )
        )
    )
)

defun( mts_file_stem (file_path)
    let((norm parts base dot_parts)
        norm = if(stringp(file_path) then axlOSSlash(file_path) else "")
        parts = parseString(norm "/")
        base = if(parts then car(reverse(parts)) else "")
        dot_parts = parseString(base ".")
        if(length(dot_parts) > 1 then
            buildString(reverse(cdr(reverse(dot_parts))) ".")
        else
            base
        )
    )
)

defun( mts_slider_to_thr (pos)
    let((v)
        v = round(float(pos) * 2.55)
        if(v < 0 then 0 else if(v > 255 then 255 else v))
    )
)

defun( mts_thr_to_slider (thr)
    let((v)
        v = round(float(thr) / 2.55)
        if(v < 0 then 0 else if(v > 100 then 100 else v))
    )
)

defun( mts_imp_write_form (form_file preview_name)
    let((port)
        port = outfile(form_file)
        if(port then
            progn(
                fprintf(port "FILE_TYPE=FORM_DEFN VERSION=2\n")
                fprintf(port "FORM\nFIXED\nPORT 74 34\n")
                fprintf(port "HEADER \"%s\"\n" mts_ui_text("imp_title"))
                fprintf(port "TILE\n")
                fprintf(port "TEXT \"%s\"\nTLOC 2 1\nENDTEXT\n" mts_ui_text("imp_file"))
                fprintf(port "FIELD imp_file\nFLOC 2 3\nSTRFILLIN 52 260\nENDFIELD\n")
                fprintf(port "FIELD btn_browse\nFLOC 56 3\nMENUBUTTON \"%s\" 16 2\nENDFIELD\n" mts_ui_text("imp_browse"))
                fprintf(port "TEXT \"%s\"\nTLOC 2 6\nENDTEXT\n" mts_ui_text("imp_name"))
                fprintf(port "FIELD imp_name\nFLOC 14 6\nSTRFILLIN 40 48\nENDFIELD\n")
                fprintf(port "TEXT \"%s\"\nTLOC 2 9\nENDTEXT\n" mts_ui_text("imp_threshold"))
                fprintf(port "FIELD threshold_bar\nFLOC 14 8\nTRACKBAR 18 3\nMIN 0\nMAX 100\nENDFIELD\n")
                fprintf(port "FIELD threshold\nFLOC 34 9\nINTFILLIN 4 3\nMIN 0\nMAX 255\nENDFIELD\n")
                fprintf(port "FIELD invert\nFLOC 42 9\nCHECKLIST \"%s\"\nENDFIELD\n" mts_ui_text("imp_invert_short"))
                fprintf(port "GROUP \"%s\"\nGLOC 2 12\nGSIZE 50 18\nENDGROUP\n" mts_ui_text("imp_preview"))
                if(stringp(preview_name) && strlen(preview_name) > 0 then
                    fprintf(port "FIELD imp_preview\nTHUMBNAIL %s\nOPTIONS stretch\nFLOC 4 14\nFSIZE 46 15\nENDFIELD\n" preview_name)
                else
                    fprintf(port "FIELD imp_preview\nTHUMBNAIL\nOPTIONS stretch\nFLOC 4 14\nFSIZE 46 15\nENDFIELD\n")
                )
                fprintf(port "FIELD btn_preview\nFLOC 56 13\nMENUBUTTON \"%s\" 16 3\nENDFIELD\n" mts_ui_text("imp_preview"))
                fprintf(port "FIELD btn_place_now\nFLOC 56 17\nMENUBUTTON \"%s\" 16 3\nENDFIELD\n" mts_ui_text("imp_place_now"))
                fprintf(port "FIELD btn_save\nFLOC 56 21\nMENUBUTTON \"%s\" 16 3\nENDFIELD\n" mts_ui_text("imp_save"))
                fprintf(port "FIELD btn_cancel\nFLOC 56 25\nMENUBUTTON \"%s\" 16 3\nENDFIELD\n" mts_ui_text("imp_cancel"))
                fprintf(port "TEXT \"%s\"\nTLOC 2 31\nENDTEXT\n" mts_ui_text("imp_note"))
                fprintf(port "ENDTILE\nENDFORM\n")
                close(port)
                t
            )
        else
            nil
        )
    )
)

defun( mts_imp_store (form)
    let((raw)
        raw = axlFormGetField(form "imp_file")
        when(stringp(raw) _mts_imp_file = raw)
        raw = axlFormGetField(form "imp_name")
        when(stringp(raw) _mts_imp_name = raw)
        _mts_imp_threshold = mts_to_int(axlFormGetField(form "threshold") _mts_imp_threshold)
        _mts_imp_threshold = if(_mts_imp_threshold < 0 then 0
                                else if(_mts_imp_threshold > 255 then 255 else _mts_imp_threshold))
        _mts_imp_invert = if(axlFormGetField(form "invert") then t else nil)
    )
)

/* Render preview BMP via the persistent IPC bridge (or CLI fallback) and return
   the new preview filename (relative to mts_icon_dir()), or "" on failure. */
defun( mts_imp_render_preview_bmp ()
    let((preview_name out_bmp log_file code req_thr thr_file thr_port thr_line auto_v)
        preview_name = ""
        when(_mts_imp_file && isFile(_mts_imp_file)
            _mts_import_rev = _mts_import_rev + 1
            preview_name = strcat("mts_imp_preview_" sprintf(nil "%d" _mts_import_rev) ".bmp")
            out_bmp = strcat(mts_icon_dir() "/" preview_name)
            log_file = axlTempFile(t)
            req_thr = if(_mts_imp_auto_thr then -1 else _mts_imp_threshold)
            _mts_imp_auto_thr = nil
            code = mts_bridge_run_preview(_mts_imp_file req_thr _mts_imp_invert out_bmp log_file)
            when(isFile(log_file) errset(axlTempFileRemove(log_file) nil))
            when(req_thr < 0
                if(numberp(_mts_imp_last_auto_thr) then
                    _mts_imp_threshold = if(_mts_imp_last_auto_thr < 0 then 0
                        else if(_mts_imp_last_auto_thr > 255 then 255 else _mts_imp_last_auto_thr))
                else
                    progn(
                        thr_file = strcat(out_bmp ".thr")
                        when(isFile(thr_file)
                            when(thr_port = infile(thr_file)
                                when(gets(thr_line thr_port)
                                    auto_v = mts_to_int(thr_line nil)
                                    when(auto_v && numberp(auto_v)
                                        _mts_imp_threshold = if(auto_v < 0 then 0
                                            else if(auto_v > 255 then 255 else auto_v))
                                    )
                                )
                                close(thr_port)
                            )
                            errset(deleteFile(thr_file) nil)
                        )
                    )
                )
            )
            unless(code == 0 || code == nil
                mts_put_msg(mts_ui_text("empty_ink"))
            )
            when(_mts_imp_prev_bmp && _mts_imp_prev_bmp != out_bmp && isFile(_mts_imp_prev_bmp)
                errset(deleteFile(_mts_imp_prev_bmp) nil)
            )
            _mts_imp_prev_bmp = out_bmp
        )
        preview_name
    )
)

/* Update the already-open import dialog's preview THUMBNAIL in place without
   closing or recreating the window -- enables flicker-free live slider preview. */
defun( mts_imp_refresh_preview (form)
    let((preview_name)
        when(form && _mts_imp_file && isFile(_mts_imp_file)
            preview_name = mts_imp_render_preview_bmp()
            when(stringp(preview_name) && strlen(preview_name) > 0
                axlFormSetField(form "threshold" sprintf(nil "%d" _mts_imp_threshold))
                axlFormSetField(form "threshold_bar" mts_thr_to_slider(_mts_imp_threshold))
                axlFormSetField(form "imp_preview" preview_name)
            )
        )
        t
    )
)

/* Preview + (re)create the import dialog. Invoked only from general
   commands, never directly inside a form callback. */
defun( mts_imp_show ()
    let((preview_name form_file form)
        mts_register_bitmap_path()
        preview_name = mts_imp_render_preview_bmp()
        errset(axlFormClose(_mts_imp_form) nil)
        _mts_imp_form = nil
        form_file = axlTempFile(t)
        when(mts_imp_write_form(form_file preview_name)
            form = axlFormCreate(
                (gensym)
                form_file
                list("E" "OUT" "center")
                'mts_imp_callback
                t)
            when(isFile(form_file) errset(axlTempFileRemove(form_file) nil))
            if(form then
                progn(
                    _mts_imp_form = form
                    axlFormSetField(form "imp_file" _mts_imp_file)
                    axlFormSetField(form "imp_name" _mts_imp_name)
                    axlFormSetField(form "threshold" sprintf(nil "%d" _mts_imp_threshold))
                    axlFormSetField(form "threshold_bar" mts_thr_to_slider(_mts_imp_threshold))
                    axlFormSetField(form "invert" _mts_imp_invert)
                    axlFormDisplay(form)
                )
            else
                mts_put_msg("Unable to create the import dialog.")
            )
        )
        t
    )
)

defun( mts_imp_cleanup_preview ()
    when(_mts_imp_prev_bmp && isFile(_mts_imp_prev_bmp)
        errset(deleteFile(_mts_imp_prev_bmp) nil)
    )
    _mts_imp_prev_bmp = nil
)

defun( mts_imp_close ()
    when(_mts_imp_form errset(axlFormClose(_mts_imp_form) nil))
    _mts_imp_form = nil
    mts_imp_cleanup_preview()
    mts_bridge_stop()
)

defun( mts_imp_browse ()
    let((picked)
        picked = axlDMFileBrowse(
            nil
            t
            ?title mts_ui_text("imp_file")
            ?optFilters "Images (*.png *.jpg *.jpeg *.bmp *.gif *.tif *.tiff *.svg)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.svg|All files (*.*)|*.*"
        )
        when(stringp(picked) && strlen(picked) > 0
            _mts_imp_file = picked
            _mts_imp_name = mts_unique_import_label(mts_file_stem(picked))
            _mts_imp_auto_thr = t
            if(_mts_imp_form then
                progn(
                    axlFormSetField(_mts_imp_form "imp_file" _mts_imp_file)
                    axlFormSetField(_mts_imp_form "imp_name" _mts_imp_name)
                    mts_imp_refresh_preview(_mts_imp_form)
                )
            else
                mts_imp_show()
            )
        )
    )
)

/* Vectorize the selected image into a transient glyph and immediately launch
   interactive placement without saving to user_symbols.il or icons/. */
defun( mts_imp_place_now ()
    let((bridge entry_il log_file entry final_label error_message)
        if(!(_mts_imp_file && isFile(_mts_imp_file)) then
            mts_put_msg(mts_ui_text("pick_file_first"))
        else
            progn(
                bridge = mts_bridge_file()
                if(!isFile(bridge) then
                    mts_put_msg(mts_ui_text("no_bridge"))
                else
                    progn(
                        entry_il = axlTempFile(t)
                        log_file = axlTempFile(t)
                        when(isFile(log_file) errset(axlTempFileRemove(log_file) nil))
                        if(!mts_bridge_run_commit(
                               _mts_imp_file _mts_imp_threshold _mts_imp_invert
                               entry_il "-" "-"
                               "__tmp_import__" "import" log_file) then
                            progn(
                                mts_put_msg(mts_ui_text("empty_ink"))
                                when(isFile(entry_il) errset(axlTempFileRemove(entry_il) nil))
                                when(isFile(log_file) errset(axlTempFileRemove(log_file) nil))
                            )
                        else
                            progn(
                                errset(_mts_import_entry = nil)
                                errset(load(entry_il) nil)
                                when(isFile(entry_il) errset(axlTempFileRemove(entry_il) nil))
                                when(isFile(log_file) errset(axlTempFileRemove(log_file) nil))
                                entry = if(_mts_import_entry && listp(_mts_import_entry) then car(_mts_import_entry) else nil)
                                if(!(entry && stringp(car(entry)) && listp(caddr(entry)) && length(caddr(entry)) > 0) then
                                    mts_put_msg(mts_ui_text("empty_ink"))
                                else
                                    progn(
                                        final_label = if(strlen(_mts_imp_name) > 0 then _mts_imp_name else mts_file_stem(_mts_imp_file))
                                        when(strlen(final_label) == 0 final_label = "import")
                                        _mts_temp_glyph = list("__tmp_import__" final_label caddr(entry))
                                        _mts_symbol = "__tmp_import__"
                                        when(_mts_form mts_form_store(_mts_form))
                                        error_message = mts_validate_settings()
                                        if(error_message then
                                            mts_put_msg(error_message)
                                        else
                                            axlShellPost("mts_place")
                                        )
                                    )
                                )
                            )
                        )
                    )
                )
            )
        )
    )
)

defun( mts_imp_save ()
    /* NOTE: no `return` here -- Allegro SKILL rejects `return` outside a
       `prog`, so the flow is expressed as a nested if/else chain instead. */
    let((bridge key final_label icon_lo icon_hi entry_il log_file entry top_len car_ok cont_len)
        if(!(_mts_imp_file && isFile(_mts_imp_file)) then
            mts_put_msg(mts_ui_text("pick_file_first"))
        else
            progn(
                bridge = mts_bridge_file()
                if(!isFile(bridge) then
                    mts_put_msg(mts_ui_text("no_bridge"))
                else
                    progn(
                        /* The icon filename is derived from the entry's UNIQUE key
                           (never from the grid position). Index-based names collide
                           after a delete (indices shift) and Allegro keeps the bitmap
                           cached under the reused name, so a fresh import would show
                           the deleted one's picture. Key-based names are never reused. */
                        key = mts_import_new_key()
                        icon_lo = strcat(mts_icon_dir() "/moka_i_" key ".bmp")
                        icon_hi = strcat(mts_icon_dir() "/moka_i_" key "_h.bmp")
                        entry_il = axlTempFile(t)
                        log_file = axlTempFile(t)
                        when(isFile(log_file) errset(axlTempFileRemove(log_file) nil))
                        if(!mts_bridge_run_commit(
                               _mts_imp_file _mts_imp_threshold _mts_imp_invert
                               entry_il icon_lo icon_hi
                               key "import" log_file) then
                            progn(
                                mts_put_msg(mts_ui_text("empty_ink"))
                                when(isFile(entry_il) errset(axlTempFileRemove(entry_il) nil))
                            )
                        else
                            progn(
                                errset(_mts_import_entry = nil)
                                errset(load(entry_il) nil)
                                entry = if(_mts_import_entry && listp(_mts_import_entry) then car(_mts_import_entry) else nil)
                                if(!(entry && stringp(car(entry)) && listp(caddr(entry)) && length(caddr(entry)) > 0) then
                                    progn(
                                        /* Parse failed. Keep the temp file so the exact
                                           failing shape can be reported; print the stage. */
                                        top_len  = if(listp(_mts_import_entry) then length(_mts_import_entry) else -1)
                                        car_ok   = if(entry && stringp(car(entry)) then 1 else 0)
                                        cont_len = if(entry && listp(caddr(entry)) then length(caddr(entry)) else -1)
                                        mts_put_msg(sprintf(nil "%s%s (parse) carOK=%d contLen=%d"
                                            mts_ui_text("committed") entry_il car_ok cont_len))
                                    )
                                else
                                    progn(
                                        when(isFile(entry_il) errset(axlTempFileRemove(entry_il) nil))
                                        when(isFile(log_file) errset(axlTempFileRemove(log_file) nil))
                                        /* unique key + user/unique label, then add to the set */
                                        final_label = mts_unique_import_label(
                                            if(strlen(_mts_imp_name) > 0 then _mts_imp_name else mts_file_stem(_mts_imp_file)))
                                        entry = list(key final_label caddr(entry))
                                        _mts_glyph_data = append1(_mts_glyph_data entry)
                                        _mts_user_glyph_data = append1(_mts_user_glyph_data entry)
                                        errset(mts_persist_user_symbols() nil)
                                        mts_imp_close()
                                        mts_put_msg(strcat(mts_ui_text("saved") " - " final_label))
                                        /* rebuild main panel so the new cell shows immediately */
                                        when(_mts_form errset(axlFormClose(_mts_form) nil))
                                        _mts_form = nil
                                        mts_open_panel()
                                    )
                                )
                            )
                        )
                    )
                )
            )
        )
    )
)

defun( mts_imp_callback (form)
    let((val)
        if(form->doneState > 0 then
            mts_imp_close()
        else
            case(form->curField
                ("btn_browse"
                    progn(mts_imp_store(form) axlShellPost("moka_imp_browse")))
                ("btn_preview"
                    progn(
                        mts_imp_store(form)
                        mts_imp_refresh_preview(form)
                    ))
                ("btn_place_now"
                    progn(mts_imp_store(form) axlShellPost("moka_imp_place")))
                ("btn_save"
                    progn(mts_imp_store(form) axlShellPost("moka_imp_save")))
                ("btn_cancel" mts_imp_close())
                ("threshold_bar"
                    progn(
                        val = mts_to_int(form->curValue mts_thr_to_slider(_mts_imp_threshold))
                        _mts_imp_threshold = mts_slider_to_thr(val)
                        axlFormSetField(form "threshold" sprintf(nil "%d" _mts_imp_threshold))
                        mts_imp_refresh_preview(form)
                    ))
                ("threshold"
                    progn(
                        val = mts_to_int(form->curValue _mts_imp_threshold)
                        _mts_imp_threshold = if(val < 0 then 0 else if(val > 255 then 255 else val))
                        axlFormSetField(form "threshold_bar" mts_thr_to_slider(_mts_imp_threshold))
                        mts_imp_refresh_preview(form)
                    ))
                ("invert"
                    progn(
                        _mts_imp_invert = if(form->curValue then t else nil)
                        mts_imp_refresh_preview(form)
                    ))
                (t mts_imp_store(form))
            )
        )
        t
    )
)

defun( mts_imp_open_cmd ()
    _mts_imp_file = ""
    _mts_imp_name = ""
    _mts_imp_threshold = 128
    _mts_imp_invert = nil
    mts_imp_show()
    /* Pre-warm the persistent bridge worker right after displaying the dialog
       so file selection, slider drags, direct place, and save have zero cold-start. */
    mts_bridge_start()
    t
)

/* ------------------------------------------------------------------ *
 * Manage (delete) custom-imported symbols. Uses a scrollable multi-select
 * LIST paired with a live icon THUMBNAIL preview, Select All toggle, and
 * aligned Delete/Cancel actions so both small and large libraries stay clean.
 * ------------------------------------------------------------------ */
defvar(_mts_del_form nil)
defvar(_mts_del_keys nil)
defvar(_mts_del_labels nil)
defvar(_mts_del_all_sel nil)

defun( mts_glyph_list_without_keys (lst keys)
    let((out)
        out = nil
        foreach(entry lst
            unless(member(nth(0 entry) keys)
                out = append1(out entry)
            )
        )
        out
    )
)

/* Remove the icon bitmap files of deleted imports so the icons folder does not
   accumulate stale cache. Each import commit writes BOTH moka_i_<key>.bmp (lo)
   and moka_i_<key>_h.bmp (hi). deleteFile is wrapped in errset so an older SKILL
   build that lacks it degrades silently (leaves the file) instead of erroring. */
defun( mts_purge_icon_files (keys)
    let((dir base)
        when(keys
            dir = strcat(mts_icon_dir() "/")
            foreach(k keys
                foreach(sfx (list "" "_h")
                    base = strcat(dir "moka_i_" k sfx ".bmp")
                    when(isFile(base) errset(deleteFile(base) nil))
                )
            )
        )
        t
    )
)

defun( mts_del_write_form (form_file)
    let((port)
        port = outfile(form_file)
        if(!port then
            nil
        else
            progn(
                fprintf(port "FILE_TYPE=FORM_DEFN VERSION=2\n")
                fprintf(port "FORM\nFIXED\nPORT 62 23\n")
                fprintf(port "HEADER \"%s\"\n" mts_ui_text("del_title"))
                fprintf(port "TILE\n")
                fprintf(port "TEXT \"%s\"\nTLOC 2 1\nENDTEXT\n" mts_ui_text("del_hint_ms"))
                fprintf(port "GROUP \"%s\"\nGLOC 2 3\nGSIZE 28 15\nENDGROUP\n" mts_ui_text("del_list"))
                fprintf(port "FIELD del_list\nFLOC 4 5\nLIST \"\" 24 6\nOPTIONS multiselect\nENDFIELD\n")
                fprintf(port "GROUP \"%s\"\nGLOC 32 3\nGSIZE 28 15\nENDGROUP\n" mts_ui_text("del_preview"))
                fprintf(port "FIELD del_preview\nTHUMBNAIL\nFLOC 34 5\nFSIZE 24 10\nENDFIELD\n")
                fprintf(port "TEXT\nFLOC 34 16\nINFO del_sel_name 24\nENDTEXT\n")
                fprintf(port "FIELD btn_del_selall\nFLOC 2 19\nMENUBUTTON \"%s\" 12 3\nENDFIELD\n" mts_ui_text("del_sel_all"))
                fprintf(port "FIELD btn_del_confirm\nFLOC 32 19\nMENUBUTTON \"%s\" 14 3\nENDFIELD\n" mts_ui_text("del_confirm"))
                fprintf(port "FIELD btn_del_cancel\nFLOC 48 19\nMENUBUTTON \"%s\" 12 3\nENDFIELD\n" mts_ui_text("del_cancel"))
                fprintf(port "ENDTILE\nENDFORM\n")
                close(port)
                t
            )
        )
    )
)

defun( mts_del_update_preview (form idx)
    let((k icon_hi icon_lo icon lbl)
        when(form && numberp(idx) && idx >= 0 && idx < length(_mts_del_keys)
            k = nth(idx _mts_del_keys)
            lbl = nth(idx _mts_del_labels)
            icon_hi = strcat("moka_i_" k "_h.bmp")
            icon_lo = strcat("moka_i_" k ".bmp")
            icon = if(isFile(strcat(mts_icon_dir() "/" icon_hi)) then icon_hi
                      else if(isFile(strcat(mts_icon_dir() "/" icon_lo)) then icon_lo else nil))
            when(icon
                axlFormSetField(form "del_preview" icon)
            )
            axlFormSetField(form "del_sel_name" lbl)
        )
        t
    )
)

defun( mts_del_show ()
    let((form_file form lbl)
        if(!(_mts_user_glyph_data && length(_mts_user_glyph_data) > 0) then
            mts_put_msg(mts_ui_text("del_none"))
        else
            progn(
                mts_register_bitmap_path()
                _mts_del_keys = nil
                _mts_del_labels = nil
                _mts_del_all_sel = nil
                foreach(entry _mts_user_glyph_data
                    _mts_del_keys = append1(_mts_del_keys nth(0 entry))
                    _mts_del_labels = append1(_mts_del_labels mts_sanitize_form_label(cadr(entry)))
                )
                when(_mts_del_form errset(axlFormClose(_mts_del_form) nil))
                _mts_del_form = nil
                form_file = axlTempFile(t)
                if(mts_del_write_form(form_file) then
                    progn(
                        form = axlFormCreate((gensym) form_file
                            list("E" "OUT" "center") 'mts_del_callback t)
                        when(isFile(form_file) errset(axlTempFileRemove(form_file) nil))
                        if(form then
                            progn(
                                _mts_del_form = form
                                foreach(lbl _mts_del_labels
                                    axlFormListAddItem(form "del_list" lbl -1)
                                )
                                mts_del_update_preview(form 0)
                                axlFormDisplay(form)
                            )
                        else
                            mts_put_msg("Unable to create the manage dialog.")
                        )
                    )
                else
                    mts_put_msg("Unable to write the manage form definition.")
                )
            )
        )
        t
    )
)

defun( mts_del_callback (form)
    let((keys sel_items cnt idx)
        if(form->doneState > 0 then
            progn(
                errset(axlFormClose(form) nil)
                _mts_del_form = nil
            )
        else
            case(form->curField
                ("del_list"
                    mts_del_update_preview(form form->curValueInt))
                ("btn_del_selall"
                    progn(
                        _mts_del_all_sel = !_mts_del_all_sel
                        axlFormListSelAll(form "del_list" _mts_del_all_sel)
                    ))
                ("btn_del_cancel"
                    progn(errset(axlFormClose(form) nil) _mts_del_form = nil))
                ("btn_del_confirm"
                    progn(
                        sel_items = axlFormListGetSelItems(form "del_list")
                        keys = nil
                        when(sel_items && listp(sel_items)
                            idx = 0
                            foreach(lbl _mts_del_labels
                                when(member(lbl sel_items)
                                    keys = append1(keys nth(idx _mts_del_keys))
                                )
                                idx = idx + 1
                            )
                        )
                        if(keys then
                            progn(
                                mts_purge_icon_files(keys)
                                _mts_user_glyph_data = mts_glyph_list_without_keys(_mts_user_glyph_data keys)
                                _mts_glyph_data = mts_glyph_list_without_keys(_mts_glyph_data keys)
                                errset(mts_persist_user_symbols() nil)
                                cnt = length(keys)
                                errset(axlFormClose(form) nil)
                                _mts_del_form = nil
                                when(_mts_form errset(axlFormClose(_mts_form) nil))
                                _mts_form = nil
                                mts_open_panel()
                                mts_put_msg(strcat(mts_ui_text("del_done") " (" sprintf(nil "%d" cnt) ")"))
                            )
                        else
                            mts_put_msg(mts_ui_text("del_pick_one"))
                        )
                    )
                )
                (t nil)
            )
        )
        t
    )
)

defun( mts_del_cmd ()
    mts_del_show()
)

defun( mts_open_panel ()
    let((form_file form missing_icon)
        mts_init_defaults()
        missing_icon = mts_missing_icon()
        mts_register_bitmap_path()
        if(!boundp('_mts_glyph_data) || !_mts_glyph_data then
            mts_put_msg("Glyph data is unavailable; check the loader and install directory.")
        else
            if(missing_icon then
                mts_put_msg(sprintf(nil "Icon file not found: %s" missing_icon))
            else
              if(_mts_form then
                progn(
                    mts_form_initialize(_mts_form)
                    axlFormDisplay(_mts_form)
                )
            else
                progn(
                    form_file = axlTempFile(t)
                    if(mts_write_form(form_file) then
                        progn(
                            form = axlFormCreate(
                                (gensym)
                                form_file
                                list("E" "OUT" "center")
                                'mts_form_callback
                                t)
                            when(isFile(form_file)
                                errset(axlTempFileRemove(form_file) nil))
                            if(form then
                                progn(
                                    _mts_form = form
                                    mts_form_initialize(form)
                                    axlFormDisplay(form)
                                )
                            else
                                mts_put_msg("Unable to create the control panel.")
                            )
                        )
                    else
                        mts_put_msg("Unable to write the temporary form definition.")
                    )
                )
              )
        )
        )
        t
    )
)

when(isCallable('axlCmdRegister)
    axlCmdRegister("moka_symbols" 'mts_open_panel ?cmdType "general")
    axlCmdRegister("moka_imp_open" 'mts_imp_open_cmd ?cmdType "general")
    axlCmdRegister("moka_imp_show" 'mts_imp_show ?cmdType "general")
    axlCmdRegister("moka_imp_browse" 'mts_imp_browse ?cmdType "general")
    axlCmdRegister("moka_imp_place" 'mts_imp_place_now ?cmdType "general")
    axlCmdRegister("moka_imp_save" 'mts_imp_save ?cmdType "general")
    axlCmdRegister("moka_imp_del" 'mts_del_cmd ?cmdType "general")
    axlCmdRegister(
        "moka_symbols_place"
        'mts_place_cmd
        ?cmdType "interactive"
        ?doneCmd 'mts_place_done
        ?cancelCmd 'mts_place_cancel)
    /* Backward-compatible standalone command names. */
    axlCmdRegister("mts_symbols" 'mts_open_panel ?cmdType "general")
    axlCmdRegister("mooretronics_symbols" 'mts_open_panel ?cmdType "general")
    axlCmdRegister(
        "mts_place"
        'mts_place_cmd
        ?cmdType "interactive"
        ?doneCmd 'mts_place_done
        ?cancelCmd 'mts_place_cancel)
)

/* Startup self-heal: a sidecar written by an earlier (pre-fix) build could be
   truncated / parenthesis-unbalanced, which makes the Allegro reader emit
   "a '(' ... unclosed on EOF" warnings on every launch. Rewrite user_symbols.il
   canonically from the validated in-memory user set so the on-disk file is
   always well formed. Placed here (not in the loader block) because
   mts_persist_user_symbols / mts_glyph_entry_valid are defined below that block. */
when(_mts_user_file_present &&
     boundp('_mts_user_glyph_data) && listp(_mts_user_glyph_data)
    errset(mts_persist_user_symbols() nil)
)

