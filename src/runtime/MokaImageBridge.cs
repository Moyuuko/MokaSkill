/*
  MokaImageBridge.cs -- image -> Allegro SKILL glyph contour converter for
  the Moka Skill "PCB 标识放置" (marking placement) panel.

  It turns a raster (PNG/JPG/JPEG/BMP/GIF/TIFF) or vector (SVG) image into the
  same outline hierarchy (OUTLINE_V1) that mooretronics_glyphs.il stores, so an
  imported image can be placed as filled board geometry exactly like a built-in
  glyph. The heavy pixel/vector work (decoding, thresholding, contour tracing,
  nesting, simplification) lives here because Allegro SKILL cannot decode those
  formats itself; the SKILL panel only shells out and reads back the result.

  Build (matches installer/Build-Installer.ps1 toolchain):
    csc /nologo /target:exe /optimize+ /reference:System.Drawing.dll
        /reference:System.Xml.dll /out:MokaImageBridge.exe MokaImageBridge.cs

  CLI:
    MokaImageBridge preview <in> <threshold 0..255> <invert 0|1> <preview_bmp> <log>
    MokaImageBridge commit  <in> <threshold> <invert> <contours_il> <icon_lo_bmp>
                            <icon_hi_bmp> <key> <label> <log>
    MokaImageBridge render  <in> <threshold> <invert> <debug_bmp> <log>   (self check)
    MokaImageBridge selftest <log>

  Requires .NET Framework 4.0 / C# 5. Target box already runs MokaStackupBridge.exe.
*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

class MokaImageBridge
{
    const int MaxWork = 1024;     // working resolution cap for bitmap inputs (max dimension)
    const int MinWork = 768;      // bicubic-upscale small raster inputs toward this target for smooth edges
    const int VectorWork = 2000;  // vector (SVG/EMF) max-dimension raster cap (smooth curves even on small sub-glyphs)
    const double RdpEps = 0.5;    // simplification epsilon, in working pixels; lower = keep more vector points
    const double VectorRdpEps = 0.35; // fine vector curve fidelity matching v1.3.5 smoothness
    const double MinNormArea = 1.0e-6; // drop specks (normalized area)
    const double VectorMinSpeck = 0.5; // pixel-space area floor to drop when tracing vector input

    class Loop
    {
        public List<PointF> pts;      // pixel coords in working grid
        public double area;           // signed shoelace area
        public List<PointD> norm;     // normalized board coords after build
        public int parent;            // index of immediate container, -1 if none
        public int depth;
    }

    static int Main(string[] args)
    {
        try
        {
            if (args == null || args.Length < 1) return Usage();
            string cmd = args[0].ToLowerInvariant();
            if (cmd == "selftest") { string tl = args.Length > 1 ? args[1] : null; return SelfTest(tl); }
            if (cmd == "serve") return DoServe();
            if (cmd == "daemon" && args.Length >= 2) return DoDaemon(args[1]);
            if (cmd == "autothr" && args.Length >= 3)
                return DoAutoThr(args[1], args[2], args.Length > 3 ? args[3] : null);
            if (cmd == "preview" && args.Length >= 6)
                return DoPreview(args[1], ParseI(args[2], 128), ParseI(args[3], 0), args[4], args[5]);
            if (cmd == "render" && args.Length >= 6)
                return DoRender(args[1], ParseI(args[2], 128), ParseI(args[3], 0), args[4], args[5]);
            if (cmd == "commit" && args.Length >= 10)
                return DoCommit(args[1], ParseI(args[2], 128), ParseI(args[3], 0),
                                args[4], args[5], args[6], args[7], args[8], args[9]);
            return Usage();
        }
        catch (Exception ex)
        {
            try { if (args.Length > 0) { } } catch { }
            Console.Error.WriteLine("ERROR " + ex.Message);
            return 2;
        }
    }

    static int Usage()
    {
        Console.Error.WriteLine("bad args: preview|commit|render|selftest (see file header)");
        return 3;
    }

    static int ParseI(string s, int dflt)
    {
        int v; if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
        return dflt;
    }

    static bool _serveMode = false;

    static void Log(string path, string msg)
    {
        if (!_serveMode) Console.WriteLine(msg);
        if (!string.IsNullOrEmpty(path))
            try { File.AppendAllText(path, msg + "\r\n"); } catch { }
    }

    // ---- grayscale decode ----------------------------------------------------
    class Gray { public int w, h; public byte[] lum; }

    static Gray LoadGray(string path, string log)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".svg" || ext == ".xml")
            return SvgToGray(path, log);

        using (Image raw = Image.FromFile(path))
        using (Bitmap src = new Bitmap(raw))
        {
            int w = src.Width, h = src.Height;
            double s = 1.0;
            int mx = Math.Max(w, h);
            if (mx > MaxWork) { s = (double)MaxWork / mx; }
            else if (mx > 0 && mx < MinWork) { s = Math.Min(4.0, (double)MinWork / mx); }
            int dw = Math.Max(1, (int)Math.Round(w * s));
            int dh = Math.Max(1, (int)Math.Round(h * s));
            using (Bitmap bmp = new Bitmap(dw, dh, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White); // transparent becomes white background
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src, new Rectangle(0, 0, dw, dh),
                                    new Rectangle(0, 0, w, h), GraphicsUnit.Pixel);
                }
                Gray outg = new Gray();
                outg.w = dw; outg.h = dh; outg.lum = new byte[dw * dh];
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, dw, dh),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                int[] buf = new int[dw * dh];
                System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
                bmp.UnlockBits(bd);
                for (int i = 0; i < buf.Length; i++)
                {
                    int px = buf[i];
                    int a = (px >> 24) & 0xFF;
                    int r = (px >> 16) & 0xFF, gg = (px >> 8) & 0xFF, b = px & 0xFF;
                    double lum = 0.299 * r + 0.587 * gg + 0.114 * b;
                    if (a < 128) lum = 255; // fully transparent -> background
                    outg.lum[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(lum)));
                }
                return outg;
            }
        }
    }

    // ---- very small SVG -> GraphicsPath (path/shapes/g transforms) ----------
    static Gray SvgToGray(string path, string log)
    {
        XmlDocument doc = new XmlDocument();
        doc.Load(path);
        XmlElement svg = doc.DocumentElement;
        double vbX = 0, vbY = 0, vbW = 100, vbH = 100;
        string vb = svg.GetAttribute("viewBox");
        if (!string.IsNullOrEmpty(vb))
        {
            string[] p = vb.Trim().Split(new char[] { ' ', ',', '\t', '\n', '\r' },
                StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 4)
            { vbX = Pd(p[0]); vbY = Pd(p[1]); vbW = Pd(p[2]); vbH = Pd(p[3]); }
        }
        else
        {
            double wA = ParseLen(svg.GetAttribute("width"), 0), hA = ParseLen(svg.GetAttribute("height"), 0);
            if (wA > 0 && hA > 0) { vbW = wA; vbH = hA; }
        }
        if (vbW <= 0) vbW = 100; if (vbH <= 0) vbH = 100;

        int outW, outH;
        if (vbW >= vbH)
        {
            outW = VectorWork;
            outH = (int)Math.Round(VectorWork * vbH / vbW);
        }
        else
        {
            outH = VectorWork;
            outW = (int)Math.Round(VectorWork * vbW / vbH);
        }
        if (outH < 1) outH = 1; if (outW < 1) outW = 1;
        double scale = (double)outW / vbW;

        // Build each drawable as its OWN filled GraphicsPath in device pixel
        // coordinates (viewBox -> pixel scale and the element's own transform are
        // baked in at build time). Rendering per drawable matches SVG's painter
        // model so overlapping siblings UNION instead of cancelling (that merging
        // was what made elements look "incomplete" no matter the threshold).
        Matrix baseM = new Matrix();
        baseM.Translate((float)-vbX, (float)-vbY);
        baseM.Scale((float)scale, (float)((double)outH / vbH));
        List<GraphicsPath> shapes = new List<GraphicsPath>();
        List<bool> shapeEO = new List<bool>();
        List<byte> shapeLum = new List<byte>();
        int unsupported = 0;
        try { AddSvgChildren(shapes, shapeEO, shapeLum, svg, baseM, 0, log, ref unsupported); }
        catch (Exception ex) { Log(log, "SVG warn: " + ex.Message); }
        baseM.Dispose();

        Gray outg = new Gray();
        outg.w = outW; outg.h = outH; outg.lum = new byte[outW * outH];
        // Paint each drawable with its own fill luminance in document order over a
        // white background (SVG -> faithful grayscale image). Light layers (white
        // knock-outs, pale fills) stay light so the later threshold step can pick the
        // ink polarity; forcing everything black is what merged same-colour overlaps
        // and made elements look missing unless inverted.
        byte[] lum = outg.lum;
        for (int i = 0; i < lum.Length; i++) lum[i] = 255;
        bool[] cov = new bool[outW * outH];
        for (int si = 0; si < shapes.Count; si++)
        {
            byte val = shapeLum[si];
            if (si > 0) Array.Clear(cov, 0, cov.Length);
            FillPolys(outW, outH, shapes[si], shapeEO[si], cov);
            for (int i = 0; i < cov.Length; i++) if (cov[i]) lum[i] = val;
        }
        cov = null;
        if (Environment.GetEnvironmentVariable("MOKA_DUMP_RASTER") != null)
        {
            try
            {
                string dp = Environment.GetEnvironmentVariable("MOKA_DUMP_RASTER");
                using (FileStream fs = new FileStream(dp, FileMode.Create))
                {
                    byte[] hdr = Encoding.ASCII.GetBytes("P5\n" + outW + " " + outH + "\n255\n");
                    fs.Write(hdr, 0, hdr.Length);
                    fs.Write(lum, 0, lum.Length);
                }
                StringBuilder dbg = new StringBuilder();
                for (int si = 0; si < shapes.Count; si++)
                {
                    byte[] types = shapes[si].PathTypes; PointF[] pts = shapes[si].PathPoints;
                    int figStart = -1, figCount = 0;
                    for (int i = 0; i <= pts.Length; i++)
                    {
                        bool brk = (i == pts.Length) || ((types[i] & 0x08) != 0) || ((types[i] & 0x0F) == 0);
                        if (brk)
                        {
                            if (figStart >= 0 && i - figStart >= 3)
                            {
                                figCount++;
                                double fx0 = 1e9, fy0 = 1e9, fx1 = -1e9, fy1 = -1e9;
                                for (int k = figStart; k < i; k++)
                                {
                                    if (pts[k].X < fx0) fx0 = pts[k].X; if (pts[k].X > fx1) fx1 = pts[k].X;
                                    if (pts[k].Y < fy0) fy0 = pts[k].Y; if (pts[k].Y > fy1) fy1 = pts[k].Y;
                                }
                                dbg.AppendFormat("shape{0} fig{1} n={2} bbox=({3:F0},{4:F0})-({5:F0},{6:F0}) lum={7}\n",
                                    si, figCount - 1, i - figStart, fx0, fy0, fx1, fy1, shapeLum[si]);
                            }
                            figStart = (i < pts.Length) ? i : -1;
                        }
                    }
                    dbg.AppendFormat("shape{0}: {1} figure(s), total pts={2}\n", si, figCount, pts.Length);
                }
                Log(dp + ".figlog", dbg.ToString());
            }
            catch { }
        }
        foreach (GraphicsPath p in shapes) p.Dispose();
        if (unsupported > 0) Log(log, "SVG note: " + unsupported + " element(s) not rendered (text/gradients unsupported).");
        return outg;
    }

    // Split a GraphicsPath's device-space points into closed figures (a new figure
    // starts on PathPointTypeStart bit 0x01), then scanline-fill into cov[] using the
    // requested rule. Supports both SVG fill-rules so overlapping/hollow subpaths
    // render exactly like a browser (GDI+ FillPath was unreliable for flattened cubics).
    static void FillPolys(int w, int h, GraphicsPath path, bool evenOdd, bool[] cov)
    {
        byte[] types; PointF[] pts;
        try { types = path.PathTypes; pts = path.PathPoints; } catch { return; }
        List<PointF[]> figs = new List<PointF[]>();
        List<PointF> cur = null;
        for (int i = 0; i < pts.Length; i++)
        {
            if ((types[i] & 0x08) != 0 || (types[i] & 0x0F) == 0) { if (cur != null && cur.Count >= 3) figs.Add(cur.ToArray()); cur = new List<PointF>(); }
            if (cur == null) cur = new List<PointF>();
            cur.Add(pts[i]);
        }
        if (cur != null && cur.Count >= 3) figs.Add(cur.ToArray());
        for (int y = 0; y < h; y++)
        {
            float py = y + 0.5f;
            List<float> xs = new List<float>();
            List<int> dir = new List<int>();
            foreach (PointF[] fig in figs)
            {
                int m = fig.Length;
                for (int i = 0; i < m; i++)
                {
                    PointF a = fig[i], b = fig[(i + 1) % m];
                    if ((a.Y <= py && b.Y > py) || (b.Y <= py && a.Y > py))
                    {
                        float t = (py - a.Y) / (b.Y - a.Y);
                        xs.Add(a.X + t * (b.X - a.X));
                        dir.Add(b.Y > a.Y ? 1 : -1);
                    }
                }
            }
            int c = xs.Count; if (c < 2) continue;
            int[] ord = new int[c]; for (int i = 0; i < c; i++) ord[i] = i;
            Array.Sort(ord, delegate (int aa, int bb) { return xs[aa].CompareTo(xs[bb]); });
            if (evenOdd)
            {
                for (int k = 0; k + 1 < c; k += 2) FillSpan(cov, w, y, xs[ord[k]], xs[ord[k + 1]]);
            }
            else
            {
                int wind = 0;
                for (int k = 0; k < c; k++)
                {
                    wind += dir[ord[k]];
                    if (k + 1 < c && wind != 0) FillSpan(cov, w, y, xs[ord[k]], xs[ord[k + 1]]);
                }
            }
        }
    }
    static void FillSpan(bool[] cov, int w, int y, double xa, double xb)
    {
        int px0 = (int)Math.Floor(xa); if (px0 < 0) px0 = 0;
        int px1 = (int)Math.Ceiling(xb); if (px1 > w) px1 = w;
        int row = y * w;
        for (int x = px0; x < px1; x++) { double cx = x + 0.5; if (cx > xa && cx < xb) cov[x + row] = true; }
    }

    static double Pd(string s)
    {
        double v; if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
        return 0;
    }
    static double ParseLen(string s, double dflt)
    {
        if (string.IsNullOrEmpty(s)) return dflt;
        s = s.Trim();
        s = s.Replace("px", "").Replace("pt", "").Replace("mm", "").Replace("in", "").Trim();
        double v; if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
        return dflt;
    }

    // Render each drawable with its ACTUAL SVG fill luminance (not forced black), in
    // document order over a white background. This reproduces the browser's layering
    // so white knock-outs and light colored layers survive into the grayscale image,
    // exactly the "SVG -> image -> high-contrast mono" pipeline; the threshold step
    // then decides which layers are ink. shapeLum[i] is that drawable's luminance.
    static byte FillLuminance(string fill, byte inherit)
    {
        string s = (fill == null) ? "" : fill.Trim();
        if (s.Length == 0) return inherit;
        string l = s.ToLowerInvariant();
        if (l.StartsWith("rgb"))
        {
            int a = s.IndexOf('('), b = s.IndexOf(')');
            if (a > 0 && b > a)
            {
                string[] p = s.Substring(a + 1, b - a - 1).Split(new char[] { ',', ' ', '%', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 3)
                {
                    int r = (int)Pd(p[0]), gg = (int)Pd(p[1]), bb = (int)Pd(p[2]);
                    if (r > 255) { r = 255; } if (gg > 255) gg = 255; if (bb > 255) bb = 255;
                    return (byte)Math.Round(0.299 * r + 0.587 * gg + 0.114 * bb);
                }
            }
            return inherit;
        }
        if (l.StartsWith("#"))
        {
            string h = l.Substring(1);
            if (h.Length == 3) { int r = Convert.ToInt32(new string(h[0], 2), 16), gg = Convert.ToInt32(new string(h[1], 2), 16), bb = Convert.ToInt32(new string(h[2], 2), 16); return (byte)Math.Round(0.299 * r + 0.587 * gg + 0.114 * bb); }
            if (h.Length >= 6) { int r = Convert.ToInt32(h.Substring(0, 2), 16), gg = Convert.ToInt32(h.Substring(2, 2), 16), bb = Convert.ToInt32(h.Substring(4, 2), 16); return (byte)Math.Round(0.299 * r + 0.587 * gg + 0.114 * bb); }
            return inherit;
        }
        // a handful of named colours; unknown -> inherit (keeps vector layers alive)
        if (l == "black") return 0;
        if (l == "white") return 255;
        if (l == "none") return 255;
        if (l == "currentColor") return inherit;
        return inherit;
    }

    static void AddSvgChildren(List<GraphicsPath> shapes, List<bool> shapeEO, List<byte> shapeLum, XmlElement parent, Matrix cur, byte inherit, string log, ref int unsupported)
    {
        foreach (XmlNode n in parent.ChildNodes)
        {
            XmlElement e = n as XmlElement; if (e == null) continue;
            Matrix m = (Matrix)cur.Clone();
            string tr = e.GetAttribute("transform");
            if (!string.IsNullOrEmpty(tr)) ApplyTransform(m, tr);
            string vis = e.GetAttribute("visibility");
            string disp = e.GetAttribute("display");
            string op = e.GetAttribute("opacity");
            bool hidden = (vis == "hidden") || (disp == "none") ||
                          (!string.IsNullOrEmpty(op) && Pd(op) <= 0.001);
            string name = e.LocalName.ToLowerInvariant();
            // fill inherits down the tree (a <g fill="#1871FF"> colours its children)
            string fillAttr = e.GetAttribute("fill");
            if (string.IsNullOrEmpty(fillAttr)) fillAttr = e.GetAttribute("color");
            byte myLum = string.IsNullOrEmpty(fillAttr) ? inherit : FillLuminance(fillAttr, inherit);
            if (name == "svg" || name == "g" || name == "switch" || name == "a")
            { AddSvgChildren(shapes, shapeEO, shapeLum, e, m, myLum, log, ref unsupported); }
            else if (hidden) { /* skip */ }
            else if (e.GetAttribute("fill").Trim().ToLowerInvariant() == "none") { /* fill-less: nothing to binarize */ }
            else
            {
                // One GraphicsPath per drawable so overlaps union instead of
                // cancelling. Each path keeps its own fill-rule (default nonzero).
                // Each closed subpath is committed with AddPolygon so GDI+ sees a
                // single clean closed figure per contour (the StartFigure + per-
                // segment AddLine chain could yield degenerate figures that fill
                // as empty). Curve flattening feeds a point buffer flushed on M/Z.
                GraphicsPath p = new GraphicsPath();
                bool eo = (e.GetAttribute("fill-rule").Trim().ToLowerInvariant() == "evenodd");
                p.FillMode = eo ? FillMode.Alternate : FillMode.Winding;
                bool drew = true;
                if (name == "path") SvgPath(p, e.GetAttribute("d"), m);
                else if (name == "rect") SvgRect(p, e, m);
                else if (name == "circle") SvgCircle(p, e, m);
                else if (name == "ellipse") SvgEllipse(p, e, m);
                else if (name == "line") SvgLine(p, e, m);
                else if (name == "polygon" || name == "polyline") SvgPoly(p, e.GetAttribute("points"), m, true);
                else drew = false;
                if (drew && p.PointCount > 0) { shapes.Add(p); shapeEO.Add(eo); shapeLum.Add(myLum); }
                else { p.Dispose(); if (!drew) unsupported++; }
            }
            m.Dispose();
        }
    }

    static void ApplyTransform(Matrix m, string tr)
    {
        // supports translate(a[,b]) scale(a[,b]) rotate(a[,cx,cy]) matrix(a,b,c,d,e,f)
        int i = 0;
        while (i < tr.Length)
        {
            while (i < tr.Length && (char.IsWhiteSpace(tr[i]) || tr[i] == ',')) i++;
            int fn0 = i;
            while (i < tr.Length && tr[i] != '(') i++;
            if (i >= tr.Length) break;
            string fn = tr.Substring(fn0, i - fn0).Trim().ToLowerInvariant();
            i++; int p0 = i;
            while (i < tr.Length && tr[i] != ')') i++;
            string arg = tr.Substring(p0, i - p0);
            i++;
            string[] a = arg.Split(new char[] { ' ', ',', '\t', '\n', '\r' },
                StringSplitOptions.RemoveEmptyEntries);
            double[] v = new double[a.Length];
            for (int k = 0; k < a.Length; k++) v[k] = Pd(a[k]);
            if (fn == "translate") m.Translate((float)(v.Length > 0 ? v[0] : 0), (float)(v.Length > 1 ? v[1] : 0), MatrixOrder.Append);
            else if (fn == "scale") m.Scale((float)(v.Length > 0 ? v[0] : 1), (float)(v.Length > 1 ? v[1] : v[0]), MatrixOrder.Append);
            else if (fn == "rotate")
            {
                if (v.Length >= 3) { m.Translate((float)v[1], (float)v[2], MatrixOrder.Append); m.Rotate((float)v[0], MatrixOrder.Append); m.Translate((float)-v[1], (float)-v[2], MatrixOrder.Append); }
                else if (v.Length >= 1) m.Rotate((float)v[0], MatrixOrder.Append);
            }
            else if (fn == "matrix" && v.Length >= 6)
                m.Multiply(new Matrix((float)v[0], (float)v[1], (float)v[2], (float)v[3], (float)v[4], (float)v[5]), MatrixOrder.Append);
        }
    }

    static PointF T(Matrix m, float x, float y)
    {
        PointF[] p = new PointF[] { new PointF(x, y) };
        m.TransformPoints(p);
        return p[0];
    }

    static double[] Tokens(string d)
    {
        List<double> outl = new List<double>();
        StringBuilder sb = new StringBuilder();
        foreach (char c in d)
        {
            if (char.IsDigit(c) || c == '.' || c == '-' || c == '+')
            {
                if (c == '.' && sb.ToString().IndexOf('.') >= 0)
                {
                    /* Minified SVG data lets a second '.' terminate the current
                       number and start the next one ("50.466.01728" = 50.466
                       and .01728; "-.0115.0115" = -.0115 and .0115). Flush the
                       completed number first, otherwise the fragment becomes
                       unparseable ("50.466.01728") and the WHOLE svg render
                       aborts with a FormatException -- which is what made such
                       files come out blank at every threshold. */
                    FlushNum(outl, sb);
                }
                else if ((c == '-' || c == '+') && sb.Length > 0)
                { char last = sb[sb.Length - 1]; if (last != 'e' && last != 'E') { FlushNum(outl, sb); } }
                sb.Append(c);
            }
            else if (c == 'e' || c == 'E') sb.Append(c);
            else { FlushNum(outl, sb); }
        }
        FlushNum(outl, sb);
        return outl.ToArray();
    }

    /* Parse and append the buffered number, then clear the buffer. Fragments
       that are not numbers (a lone "." / "-" from malformed data) are skipped
       so one bad token degrades that contour instead of aborting the SVG. */
    static void FlushNum(List<double> outl, StringBuilder sb)
    {
        if (sb.Length == 0) return;
        double v;
        if (double.TryParse(sb.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
            outl.Add(v);
        sb.Remove(0, sb.Length);
    }

    // Build each closed subpath of a `d` string as its OWN polygon figure via
    // gp.AddPolygon (curve segments flattened to a point list first). This makes
    // GDI+ see exactly one clean closed figure per contour; the old per-segment
    // StartFigure + AddLine chain could leave degenerate figures whose FillPath
    // came out empty (that dropped the hollow "0" glyphs of a stock-code row).
    static void SvgPath(GraphicsPath gp, string d, Matrix m)
    {
        if (string.IsNullOrEmpty(d)) return;
        float curX = 0, curY = 0, start_x = 0, start_y = 0;
        float lastCX = 0, lastCY = 0; char lastCmd = ' ';
        // Pass 1: split the data into (command letter, the numbers that follow
        // it). Numbers sitting between two letters belong to the earlier one.
        List<char> rawCmds = new List<char>();
        List<StringBuilder> numBufs = new List<StringBuilder>();
        StringBuilder num = new StringBuilder();
        foreach (char c in d)
        {
            if (char.IsLetter(c) && c != 'e' && c != 'E')
            {
                if (numBufs.Count > 0) numBufs[numBufs.Count - 1].Append(num);
                rawCmds.Add(c);
                numBufs.Add(new StringBuilder());
                num.Remove(0, num.Length);
            }
            else num.Append(c);
        }
        if (numBufs.Count > 0) numBufs[numBufs.Count - 1].Append(num);
        // Pass 2: expand SVG's implicit command repetition -- one command letter
        // applies to as many parameter groups as its numbers provide (minified
        // SVGs omit the repeated letters, e.g. a single "c" followed by 12
        // numbers = two cubic segments), and extra M pairs are implicit L.
        // Without this the leftover numbers shift into the following commands
        // and corrupt every contour after the first repeated group.
        List<char> cmds = new List<char>();
        List<double> numList = new List<double>();
        for (int ci = 0; ci < rawCmds.Count; ci++)
        {
            char c = rawCmds[ci];
            char C = char.ToUpperInvariant(c);
            double[] vals = Tokens(numBufs[ci].ToString());
            int pp;
            if (C == 'M' || C == 'L' || C == 'T') pp = 2;
            else if (C == 'H' || C == 'V') pp = 1;
            else if (C == 'C') pp = 6;
            else if (C == 'S' || C == 'Q') pp = 4;
            else if (C == 'A') pp = 7;
            else pp = 0;
            if (pp == 0) { cmds.Add(c); continue; }
            int groups = vals.Length / pp;
            if (C == 'M' && groups > 0)
            {
                cmds.Add(c);
                for (int g = 1; g < groups; g++) cmds.Add(c >= 'a' && c <= 'z' ? 'l' : 'L');
            }
            else
            {
                for (int g = 0; g < groups; g++) cmds.Add(c);
            }
            int take = groups * pp; if (take > vals.Length) take = vals.Length;
            for (int g = 0; g < take; g++) numList.Add(vals[g]);
        }
        double[] nums = numList.ToArray();
        int ni = 0;
        List<PointF> poly = null;   // current subpath, in DEVICE pixel coords
        foreach (char c in cmds)
        {
            if (c == '\0') continue;
            bool rel = c >= 'a' && c <= 'z';
            char C = char.ToUpperInvariant(c);
            Func<double> Nx = delegate { return ni < nums.Length ? nums[ni++] : 0; };
            switch (C)
            {
                case 'M':
                {
                    double x = Nx(), y = Nx();
                    curX = rel ? (float)(curX + x) : (float)x;
                    curY = rel ? (float)(curY + y) : (float)y;
                    start_x = curX; start_y = curY;
                    FlushPoly(gp, poly);
                    poly = new List<PointF>();
                    poly.Add(T(m, curX, curY));
                    break;
                }
                case 'L':
                {
                    double x = Nx(), y = Nx();
                    curX = rel ? (float)(curX + x) : (float)x;
                    curY = rel ? (float)(curY + y) : (float)y;
                    if (poly != null) poly.Add(T(m, curX, curY));
                    break;
                }
                case 'H':
                {
                    double x = Nx();
                    curX = rel ? (float)(curX + x) : (float)x;
                    if (poly != null) poly.Add(T(m, curX, curY));
                    break;
                }
                case 'V':
                {
                    double y = Nx();
                    curY = rel ? (float)(curY + y) : (float)y;
                    if (poly != null) poly.Add(T(m, curX, curY));
                    break;
                }
                case 'C':
                {
                    double x1 = Nx(), y1 = Nx(), x2 = Nx(), y2 = Nx(), x = Nx(), y = Nx();
                    float cx1 = rel ? (float)(curX + x1) : (float)x1, cy1 = rel ? (float)(curY + y1) : (float)y1;
                    float cx2 = rel ? (float)(curX + x2) : (float)x2, cy2 = rel ? (float)(curY + y2) : (float)y2;
                    float nx = rel ? (float)(curX + x) : (float)x, ny = rel ? (float)(curY + y) : (float)y;
                    CubicTo(poly, m, curX, curY, cx1, cy1, cx2, cy2, nx, ny);
                    curX = nx; curY = ny; break;
                }
                case 'S':
                {
                    double x2 = Nx(), y2 = Nx(), x = Nx(), y = Nx();
                    float cx1 = curX, cy1 = curY;
                    if (lastCmd == 'C' || lastCmd == 'S') { cx1 = 2 * curX - lastCX; cy1 = 2 * curY - lastCY; }
                    float cx2 = rel ? (float)(curX + x2) : (float)x2, cy2 = rel ? (float)(curY + y2) : (float)y2;
                    float nx = rel ? (float)(curX + x) : (float)x, ny = rel ? (float)(curY + y) : (float)y;
                    CubicTo(poly, m, curX, curY, cx1, cy1, cx2, cy2, nx, ny);
                    curX = nx; curY = ny; break;
                }
                case 'Q':
                {
                    double x1 = Nx(), y1 = Nx(), x = Nx(), y = Nx();
                    float cx = rel ? (float)(curX + x1) : (float)x1, cy = rel ? (float)(curY + y1) : (float)y1;
                    float nx = rel ? (float)(curX + x) : (float)x, ny = rel ? (float)(curY + y) : (float)y;
                    QuadTo(poly, m, curX, curY, cx, cy, nx, ny);
                    curX = nx; curY = ny; break;
                }
                case 'T':
                {
                    double x = Nx(), y = Nx();
                    float cx = (lastCmd == 'Q' || lastCmd == 'T') ? 2 * curX - lastCX : curX;
                    float cy = (lastCmd == 'Q' || lastCmd == 'T') ? 2 * curY - lastCY : curY;
                    float nx = rel ? (float)(curX + x) : (float)x, ny = rel ? (float)(curY + y) : (float)y;
                    QuadTo(poly, m, curX, curY, cx, cy, nx, ny);
                    curX = nx; curY = ny; break;
                }
                case 'A':
                {
                    Nx(); Nx(); Nx(); Nx(); Nx();
                    double x = Nx(), y = Nx();
                    curX = rel ? (float)(curX + x) : (float)x;
                    curY = rel ? (float)(curY + y) : (float)y;
                    if (poly != null) poly.Add(T(m, curX, curY));
                    break;
                }
                case 'Z':
                    if (poly != null && poly.Count >= 3)
                    {
                        PointF s = T(m, start_x, start_y);
                        PointF last = poly[poly.Count - 1];
                        if (last != s) poly.Add(s);
                    }
                    FlushPoly(gp, poly);
                    poly = null;
                    curX = start_x; curY = start_y;
                    break;
            }
            lastCX = curX; lastCY = curY; lastCmd = C;
        }
        FlushPoly(gp, poly);
    }

    static void FlushPoly(GraphicsPath gp, List<PointF> poly)
    {
        if (poly == null) return;
        if (poly.Count >= 3) gp.AddPolygon(poly.ToArray());
    }
    static void CubicTo(List<PointF> poly, Matrix m, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3)
    {
        if (poly == null) return;
        // Adaptive flattening: sample the Bezier at roughly one point per ~1.5
        // DEVICE pixels (using the transformed control polygon length) so the
        // flattened polyline IS the true curve at raster resolution -- smoother
        // without altering the original geometry (no corner cutting).
        PointF d0 = T(m, x0, y0), d1 = T(m, x1, y1), d2 = T(m, x2, y2), d3 = T(m, x3, y3);
        double len = Dist(d0, d1) + Dist(d1, d2) + Dist(d2, d3);
        int n = (int)Math.Ceiling(len / 3.0);
        if (n < 6) n = 6; if (n > 200) n = 200;
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n, u = 1 - t;
            float bx = u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3;
            float by = u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3;
            poly.Add(T(m, bx, by));
        }
    }
    static double Dist(PointF a, PointF b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
    static void QuadTo(List<PointF> poly, Matrix m, float x0, float y0, float x1, float y1, float x2, float y2)
    {
        if (poly == null) return;
        PointF d0 = T(m, x0, y0), d1 = T(m, x1, y1), d2 = T(m, x2, y2);
        double len = Dist(d0, d1) + Dist(d1, d2);
        int n = (int)Math.Ceiling(len / 3.0);
        if (n < 6) n = 6; if (n > 200) n = 200;
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n, u = 1 - t;
            float bx = u * u * x0 + 2 * u * t * x1 + t * t * x2;
            float by = u * u * y0 + 2 * u * t * y1 + t * t * y2;
            poly.Add(T(m, bx, by));
        }
    }

    static void SvgRect(GraphicsPath gp, XmlElement e, Matrix m)
    {
        float x = (float)Pd(e.GetAttribute("x")), y = (float)Pd(e.GetAttribute("y"));
        float w = (float)Pd(e.GetAttribute("width")), h = (float)Pd(e.GetAttribute("height"));
        if (w <= 0 || h <= 0) return;
        float rx = (float)Pd(e.GetAttribute("rx")), ry = (float)Pd(e.GetAttribute("ry"));
        if (rx > 0 && ry <= 0) ry = rx; if (ry > 0 && rx <= 0) rx = ry;
        if (rx > w / 2f) rx = w / 2f;
        if (ry > h / 2f) ry = h / 2f;
        if (rx > 0 && ry > 0)
        {
            List<PointF> pts = new List<PointF>(40);
            int arcSteps = 8;
            for (int i = 0; i <= arcSteps; i++)
            {
                double a = -Math.PI / 2.0 + (Math.PI / 2.0) * i / arcSteps;
                pts.Add(T(m, x + w - rx + (float)(rx * Math.Cos(a)), y + ry + (float)(ry * Math.Sin(a))));
            }
            for (int i = 0; i <= arcSteps; i++)
            {
                double a = (Math.PI / 2.0) * i / arcSteps;
                pts.Add(T(m, x + w - rx + (float)(rx * Math.Cos(a)), y + h - ry + (float)(ry * Math.Sin(a))));
            }
            for (int i = 0; i <= arcSteps; i++)
            {
                double a = Math.PI / 2.0 + (Math.PI / 2.0) * i / arcSteps;
                pts.Add(T(m, x + rx + (float)(rx * Math.Cos(a)), y + h - ry + (float)(ry * Math.Sin(a))));
            }
            for (int i = 0; i <= arcSteps; i++)
            {
                double a = Math.PI + (Math.PI / 2.0) * i / arcSteps;
                pts.Add(T(m, x + rx + (float)(rx * Math.Cos(a)), y + ry + (float)(ry * Math.Sin(a))));
            }
            gp.AddPolygon(pts.ToArray());
        }
        else gp.AddPolygon(new PointF[] { T(m, x, y), T(m, x + w, y), T(m, x + w, y + h), T(m, x, y + h) });
    }
    static void SvgCircle(GraphicsPath gp, XmlElement e, Matrix m)
    {
        float cx = (float)Pd(e.GetAttribute("cx")), cy = (float)Pd(e.GetAttribute("cy")), r = (float)Pd(e.GetAttribute("r"));
        if (r <= 0) return; SvgEllipse(gp, e, m);
    }
    static void SvgEllipse(GraphicsPath gp, XmlElement e, Matrix m)
    {
        float cx = (float)Pd(e.GetAttribute("cx")), cy = (float)Pd(e.GetAttribute("cy"));
        float rx = (float)Pd(e.GetAttribute("rx")), ry = (float)Pd(e.GetAttribute("ry"));
        if (string.IsNullOrEmpty(e.GetAttribute("rx"))) rx = (float)Pd(e.GetAttribute("r"));
        if (string.IsNullOrEmpty(e.GetAttribute("ry"))) ry = rx;
        if (rx <= 0 || ry <= 0) return;
        int n = 40; PointF[] pts = new PointF[n];
        for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n; pts[i] = T(m, cx + (float)(rx * Math.Cos(a)), cy + (float)(ry * Math.Sin(a))); }
        gp.AddPolygon(pts);
    }
    static void SvgLine(GraphicsPath gp, XmlElement e, Matrix m)
    {
        float x1 = (float)Pd(e.GetAttribute("x1")), y1 = (float)Pd(e.GetAttribute("y1"));
        float x2 = (float)Pd(e.GetAttribute("x2")), y2 = (float)Pd(e.GetAttribute("y2"));
        float sw = 2f; string stw = e.GetAttribute("stroke-width"); if (!string.IsNullOrEmpty(stw)) sw = (float)Pd(stw);
        if (sw <= 0) sw = 1;
        double dx = x2 - x1, dy = y2 - y1, len = Math.Sqrt(dx * dx + dy * dy);
        if (len == 0) return; float ox = (float)(dy / len * sw / 2), oy = (float)(-dx / len * sw / 2);
        gp.AddPolygon(new PointF[] { T(m, x1 + ox, y1 + oy), T(m, x2 + ox, y2 + oy), T(m, x2 - ox, y2 - oy), T(m, x1 - ox, y1 - oy) });
    }
    static void SvgPoly(GraphicsPath gp, string pts, Matrix m, bool close)
    {
        if (string.IsNullOrEmpty(pts)) return;
        double[] nums = Tokens(pts);
        if (nums.Length < 4) return;
        List<PointF> p = new List<PointF>();
        for (int i = 0; i + 1 < nums.Length; i += 2) p.Add(T(m, (float)nums[i], (float)nums[i + 1]));
        if (p.Count < 2) return;
        if (!close) p.Add(p[0]);
        gp.AddPolygon(p.ToArray());
    }

    // ---- threshold + contour tracing ----------------------------------------
    static bool[] ToInk(Gray g, int threshold, bool invert)
    {
        bool[] ink = new bool[g.w * g.h];
        for (int i = 0; i < ink.Length; i++)
        {
            bool dark = g.lum[i] <= threshold;
            ink[i] = invert ? !dark : dark;
        }
        return ink;
    }

    // Otsu's method: pick the 0..255 luminance split that maximizes between-class
    // variance. Used as the FIRST conversion step so an imported image becomes a
    // clean black & white with a sensible default threshold before the user
    // fine-tunes it. Returns a value in 0..255.
    static int OtsuThreshold(Gray g)
    {
        long[] hist = new long[256];
        for (int i = 0; i < g.lum.Length; i++) hist[g.lum[i]]++;
        long total = g.lum.Length;
        if (total == 0) return 128;
        double sum = 0;
        for (int t = 0; t < 256; t++) sum += (double)t * hist[t];
        double sumB = 0; long wB = 0; double best = -1.0; int bestFirst = 128, bestLast = 128;
        for (int t = 0; t < 256; t++)
        {
            wB += hist[t]; if (wB == 0) continue;
            long wF = total - wB; if (wF == 0) break;
            sumB += (double)t * hist[t];
            double mB = sumB / wB;
            double mF = (sum - sumB) / wF;
            double between = (double)wB * (double)wF * (mB - mF) * (mB - mF);
            if (between > best + 1e-6) { best = between; bestFirst = t; bestLast = t; }
            else if (Math.Abs(between - best) <= 1e-6) { bestLast = t; }
        }
        return (bestFirst + bestLast) / 2;
    }

    // Resolve the threshold argument: a negative value means "auto (Otsu)".
    static int ResolveThreshold(Gray g, int thr)
    {
        if (thr < 0) return OtsuThreshold(g);
        if (thr > 255) return 255;
        return thr;
    }
    // shared ink-ink edges cancel). Guarantees balanced in/out at every corner so
    // the walk yields one closed loop per outer/hole boundary. Returns loops of
    // pixel-corner coords.
    static List<Loop> TraceContours(bool[] ink, int w, int h)
    {
        int stride = w + 1;
        // vertex key = cornerJ*stride + cornerI ; adjacency = outgoing neighbor keys
        Dictionary<int, List<int>> adj = new Dictionary<int, List<int>>();
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            int cRow = y * stride;
            int cNext = cRow + stride;
            for (int x = 0; x < w; x++)
            {
                if (!ink[row + x]) continue;
                int TL = cRow + x;
                int TR = TL + 1;
                int BL = cNext + x;
                int BR = BL + 1;
                if (y == 0 || !ink[row - w + x]) AddEdge(adj, TL, TR);      // top
                if (x + 1 == w || !ink[row + x + 1]) AddEdge(adj, TR, BR);  // right
                if (y + 1 == h || !ink[row + w + x]) AddEdge(adj, BR, BL);  // bottom
                if (x == 0 || !ink[row + x - 1]) AddEdge(adj, BL, TL);      // left
            }
        }
        // walk loops, preferring a right turn (staying on the ink side) at 4-way
        // diagonal saddle junctions so touching corners split into simple loops.
        List<Loop> loops = new List<Loop>();
        List<int> starts = new List<int>(adj.Keys);
        foreach (int v0 in starts)
            while (adj.ContainsKey(v0) && adj[v0].Count > 0)
            {
                Loop lp = new Loop(); lp.pts = new List<PointF>();
                int cur = v0; int prev = -1; int guard = 0; int maxSteps = ink.Length * 4 + 8;
                while (true)
                {
                    lp.pts.Add(CornerPt(cur, stride));
                    List<int> outs;
                    if (!adj.TryGetValue(cur, out outs) || outs.Count == 0) break;
                    int next = PickNext(prev, cur, outs, stride);
                    if (next < 0) break;
                    outs.Remove(next);
                    if (outs.Count == 0) adj.Remove(cur);
                    prev = cur; cur = next; guard++;
                    if (cur == v0 || guard > maxSteps) { if (cur == v0) lp.pts.Add(CornerPt(cur, stride)); break; }
                }
                if (lp.pts.Count >= 4)
                {
                    // drop the duplicated closing point for area/poly work
                    List<PointF> pts = new List<PointF>(lp.pts);
                    if (pts.Count > 1 && pts[0].X == pts[pts.Count - 1].X && pts[0].Y == pts[pts.Count - 1].Y)
                        pts.RemoveAt(pts.Count - 1);
                    if (pts.Count >= 3) { lp.pts = pts; lp.area = Shoelace(pts); loops.Add(lp); }
                }
            }
        return loops;
    }

    static void AddEdge(Dictionary<int, List<int>> adj, int a, int b)
    {
        List<int> l;
        if (!adj.TryGetValue(a, out l)) { l = new List<int>(); adj[a] = l; }
        l.Add(b);
    }

    static PointF CornerPt(int key, int stride)
    {
        int x = key % stride, y = key / stride;
        return new PointF(x, y);
    }

    // From prev->cur, prefer the right-most turn (ink is to the right of every
    // directed boundary edge in screen coordinates). At a 4-way saddle corner
    // where two ink pixels touch diagonally, turning right splits them into two
    // non-crossing simple loops instead of a figure-8 self-touching boundary.
    static int PickNext(int prev, int cur, List<int> outs, int stride)
    {
        if (outs.Count == 1) return outs[0];
        if (prev < 0) return outs[0];
        double dx = (cur % stride) - (prev % stride);
        double dy = (cur / stride) - (prev / stride);
        int best = outs[0]; double bestScore = -1e30;
        foreach (int cand in outs)
        {
            double ex = (cand % stride) - (cur % stride);
            double ey = (cand / stride) - (cur / stride);
            double cross = dx * ey - dy * ex; // >0 = right turn (clockwise, into ink)
            double dot = ex * dx + ey * dy;
            double score = (cross > 0 ? 2.0 : (cross == 0 ? 1.0 : 0.0)) + dot * 0.1;
            if (score > bestScore) { bestScore = score; best = cand; }
        }
        return best;
    }

    // Remove consecutive duplicate points and 180-degree collinear hairpin spikes
    // that can arise after RDP simplification.
    static List<PointF> CleanLoop(List<PointF> pts)
    {
        if (pts == null || pts.Count < 3) return pts;
        List<PointF> cur = new List<PointF>(pts);
        bool changed = true;
        int pass = 0;
        while (changed && cur.Count >= 3 && pass < 8)
        {
            changed = false;
            pass++;
            for (int i = cur.Count - 1; i >= 0 && cur.Count >= 3; i--)
            {
                PointF a = cur[(i - 1 + cur.Count) % cur.Count];
                PointF b = cur[i];
                PointF c = cur[(i + 1) % cur.Count];
                double dx1 = b.X - a.X, dy1 = b.Y - a.Y;
                double dx2 = c.X - b.X, dy2 = c.Y - b.Y;
                double l1 = dx1 * dx1 + dy1 * dy1;
                double l2 = dx2 * dx2 + dy2 * dy2;
                if (l1 < 1e-8 || l2 < 1e-8)
                {
                    cur.RemoveAt(i);
                    changed = true;
                    continue;
                }
                double cross = Math.Abs(dx1 * dy2 - dy1 * dx2);
                double dot = dx1 * dx2 + dy1 * dy2;
                // Exact collinear continuation or 180-degree backtrack spike
                if (cross < 1e-6 * Math.Sqrt(l1 * l2) && (dot <= 0 || cross < 1e-9))
                {
                    cur.RemoveAt(i);
                    changed = true;
                }
            }
        }
        return cur;
    }

    static double Shoelace(List<PointF> p)
    {
        double s = 0;
        for (int i = 0, n = p.Count; i < n; i++)
        {
            PointF a = p[i], b = p[(i + 1) % n];
            s += (double)a.X * b.Y - (double)b.X * a.Y;
        }
        return s / 2.0;
    }

    // Chaikin corner-cutting on a CLOSED polyline: each edge (a,b) is replaced by
    // Q=0.75a+0.25b and R=0.25a+0.75b. Repeated passes converge to a quadratic
    // B-spline, which removes the marching-squares staircase and makes traced
    // curves visibly smoother -- the user's "使边缘曲线更平滑". ~1.4% shrink per pass
    // is negligible on the fine vector raster and self-centers via Normalize.
    // Corner-preserving, distance-clamped Chaikin smoothing: removes 1..5px
    // pixel-grid staircases on curves while keeping straight vertical/horizontal
    // stems dead straight and sharp corners crisp (never bowing long edges).
    static List<PointF> SmoothClosed(List<PointF> pts, int passes)
    {
        if (pts == null || pts.Count < 4 || passes <= 0) return pts;
        List<PointF> cur = pts;
        for (int pass = 0; pass < passes; pass++)
        {
            int n = cur.Count;
            bool[] pin = new bool[n];
            for (int i = 0; i < n; i++)
            {
                PointF a = cur[(i - 1 + n) % n];
                PointF b = cur[i];
                PointF c = cur[(i + 1) % n];
                double dx1 = b.X - a.X, dy1 = b.Y - a.Y;
                double dx2 = c.X - b.X, dy2 = c.Y - b.Y;
                double l1 = Math.Sqrt(dx1 * dx1 + dy1 * dy1);
                double l2 = Math.Sqrt(dx2 * dx2 + dy2 * dy2);
                if (l1 > 1e-6 && l2 > 1e-6)
                {
                    double cosA = (dx1 * dx2 + dy1 * dy2) / (l1 * l2);
                    // Pin any sharp corner (~60 deg or sharper) touching a straight segment (>=5 px)
                    if (Math.Max(l1, l2) >= 5.0 && cosA < 0.5) pin[i] = true;
                }
            }
            List<PointF> nx = new List<PointF>(n * 2);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                PointF a = cur[i];
                PointF b = cur[j];
                double ex = b.X - a.X, ey = b.Y - a.Y;
                double len = Math.Sqrt(ex * ex + ey * ey);
                // Clamp cut distance to <= 1.2 px so long straight segments never bow into arcs
                float t = (len > 4.8) ? (float)(1.2 / len) : 0.25f;
                if (pin[i])
                {
                    nx.Add(a);
                    if (!pin[j]) nx.Add(new PointF(a.X + (1f - t) * (float)ex, a.Y + (1f - t) * (float)ey));
                }
                else if (pin[j])
                {
                    nx.Add(new PointF(a.X + t * (float)ex, a.Y + t * (float)ey));
                }
                else
                {
                    nx.Add(new PointF(a.X + t * (float)ex, a.Y + t * (float)ey));
                    nx.Add(new PointF(a.X + (1f - t) * (float)ex, a.Y + (1f - t) * (float)ey));
                }
            }
            cur = nx;
        }
        return cur;
    }

    static List<PointF> RDP(List<PointF> pts, double eps)
    {
        if (pts.Count < 3) return pts;
        bool[] keep = new bool[pts.Count];
        keep[0] = true; keep[pts.Count - 1] = true;
        RDPRec(pts, 0, pts.Count - 1, eps * eps, keep);
        List<PointF> outp = new List<PointF>();
        for (int i = 0; i < pts.Count; i++) if (keep[i]) outp.Add(pts[i]);
        if (outp.Count < 3) return pts;
        return outp;
    }
    static void RDPRec(List<PointF> p, int i0, int i1, double eps2, bool[] keep)
    {
        double maxd = -1; int idx = -1;
        PointF a = p[i0], b = p[i1];
        double dx = b.X - a.X, dy = b.Y - a.Y; double len2 = dx * dx + dy * dy;
        for (int i = i0 + 1; i < i1; i++)
        {
            double d2;
            if (len2 == 0) { double ex = p[i].X - a.X, ey = p[i].Y - a.Y; d2 = ex * ex + ey * ey; }
            else
            {
                double t = ((p[i].X - a.X) * dx + (p[i].Y - a.Y) * dy) / len2;
                if (t < 0) t = 0; else if (t > 1) t = 1;
                double px = a.X + t * dx, py = a.Y + t * dy;
                double ex = p[i].X - px, ey = p[i].Y - py; d2 = ex * ex + ey * ey;
            }
            if (d2 > maxd) { maxd = d2; idx = i; }
        }
        if (maxd > eps2 && idx > 0)
        {
            keep[idx] = true;
            RDPRec(p, i0, idx, eps2, keep);
            RDPRec(p, idx, i1, eps2, keep);
        }
    }

    static bool PointInPoly(double x, double y, List<PointF> poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            double xi = poly[i].X, yi = poly[i].Y, xj = poly[j].X, yj = poly[j].Y;
            if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi) + xi))
                inside = !inside;
        }
        return inside;
    }

    // Build the OUTLINE_V1 hierarchy: parent index (in output order) + depth.
    static void BuildHierarchy(List<Loop> loops)
    {
        // representative point per loop: centroid of bbox-safe interior point
        PointF[] rep = new PointF[loops.Count];
        double[] areas = new double[loops.Count];
        double[] minX = new double[loops.Count], maxX = new double[loops.Count];
        double[] minY = new double[loops.Count], maxY = new double[loops.Count];
        for (int i = 0; i < loops.Count; i++)
        {
            areas[i] = Math.Abs(loops[i].area);
            rep[i] = InteriorSample(loops[i].pts);
            double x0 = 1e30, x1 = -1e30, y0 = 1e30, y1 = -1e30;
            foreach (PointF pt in loops[i].pts)
            {
                if (pt.X < x0) x0 = pt.X; if (pt.X > x1) x1 = pt.X;
                if (pt.Y < y0) y0 = pt.Y; if (pt.Y > y1) y1 = pt.Y;
            }
            minX[i] = x0; maxX[i] = x1; minY[i] = y0; maxY[i] = y1;
        }
        // Immediate container = the SMALLEST-area loop that strictly contains i.
        // Depth is then the length of the immediate-parent chain, NOT the raw count
        // of all containers. Raw count mis-parities a counter when a contour from a
        // DIFFERENT element (e.g. the red swoosh, or a neighbouring glyph) merely
        // overlaps and encloses the counter's point without being its true owner --
        // that flips the counter to even (solid) so its hole only shows when the
        // whole symbol is inverted. The parent-chain depth follows true nesting only.
        int[] par = new int[loops.Count];
        for (int i = 0; i < loops.Count; i++)
        {
            int best = -1; double bestArea = double.MaxValue;
            double rx = rep[i].X, ry = rep[i].Y;
            for (int j = 0; j < loops.Count; j++)
            {
                if (i == j || areas[j] <= areas[i] || areas[j] >= bestArea) continue;
                if (rx < minX[j] || rx > maxX[j] || ry < minY[j] || ry > maxY[j]) continue;
                if (PointInPoly(rx, ry, loops[j].pts))
                { bestArea = areas[j]; best = j; }
            }
            par[i] = best;
            loops[i].parent = best;
        }
        // depth[i] = 1 + depth[par[i]]; a parent always has strictly LARGER area,
        // so process in descending area order to resolve parents before children.
        int[] order = new int[loops.Count];
        for (int i = 0; i < loops.Count; i++) order[i] = i;
        Array.Sort(order, (a, b) => areas[b].CompareTo(areas[a]));
        foreach (int i in order)
            loops[i].depth = (par[i] >= 0 && par[i] != i) ? loops[par[i]].depth + 1 : 0;
    }

    static PointF InteriorSample(List<PointF> poly)
    {
        // Step a small distance perpendicular to the midpoint of a boundary edge so
        // the sample stays just inside the outer wall (never jumping into an inner hole
        // of a thin hollow frame or ring).
        if (poly.Count >= 3)
        {
            PointF a = poly[0], b = poly[1];
            double mx = (a.X + b.X) * 0.5, my = (a.Y + b.Y) * 0.5;
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len > 1e-6)
            {
                double nx = -dy / len, ny = dx / len;
                double[] steps = new double[] { 0.25, 0.05, 0.01 };
                foreach (double st in steps)
                {
                    if (PointInPoly(mx + nx * st, my + ny * st, poly))
                        return new PointF((float)(mx + nx * st), (float)(my + ny * st));
                    if (PointInPoly(mx - nx * st, my - ny * st, poly))
                        return new PointF((float)(mx - nx * st), (float)(my - ny * st));
                }
            }
        }
        double x = 0, y = 0;
        int n = Math.Min(3, poly.Count);
        for (int i = 0; i < n; i++) { x += poly[i].X; y += poly[i].Y; }
        double cx = x / n, cy = y / n;
        double gx = 0, gy = 0; foreach (PointF p in poly) { gx += p.X; gy += p.Y; }
        gx /= poly.Count; gy /= poly.Count;
        double tx = cx + (gx - cx) * 0.15, ty = cy + (gy - cy) * 0.15;
        if (PointInPoly(tx, ty, poly)) return new PointF((float)tx, (float)ty);
        tx = cx + (gx - cx) * 0.03; ty = cy + (gy - cy) * 0.03;
        if (PointInPoly(tx, ty, poly)) return new PointF((float)tx, (float)ty);
        return new PointF((float)gx, (float)gy);
    }

    static void Normalize(List<Loop> loops)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (Loop lp in loops)
            foreach (PointF p in lp.pts)
            {
                if (p.X < minX) minX = p.X; if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y; if (p.Y > maxY) maxY = p.Y;
            }
        double w = maxX - minX, h = maxY - minY;
        // The user defines "height" as topmost..bottommost ink pixel with the
        // excess white cropped, so scale the VERTICAL ink span to exactly 1.0 --
        // the placed symbol's height then equals its true ink height and there is
        // no top/bottom white border. Width follows aspect (may exceed the box for
        // a wide logo; that is correct, not padding).
        double scale = h;
        if (scale < 1) scale = 1;
        double cx = (minX + maxX) / 2.0, cy = (minY + maxY) / 2.0;
        foreach (Loop lp in loops)
        {
            lp.norm = new List<PointD>();
            foreach (PointF p in lp.pts)
            {
                // map to [-0.5,0.5], flip Y so board-up matches image-up
                double nx = (p.X - cx) / scale;
                double ny = -(p.Y - cy) / scale;
                lp.norm.Add(new PointD(nx, ny));
            }
        }
    }

    static string Fmt(double v)
    {
        if (Math.Abs(v) < 0.00000005) v = 0.0;
        return v.ToString("0.0000000", CultureInfo.InvariantCulture);
    }

    static string BuildSkillEntry(string key, string label, List<Loop> loops)
    {
        // Must be valid SKILL *data*: emit list(...) so it can be read AND
        // evaluated by load(). A bare (…) form would be read as a function
        // call (car = the key string) and error on load. Points are complex
        // literals x:y (car=real, cadr=imaginary), matching mooretronics_glyphs.il.
        StringBuilder sb = new StringBuilder();
        sb.Append("list(\"").Append(Esc(key)).Append("\" \"").Append(Esc(label)).Append("\" list(");
        foreach (Loop lp in loops)
        {
            sb.Append("list(").Append(lp.parent).Append(" ").Append(lp.depth).Append(" list(");
            bool first = true;
            foreach (PointD d in lp.norm)
            {
                if (!first) sb.Append(" ");
                sb.Append(Fmt(d.x)).Append(":").Append(Fmt(d.y));
                first = false;
            }
            sb.Append(")) ");
        }
        sb.Append("))");
        return sb.ToString();
    }

    static string Esc(string s)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in s) { if (c == '"' || c == '\\') sb.Append('\\'); sb.Append(c); }
        return sb.ToString();
    }

    // ---- bitmap output -------------------------------------------------------
    static Bitmap Silhouette(Gray g, bool[] ink, int tw, int th)
    {
        Bitmap bmp = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
        using (Graphics gg = Graphics.FromImage(bmp))
            gg.Clear(Color.White);
        int[] px = new int[tw * th];
        for (int i = 0; i < px.Length; i++) px[i] = unchecked((int)0xFFFFFFFF);
        // fit g into tw x th
        double s = Math.Min((double)tw / g.w, (double)th / g.h);
        int dw = Math.Max(1, (int)Math.Round(g.w * s)), dh = Math.Max(1, (int)Math.Round(g.h * s));
        int ox = (tw - dw) / 2, oy = (th - dh) / 2;
        for (int j = 0; j < dh; j++)
            for (int i = 0; i < dw; i++)
            {
                int sx = (int)((double)i / dw * g.w), sy = (int)((double)j / dh * g.h);
                if (sx >= g.w) sx = g.w - 1; if (sy >= g.h) sy = g.h - 1;
                if (ink[sx + sy * g.w])
                {
                    int dxp = ox + i, dyp = oy + j;
                    if (dxp < tw && dyp < th) px[dyp * tw + dxp] = unchecked((int)0xFF000000);
                }
            }
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, tw, th), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length);
        bmp.UnlockBits(bd);
        return bmp;
    }

    static void Save8bitRamp(Bitmap src32, string outPath)
    {
        int w = src32.Width, h = src32.Height;
        Bitmap outb = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
        ColorPalette pal = outb.Palette;
        for (int i = 0; i < 256; i++) { int shade = 255 - i; pal.Entries[i] = Color.FromArgb(shade, shade, shade); }
        outb.Palette = pal;
        BitmapData sbd = src32.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int[] buf = new int[w * h]; System.Runtime.InteropServices.Marshal.Copy(sbd.Scan0, buf, 0, buf.Length);
        src32.UnlockBits(sbd);
        byte[] ob = new byte[w * h];
        for (int i = 0; i < buf.Length; i++)
        {
            int px = buf[i]; int r = (px >> 16) & 0xFF, g = (px >> 8) & 0xFF, b = px & 0xFF;
            int lum = (int)Math.Round(0.299 * r + 0.587 * g + 0.114 * b);
            ob[i] = (byte)(255 - lum); // white->0, black->255
        }
        BitmapData dbd = outb.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
        System.Runtime.InteropServices.Marshal.Copy(ob, 0, dbd.Scan0, ob.Length);
        outb.UnlockBits(dbd);
        outb.Save(outPath, ImageFormat.Bmp);
        outb.Dispose();
    }

    // ---- commands ------------------------------------------------------------
    // Shared geometry pipeline: the EXACT contour list that gets committed must
    // also be what the preview shows, otherwise "preview != what I placed". Do
    // the whole trace -> RDP -> de-speck -> hierarchy -> normalize -> de-speck
    // chain once here and use it for both preview and commit.
    static List<Loop> BuildLoops(Gray g, bool[] ink)
    {
        return BuildLoops(g, ink, RdpEps, 2.0, 1);
    }

    // Vector-tuned knobs (finer eps, lower pixel speck floor) so thin strokes and
    // small glyphs survive the trace instead of being simplified/dropped away.
    static bool IsVector(string path)
    {
        string e = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return e == ".svg" || e == ".emf";
    }
    static List<Loop> BuildLoops(Gray g, bool[] ink, double rdp, double speck)
    {
        return BuildLoops(g, ink, rdp, speck, 1);
    }

    static List<Loop> BuildLoops(Gray g, bool[] ink, double rdp, double speck, int smooth)
    {
        List<Loop> loops = TraceContours(ink, g.w, g.h);
        foreach (Loop lp in loops) lp.pts = CleanLoop(RDP(lp.pts, rdp));
        // Smooth pixel-grid staircases into clean curves while preserving sharp corners,
        // then run a light RDP pass to keep vertex counts lean for fast Allegro placement.
        if (smooth > 0)
        {
            double postEps = Math.Max(0.18, rdp * 0.45);
            foreach (Loop lp in loops)
                lp.pts = CleanLoop(RDP(SmoothClosed(lp.pts, smooth), postEps));
        }
        for (int i = loops.Count - 1; i >= 0; i--)
            if (loops[i].pts.Count < 3 || Math.Abs(Shoelace(loops[i].pts)) < speck) loops.RemoveAt(i);
        if (loops.Count == 0) return loops;
        // User's "height" = topmost..bottommost INK row with excess white cropped.
        // Stray speck contours (isolated antialias/threshold noise) far above/below
        // the glyphs inflate that top/bottom extent. Drop them HERE -- before the
        // hierarchy is built -- so bounding-box, parent indices and depth stay valid.
        {
            double areaSum = 0;
            foreach (Loop lp in loops) areaSum += Math.Abs(Shoelace(lp.pts));
            double speckFloor = areaSum * 2.0e-4;
            for (int i = loops.Count - 1; i >= 0; i--)
                if (Math.Abs(Shoelace(loops[i].pts)) < speckFloor) loops.RemoveAt(i);
            if (loops.Count == 0) return loops;
        }
        Normalize(loops);
        bool droppedNorm = false;
        for (int i = loops.Count - 1; i >= 0; i--)
            if (PolyArea(loops[i].norm) < MinNormArea) { loops.RemoveAt(i); droppedNorm = true; }
        if (loops.Count == 0) return loops;
        if (droppedNorm) Normalize(loops);
        // Build hierarchy AFTER all filtering so parent indices match final output order.
        BuildHierarchy(loops);
        return loops;
    }

    // Rasterize the committed (normalized) geometry so the preview / icon bitmaps
    // are a faithful picture of the placed shape. Containers are painted before
    // their children by depth, even depth = filled ink, odd = hole (white).
    static Bitmap RenderLoops(List<Loop> loops, int tw, int th)
    {
        List<Loop> ordered = new List<Loop>(loops);
        ordered.Sort(delegate(Loop a, Loop b) { return a.depth.CompareTo(b.depth); });
        Bitmap bmp = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
        using (Graphics gg = Graphics.FromImage(bmp))
        {
            gg.Clear(Color.White);
            gg.SmoothingMode = SmoothingMode.AntiAlias;
            double margin = 0.98;
            // Aspect-FIT the whole normalized geometry into the target box instead
            // of assuming a 1.0 span on both axes. After height-based Normalize a
            // wide logo's normalized x-span is > 1.0, so scaling by min(tw,th) used
            // to CLIP its left/right in the fixed-size preview -- "预览显示不完整".
            // Fit by the actual bbox so nothing is ever cut off (letterboxed as needed).
            double nMinX = 1e9, nMaxX = -1e9, nMinY = 1e9, nMaxY = -1e9;
            foreach (Loop lp in loops)
                if (lp.norm != null)
                    foreach (PointD p in lp.norm)
                    {
                        if (p.x < nMinX) nMinX = p.x; if (p.x > nMaxX) nMaxX = p.x;
                        if (p.y < nMinY) nMinY = p.y; if (p.y > nMaxY) nMaxY = p.y;
                    }
            double bw = nMaxX - nMinX, bh = nMaxY - nMinY;
            if (bw < 1e-6) bw = 1; if (bh < 1e-6) bh = 1;
            double s = Math.Min(tw / bw, th / bh) * margin;
            double bcx = (nMinX + nMaxX) / 2.0, bcy = (nMinY + nMaxY) / 2.0;
            double cx = tw / 2.0, cy = th / 2.0;
            foreach (Loop lp in ordered)
            {
                if (lp.norm == null || lp.norm.Count < 3) continue;
                bool even = (lp.depth % 2 == 0);
                PointF[] pts = new PointF[lp.norm.Count];
                for (int k = 0; k < lp.norm.Count; k++)
                    pts[k] = new PointF((float)(cx + (lp.norm[k].x - bcx) * s), (float)(cy - (lp.norm[k].y - bcy) * s));
                GraphicsPath p = new GraphicsPath();
                p.AddPolygon(pts);
                gg.FillPath(even ? Brushes.Black : Brushes.White, p);
                p.Dispose();
            }
        }
        return bmp;
    }

    // Write the auto (Otsu) black & white threshold to a one-line text file so
    // the SKILL panel can seed its threshold field on the first conversion.
    static int DoAutoThr(string input, string outTxt, string log)
    {
        if (!File.Exists(input)) { Log(log, "ERR input not found: " + input); return 4; }
        Gray g = LoadGray(input, log);
        int t = OtsuThreshold(g);
        File.WriteAllText(outTxt, t.ToString(CultureInfo.InvariantCulture) + "\n", new UTF8Encoding(false));
        Log(log, "OK autothr " + t + " -> " + outTxt);
        return 0;
    }

    const int PreviewW = 480;
    const int PreviewH = 240;

    // Precompute an aspect-fitted 480x240 grayscale preview buffer so real-time
    // threshold slider updates only threshold 115,200 bytes and write a raw 8-bit
    // BMP (~1 ms) without re-decoding or running full contour vectorization.
    static void BuildPreviewBuffer(Gray g, int tw, int th, out byte[] lumBuf, out bool[] maskBuf)
    {
        lumBuf = new byte[tw * th];
        maskBuf = new bool[tw * th];
        for (int i = 0; i < lumBuf.Length; i++) lumBuf[i] = 255;
        if (g == null || g.w <= 0 || g.h <= 0) return;

        double margin = 0.96;
        double s = Math.Min((double)tw / g.w, (double)th / g.h) * margin;
        int dw = Math.Max(1, (int)Math.Round(g.w * s));
        int dh = Math.Max(1, (int)Math.Round(g.h * s));
        int ox = (tw - dw) / 2;
        int oy = (th - dh) / 2;
        double rx = (double)g.w / dw;
        double ry = (double)g.h / dh;
        byte[] src = g.lum;
        int sw = g.w, sh = g.h;

        for (int j = 0; j < dh; j++)
        {
            int sy0 = (int)(j * ry);
            int sy1 = Math.Min(sh, Math.Max(sy0 + 1, (int)((j + 1) * ry)));
            int dstRow = (oy + j) * tw + ox;
            for (int i = 0; i < dw; i++)
            {
                int sx0 = (int)(i * rx);
                int sx1 = Math.Min(sw, Math.Max(sx0 + 1, (int)((i + 1) * rx)));
                int sum = 0, cnt = 0;
                for (int sy = sy0; sy < sy1; sy++)
                {
                    int sRow = sy * sw;
                    for (int sx = sx0; sx < sx1; sx++)
                    {
                        sum += src[sRow + sx];
                        cnt++;
                    }
                }
                int dstIdx = dstRow + i;
                lumBuf[dstIdx] = (byte)(cnt > 0 ? (sum / cnt) : 255);
                maskBuf[dstIdx] = true;
            }
        }
    }

    // Write an 8-bit indexed grayscale BMP directly (palette 0=white, 255=black,
    // matching Save8bitRamp) with zero GDI+ overhead.
    static int WriteFastPreviewBmp(byte[] prevLum, bool[] prevMask, int w, int h, int thr, bool inv, string outPath)
    {
        int stride = (w + 3) & ~3;
        int imgSize = stride * h;
        int off = 14 + 40 + 1024;
        int fileSize = off + imgSize;
        byte[] buf = new byte[fileSize];

        // BITMAPFILEHEADER
        buf[0] = (byte)'B'; buf[1] = (byte)'M';
        WriteInt32LE(buf, 2, fileSize);
        WriteInt32LE(buf, 10, off);

        // BITMAPINFOHEADER
        WriteInt32LE(buf, 14, 40);
        WriteInt32LE(buf, 18, w);
        WriteInt32LE(buf, 22, h);
        buf[26] = 1; buf[27] = 0; // planes = 1
        buf[28] = 8; buf[29] = 0; // bpp = 8
        WriteInt32LE(buf, 34, imgSize);
        WriteInt32LE(buf, 38, 2835);
        WriteInt32LE(buf, 42, 2835);
        WriteInt32LE(buf, 46, 256);
        WriteInt32LE(buf, 50, 256);

        // Palette: index i -> shade (255 - i), so 0 = white, 255 = black
        int palOff = 54;
        for (int i = 0; i < 256; i++)
        {
            byte shade = (byte)(255 - i);
            buf[palOff++] = shade;
            buf[palOff++] = shade;
            buf[palOff++] = shade;
            buf[palOff++] = 0;
        }

        int inkCount = 0;
        for (int y = 0; y < h; y++)
        {
            int srcRow = (h - 1 - y) * w;
            int dstRow = off + y * stride;
            for (int x = 0; x < w; x++)
            {
                int si = srcRow + x;
                if (prevMask[si])
                {
                    bool dark = prevLum[si] <= thr;
                    bool on = inv ? !dark : dark;
                    if (on)
                    {
                        buf[dstRow + x] = 255;
                        inkCount++;
                    }
                }
            }
        }
        File.WriteAllBytes(outPath, buf);
        return inkCount;
    }

    static void WriteInt32LE(byte[] b, int o, int v)
    {
        b[o] = (byte)(v & 0xFF);
        b[o + 1] = (byte)((v >> 8) & 0xFF);
        b[o + 2] = (byte)((v >> 16) & 0xFF);
        b[o + 3] = (byte)((v >> 24) & 0xFF);
    }

    // ---- persistent IPC worker (serve mode) ----------------------------------
    static string _cachePath = null;
    static DateTime _cacheMtime = DateTime.MinValue;
    static Gray _cacheGray = null;
    static int _cacheOtsu = 128;
    static byte[] _cachePrevLum = null;
    static bool[] _cachePrevMask = null;

    static Gray EnsureCachedGray(string path, string log)
    {
        DateTime mt = File.GetLastWriteTimeUtc(path);
        if (_cacheGray != null &&
            string.Equals(_cachePath, path, StringComparison.OrdinalIgnoreCase) &&
            _cacheMtime == mt)
        {
            return _cacheGray;
        }
        Gray g = LoadGray(path, log);
        _cachePath = path;
        _cacheMtime = mt;
        _cacheGray = g;
        _cacheOtsu = OtsuThreshold(g);
        BuildPreviewBuffer(g, PreviewW, PreviewH, out _cachePrevLum, out _cachePrevMask);
        return g;
    }

    static string HandleProtocolLine(string line, bool allowUtf8Fallback, byte[] rawBytes)
    {
        string[] parts = line.Split('\t');
        string op = parts[0].ToUpperInvariant();
        if (op == "QUIT" || op == "EXIT") return "QUIT";
        try
        {
            if (op == "PREVIEW" && parts.Length >= 5)
            {
                string inPath = parts[1];
                string outBmp = parts[4];
                if (!File.Exists(inPath) && allowUtf8Fallback && rawBytes != null)
                {
                    string utf8Line = Encoding.UTF8.GetString(rawBytes).TrimEnd('\r', '\n');
                    string[] up = utf8Line.Split('\t');
                    if (up.Length >= 5 && File.Exists(up[1])) { parts = up; inPath = up[1]; outBmp = up[4]; }
                }
                int thr = ParseI(parts[2], 128);
                int inv = ParseI(parts[3], 0);
                if (!File.Exists(inPath)) return "ERR\tnot_found";
                EnsureCachedGray(inPath, null);
                if (thr < 0) thr = _cacheOtsu;
                if (thr < 0) thr = 0; else if (thr > 255) thr = 255;
                int inkCount = WriteFastPreviewBmp(_cachePrevLum, _cachePrevMask, PreviewW, PreviewH, thr, inv != 0, outBmp);
                return "OK\t" + thr.ToString(CultureInfo.InvariantCulture) + "\t" + inkCount.ToString(CultureInfo.InvariantCulture);
            }
            else if (op == "COMMIT" && parts.Length >= 9)
            {
                string inPath = parts[1];
                if (!File.Exists(inPath) && allowUtf8Fallback && rawBytes != null)
                {
                    string utf8Line = Encoding.UTF8.GetString(rawBytes).TrimEnd('\r', '\n');
                    string[] up = utf8Line.Split('\t');
                    if (up.Length >= 9 && File.Exists(up[1])) { parts = up; inPath = up[1]; }
                }
                int thr = ParseI(parts[2], 128);
                int inv = ParseI(parts[3], 0);
                string contoursIl = parts[4];
                string iconLo = parts[5];
                string iconHi = parts[6];
                string key = parts[7];
                string label = parts[8];
                if (!File.Exists(inPath)) return "ERR\tnot_found";
                Gray g = EnsureCachedGray(inPath, null);
                if (thr < 0) thr = _cacheOtsu;
                if (thr < 0) thr = 0; else if (thr > 255) thr = 255;
                int rc = CommitFromGray(g, inPath, thr, inv, contoursIl, iconLo, iconHi, key, label, null);
                return (rc == 0) ? "OK\t0" : ("ERR\tcode_" + rc.ToString(CultureInfo.InvariantCulture));
            }
            return "ERR\tbad_cmd";
        }
        catch (Exception ex)
        {
            string msg = (ex.Message ?? "error").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            return "ERR\t" + msg;
        }
    }

    static int DoServe()
    {
        _serveMode = true;
        Encoding enc = Encoding.Default;
        using (StreamReader sr = new StreamReader(Console.OpenStandardInput(), enc))
        using (StreamWriter sw = new StreamWriter(Console.OpenStandardOutput(), enc))
        {
            sw.AutoFlush = true;
            sw.WriteLine("READY");
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                line = line.TrimEnd('\r', '\n');
                if (line.Length == 0) continue;
                string reply = HandleProtocolLine(line, false, null);
                if (reply == "QUIT") { sw.WriteLine("OK\tBYE"); break; }
                sw.WriteLine(reply);
            }
        }
        return 0;
    }

    // File-mailbox daemon mode for Allegro PCB Editor (which lacks ipcBeginProcess).
    // Watches <sessionDir>\req.txt, executes PREVIEW/COMMIT against the in-RAM cached
    // Gray image (~1 ms per slider update), and atomically writes <sessionDir>\resp.txt.
    // Auto-exits on QUIT or after 10 minutes of inactivity so no orphan process remains.
    static int DoDaemon(string sessionDir)
    {
        _serveMode = true;
        if (string.IsNullOrEmpty(sessionDir)) return 3;
        Directory.CreateDirectory(sessionDir);
        string readyPath = Path.Combine(sessionDir, "ready.txt");
        string reqPath = Path.Combine(sessionDir, "req.txt");
        string respTmp = Path.Combine(sessionDir, "resp.tmp");
        string respPath = Path.Combine(sessionDir, "resp.txt");

        try { File.WriteAllText(readyPath, "READY\n", new UTF8Encoding(false)); } catch { }
        DateTime lastActive = DateTime.UtcNow;

        while (true)
        {
            if (File.Exists(reqPath))
            {
                byte[] raw = null;
                for (int tries = 0; tries < 5; tries++)
                {
                    try { raw = File.ReadAllBytes(reqPath); break; }
                    catch { System.Threading.Thread.Sleep(2); }
                }
                try { File.Delete(reqPath); } catch { }

                if (raw != null && raw.Length > 0)
                {
                    lastActive = DateTime.UtcNow;
                    string line = Encoding.Default.GetString(raw).TrimEnd('\r', '\n');
                    int nl = line.IndexOf('\n');
                    if (nl >= 0) line = line.Substring(0, nl).TrimEnd('\r');
                    string reply = HandleProtocolLine(line, true, raw);
                    if (reply == "QUIT")
                    {
                        try { if (File.Exists(readyPath)) File.Delete(readyPath); } catch { }
                        break;
                    }
                    try
                    {
                        File.WriteAllBytes(respTmp, Encoding.Default.GetBytes(reply + "\n"));
                        if (File.Exists(respPath)) File.Delete(respPath);
                        File.Move(respTmp, respPath);
                    }
                    catch { }
                }
            }
            else
            {
                if ((DateTime.UtcNow - lastActive).TotalMinutes >= 10.0)
                {
                    try { if (File.Exists(readyPath)) File.Delete(readyPath); } catch { }
                    break;
                }
                System.Threading.Thread.Sleep(2);
            }
        }
        return 0;
    }

    static int DoPreview(string input, int thr, int inv, string previewBmp, string log)
    {
        if (!File.Exists(input)) { Log(log, "ERR input not found: " + input); return 4; }
        Gray g = LoadGray(input, log);
        thr = ResolveThreshold(g, thr);
        try { File.WriteAllText(previewBmp + ".thr", thr.ToString(CultureInfo.InvariantCulture), new UTF8Encoding(false)); }
        catch { }
        byte[] prevLum; bool[] prevMask;
        BuildPreviewBuffer(g, PreviewW, PreviewH, out prevLum, out prevMask);
        int on = WriteFastPreviewBmp(prevLum, prevMask, PreviewW, PreviewH, thr, inv != 0, previewBmp);
        if (on == 0) { Log(log, "WARN empty ink mask (adjust threshold/invert)"); }
        Log(log, "OK preview " + g.w + "x" + g.h + " ink=" + on);
        return 0;
    }

    static int DoRender(string input, int thr, int inv, string outBmp, string log)
    {
        // Self check: render traced hierarchy back as fill; should match silhouette.
        Gray g = LoadGray(input, log);
        bool[] ink = ToInk(g, thr, inv != 0);
        List<Loop> loops = TraceContours(ink, g.w, g.h);
        for (int i = loops.Count - 1; i >= 0; i--)
            if (Math.Abs(ShoelaceF(loops[i].pts)) < 3) loops.RemoveAt(i);
        BuildHierarchy(loops);
        Bitmap bmp = new Bitmap(g.w, g.h, PixelFormat.Format32bppArgb);
        using (Graphics gg = Graphics.FromImage(bmp))
        {
            gg.Clear(Color.White);
            gg.SmoothingMode = SmoothingMode.None;
            foreach (Loop lp in loops)
                if (lp.depth % 2 == 0)
                {
                    GraphicsPath p = new GraphicsPath();
                    p.AddPolygon(lp.pts.ToArray());
                    gg.FillPath(Brushes.Black, p); p.Dispose();
                }
            foreach (Loop lp in loops)
                if (lp.depth % 2 == 1)
                {
                    GraphicsPath p = new GraphicsPath();
                    p.AddPolygon(lp.pts.ToArray());
                    gg.FillPath(Brushes.White, p); p.Dispose();
                }
        }
        bmp.Save(outBmp, ImageFormat.Bmp);
        bmp.Dispose();
        Log(log, "OK render loops=" + loops.Count);
        return 0;
    }
    static double ShoelaceF(List<PointF> p) { return Shoelace(p); }

    static int DoCommit(string input, int thr, int inv, string contoursIl, string iconLo, string iconHi, string key, string label, string log)
    {
        if (!File.Exists(input)) { Log(log, "ERR input not found: " + input); return 4; }
        Gray g = LoadGray(input, log);
        thr = ResolveThreshold(g, thr);
        return CommitFromGray(g, input, thr, inv, contoursIl, iconLo, iconHi, key, label, log);
    }

    static int CommitFromGray(Gray g, string input, int thr, int inv, string contoursIl, string iconLo, string iconHi, string key, string label, string log)
    {
        bool[] ink = ToInk(g, thr, inv != 0);
        int on = 0; for (int i = 0; i < ink.Length; i++) if (ink[i]) on++;
        if (on == 0) { Log(log, "ERR empty ink mask"); return 5; }
        List<Loop> loops = IsVector(input)
            ? BuildLoops(g, ink, VectorRdpEps, VectorMinSpeck, 1)
            : BuildLoops(g, ink);
        if (loops.Count == 0) { Log(log, "ERR no contours produced"); return 6; }

        string entry = BuildSkillEntry(key, label, loops);
        // Emit a loadable statement: after load(), car(_mts_import_entry) is the new glyph entry.
        File.WriteAllText(contoursIl,
            "_mts_import_entry = list(\r\n  " + entry + "\r\n)\r\n",
            new UTF8Encoding(false));

        // Icon bitmaps are rendered from the SAME committed geometry as the
        // preview and the placed shape. The canvas ASPECT is derived from the
        // normalized geometry bounding box (Normalize makes the longer axis span
        // 1.0) instead of a fixed 2:1 box, so a tall logo is not squeezed into a
        // wide letterbox and a wide logo keeps its height -- i.e. the thumbnail
        // reflects the image's own proportions ("auto-detect image height").
        bool writeLo = !string.IsNullOrEmpty(iconLo) && iconLo != "-";
        bool writeHi = !string.IsNullOrEmpty(iconHi) && iconHi != "-";
        if (writeLo || writeHi)
        {
            double nMinX = 1e9, nMaxX = -1e9, nMinY = 1e9, nMaxY = -1e9;
            foreach (Loop lp in loops)
                foreach (PointD p in lp.norm)
                {
                    if (p.x < nMinX) nMinX = p.x; if (p.x > nMaxX) nMaxX = p.x;
                    if (p.y < nMinY) nMinY = p.y; if (p.y > nMaxY) nMaxY = p.y;
                }
            double nW = nMaxX - nMinX, nH = nMaxY - nMinY;
            if (nW < 1e-6) nW = 1; if (nH < 1e-6) nH = 1;
            int loLong = 72, hiLong = 144;
            int loW, loH, hiW, hiH;
            if (nW >= nH) { double ar = nH / nW; loW = loLong; loH = (int)Math.Round(loLong * ar); hiW = hiLong; hiH = (int)Math.Round(hiLong * ar); }
            else { double ar = nW / nH; loH = loLong; loW = (int)Math.Round(loLong * ar); hiH = hiLong; hiW = (int)Math.Round(hiLong * ar); }
            if (loW < 16) loW = 16; if (loH < 16) loH = 16;
            if (hiW < 32) hiW = 32; if (hiH < 32) hiH = 32;
            if (writeLo) using (Bitmap bLo = RenderLoops(loops, loW, loH)) Save8bitRamp(bLo, iconLo);
            if (writeHi) using (Bitmap bHi = RenderLoops(loops, hiW, hiH)) Save8bitRamp(bHi, iconHi);
        }

        Log(log, "OK commit loops=" + loops.Count + " pts=" + TotalPts(loops) + " key=" + key);
        return 0;
    }
    static double PolyArea(List<PointD> p)
    {
        double s = 0;
        for (int i = 0, n = p.Count; i < n; i++)
        {
            PointD a = p[i], b = p[(i + 1) % n];
            s += a.x * b.y - b.x * a.y;
        }
        return Math.Abs(s / 2.0);
    }
    static int TotalPts(List<Loop> loops) { int c = 0; foreach (Loop l in loops) c += l.norm.Count; return c; }

    static int SelfTest(string log)
    {
        // Make a small test image with a ring (donut) -> expect 2 loops: depth0 + depth1.
        int w = 100, h = 100;
        Gray g = new Gray(); g.w = w; g.h = h; g.lum = new byte[w * h];
        for (int i = 0; i < w * h; i++) g.lum[i] = 255;
        for (int j = 20; j < 80; j++)
            for (int i = 20; i < 80; i++)
            {
                double dx = i - 50, dy = j - 50, r = Math.Sqrt(dx * dx + dy * dy);
                if (r < 30 && r > 12) g.lum[i + j * w] = 0; // ring
            }
        bool[] ink = ToInk(g, 128, false);
        List<Loop> loops = TraceContours(ink, w, h);
        foreach (Loop l in loops) l.pts = RDP(l.pts, RdpEps);
        for (int i = loops.Count - 1; i >= 0; i--) if (loops[i].pts.Count < 3) loops.RemoveAt(i);
        BuildHierarchy(loops);
        int d0 = 0, d1 = 0; foreach (Loop l in loops) { if (l.depth == 0) d0++; else if (l.depth == 1) d1++; }
        bool ok = (d0 >= 1 && d1 >= 1);
        Log(log, "selftest donut loops=" + loops.Count + " depth0=" + d0 + " depth1=" + d1 + " => " + (ok ? "PASS" : "FAIL"));
        // square: expect 1 loop depth0
        for (int i = 0; i < w * h; i++) g.lum[i] = 255;
        for (int j = 30; j < 70; j++) for (int i = 30; i < 70; i++) g.lum[i + j * w] = 0;
        ink = ToInk(g, 128, false);
        loops = TraceContours(ink, w, h);
        foreach (Loop l in loops) l.pts = RDP(l.pts, RdpEps);
        for (int i = loops.Count - 1; i >= 0; i--) if (loops[i].pts.Count < 3) loops.RemoveAt(i);
        BuildHierarchy(loops);
        bool ok2 = (loops.Count == 1 && loops[0].depth == 0);
        Log(log, "selftest square loops=" + loops.Count + " => " + (ok2 ? "PASS" : "FAIL"));

        // hierarchy index integrity after BuildLoops MinNormArea filtering
        int bw = 1200, bh = 1200;
        Gray g3 = new Gray(); g3.w = bw; g3.h = bh; g3.lum = new byte[bw * bh];
        for (int i = 0; i < bw * bh; i++) g3.lum[i] = 255;
        // 1-pixel speck at top-left (area=1.0 > VectorMinSpeck=0.5, normArea ~ 8e-7 < MinNormArea=1e-6)
        g3.lum[2 + 2 * bw] = 0;
        // thin hollow rectangular ring spanning ~1100px vertically (small total ink area so speck survives speckFloor)
        for (int j = 50; j < 1150; j++) { g3.lum[50 + j * bw] = 0; g3.lum[250 + j * bw] = 0; }
        for (int i = 50; i <= 250; i++) { g3.lum[i + 50 * bw] = 0; g3.lum[i + 1149 * bw] = 0; }
        List<Loop> built = BuildLoops(g3, ToInk(g3, 128, false), VectorRdpEps, VectorMinSpeck, 0);
        bool ok3 = built.Count == 2;
        foreach (Loop lp in built)
        {
            if (lp.depth == 0 && lp.parent != -1) ok3 = false;
            if (lp.depth > 0 && (lp.parent < 0 || lp.parent >= built.Count || built[lp.parent].depth != lp.depth - 1))
                ok3 = false;
        }
        Log(log, "selftest parent-index integrity loops=" + built.Count + " => " + (ok3 ? "PASS" : "FAIL"));

        // 3-level bullseye (outer ring + hole + inner solid island: depth 0, 1, 2)
        for (int i = 0; i < w * h; i++) g.lum[i] = 255;
        for (int j = 10; j < 90; j++)
            for (int i = 10; i < 90; i++)
            {
                double dx = i - 50, dy = j - 50, r = Math.Sqrt(dx * dx + dy * dy);
                if ((r < 36 && r > 22) || r < 10) g.lum[i + j * w] = 0;
            }
        List<Loop> bull = BuildLoops(g, ToInk(g, 128, false));
        int bd0 = 0, bd1 = 0, bd2 = 0;
        foreach (Loop lp in bull)
        {
            if (lp.depth == 0) bd0++;
            else if (lp.depth == 1) bd1++;
            else if (lp.depth == 2) bd2++;
        }
        bool ok4 = (bull.Count == 3 && bd0 == 1 && bd1 == 1 && bd2 == 1);
        Log(log, "selftest bullseye depth0/1/2=" + bd0 + "/" + bd1 + "/" + bd2 + " => " + (ok4 ? "PASS" : "FAIL"));
        return (ok && ok2 && ok3 && ok4) ? 0 : 1;
    }

    struct PointD
    {
        public double x, y;
        public PointD(double x, double y) { this.x = x; this.y = y; }
    }
}
