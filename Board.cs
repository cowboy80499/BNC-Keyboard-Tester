using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace BncKeyboardTester
{
    /// <summary>One physical key on the 75% board.</summary>
    public sealed class KeyDef
    {
        public string Label, Lcd; public float X, W; public int Row; public char T; public bool Arrow;
        public int Code;                         // scan code | (extended ? 0x100 : 0)
        public RectangleF Cell; public float CX, CY;   // cell in px, centre in key units
        // ---- state ----
        public int N, P; public bool On, Done, Held; public Color C = Color.White;
        public float Sink, OnAmt, HeldAmt, Meter;
        public double RippleAt = -9, WaveAt = -9, WaveDur = .45, PopAt = -9, ChatterAt = -9, RelAt = -1;
        public Color WaveC = Color.White; public bool WaveParty;
    }

    static class Fonts
    {
        static readonly List<PrivateFontCollection> keep = new List<PrivateFontCollection>();
        public static FontFamily Mono, Head, Body, Sym;
        public static void Init()
        {
            Mono = Load("JetBrainsMono-SemiBold.ttf", "Consolas");
            Head = Load("SpaceGrotesk-Bold.ttf", "Segoe UI");
            Body = Load("SpaceGrotesk-Medium.ttf", "Segoe UI");
            try { Sym = new FontFamily("Segoe UI Symbol"); } catch { Sym = Mono; }
        }
        static FontFamily Load(string file, string fallback)
        {
#if SHOT
            try { return new FontFamily(fallback == "Consolas" ? "DejaVu Sans Mono" : "DejaVu Sans"); } catch { }
#endif
            try
            {
                var asm = Assembly.GetExecutingAssembly(); string res = null;
                foreach (var n in asm.GetManifestResourceNames()) if (n.EndsWith(file, StringComparison.OrdinalIgnoreCase)) res = n;
                if (res != null)
                {
                    byte[] data;
                    using (var s = asm.GetManifestResourceStream(res)) using (var ms = new MemoryStream()) { s.CopyTo(ms); data = ms.ToArray(); }
                    IntPtr p = Marshal.AllocCoTaskMem(data.Length); Marshal.Copy(data, 0, p, data.Length);
                    var pfc = new PrivateFontCollection(); pfc.AddMemoryFont(p, data.Length); keep.Add(pfc);
                    return pfc.Families[0];
                }
            }
            catch { }
            try { return new FontFamily(fallback); } catch { return FontFamily.GenericMonospace; }
        }
        public static Font Make(FontFamily f, float px)
        {
            foreach (var st in new[] { FontStyle.Regular, FontStyle.Bold })
                if (f.IsStyleAvailable(st)) return new Font(f, Math.Max(1f, px), st, GraphicsUnit.Pixel);
            return new Font(FontFamily.GenericSansSerif, Math.Max(1f, px), GraphicsUnit.Pixel);
        }
    }

    /// <summary>All keyboard logic + drawing (no WinForms dependency, so it can be unit-rendered).</summary>
    public sealed class Board
    {
        public int W, H; float u;
        public readonly List<KeyDef> Keys = new List<KeyDef>();
        readonly Dictionary<int, KeyDef> map = new Dictionary<int, KeyDef>();
        readonly HashSet<int> down = new HashSet<int>();
        static readonly Color[] Heat = {
            ColorTranslator.FromHtml("#4da3ff"), ColorTranslator.FromHtml("#38e1b0"), ColorTranslator.FromHtml("#9be564"), ColorTranslator.FromHtml("#ffd21e"),
            ColorTranslator.FromHtml("#ff8a3d"), ColorTranslator.FromHtml("#ff4d6d"), ColorTranslator.FromHtml("#c06bff"), Color.White };
        static readonly Color Yellow = ColorTranslator.FromHtml("#f2c500");
        static Color Hx(string s) { return ColorTranslator.FromHtml(s); }

        // ---- layout rects ----
        RectangleF caseR, knobR, lcdR, chinR, xR; float rowX0, rowY0, headerY, fs1, fs2;
        Bitmap bg, front;
        // ---- global state ----
        bool active, celebrated; double dim, lastT = -1, okAt = -9, holdStart = -1, escStart = -1; KeyDef lastKey;
        float rot, angle, hold; bool holding; int chinCount; readonly float[] chinAmt = new float[8];
        string lcdTop = "0/80", lcdMid = "\u2014", lcdBot = "ready"; int total;
        public bool HoverKnob, HoverX; public bool ExitRequested;

        public Board(int w, int h) { BuildKeys(); Resize(w, h); }

        // ================= layout =================
        void BuildKeys()
        {
            int row = 0; float x = 0;
            Action<string, int, bool, float, char, bool> add = (label, scan, ext, w, t, arrow) =>
            {
                var k = new KeyDef { Label = label, X = x, W = w, Row = row, T = t, Arrow = arrow, Code = scan | (ext ? 0x100 : 0) };
                k.Lcd = LcdName(label); k.CX = x + w / 2; k.CY = row + .5f; Keys.Add(k); map[k.Code] = k; x += w;
            };
            Action<float> gap = g => { x += g; };
            Action nl = () => { row++; x = 0; };
            // row 0
            add("Esc", 0x01, false, 1, 'y', false); gap(.25f);
            for (int i = 0; i < 4; i++) add("F" + (i + 1), 0x3B + i, false, 1, 'l', false); gap(.25f);
            for (int i = 4; i < 8; i++) add("F" + (i + 1), 0x3B + i, false, 1, 'd', false); gap(.25f);
            add("F9", 0x43, false, 1, 'l', false); add("F10", 0x44, false, 1, 'l', false); add("F11", 0x57, false, 1, 'l', false); add("F12", 0x58, false, 1, 'l', false); gap(.25f);
            add("Del", 0x53, true, 1, 'd', false);
            // row 1
            nl(); string nums = "`1234567890-="; int[] ns = { 0x29, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 };
            for (int i = 0; i < nums.Length; i++) add(nums[i].ToString(), ns[i], false, 1, 'l', false);
            add("Backspace", 0x0E, false, 2, 'd', false); add("Home", 0x47, true, 1, 'd', false);
            // row 2
            nl(); add("Tab", 0x0F, false, 1.5f, 'd', false); string q = "QWERTYUIOP";
            for (int i = 0; i < q.Length; i++) add(q[i].ToString(), 0x10 + i, false, 1, 'l', false);
            add("[", 0x1A, false, 1, 'l', false); add("]", 0x1B, false, 1, 'l', false); add("\\", 0x2B, false, 1.5f, 'l', false); add("PgUp", 0x49, true, 1, 'd', false);
            // row 3
            nl(); add("Caps", 0x3A, false, 1.75f, 'd', false); string a = "ASDFGHJKL";
            for (int i = 0; i < a.Length; i++) add(a[i].ToString(), 0x1E + i, false, 1, 'l', false);
            add(";", 0x27, false, 1, 'l', false); add("'", 0x28, false, 1, 'l', false); add("Enter", 0x1C, false, 2.25f, 'y', false); add("PgDn", 0x51, true, 1, 'd', false);
            // row 4
            nl(); add("Shift", 0x2A, false, 2.25f, 'd', false); string z = "ZXCVBNM";
            for (int i = 0; i < z.Length; i++) add(z[i].ToString(), 0x2C + i, false, 1, 'l', false);
            add(",", 0x33, false, 1, 'l', false); add(".", 0x34, false, 1, 'l', false); add("/", 0x35, false, 1, 'l', false);
            add("Shift", 0x36, true, 1.75f, 'd', false); add("\u2191", 0x48, true, 1, 'd', true);
            // row 5
            nl(); add("Ctrl", 0x1D, false, 1.25f, 'd', false); add("Win", 0x5B, true, 1.25f, 'd', false); add("Alt", 0x38, false, 1.25f, 'd', false);
            add("", 0x39, false, 6.25f, 'y', false); add("Alt", 0x38, true, 1.5f, 'd', false); add("Ctrl", 0x1D, true, 1.5f, 'd', false);
            add("\u2190", 0x4B, true, 1, 'd', true); add("\u2193", 0x50, true, 1, 'd', true); add("\u2192", 0x4D, true, 1, 'd', true);
        }
        static string LcdName(string l)
        {
            switch (l)
            {
                case "": return "Spc"; case "Esc": return "Esca"; case "Del": return "Dele"; case "Backspace": return "Back"; case "Caps": return "Caps";
                case "Enter": return "Ente"; case "Shift": return "Shif"; case "Ctrl": return "Cont"; case "Win": return "Meta"; case "PgUp": return "Page"; case "PgDn": return "Page";
                case "\u2191": case "\u2193": case "\u2190": case "\u2192": return "Arro";
            }
            return l.Length == 1 ? l.ToLowerInvariant() : l;
        }
        public int KeyCount { get { return Keys.Count; } }

        public void Resize(int w, int h)
        {
            W = w; H = h; if (Fonts.Mono == null) Fonts.Init();
            u = Math.Max(26f, Math.Min(180f, Math.Min((W - 64) / 16.8f, (H - 200) / 7.3f)));
            fs1 = Math.Max(20f, Math.Min(44f, u * .46f)); fs2 = Math.Max(13f, Math.Min(19f, u * .22f));
            float headerH = fs1 * 1.25f + 4 + fs2 * 1.3f, pad = u * .28f, caseW = u * 16.6f, caseH = pad * 2 + 6 * u + u * .22f + 14;
            float block = 20 + headerH + 22 + 4 + caseH + 4 + 20, top = (H - block) / 2f;
            headerY = top + 20; float cy = headerY + headerH + 22 + 4, cx = (W - caseW) / 2f;
            caseR = new RectangleF(cx, cy, caseW, caseH); rowX0 = cx + pad; rowY0 = cy + pad;
            foreach (var k in Keys) k.Cell = new RectangleF(rowX0 + k.X * u, rowY0 + k.Row * u, k.W * u, u);
            knobR = new RectangleF(rowX0 + 15 * u + 4, rowY0 + 4, u - 8, u - 8);
            lcdR = new RectangleF(rowX0 + 15 * u + 4, rowY0 + 4 * u + 4, u - 8, u - 8);
            float chinW = u * 6; chinR = new RectangleF(cx + (caseW - chinW) / 2f, rowY0 + 6 * u + u * .22f, chinW, 14);
            xR = new RectangleF(W - 16 - 40, 14, 40, 40);
            BuildCaches();
        }

        // ================= caches (static layers) =================
        void BuildCaches()
        {
            if (bg != null) bg.Dispose(); if (front != null) front.Dispose();
            bg = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bg))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Hx("#16181c"));
                var ell = new GraphicsPath(); float rx = 1100 * .72f, ry = 520 * .72f, ccx = W / 2f, ccy = H * .25f;
                ell.AddEllipse(ccx - rx, ccy - ry, rx * 2, ry * 2);
                using (var pb = new PathGradientBrush(ell))
                {
                    pb.CenterColor = Hx("#2c2f36"); pb.SurroundColors = new[] { Color.FromArgb(0, Hx("#2c2f36")) };
                    g.FillPath(pb, ell);
                }
            }
            front = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(front))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                DrawHeader(g); DrawCase(g);
                foreach (var k in Keys) DrawSocket(g, k.Cell);
                foreach (var k in Keys) DrawKey(g, k, 0, true);
                DrawChinPill(g);
            }
        }

        // ================= helpers =================
        static GraphicsPath RR(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= .5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        static RectangleF Inf(RectangleF r, float d) { return new RectangleF(r.X - d, r.Y - d, r.Width + 2 * d, r.Height + 2 * d); }
        static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        static Color A(Color c, float a) { return Color.FromArgb((int)Math.Max(0, Math.Min(255, a * 255)), c); }
        static void Fill(Graphics g, Color c, RectangleF r, float rad) { using (var b = new SolidBrush(c)) using (var p = RR(r, rad)) g.FillPath(b, p); }
        static void Glow(Graphics g, RectangleF r, float rad, Color c, float blur, float alpha)
        {
            if (alpha < .01f || blur < 1) return;
            const int steps = 12;
            for (int k = steps; k >= 1; k--) { float sp = blur * k / steps; Fill(g, A(c, alpha * .085f), Inf(r, sp), rad + sp); }
        }
        static readonly StringFormat SF = StringFormat.GenericTypographic;
        static StringFormat SFc() { var f = new StringFormat(StringFormat.GenericTypographic); f.Alignment = StringAlignment.Center; f.LineAlignment = StringAlignment.Center; return f; }
        static float Ease(float t) { t = Math.Max(0, Math.Min(1, t)); return 1 - (1 - t) * (1 - t); }

        // ================= static parts =================
        void DrawHeader(Graphics g)
        {
            using (var f1 = Fonts.Make(Fonts.Head, fs1)) using (var f2 = Fonts.Make(Fonts.Body, fs2))
            {
                string a = "BNC", b = " Laptop & Computers \u00B7 Keyboard Tester";
                float wa = g.MeasureString(a, f1, 9999, SF).Width, wb = g.MeasureString(b, f1, 9999, SF).Width + fs1 * .25f;

                // Logo ki jagah aur size calculate karo
                float logoSize = fs1 * 1.1f;
                float totalWidth = wa + wb + (logoSize > 0 ? logoSize + 12 : 0);
                float x = (W - totalWidth) / 2f;

                // Logo draw karo (Yellow border ke sath)
                LogoManager.DrawLogo(g, new RectangleF(x, headerY + (fs1 - logoSize) / 2, logoSize, logoSize), Yellow);
                x += logoSize + 12; // Text ko logo ke baad shift karo

                using (var by = new SolidBrush(Yellow)) using (var bw = new SolidBrush(Hx("#ecebe6")))
                { g.DrawString(a, f1, by, x, headerY, SF); g.DrawString(b, f1, bw, x + wa, headerY, SF); }
                using (var by = new SolidBrush(Yellow)) using (var bw = new SolidBrush(Hx("#ecebe6")))
                { g.DrawString(a, f1, by, x, headerY, SF); g.DrawString(b, f1, bw, x + wa, headerY, SF); }
                string sub = "Press any key to test it. Hold the knob at the top right to reset. Hold Esc for 2 seconds to exit.";
                float sw = g.MeasureString(sub, f2, 9999, SF).Width;
                using (var bm = new SolidBrush(Hx("#9a9da3"))) g.DrawString(sub, f2, bm, (W - sw) / 2f, headerY + fs1 * 1.25f + 4, SF);
            }
        }
        void DrawCase(Graphics g)
        {
            // soft drop shadow: 0 30px 60px -20px #000
            var sr = Inf(caseR, -20); sr.Y += 30;
            for (int k = 8; k >= 1; k--) Fill(g, A(Color.Black, .075f), Inf(sr, 30f * k / 8f), 14 + 30f * k / 8f);
            using (var p = RR(caseR, 14)) using (var br = new LinearGradientBrush(caseR, Hx("#1a1b1e"), Hx("#0b0c0d"), 90f)) g.FillPath(br, p);
            using (var pen = new Pen(Color.Black, 1f)) using (var p = RR(Inf(caseR, -.5f), 14)) g.DrawPath(pen, p);
            using (var pen = new Pen(Hx("#34363b"), 1f)) g.DrawLine(pen, caseR.X + 12, caseR.Y + 1.5f, caseR.Right - 12, caseR.Y + 1.5f);
        }
        void DrawSocket(Graphics g, RectangleF cell)
        {
            float gap = u * 0.02f;
            var r = new RectangleF(cell.X + gap, cell.Y + gap, cell.Width - gap * 2, cell.Height - gap * 2);
            Fill(g, Hx("#2a2d33"), r, 9);
            var ir = Inf(r, -1f);
            var old = g.Clip; using (var p = RR(ir, 8)) { g.SetClip(p, CombineMode.Intersect);
                using (var br = new LinearGradientBrush(new RectangleF(ir.X, ir.Y, ir.Width, 7), A(Color.Black, .62f), A(Color.Black, 0f), 90f)) g.FillRectangle(br, ir.X, ir.Y, ir.Width, 7);
                g.Clip = old; }
            using (var pen = new Pen(Hx("#3d4048"), 1f)) using (var p = RR(Inf(r, -.5f), 9)) g.DrawPath(pen, p);
        }
        void DrawChinPill(Graphics g) { Fill(g, Hx("#050607"), chinR, 6); }

        // ================= keys =================
        bool IsIdle(KeyDef k, double now)
        {
            return !k.On && !k.Held && k.Sink < .002f && k.OnAmt < .002f && k.HeldAmt < .002f && k.Meter < .002f && k.RelAt < 0 &&
                   now - k.RippleAt > .65 && now - k.WaveAt > k.WaveDur + .05 && now - k.PopAt > .4 && now - k.ChatterAt > .65;
        }

        void DrawKey(Graphics g, KeyDef k, double now, bool idle)
        {
            float pad = u * 0.08f;
            var cap = new RectangleF(k.Cell.X + pad, k.Cell.Y + pad, k.Cell.Width - pad * 2, k.Cell.Height - pad * 2);
            float dy = 0, sc = 1;
            if (!idle)
            {
                dy = 4 * k.Sink; sc = 1 - .03f * k.Sink;
                float pt = (float)((now - k.PopAt) / .36);
                if (pt >= 0 && pt < 1) { float p = pt < .4f ? Ease(pt / .4f) : pt < .5f ? 1f : 1f - Ease((pt - .5f) / .5f); dy = 4 - 8 * p; sc = .97f + .06f * p; }
            }
            float cw = cap.Width * sc, ch = cap.Height * sc;
            var cr = new RectangleF(cap.X + (cap.Width - cw) / 2, cap.Y + (cap.Height - ch) / 2 + dy, cw, ch);
            Color c = k.C; float on = idle ? 0 : k.OnAmt, held = idle ? 0 : k.HeldAmt;
            float wt = idle ? 0 : (float)((now - k.WaveAt) / k.WaveDur); bool waving = !idle && wt >= 0 && wt < 1; float wi = waving ? (float)Math.Pow(1 - wt, 1.4) : 0;

            if (!idle)
            {
                // glows are drawn first (under the cap)
                if (on > 0) Glow(g, Inf(cr, -2), 6, c, u * .25f, on * (1 - held) * .5f);
                if (held > 0) { Glow(g, cr, 6, c, u * .7f, held * .8f); using (var pen = new Pen(c, 2f)) using (var p = RR(Inf(cr, 1), 7)) g.DrawPath(pen, p); }
                if (waving)
                {
                    Color wc = k.WaveParty ? Color.White : k.WaveC; Glow(g, cr, 6, wc, k.WaveParty ? 30 : 24, wi * .8f);
                    using (var pen = new Pen(A(wc, wi), k.WaveParty ? 3f : 2f)) using (var p = RR(Inf(cr, 1), 7)) g.DrawPath(pen, p);
                }
                // erase old cap area (socket) so a sunk key does not leave the idle cap behind
                var sock = k.Cell; var oc = g.Clip; using (var sp = RR(new RectangleF(sock.X + 1, sock.Y + 1, sock.Width - 2, sock.Height - 2), 9)) { g.SetClip(sp, CombineMode.Intersect); DrawSocket(g, sock); g.Clip = oc; }
            }
            // cap drop shadow (only while not latched)
            float sh = 1 - on;
            if (sh > .01f)
            {
                Fill(g, A(Hx("#050505"), sh), new RectangleF(cr.X, cr.Y + 3, cr.Width, cr.Height), 6);
                for (int i = 4; i >= 1; i--) Fill(g, A(Color.Black, .5f * sh * .18f), Inf(new RectangleF(cr.X, cr.Y + 5, cr.Width, cr.Height), 8f * i / 4f), 6 + 8f * i / 4f);
            }
            // base colours
            Color it, ib; switch (k.T) { case 'd': it = Hx("#a3a6ad"); ib = Hx("#80838a"); break; case 'y': it = Hx("#ffd92e"); ib = Hx("#f2c500"); break; default: it = Hx("#e6e4dc"); ib = Hx("#d9d7cf"); break; }
            Color lt = Lerp(Lerp(Hx("#26282d"), c, .24f), Lerp(Hx("#26282d"), c, .45f), held), lb = Lerp(Lerp(Hx("#17181b"), c, .12f), Lerp(Hx("#17181b"), c, .28f), held);
            Color top = Lerp(it, lt, on), bot = Lerp(ib, lb, on);
            using (var path = RR(cr, 6))
            {
                var oc = g.Clip; g.SetClip(path, CombineMode.Intersect);
                using (var br = new LinearGradientBrush(new RectangleF(cr.X, cr.Y - 1, cr.Width, cr.Height + 2), top, bot, 90f)) g.FillRectangle(br, cr);
                float band = 5 - 3 * on; using (var b2 = new SolidBrush(A(Color.Black, .22f + .08f * on))) g.FillRectangle(b2, cr.X, cr.Bottom - band, cr.Width, band);
                if (on > .01f) using (var pen = new Pen(A(c, .55f * on), 2f)) g.DrawPath(pen, path);
                if (waving) using (var b3 = new SolidBrush(A(Color.White, (k.WaveParty ? .2f : .12f) * wi))) g.FillRectangle(b3, cr);
                double ct = (now - k.ChatterAt) / .6; if (!idle && ct >= 0 && ct < 1) using (var b4 = new SolidBrush(A(Hx("#ff2d4d"), ct < .5 ? 1f : (float)(1 - (ct - .5) / .5)))) g.FillRectangle(b4, cr);
                if (!idle && k.Meter > .002f) using (var b5 = new SolidBrush(c)) g.FillRectangle(b5, cr.X, cr.Bottom - u * .16f, cr.Width * k.Meter, u * .16f);
                double rt = (now - k.RippleAt) / .6;
                if (!idle && rt >= 0 && rt < 1) { float rr = 5 + 40 * Ease((float)rt) ; using (var b6 = new SolidBrush(A(c, .7f * (float)(1 - rt)))) g.FillEllipse(b6, cr.X + cr.Width / 2 - rr, cr.Y + cr.Height / 2 - rr, rr * 2, rr * 2); }
                // legend
                Color leg = Lerp(Hx("#17181a"), Lerp(Color.White, c, .40f), on);
                using (var br = new SolidBrush(leg))
                {
                    if (k.Arrow) { using (var f = Fonts.Make(Fonts.Sym, u * .24f)) using (var sf = SFc()) g.DrawString(k.Label, f, br, cr, sf); }
                    else if (k.Label.Length > 0) using (var f = Fonts.Make(Fonts.Mono, u * .24f)) g.DrawString(k.Label, f, br, cr.X + u * .14f, cr.Y + u * .14f - .16f * u * .24f, SF);
                    if (!idle && k.N > 1) using (var f = Fonts.Make(Fonts.Mono, u * .2f)) using (var bn = new SolidBrush(A(leg, .6f)))
                    {
                        string s = k.N.ToString(); float tw = g.MeasureString(s, f, 999, SF).Width;
                        g.DrawString(s, f, bn, cr.Right - u * .1f - tw, cr.Bottom - u * .4f - .16f * u * .2f, SF);
                    }
                }
                g.Clip = oc;
            }
        }

        // ================= knob / LCD / chin / x =================
        void DrawKnob(Graphics g, double now)
        {
            float d = knobR.Width, r = d / 2, cx = knobR.X + r, cy = knobR.Y + r;
            float gProg = hold; double ot = (now - okAt) / .6;
            // shadow
            Fill(g, A(Color.Black, .5f), new RectangleF(knobR.X - 2, knobR.Y + 1, d + 4, d + 8), r + 4);
            using (var pb = new SolidBrush(Color.Black)) g.FillEllipse(pb, cx - r - 2, cy - r - 2, d + 4, d + 4);
            // conic body
            float lift = HoverKnob ? .25f : 0;
            for (int i = 0; i < 90; i++)
            {
                float f = i / 90f, tri = f < .25f ? f / .25f : f < .5f ? 1 - (f - .25f) / .25f : f < .75f ? (f - .5f) / .25f : 1 - (f - .75f) / .25f;
                Color col = Lerp(Hx("#1c1d20"), Hx("#3a3c41"), tri); col = Lerp(col, Color.White, lift * .25f);
                using (var b = new SolidBrush(col)) g.FillPie(b, cx - r, cy - r, d, d, angle - 90 + i * 4f, 4.6f);
            }
            // notch
            var st = g.Save(); g.TranslateTransform(cx, cy); g.RotateTransform(angle);
            using (var b = new SolidBrush(Yellow)) using (var p = RR(new RectangleF(-1.5f, -r + d * .07f, 3, d * .22f), 1.5f)) g.FillPath(b, p);
            g.Restore(st);
            // progress ring (inset -6px, 3px thick)
            float ro = r + 6, ri = r + 3, mid = (ro + ri) / 2; float breathe = (float)(.35 + (.9 - .35) * (.5 + .5 * Math.Cos(now * 2 * Math.PI / 2.4)));
            using (var pen = new Pen(A(Hx("#2a2d33"), breathe), 3f)) g.DrawEllipse(pen, cx - mid, cy - mid, mid * 2, mid * 2);
            if (gProg > .002f) using (var pen = new Pen(A(Yellow, breathe), 3f)) g.DrawArc(pen, cx - mid, cy - mid, mid * 2, mid * 2, -90, 360 * gProg);
            if (ot >= 0 && ot < 1) using (var pen = new Pen(A(Yellow, (float)(1 - ot)), 3f)) { float rr = r + 22 * (float)ot; g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2, rr * 2); }
        }
        void DrawLcd(Graphics g)
        {
            Fill(g, Hx("#2d3035"), lcdR, 4); Fill(g, Hx("#050607"), Inf(lcdR, -2), 3);
            float ix = lcdR.X + 2 + 4, iy = lcdR.Y + 2 + 4, ih = lcdR.Height - 4 - 8;
            using (var f1 = Fonts.Make(Fonts.Mono, u * .17f)) using (var f2 = Fonts.Make(Fonts.Mono, u * .22f)) using (var m = new SolidBrush(Hx("#7ef0c8"))) using (var w = new SolidBrush(Color.White))
            {
                float h1 = u * .17f * 1.25f, h2 = u * .22f * 1.25f;
                g.DrawString(lcdTop, f1, m, ix, iy, SF);
                g.DrawString(lcdMid, f2, w, ix, iy + (ih - h2) / 2, SF);
                g.DrawString(lcdBot, f1, m, ix, iy + ih - h1, SF);
            }
        }
        void DrawChin(Graphics g)
        {
            float inner = chinR.Width - 8, sw = (inner - 7 * 6) / 8f;
            for (int i = 0; i < 8; i++)
            {
                var r = new RectangleF(chinR.X + 4 + i * (sw + 6), chinR.Y + 4, sw, 6); float a = chinAmt[i];
                if (a > .02f) Glow(g, r, 3, Heat[i], 10, a * .6f);
                Fill(g, Lerp(Hx("#202226"), Heat[i], a), r, 3);
            }
        }
        void DrawX(Graphics g)
        {
            g.FillEllipse(new SolidBrush(HoverX ? Hx("#ff2d4d") : Color.FromArgb(115, 0, 0, 0)), xR);
            using (var pen = new Pen(HoverX ? Hx("#ff2d4d") : Hx("#3d4048"), 1f)) g.DrawEllipse(pen, xR.X + .5f, xR.Y + .5f, xR.Width - 1, xR.Height - 1);
            using (var pen = new Pen(HoverX ? Color.White : Hx("#9a9da3"), 2f))
            { float cx = xR.X + 20, cy = xR.Y + 20; g.DrawLine(pen, cx - 6, cy - 6, cx + 6, cy + 6); g.DrawLine(pen, cx + 6, cy - 6, cx - 6, cy + 6); }
        }

        // ================= frame =================
        public void Render(Graphics g, double now)
        {
            g.CompositingQuality = CompositingQuality.HighSpeed; g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImageUnscaled(bg, 0, 0);
            if (dim > .002) using (var b = new SolidBrush(Color.FromArgb((int)(255 * .74 * dim), 0, 0, 0))) g.FillRectangle(b, 0, 0, W, H);
            g.DrawImageUnscaled(front, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.CompositingQuality = CompositingQuality.Default;
            foreach (var k in Keys) if (!IsIdle(k, now)) DrawKey(g, k, now, false);
            DrawChin(g); DrawLcd(g); DrawKnob(g, now); DrawX(g);
        }
        public RectangleF KnobArea { get { return Inf(knobR, 30); } }
        public bool NeedsFull(double now)
        {
            if (dim > .002 && !active || dim < .998 && active || holding || hold > 0 || Math.Abs(angle - (rot)) > .05f && !holding) return true;
            if (now - okAt < .65) return true;
            foreach (var k in Keys) if (!IsIdle(k, now)) return true;
            for (int i = 0; i < 8; i++) if (chinAmt[i] > .01f && chinAmt[i] < .99f || (i < chinCount) != (chinAmt[i] > .5f)) return true;
            return false;
        }

        public void Update(double dt, double now)
        {
            dim += (active ? 1 : -1) * dt / .9; dim = Math.Max(0, Math.Min(1, dim));
            foreach (var k in Keys)
            {
                if (k.RelAt >= 0 && now >= k.RelAt) { k.On = false; k.Done = false; k.P = 0; k.Held = false; k.RelAt = -1; }
                float st = k.On ? 1 : 0; k.Sink += Math.Sign(st - k.Sink) * (float)(dt / .09); if (Math.Abs(k.Sink - st) < dt / .09) k.Sink = st;
                k.OnAmt += Math.Sign(st - k.OnAmt) * (float)(dt / .18); if (Math.Abs(k.OnAmt - st) < dt / .18) k.OnAmt = st;
                float ht = k.Held ? 1 : 0; k.HeldAmt += Math.Sign(ht - k.HeldAmt) * (float)(dt / .18); if (Math.Abs(k.HeldAmt - ht) < dt / .18) k.HeldAmt = ht;
                float mt = k.Done ? k.P / 8f : 0; k.Meter += Math.Sign(mt - k.Meter) * (float)(dt / .25) * .5f; if (Math.Abs(k.Meter - mt) < dt / .25 * .5) k.Meter = mt;
            }
            for (int i = 0; i < 8; i++) { float t = i < chinCount ? 1 : 0; chinAmt[i] += Math.Sign(t - chinAmt[i]) * (float)(dt / .2); if (Math.Abs(chinAmt[i] - t) < dt / .2) chinAmt[i] = t; }
            if (holding)
            {
                hold = (float)Math.Min(1, (now - holdStart) / .9); angle = rot + hold * 300;
                if (hold >= 1) { holding = false; rot += 300; DoReset(now); okAt = now; rot += 360; hold = 0; }
            }
            else { hold = 0; angle += (rot - angle) * (float)(1 - Math.Exp(-dt / .07)); }
            if (escStart >= 0 && now - escStart >= 2.0) ExitRequested = true;
        }

        // ================= input =================
        public void KeyDown(int code, double now)
        {
            if (!down.Add(code)) return;
            if (code == 0x01) escStart = now;
            active = true; KeyDef k; if (!map.TryGetValue(code, out k)) { rot += 38; return; }
            int n = ++k.N; Color color = Heat[Math.Min(n, 8) - 1]; bool was = k.On;
            double gap = (lastKey == k && lastT > 0) ? (now - lastT) * 1000 : -1;
            k.C = color; k.On = true; k.Done = true; k.Held = true; k.P = Math.Min(n, 8); k.RelAt = -1;
            if (was) k.PopAt = now; k.RippleAt = now;
            foreach (var o in Keys)
            {
                if (o == k) continue; float dx = o.CX - k.CX, dyy = (o.CY - k.CY) * 1.1f, d = (float)Math.Sqrt(dx * dx + dyy * dyy);
                if (d <= 3.8f) { o.WaveAt = now + d * .075; o.WaveDur = .45; o.WaveC = color; o.WaveParty = false; }
            }
            if (gap >= 0 && gap < 35) k.ChatterAt = now;
            chinCount = Math.Min(n, 8); lastKey = k; lastT = now; rot += 38; total++;
            int done = 0; foreach (var o in Keys) if (o.N > 0) done++;
            lcdTop = done + "/" + Keys.Count; lcdMid = k.Lcd; lcdBot = "x" + n;
            if (done == Keys.Count && !celebrated) { celebrated = true; foreach (var o in Keys) { o.WaveAt = now + .3 + o.CX * .07; o.WaveDur = .7; o.WaveParty = true; } }
        }
        public void KeyUp(int code)
        {
            down.Remove(code); if (code == 0x01) escStart = -1;
            KeyDef k; if (map.TryGetValue(code, out k)) k.Held = false;
        }
        public bool InKnob(float x, float y) { float r = knobR.Width / 2 + 6, cx = knobR.X + knobR.Width / 2, cy = knobR.Y + knobR.Height / 2; return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r; }
        public bool InX(float x, float y) { float cx = xR.X + 20, cy = xR.Y + 20; return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= 400; }
        public void KnobDown(double now) { holding = true; holdStart = now; }
        public void KnobUp() { holding = false; hold = 0; }
        void DoReset(double now)
        {
            foreach (var k in Keys) { k.N = 0; k.RelAt = now + k.CX * .04; k.Held = false; }
            down.Clear(); lastKey = null; celebrated = false; chinCount = 0; active = false; total = 0;
            lcdTop = "0/" + Keys.Count; lcdMid = "\u2014"; lcdBot = "ready";
        }
        public void ResetNow(double now) { DoReset(now); }
    }
}
