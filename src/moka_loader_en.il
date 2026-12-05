; Backward-compatible English menu entry point; delegates to unified moka_loader.il.
axlSetVariable("MOKA_MENU_LANG" "EN")
let((moka_dir main_loader)
    moka_dir = axlOSSlash(axlGetVariable("MOKA_INSTALL_DIR") || "D:/Moka_Skill")
    main_loader = strcat(moka_dir "/moka_loader.il")
    if(isFile(main_loader) then
        load(main_loader)
    else
        when(isFile("moka_loader.il")
            load("moka_loader.il")
        )
    )
)
