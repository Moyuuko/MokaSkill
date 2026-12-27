; Load this script by absolute path, retaining the filename try.il.
let((self root)
    self = get_filename(piport)
    root = substring(self 1 strlen(self)-6)
    cond(
        (!isFile(strcat(root "MokaFab.exe"))
            axlUIConfirm("Extract all files and load try.il by its full path."))
        (t
            load(strcat(root "moka_fabrication.il"))
            _mfab_helper = strcat(root "MokaFab.exe")
            axlMsgPut("MokaFab ready: moka_stackup_table / moka_fabrication")
        )
    )
)
