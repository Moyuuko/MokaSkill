; ============================================================================
; Allegro project log cleanup module for Moka Skill.
; Deletes only files ending in .log or ,<number> under the active project directory.
; ============================================================================

defvar(allegro_cleanup_version "1.3.6.1")
allegro_cleanup_version = if(boundp('MOKA_SKILL_VERSION) && stringp(MOKA_SKILL_VERSION) then MOKA_SKILL_VERSION else "1.3.6.1")
defvar(allegro_cleanup_excluded_dirs list(".git" ".svn" ".hg" "node_modules" "gerber" "output_files" "ibom"))
defvar(allegro_cleanup_max_depth 8)

defun( allegro_cleanup_trim_slash (path)
    let((norm len)
        norm = if(stringp(path) then axlOSSlash(path) else "")
        len = strlen(norm)
        while(len > 1 && equal(substring(norm len 1) "/") && !equal(substring(norm len - 1 2) ":/")
            norm = substring(norm 1 len - 1)
            len = strlen(norm)
        )
        norm
    )
)

defun( allegro_cleanup_drawing_dir ()
    let((res dname parts dir)
        dir = ""
        when(isCallable('axlGetDrawingName)
            res = errset(axlGetDrawingName() nil)
            dname = if(res && stringp(car(res)) then axlOSSlash(car(res)) else "")
            when(strlen(dname) > 0 && index(dname "/")
                parts = parseString(dname "/")
                when(length(parts) > 1
                    dir = buildString(reverse(cdr(reverse(parts))) "/")
                    when(equal(substring(dname 1 1) "/")
                        dir = strcat("/" dir)
                    )
                )
            )
        )
        if(strlen(dir) > 0 && isDir(dir) then allegro_cleanup_trim_slash(dir) else "")
    )
)

defun( allegro_cleanup_project_root ()
    let((root value cand)
        root = allegro_cleanup_drawing_dir()
        when(strlen(root) == 0
            value = errset(axlGetVariable("designPath") nil)
            cand = if(value && stringp(car(value)) then car(value) else "")
            /* Only accept designPath when it is a single concrete directory, not a search list. */
            when(strlen(cand) > 0 && !index(cand ";") && !equal(cand ".") && isDir(cand)
                root = allegro_cleanup_trim_slash(cand)
            )
        )
        when(strlen(root) == 0
            cand = getWorkingDir()
            when(stringp(cand) && strlen(cand) > 0 && isDir(cand)
                root = allegro_cleanup_trim_slash(cand)
            )
        )
        root
    )
)

defun( allegro_cleanup_unsafe_root_p (root)
    let((lower home userprof sysroot sys_prefix)
        lower = lowerCase(allegro_cleanup_trim_slash(root))
        home = lowerCase(allegro_cleanup_trim_slash(axlGetVariable("HOME") || ""))
        userprof = lowerCase(allegro_cleanup_trim_slash(getShellEnvVar("USERPROFILE") || ""))
        sysroot = lowerCase(allegro_cleanup_trim_slash(getShellEnvVar("SystemRoot") || "c:/windows"))
        sys_prefix = strcat(sysroot "/")
        strlen(lower) == 0 ||
        equal(lower "/") ||
        rexMatchp("^[a-z]:$" lower) ||
        rexMatchp("^[a-z]:/$" lower) ||
        (strlen(home) > 0 && equal(lower home)) ||
        (strlen(userprof) > 0 && equal(lower userprof)) ||
        (strlen(sysroot) > 0 && (equal(lower sysroot) || strncmp(lower sys_prefix strlen(sys_prefix)) == 0))
    )
)

defun( allegro_cleanup_candidate_p (name)
    let((lower_name)
        lower_name = lowerCase(name)
        rexMatchp("\\.log$" lower_name) || rexMatchp(",[0-9]+$" name)
    )
)

defun( allegro_cleanup_collect_into (directory acc depth)
    let((entries full_name entry)
        when(depth <= allegro_cleanup_max_depth
            entries = errset(getDirFiles(directory) nil)
            when(entries
                foreach(entry car(entries)
                    when(stringp(entry) && entry != "." && entry != ".."
                        full_name = strcat(directory "/" entry)
                        if(isDir(full_name) then
                            unless(member(lowerCase(entry) allegro_cleanup_excluded_dirs)
                                acc = allegro_cleanup_collect_into(full_name acc depth + 1)
                            )
                        else
                            when(isFile(full_name) && allegro_cleanup_candidate_p(entry)
                                acc = cons(full_name acc)
                            )
                        )
                    )
                )
            )
        )
        acc
    )
)

defun( allegro_cleanup_collect (directory)
    allegro_cleanup_collect_into(directory nil 0)
)

defun( allegro_cleanup_cmd ()
    let((root candidates answer removed failed path delete_result)
        root = allegro_cleanup_project_root()
        if(strlen(root) == 0 then
            axlMsgPut("Moka skill - Clean Project Logs: project directory is unavailable.")
        else if(allegro_cleanup_unsafe_root_p(root) then
            axlMsgPut(sprintf(nil "Moka skill - Clean Project Logs: refused to scan broad root directory (%s). Open a .brd project first." root))
        else
            candidates = allegro_cleanup_collect(root)
            if(length(candidates) == 0 then
                axlMsgPut(sprintf(nil "Moka skill - Clean Project Logs: no .log or ,number files under %s" root))
            else
                axlMsgPut(sprintf(nil "Moka skill - Clean Project Logs: found %d file(s) under %s" length(candidates) root))
                foreach(path reverse(candidates)
                    axlMsgPut(sprintf(nil "  %s" path))
                )
                answer = axlUIYesNo(
                    sprintf(nil "Delete %d .log / ,number file(s) under:\n%s" length(candidates) root)
                    "Moka skill - Clean Project Logs"
                    'no)
                if(answer then
                    removed = 0
                    failed = 0
                    foreach(path candidates
                        delete_result = errset(deleteFile(path) nil)
                        if(delete_result && car(delete_result) then
                            removed = removed + 1
                        else
                            failed = failed + 1
                            axlMsgPut(sprintf(nil "Moka skill - Clean Project Logs: could not delete %s" path))
                        )
                    )
                    axlMsgPut(sprintf(nil "Moka skill - Clean Project Logs: deleted %d, failed %d" removed failed))
                else
                    axlMsgPut("Moka skill - Clean Project Logs: cancelled.")
                )
            )
        )
        )
    )
)

axlCmdRegister("moka_clean_logs" 'allegro_cleanup_cmd ?cmdType "general")
