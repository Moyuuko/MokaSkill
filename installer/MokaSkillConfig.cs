using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal static class MokaSkillConfig
{
    private const string EnvBegin = "# >>> Moka Skill managed block >>>";
    private const string EnvEnd = "# <<< Moka Skill managed block <<<";
    private const string IlBegin = "; >>> Moka Skill managed block >>>";
    private const string IlEnd = "; <<< Moka Skill managed block <<<";
    private const string StateFile = "install-state.txt";
    private const string DefaultEnvTemplate = "moka.default.env";
    // Allegro owns and regenerates this region of pcbenv/env; our block must stay above it.
    private const string UserPreferencesMarker = "User Preferences section";

    private static readonly string[] FallbackMokaEnvLines =
    {
        "# Moka Skill shortcuts",
        "alias F11 moka_ta",
        "alias F12 mokaskill",
        "alias minfo moka_info",
        "alias malign moka_align",
        "alias aa moka_align",
        "alias msbc moka_spread_between_clines",
        "alias mpinswap moka_pin_swap",
        "alias ps moka_pin_swap",
        "alias mdpa moka_dp_antipad",
        "alias msymbols moka_symbols",
        "alias mplace moka_symbols_place",
        "alias mcopper moka_copper_corner",
        "alias mqc moka_quick_copper",
        "alias msi moka_stackup_impedance",
        "alias mibom moka_ibom",
        "alias mibomcfg moka_ibom_config",
        "alias mclean moka_clean_logs",
        "alias malleft moka_al_left",
        "alias al moka_al_left",
        "alias malright moka_al_right",
        "alias ar moka_al_right",
        "alias maltop moka_al_top",
        "alias at moka_al_top",
        "alias malbot moka_al_bottom",
        "alias ab moka_al_bottom",
        "alias malhc moka_al_hcenter",
        "alias ac moka_al_hcenter",
        "alias malvc moka_al_vcenter",
        "alias av moka_al_vcenter",
        "alias malhd moka_al_hdist",
        "alias ad moka_al_hdist",
        "alias malvd moka_al_vdist",
        "alias as moka_al_vdist",
        "alias malgrid moka_al_grid",
        "alias maldrag moka_al_drag",
        "funckey Z moka_prev",
        "funckey X moka_next",
        "funckey S moka_all",
        "funckey B moka_mode",
        "funckey V moka_via",
        "funckey W moka_width",
        "funckey D moka_quick_copper"
    };

    private static int Main(string[] args)
    {
        try
        {
            if ((args.Length == 3 || args.Length == 4) && Same(args[0], "install"))
            {
                string menuLang = args.Length == 4 ? args[3] : "ZH_CN";
                Install(args[1], args[2], menuLang);
                return 0;
            }
            if (args.Length == 2 && Same(args[0], "uninstall"))
            {
                Uninstall(args[1]);
                return 0;
            }
            if ((args.Length == 1 || args.Length == 2) && Same(args[0], "self-test"))
            {
                SelfTest(args.Length == 2 ? args[1] : null);
                return 0;
            }

            Console.Error.WriteLine("Usage: MokaSkillConfig install <install-dir> <SPB_Data-HOME> [ZH_CN|EN]");
            Console.Error.WriteLine("       MokaSkillConfig uninstall <install-dir>");
            Console.Error.WriteLine("       MokaSkillConfig self-test [source-moka.env]");
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Moka Skill configuration failed: " + ex.Message);
            return 1;
        }
    }

    private static void Install(string installDir, string homeDir, string menuLang)
    {
        installDir = FullPath(installDir);
        homeDir = FullPath(homeDir);
        string normalizedLang = Same(menuLang, "EN") || Same(menuLang, "english") ? "EN" : "ZH_CN";

        // If reinstalling into a different SPB_Data HOME, clean up the old managed blocks first.
        string statePath = Path.Combine(installDir, StateFile);
        if (File.Exists(statePath))
        {
            string previousHome = File.ReadAllText(statePath, Encoding.UTF8).Trim();
            if (previousHome.Length > 0)
            {
                try
                {
                    string prevFull = FullPath(previousHome);
                    if (!Same(prevFull, homeDir))
                    {
                        RemoveHomeConfiguration(prevFull, installDir);
                    }
                }
                catch { }
            }
        }

        string pcbenvDir = Path.Combine(homeDir, "pcbenv");
        Directory.CreateDirectory(installDir);
        Directory.CreateDirectory(pcbenvDir);

        EnsureMokaEnv(Path.Combine(installDir, "moka.env"), installDir);

        string skillPath = installDir.Replace('\\', '/').Replace("\"", "\\\"");
        ConfigureEnvFile(
            Path.Combine(pcbenvDir, "env"),
            new[] { "source \"" + skillPath + "/moka.env\"" },
            installDir);

        ConfigureFile(
            Path.Combine(pcbenvDir, "allegro.ilinit"),
            IlBegin,
            IlEnd,
            new[]
            {
                "axlSetVariable(\"MOKA_INSTALL_DIR\" \"" + skillPath + "\")",
                "axlSetVariable(\"MOKA_MENU_LANG\" \"" + normalizedLang + "\")",
                "setSkillPath(cons(\"" + skillPath + "\" getSkillPath()))",
                "load(\"moka_loader.il\")"
            },
            delegate(string line) { return IsLegacyIlinitLine(line, installDir); },
            null);

        File.WriteAllText(statePath, homeDir + Environment.NewLine, new UTF8Encoding(false));
        Console.WriteLine("Configured Moka Skill for " + pcbenvDir);
    }

    private static void Uninstall(string installDir)
    {
        installDir = FullPath(installDir);
        string statePath = Path.Combine(installDir, StateFile);
        if (!File.Exists(statePath))
        {
            Console.WriteLine("No install state found; external Allegro configuration was not changed.");
            return;
        }

        string homeDir = File.ReadAllText(statePath, Encoding.UTF8).Trim();
        if (homeDir.Length == 0) return;
        RemoveHomeConfiguration(homeDir, installDir);

        Console.WriteLine("Removed Moka Skill configuration from " + Path.Combine(homeDir, "pcbenv"));
    }

    private static void RemoveHomeConfiguration(string homeDir, string installDir)
    {
        string pcbenvDir = Path.Combine(homeDir, "pcbenv");
        RemoveConfiguration(
            Path.Combine(pcbenvDir, "env"), EnvBegin, EnvEnd,
            delegate(string line) { return IsLegacyEnvLine(line, installDir); },
            true);
        RemoveConfiguration(
            Path.Combine(pcbenvDir, "allegro.ilinit"), IlBegin, IlEnd,
            delegate(string line) { return IsLegacyIlinitLine(line, installDir); },
            true);
    }

    private static IEnumerable<string> LoadRequiredEnvLines(string installDir)
    {
        string templatePath = Path.Combine(installDir, DefaultEnvTemplate);
        if (File.Exists(templatePath))
        {
            List<string> fromTemplate = ReadLines(templatePath);
            if (fromTemplate.Count > 0) return fromTemplate;
        }
        return FallbackMokaEnvLines;
    }

    private static void EnsureMokaEnv(string path, string installDir)
    {
        List<string> lines = ReadLines(path);
        int oldLineCount = lines.Count;
        // Legacy releases replaced BMPPATH with our icon directory.  That removes
        // Allegro's own toolbar images.  The symbols panel now appends its path
        // at runtime, after reading the complete existing search path.
        lines.RemoveAll(delegate(string line)
        {
            string value = line.Trim().Replace('\\', '/');
            return (value.StartsWith("set bitmappath", StringComparison.OrdinalIgnoreCase) ||
                    value.StartsWith("set bmppath", StringComparison.OrdinalIgnoreCase)) &&
                value.IndexOf("/mooretronics-symbols/icons", StringComparison.OrdinalIgnoreCase) >= 0;
        });
        var normalized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines) normalized.Add(Normalize(line));

        bool changed = !File.Exists(path) || lines.Count != oldLineCount;
        foreach (string required in LoadRequiredEnvLines(installDir))
        {
            string trimmed = required.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal) || normalized.Contains(Normalize(trimmed)))
                continue;
            if (lines.Count > 0 && String.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.RemoveAt(lines.Count - 1);
            lines.Add(trimmed);
            normalized.Add(Normalize(trimmed));
            changed = true;
        }
        if (changed) WriteLines(path, lines, Encoding.ASCII);
    }

    private static int FindTelenvIndex(List<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
            if (Regex.IsMatch(trimmed, "^source\\s+.*TELENV\\b", RegexOptions.IgnoreCase))
                return i;
        }
        return -1;
    }

    private static void ConfigureEnvFile(string path, IEnumerable<string> managedLines, string installDir)
    {
        // Never emit a UTF-8 BOM in pcbenv/env: Allegro's legacy env parser treats BOM bytes
        // on line 1 as part of the command name and fails to execute `source $TELENV`.
        Encoding encoding = DetectBomlessEncoding(path);
        List<string> lines = StripManagedAndLegacy(
            ReadLines(path), EnvBegin, EnvEnd,
            delegate(string line) { return IsLegacyEnvLine(line, installDir); });

        // Every user pcbenv/env in Allegro MUST source $TELENV first so system paths
        // (SMIPATH / allegro_smi_modules.txt, FORM_PATH, MENUPATH) are initialized.
        // Seed `source $TELENV` when creating a new env file OR repairing one that lacked it.
        int telenvAt = FindTelenvIndex(lines);
        if (telenvAt < 0)
        {
            lines.Insert(0, "source $TELENV");
            if (lines.Count > 1 && !String.IsNullOrWhiteSpace(lines[1]))
                lines.Insert(1, String.Empty);
            telenvAt = 0;
        }

        var block = new List<string>();
        block.Add(EnvBegin);
        block.AddRange(managedLines);
        block.Add(EnvEnd);

        // Place our block AFTER `source $TELENV` (so $TELENV defaults do not clobber our
        // shortcuts) and BEFORE `### User Preferences section` (which Allegro overwrites).
        int prefsAt = FindInsertIndex(lines, UserPreferencesMarker);
        if (prefsAt >= 0 && prefsAt > telenvAt)
        {
            int insertAt = prefsAt;
            while (insertAt > telenvAt + 1 && String.IsNullOrWhiteSpace(lines[insertAt - 1]))
                insertAt--;
            if (insertAt == telenvAt + 1)
            {
                lines.Insert(insertAt, String.Empty);
                insertAt++;
            }
            lines.InsertRange(insertAt, block);
            lines.Insert(insertAt + block.Count, String.Empty);
        }
        else
        {
            TrimTrailingBlankLines(lines);
            if (lines.Count > 0) lines.Add(String.Empty);
            lines.AddRange(block);
        }

        CollapseBlankLines(lines);
        WriteLines(path, lines, encoding);
    }

    private static void ConfigureFile(
        string path, string beginMarker, string endMarker, IEnumerable<string> managedLines,
        Predicate<string> removeLegacy, string insertBeforeMarker)
    {
        Encoding encoding = DetectBomlessEncoding(path);
        List<string> lines = StripManagedAndLegacy(ReadLines(path), beginMarker, endMarker, removeLegacy);
        var block = new List<string>();
        block.Add(beginMarker);
        block.AddRange(managedLines);
        block.Add(endMarker);

        int at = insertBeforeMarker == null ? -1 : FindInsertIndex(lines, insertBeforeMarker);
        if (at >= 0)
        {
            // Insert into the user-owned zone that Allegro does not regenerate.
            while (at > 0 && String.IsNullOrWhiteSpace(lines[at - 1])) at--;
            lines.InsertRange(at, block);
            lines.Insert(at + block.Count, String.Empty);
        }
        else
        {
            TrimTrailingBlankLines(lines);
            if (lines.Count > 0) lines.Add(String.Empty);
            lines.AddRange(block);
        }
        WriteLines(path, lines, encoding);
    }

    private static int FindInsertIndex(List<string> lines, string marker)
    {
        for (int i = 0; i < lines.Count; i++)
            if (lines[i].IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) return i;
        return -1;
    }

    private static void RemoveConfiguration(
        string path, string beginMarker, string endMarker, Predicate<string> removeLegacy,
        bool deleteIfEmpty)
    {
        if (!File.Exists(path)) return;
        Encoding encoding = DetectBomlessEncoding(path);
        List<string> original = ReadLines(path);
        List<string> clean = StripManagedAndLegacy(original, beginMarker, endMarker, removeLegacy);
        TrimTrailingBlankLines(clean);
        if (clean.Count == 0 && deleteIfEmpty)
        {
            // Never leave an empty 0-byte pcbenv/env behind (an empty env without
            // `source $TELENV` prevents Allegro from initializing allegro_smi_modules.txt).
            File.Delete(path);
            return;
        }
        if (!SameLines(original, clean)) WriteLines(path, clean, encoding);
    }

    private static List<string> StripManagedAndLegacy(
        List<string> input, string beginMarker, string endMarker, Predicate<string> removeLegacy)
    {
        var result = new List<string>();
        bool inBlock = false;
        foreach (string line in input)
        {
            if (line.Trim().Equals(beginMarker, StringComparison.OrdinalIgnoreCase))
            {
                inBlock = true;
                continue;
            }
            if (inBlock)
            {
                if (line.Trim().Equals(endMarker, StringComparison.OrdinalIgnoreCase)) inBlock = false;
                continue;
            }
            if (!removeLegacy(line)) result.Add(line);
        }
        CollapseBlankLines(result);
        return result;
    }

    private static bool IsLegacyEnvLine(string line, string installDir)
    {
        string value = line.Trim();
        if (value.IndexOf("Moka Skill Native Sourcing", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (Regex.IsMatch(value, "^source\\s+\\\"?[^\\\"]*moka\\.env\\\"?\\s*$", RegexOptions.IgnoreCase)) return true;
        if (value.IndexOf("MENUPATH", StringComparison.OrdinalIgnoreCase) >= 0 &&
            (value.IndexOf("Moka_Skill", StringComparison.OrdinalIgnoreCase) >= 0 || ContainsPath(value, installDir))) return true;
        return false;
    }

    private static bool IsLegacyIlinitLine(string line, string installDir)
    {
        string value = line.Trim();
        if (value.IndexOf("Moka Skill startup", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (value.IndexOf("MOKA_INSTALL_DIR", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (value.IndexOf("MOKA_MENU_LANG", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (Regex.IsMatch(value, "load\\(\\\"moka_(?:loader|core)\\.il[e]?\\\"", RegexOptions.IgnoreCase)) return true;
        if (value.IndexOf("setSkillPath", StringComparison.OrdinalIgnoreCase) >= 0 &&
            (value.IndexOf("Moka_Skill", StringComparison.OrdinalIgnoreCase) >= 0 || ContainsPath(value, installDir))) return true;
        return false;
    }

    private static bool ContainsPath(string line, string path)
    {
        string slash = path.Replace('\\', '/');
        return line.IndexOf(path, StringComparison.OrdinalIgnoreCase) >= 0 ||
               line.Replace('\\', '/').IndexOf(slash, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static List<string> ReadLines(string path)
    {
        return File.Exists(path)
            ? new List<string>(File.ReadAllLines(path, DetectEncoding(path)))
            : new List<string>();
    }

    private static Encoding DetectBomlessEncoding(string path)
    {
        Encoding detected = DetectEncoding(path);
        if (detected is UTF8Encoding) return new UTF8Encoding(false);
        return detected;
    }

    private static Encoding DetectEncoding(string path)
    {
        if (!File.Exists(path)) return Encoding.Default;
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return new UTF8Encoding(true);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return new UnicodeEncoding(false, true);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return new UnicodeEncoding(true, true);
        try
        {
            new UTF8Encoding(false, true).GetString(bytes);
            foreach (byte b in bytes) if (b >= 0x80) return new UTF8Encoding(false);
        }
        catch (DecoderFallbackException) { }
        return Encoding.Default;
    }

    private static void WriteLines(string path, List<string> lines, Encoding encoding)
    {
        string parent = Path.GetDirectoryName(path);
        if (!String.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        string content = lines.Count == 0 ? String.Empty : String.Join("\r\n", lines.ToArray()) + "\r\n";
        File.WriteAllText(path, content, encoding);
    }

    private static void CollapseBlankLines(List<string> lines)
    {
        for (int i = lines.Count - 1; i > 0; i--)
            if (String.IsNullOrWhiteSpace(lines[i]) && String.IsNullOrWhiteSpace(lines[i - 1])) lines.RemoveAt(i);
    }

    private static void TrimTrailingBlankLines(List<string> lines)
    {
        while (lines.Count > 0 && String.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.RemoveAt(lines.Count - 1);
    }

    private static bool SameLines(List<string> left, List<string> right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++) if (!String.Equals(left[i], right[i], StringComparison.Ordinal)) return false;
        return true;
    }

    private static string Normalize(string value)
    {
        return Regex.Replace(value.Trim(), "\\s+", " ");
    }

    private static string FullPath(string value)
    {
        if (String.IsNullOrWhiteSpace(value)) throw new ArgumentException("A required path is empty.");
        return Path.GetFullPath(value.Trim());
    }

    private static bool Same(string left, string right)
    {
        return String.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static void VerifyEnvSync(string sourceEnvPath)
    {
        if (String.IsNullOrEmpty(sourceEnvPath)) return;
        if (!File.Exists(sourceEnvPath))
            throw new Exception("Source moka.env not found for sync verification: " + sourceEnvPath);

        var fileSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in ReadLines(sourceEnvPath))
        {
            string t = Normalize(line);
            if (t.Length > 0 && !t.StartsWith("#", StringComparison.Ordinal)) fileSet.Add(t);
        }
        var fallbackSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in FallbackMokaEnvLines)
        {
            string t = Normalize(line);
            if (t.Length > 0 && !t.StartsWith("#", StringComparison.Ordinal)) fallbackSet.Add(t);
        }
        if (!fileSet.SetEquals(fallbackSet))
            throw new Exception("src/moka.env and MokaSkillConfig.FallbackMokaEnvLines are out of sync.");
    }

    private static void SelfTest(string sourceEnvPath)
    {
        VerifyEnvSync(sourceEnvPath);

        string root = Path.Combine(Path.GetTempPath(), "MokaSkillConfigTest-" + Guid.NewGuid().ToString("N"));
        string app = Path.Combine(root, "Moka Skill");
        string homeFresh = Path.Combine(root, "SPB_Data_Fresh");
        string home = Path.Combine(root, "SPB_Data");
        string home2 = Path.Combine(root, "SPB_Data_Moved");
        try
        {
            // 1. Brand-new SPB_Data where pcbenv/env does not exist at all:
            //    Setup must seed `source $TELENV` as the first line so Allegro can
            //    find allegro_smi_modules.txt on startup.
            Directory.CreateDirectory(app);
            Install(app, homeFresh, "ZH_CN");
            string freshEnvPath = Path.Combine(homeFresh, "pcbenv", "env");
            string freshEnv = File.ReadAllText(freshEnvPath);
            byte[] freshBytes = File.ReadAllBytes(freshEnvPath);
            if (freshBytes.Length >= 3 && freshBytes[0] == 0xEF && freshBytes[1] == 0xBB && freshBytes[2] == 0xBF)
                throw new Exception("pcbenv/env must not start with a UTF-8 BOM.");
            int freshTelenv = freshEnv.IndexOf("source $TELENV", StringComparison.Ordinal);
            int freshBlock = freshEnv.IndexOf(EnvBegin, StringComparison.Ordinal);
            if (freshTelenv != 0 || freshBlock <= freshTelenv)
                throw new Exception("Fresh pcbenv/env must start with `source $TELENV` before the managed block.");

            // 2. Repairing a broken pcbenv/env created by an older installer without `source $TELENV`
            File.WriteAllText(freshEnvPath,
                EnvBegin + "\r\nsource \"C:/old/moka.env\"\r\n" + EnvEnd + "\r\n### User Preferences section\r\n",
                new UTF8Encoding(true));
            Install(app, homeFresh, "ZH_CN");
            string repairedEnv = File.ReadAllText(freshEnvPath);
            byte[] repairedBytes = File.ReadAllBytes(freshEnvPath);
            if (repairedBytes.Length >= 3 && repairedBytes[0] == 0xEF && repairedBytes[1] == 0xBB && repairedBytes[2] == 0xBF)
                throw new Exception("Repaired pcbenv/env must strip UTF-8 BOM.");
            int repTelenv = repairedEnv.IndexOf("source $TELENV", StringComparison.Ordinal);
            int repBlock = repairedEnv.IndexOf(EnvBegin, StringComparison.Ordinal);
            int repPrefs = repairedEnv.IndexOf("User Preferences section", StringComparison.Ordinal);
            if (repTelenv != 0 || repBlock <= repTelenv || repPrefs <= repBlock)
                throw new Exception("Broken pcbenv/env was not repaired in order: source $TELENV -> managed block -> User Preferences.");
            Uninstall(app);

            // 3. Uninstalling a legacy broken env (containing ONLY our block) must delete the empty env file
            //    rather than leaving a 0-byte pcbenv/env that breaks Allegro.
            File.WriteAllText(freshEnvPath, EnvBegin + "\r\nsource \"C:/old/moka.env\"\r\n" + EnvEnd + "\r\n", Encoding.ASCII);
            File.WriteAllText(Path.Combine(app, StateFile), homeFresh + "\r\n", new UTF8Encoding(false));
            Uninstall(app);
            if (File.Exists(freshEnvPath))
                throw new Exception("Uninstalling a block-only broken pcbenv/env must remove the empty file.");

            Directory.CreateDirectory(Path.Combine(home, "pcbenv"));
            File.WriteAllText(
                Path.Combine(app, "moka.env"),
                "set bitmappath = $bitmappath \"" +
                    app.Replace('\\', '/') + "/mooretronics-symbols/icons\"\r\n",
                Encoding.ASCII);
            File.WriteAllText(Path.Combine(home, "pcbenv", "env"), "source $TELENV\r\nset keep = yes\r\n", Encoding.ASCII);
            File.WriteAllText(Path.Combine(home, "pcbenv", "allegro.ilinit"), "; keep me\r\n", Encoding.ASCII);
            Install(app, home, "ZH_CN");
            Install(app, home, "EN");

            string env = File.ReadAllText(Path.Combine(home, "pcbenv", "env"));
            string ilinit = File.ReadAllText(Path.Combine(home, "pcbenv", "allegro.ilinit"));
            string mokaEnv = File.ReadAllText(Path.Combine(app, "moka.env"));
            if (Count(env, EnvBegin) != 1 || Count(ilinit, IlBegin) != 1) throw new Exception("Install is not idempotent.");
            if (ilinit.IndexOf("MOKA_MENU_LANG\" \"EN\"", StringComparison.Ordinal) < 0)
                throw new Exception("Menu language setting was not persisted to allegro.ilinit.");
            if (env.IndexOf("set keep = yes", StringComparison.Ordinal) < 0 || ilinit.IndexOf("keep me", StringComparison.Ordinal) < 0)
                throw new Exception("Existing user configuration was not preserved.");
            if (mokaEnv.IndexOf("funckey D moka_quick_copper", StringComparison.Ordinal) < 0)
                throw new Exception("Shift+D quick-copper shortcut was not installed.");
            if (mokaEnv.IndexOf("alias msymbols moka_symbols", StringComparison.Ordinal) < 0 ||
                mokaEnv.IndexOf("alias mplace moka_symbols_place", StringComparison.Ordinal) < 0)
                throw new Exception("Mooretronics Symbols Moka commands were not installed.");
            if (mokaEnv.IndexOf("set bmppath", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new Exception("Moka environment must not replace Allegro's BMPPATH.");
            if (mokaEnv.IndexOf("set bitmappath", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new Exception("Obsolete BITMAPPATH configuration was not removed.");

            // The shortcut source line must sit in the user-owned zone, above the
            // region Allegro regenerates on a Setup -> User Preferences save.
            string prefsEnvPath = Path.Combine(home, "pcbenv", "env");
            File.WriteAllText(prefsEnvPath,
                "source $TELENV\r\nset keep = yes\r\n" +
                "### User Preferences section\r\n" +
                "### This section is computer generated.\r\n" +
                "set padpath = \"C:/lib\"\r\n", Encoding.ASCII);
            Install(app, home, "ZH_CN");
            string guarded = File.ReadAllText(prefsEnvPath);
            int blockAt = guarded.IndexOf(EnvBegin, StringComparison.Ordinal);
            int prefsAt = guarded.IndexOf("User Preferences section", StringComparison.Ordinal);
            if (blockAt < 0 || prefsAt < 0 || blockAt > prefsAt)
                throw new Exception("Managed block must be inserted before the User Preferences section.");
            if (guarded.IndexOf("set padpath", StringComparison.Ordinal) < 0 ||
                guarded.IndexOf("set keep = yes", StringComparison.Ordinal) < 0)
                throw new Exception("Guarded rewrite dropped existing configuration.");

            // Re-installing to a different SPB_Data directory must clean up the previous one.
            Directory.CreateDirectory(Path.Combine(home2, "pcbenv"));
            File.WriteAllText(Path.Combine(home2, "pcbenv", "env"), "set keep2 = yes\r\n", Encoding.ASCII);
            Install(app, home2, "ZH_CN");
            string oldEnvAfterMove = File.ReadAllText(prefsEnvPath);
            if (oldEnvAfterMove.IndexOf(EnvBegin, StringComparison.Ordinal) >= 0)
                throw new Exception("Changing SPB_Data HOME did not clean up previous pcbenv/env.");
            if (oldEnvAfterMove.IndexOf("set keep = yes", StringComparison.Ordinal) < 0)
                throw new Exception("Cleaning previous SPB_Data HOME dropped user configuration.");

            Uninstall(app);
            string env2 = File.ReadAllText(Path.Combine(home2, "pcbenv", "env"));
            if (env2.IndexOf(EnvBegin, StringComparison.Ordinal) >= 0)
                throw new Exception("Uninstall left a managed block behind.");
            if (env2.IndexOf("set keep2 = yes", StringComparison.Ordinal) < 0)
                throw new Exception("Uninstall removed user configuration.");
            Console.WriteLine("Self-test passed.");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static int Count(string value, string token)
    {
        int count = 0;
        for (int at = 0; (at = value.IndexOf(token, at, StringComparison.Ordinal)) >= 0; at += token.Length) count++;
        return count;
    }
}
