defvar(MOKA_SKILL_VERSION "1.3.6.1")
MOKA_SKILL_VERSION = "1.3.6.1"

let((moka_dir menu_lang)
    ; 获取当前插件安装目录
    moka_dir = axlGetVariable("MOKA_INSTALL_DIR")
    if(!stringp(moka_dir) || strlen(moka_dir) == 0 then
        moka_dir = "D:/Moka_Skill"
    )
    moka_dir = axlOSSlash(moka_dir)

    menu_lang = axlGetVariable("MOKA_MENU_LANG")
    unless(stringp(menu_lang) && strlen(menu_lang) > 0
        menu_lang = "ZH_CN"
    )

    axlSetVariable("MOKA_INSTALL_DIR" moka_dir)
    axlSetVariable("MOKA_MENU_LANG" upperCase(menu_lang))
    axlSetVariable("MOKA_UI_LANGUAGE" "ZH_CN")

    ; 将插件目录加入 SKILL 搜索路径
    unless(member(moka_dir getSkillPath())
        setSkillPath(cons(moka_dir getSkillPath()))
    )
)

defvar(_moka_menu_registered nil)

defun( moka_menu_items_zh ()
    '(
        (popup "&Moka skill")
        ("&\311\317\322\273\262\343" "moka_prev")
        ("&\317\302\322\273\262\343" "moka_next")
        ("&\265\245\262\343\040\057\040\266\340\262\343\317\324\312\276" "moka_all")
        ("&\304\243\312\275\307\320\273\273" "moka_mode")
        ("&\307\320\273\273\271\375\277\327" "moka_via")
        ("&\320\336\270\304\265\261\307\260\317\337\277\355" "moka_width")
        ("&\266\324\306\353\271\244\276\337\056\056\056" "moka_align")
        ("&\327\337\317\337\265\310\274\344\276\340\056\056\056" "moka_spread_between_clines")
        ("&\273\273\040\120\151\156\056\056\056" "moka_pin_swap")
        ("&\267\264\272\270\305\314\056\056\056" "moka_dp_antipad")
        ("&PCB\040\261\352\312\266\056\056\056" "moka_symbols")
        ("&\270\262\315\255\271\244\276\337\056\056\056" "moka_copper_corner")
        ("&\322\273\274\374\270\262\315\255" "moka_quick_copper")
        ("&\316\273\272\305\271\244\276\337\056\056\056" "moka_refdes")
        ("&\265\376\262\343\040\057\040\327\350\277\271\056\056\056" "moka_stackup_impedance")
        (popup "\326\306\260\345\313\265\303\367")
            ("\315\352\325\373\326\306\260\345\313\265\303\367..." "moka_fabrication")
            ("\274\323\271\244\322\252\307\363..." "moka_fab_notes")
            ("\265\376\262\343\261\355..." "moka_stackup_table")
            ("\327\350\277\271\261\355..." "moka_impedance_table")
        (end)
        ("\275\273\273\245\312\275BOM" "moka_ibom_config")
        ("\307\345\300\355\271\244\263\314\310\325\326\276\056\056\056" "moka_clean_logs")
        (separator)
        ("&\327\337\317\337\267\326\316\366" "moka_ta")
        (separator)
        ("&\262\343\311\350\326\303\056\056\056" "mokaskill")
        (separator)
        ("&\120\103\102\040\320\305\317\242" "moka_info")
    )
)

defun( moka_menu_items_en ()
    '(
        (popup "&Moka skill")
        ("&Previous Layer" "moka_prev")
        ("&Next Layer" "moka_next")
        ("Single / &Multi-Layer Display" "moka_all")
        ("Mode &Toggle" "moka_mode")
        ("&Via Toggle" "moka_via")
        ("Change Current Line &Width" "moka_width")
        ("&Alignment Tools..." "moka_align")
        ("Spread Between &Clines..." "moka_spread_between_clines")
        ("Pin &Swap..." "moka_pin_swap")
        ("Anti-Pa&d..." "moka_dp_antipad")
        ("PCB S&ymbols..." "moka_symbols")
        ("Copper &Tools..." "moka_copper_corner")
        ("&Quick Copper" "moka_quick_copper")
        ("RefDes T&ools..." "moka_refdes")
        ("Stackup / &Impedance..." "moka_stackup_impedance")
        (popup "Fabrication Instructions")
            ("Complete Instructions..." "moka_fabrication")
            ("Fabrication Notes..." "moka_fab_notes")
            ("Layer Stackup..." "moka_stackup_table")
            ("Impedance Table..." "moka_impedance_table")
        (end)
        ("Interactive &BOM..." "moka_ibom_config")
        ("Clean Project &Logs..." "moka_clean_logs")
        (separator)
        ("T&race Analysis" "moka_ta")
        (separator)
        ("&Layer Settings..." "mokaskill")
        (separator)
        ("PCB Information" "moka_info")
    )
)

defun( moka_register_menu ()
    let((menu_lang menu_items result)
        menu_lang = axlGetVariable("MOKA_MENU_LANG")
        menu_items = if(stringp(menu_lang) && equal(upperCase(menu_lang) "EN")
                        then moka_menu_items_en()
                        else moka_menu_items_zh())

        when(!_moka_menu_registered && isCallable('axlUIMenuRegister)
            result = errset(axlUIMenuRegister(-1 menu_items) t)
            when(result && car(result)
                _moka_menu_registered = t
            )
        )
    )
)

; 所有功能模块均以明文 SKILL 源码安装和加载。
foreach(mod_file '(
    "moka_core.il"
    "align_tools.il"
    "spread_between_clines.il"
    "pin_swap.il"
    "dp_antipad.il"
    "moka_copper_corner.il"
    "stackup_impedance.il"
    "moka_fabrication.il"
    "moka_cn_text.il"
    "moka_interactive_bom.il"
    "allegro_cleanup.il"
)
    when(isFile(mod_file)
        load(mod_file)
    )
)

; Mooretronics Symbols 作为 MokaSkill 内置模块加载，资源保留在独立子目录。
let((moka_dir mts_dir mts_file)
    moka_dir = axlOSSlash(axlGetVariable("MOKA_INSTALL_DIR"))
    mts_dir = strcat(moka_dir "/mooretronics-symbols")
    mts_file = strcat(mts_dir "/mooretronics_symbols.il")
    when(isFile(mts_file)
        axlSetVariable("MTS_INSTALL_DIR" mts_dir)
        unless(member(mts_dir getSkillPath())
            setSkillPath(cons(mts_dir getSkillPath()))
        )
        load(mts_file)
    )
)

errset(moka_register_menu() t)
