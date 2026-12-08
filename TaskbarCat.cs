// Taskbar Cat, a desktop pet. One file, built with the C# compiler that ships with Windows.
// Your own cat pictures go in the art folder; build.ps1 puts them inside the exe. See README.md.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Sprites
{
    // Rows of the sheet, top to bottom.
    public const int IDLE = 0, WALK = 1, RUN = 2, SIT = 3, SLEEP = 4, JUMP = 5, PLAY = 6, STRETCH = 7;

    public static Bitmap[][] Right, Left;
    public static int W, H;
    public static string Info = "";

    // Held-up poses from art/held: [pose][tilt], tilt 0..8 = -8..+8 degrees. Null if the strip gave nothing.
    public const int TILTS = 9;
    public static Bitmap[][] DangleR, DangleL;
    public static Bitmap[][] AnnoyR, AnnoyL;   // same, from art/annoyed: held too long
    public static Bitmap[] LoafR, LoafL;       // loaf sitting, from art/loaf
    public static int DW, DH, HandY;      // HandY = where the hand holds him, from the top of the frame

    class Comp { public int Id, MinX, MaxX, MinY, MaxY, Area; public long SumY, SumX; public double Cy { get { return (double)SumY / Area; } } }
    class Piece { public Bitmap Bmp; public int X; public double Cy; public double S = 1; public int Area; public double Cx; public int Y; }   // Cx = centre of mass, from the crop's left edge

    // Cuts every cat out of a magenta sheet. Each cat is one connected blob.
    static List<Piece> Cut(string resource)
    {
        Bitmap src;
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (Bitmap raw = new Bitmap(s))
            src = raw.Clone(new Rectangle(0, 0, raw.Width, raw.Height), PixelFormat.Format32bppArgb);

        int w = src.Width, h = src.Height;
        int[] px = new int[w * h];
        BitmapData bd = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(bd.Scan0, px, 0, px.Length);
        src.UnlockBits(bd);
        src.Dispose();

        // 1. Magenta key. A cat's pink ears and nose have far less blue-over-green than the background.
        bool[] fg = new bool[w * h];
        for (int i = 0; i < px.Length; i++)
        {
            int r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255;
            fg[i] = !(r - g > 60 && b - g > 60);
        }
        // 2. Shave two pixels off every edge: that is where the JPG smeared magenta into the outline.
        for (int pass = 0; pass < 2; pass++)
        {
            bool[] n = new bool[w * h];
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    n[i] = fg[i] && fg[i - 1] && fg[i + 1] && fg[i - w] && fg[i + w];
                }
            fg = n;
        }
        // 3. Connected blobs.
        int[] lab = new int[w * h];
        List<Comp> comps = new List<Comp>();
        Stack<int> st = new Stack<int>();
        for (int i0 = 0; i0 < fg.Length; i0++)
        {
            if (!fg[i0] || lab[i0] != 0) continue;
            Comp c = new Comp();
            c.Id = comps.Count + 1; c.MinX = w; c.MinY = h; c.MaxX = 0; c.MaxY = 0;
            lab[i0] = c.Id; st.Push(i0);
            while (st.Count > 0)
            {
                int i = st.Pop(); int x = i % w, y = i / w;
                c.Area++; c.SumY += y; c.SumX += x;
                if (x < c.MinX) c.MinX = x; if (x > c.MaxX) c.MaxX = x;
                if (y < c.MinY) c.MinY = y; if (y > c.MaxY) c.MaxY = y;
                if (x > 0 && fg[i - 1] && lab[i - 1] == 0) { lab[i - 1] = c.Id; st.Push(i - 1); }
                if (x < w - 1 && fg[i + 1] && lab[i + 1] == 0) { lab[i + 1] = c.Id; st.Push(i + 1); }
                if (y > 0 && fg[i - w] && lab[i - w] == 0) { lab[i - w] = c.Id; st.Push(i - w); }
                if (y < h - 1 && fg[i + w] && lab[i + w] == 0) { lab[i + w] = c.Id; st.Push(i + w); }
            }
            comps.Add(c);
        }
        List<Piece> pieces = new List<Piece>();
        foreach (Comp c in comps)
        {
            if (c.Area < 4000) continue;        // specks, motion lines
            int cw = c.MaxX - c.MinX + 1, ch = c.MaxY - c.MinY + 1;
            int[] cut = new int[cw * ch];
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    int i = (c.MinY + y) * w + c.MinX + x;
                    if (lab[i] == c.Id) cut[y * cw + x] = px[i] | unchecked((int)0xFF000000);
                }
            Bitmap crop = new Bitmap(cw, ch, PixelFormat.Format32bppArgb);
            BitmapData cd = crop.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(cut, 0, cd.Scan0, cut.Length);
            crop.UnlockBits(cd);
            Piece p = new Piece(); p.Bmp = crop; p.X = c.MinX; p.Y = c.MinY; p.Cy = c.Cy; p.Area = c.Area; p.Cx = (double)c.SumX / c.Area - c.MinX;
            pieces.Add(p);
        }
        Info += resource + " " + w + "x" + h + ", blobs " + comps.Count + ", cats " + pieces.Count + "\r\n";
        return pieces;
    }

    static Graphics Smooth(Bitmap o)
    {
        Graphics g = Graphics.FromImage(o);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        return g;
    }

    static Bitmap Flip(Bitmap b)
    {
        Bitmap m = (Bitmap)b.Clone();
        m.RotateFlip(RotateFlipType.RotateNoneFlipX);
        return m;
    }

    // The walk: either the sheet's own walk row, or one cycle cut from a video of the cat
    // walking on the spot (art/walk, made with tools/MakeStrip.cs).
    public static int WalkFrames = 4;
    public static int WalkFrameMs = 170;
    public static double WalkStepPx;        // screen px the ground goes by under him per walk frame

    // art/settings.txt: lines of name=number. Everything in it is optional.
    static Dictionary<string, double> cfg = new Dictionary<string, double>();
    static bool Has(string resource)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) return s != null;
    }
    static double Num(string key, double def) { double v; return cfg.TryGetValue(key, out v) ? v : def; }
    static void LoadSettings()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("settings"))
        {
            if (s == null) return;
            foreach (string line in new StreamReader(s).ReadToEnd().Split('\n'))
            {
                string t = line.Trim();
                int e = t.IndexOf('=');
                if (t.Length == 0 || t[0] == '#' || e < 1) continue;
                double v;
                if (double.TryParse(t.Substring(e + 1).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                    cfg[t.Substring(0, e).Trim().ToLowerInvariant()] = v;
            }
        }
    }

    static Bitmap FromPixels(int[] p, int w, int h)
    {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(p, 0, d.Scan0, p.Length);
        b.UnlockBits(d);
        return b;
    }

    // A ready-made strip: n equal cells side by side, already transparent. Every cell is the same window
    // of the video, so the frames are NOT re-centred one by one: his real bob and sway are kept.
    static List<Piece> LoadStrip(string resource, int n)
    {
        List<Piece> list = new List<Piece>();
        using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (Bitmap raw = new Bitmap(st))
        {
            int w = raw.Width, h = raw.Height, cw = w / n;
            int[] px = new int[w * h];
            BitmapData bd = raw.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(bd.Scan0, px, 0, px.Length);
            raw.UnlockBits(bd);
            long sx = 0, cnt = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if ((px[y * w + x] >> 24) != 0) { sx += x % cw; cnt++; }
            for (int k = 0; k < n; k++)
            {
                int[] cell = new int[cw * h];
                for (int y = 0; y < h; y++) Array.Copy(px, y * w + k * cw, cell, y * cw, cw);
                Piece p = new Piece();
                p.Bmp = FromPixels(cell, cw, h); p.Cx = (double)sx / cnt;
                list.Add(p);
            }
        }
        return list;
    }

    // Groups cut-out cats into sheet rows (top to bottom), each row left to right.
    static List<List<Piece>> RowsOf(List<Piece> cats)
    {
        cats.Sort(delegate(Piece a, Piece b) { return a.Cy.CompareTo(b.Cy); });
        List<List<Piece>> rows = new List<List<Piece>>();
        double last = -1000;
        foreach (Piece c in cats)
        {
            if (c.Cy - last > 110) rows.Add(new List<Piece>());
            rows[rows.Count - 1].Add(c);
            last = c.Cy;
        }
        foreach (List<Piece> row in rows) row.Sort(delegate(Piece a, Piece b) { return a.X.CompareTo(b.X); });
        return rows;
    }

    public static void Load(double scale)
    {
        LoadSettings();
        scale *= Num("size", 1);
        if (!Has("sheet")) throw new Exception("No sprite sheet was built in. Put your sheet in the art folder as sheet.png or sheet.jpg and run build.ps1 again.");
        List<Piece> cats = Cut("sheet");
        cats.Sort(delegate(Piece a, Piece b) { return a.Cy.CompareTo(b.Cy); });
        // Group into rows by height on the sheet, then left to right.
        List<List<Piece>> rows = new List<List<Piece>>();
        double last = -1000;
        foreach (Piece c in cats)
        {
            if (c.Cy - last > 110) rows.Add(new List<Piece>());
            rows[rows.Count - 1].Add(c);
            last = c.Cy;
        }
        int maxW = 0, maxH = 0;
        foreach (List<Piece> row in rows)
        {
            row.Sort(delegate(Piece a, Piece b) { return a.X.CompareTo(b.X); });
            Info += "row: " + row.Count + " frames\r\n";
            foreach (Piece c in row) { maxW = Math.Max(maxW, c.Bmp.Width); maxH = Math.Max(maxH, c.Bmp.Height); }
        }
        if (rows.Count != 8) throw new Exception("Expected 8 rows of cats on the sheet, found " + rows.Count);

        int walkW = 0;
        foreach (Piece c in rows[WALK]) walkW = Math.Max(walkW, c.Bmp.Width);
        if (Has("walk"))
        {
            // art/walk replaces the sheet's walk row. It is drawn bigger than the sheet, so S shrinks it to match.
            WalkFrames = (int)Num("walk_frames", 20);
            WalkFrameMs = (int)Num("walk_frame_ms", 125);
            List<Piece> walk = LoadStrip("walk", WalkFrames);
            int oldH = 0;
            foreach (Piece c in rows[WALK]) { oldH = Math.Max(oldH, c.Bmp.Height); c.Bmp.Dispose(); }
            // walk_size 0.85: a strip's height includes the raised tail at its highest, which makes the body too big next to the other rows.
            double ws = Num("walk_size", 0.85) * oldH / walk[0].Bmp.Height;
            foreach (Piece c in walk) c.S = ws;
            rows[WALK] = walk;
            // walk_step = how far a planted paw slides back per walk frame, in the strip's own pixels.
            WalkStepPx = Num("walk_step", 22.8) * ws * scale;
            Info += "walk: " + walk.Count + " frames from the strip, shrunk x" + ws.ToString("0.00") + ", step " + WalkStepPx.ToString("0.0") + " px\r\n";
        }
        else
        {
            WalkFrames = rows[WALK].Count;
            WalkFrameMs = (int)Num("walk_frame_ms", 170);
            WalkStepPx = Num("walk_step", 0.06 * walkW) * scale;
            Info += "walk: " + WalkFrames + " frames from the sheet, step " + WalkStepPx.ToString("0.0") + " px\r\n";
        }
        maxW = 0; maxH = 0;
        foreach (List<Piece> row in rows)
            foreach (Piece c in row)
            {
                // Frames are lined up on the cat's centre of mass, not the middle of its outline,
                // so his body does not jump sideways when a leg or the tail reaches out.
                maxW = Math.Max(maxW, (int)Math.Ceiling(2 * Math.Max(c.Cx, c.Bmp.Width - c.Cx) * c.S));
                maxH = Math.Max(maxH, (int)Math.Ceiling(c.Bmp.Height * c.S));
            }
        int sitH = rows[IDLE][0].Bmp.Height;

        // Same-size frames, every cat standing on the bottom edge, centred.
        W = (int)Math.Ceiling(maxW * scale) + 2;
        H = (int)Math.Ceiling(maxH * scale) + 2;
        Right = new Bitmap[8][]; Left = new Bitmap[8][];
        for (int r = 0; r < 8; r++)
        {
            Right[r] = new Bitmap[rows[r].Count]; Left[r] = new Bitmap[rows[r].Count];
            for (int f = 0; f < rows[r].Count; f++)
            {
                Bitmap crop = rows[r][f].Bmp;
                double fs = scale * rows[r][f].S;
                Bitmap o = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
                using (Graphics g = Smooth(o))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    int dw = (int)Math.Round(crop.Width * fs), dh = (int)Math.Round(crop.Height * fs);
                    g.DrawImage(crop, new Rectangle((int)Math.Round(W / 2.0 - rows[r][f].Cx * fs), H - dh, dw, dh), 0, 0, crop.Width, crop.Height, GraphicsUnit.Pixel, ia);
                }
                crop.Dispose();
                Right[r][f] = o; Left[r][f] = Flip(o);
            }
        }
        LoadDangle(sitH * scale);
        LoadLoaf(sitH * scale);
    }

    static int MaxW(List<Bitmap> l) { int m = 0; foreach (Bitmap b in l) m = Math.Max(m, b.Width); return m; }
    static int MaxH(List<Bitmap> l) { int m = 0; foreach (Bitmap b in l) m = Math.Max(m, b.Height); return m; }

    // The held-up strips: art/held (calm) and art/annoyed (held too long). Both are optional.
    static void LoadDangle(double sitHeightPx)
    {
        if (!Has("held")) return;
        List<Piece> d = Cut("held");
        if (d.Count == 0) return;
        d.Sort(delegate(Piece a, Piece b) { return a.X.CompareTo(b.X); });
        List<Bitmap> calm = new List<Bitmap>();
        foreach (Piece p in d) calm.Add(p.Bmp);

        List<Piece> an = Has("annoyed") ? Cut("annoyed") : new List<Piece>();
        an.Sort(delegate(Piece a, Piece b) { return a.X.CompareTo(b.X); });
        List<Bitmap> ann = new List<Bitmap>();
        foreach (Piece p in an) ann.Add(p.Bmp);

        // Stretched out, he is about 1.5x his sitting height. Each strip is scaled to that on its own,
        // because the two pictures are not the same size.
        double sc = sitHeightPx * 1.55 / MaxH(calm);
        double sa = ann.Count > 0 ? sitHeightPx * 1.55 / MaxH(ann) : 0;
        int bw = (int)Math.Ceiling(Math.Max(MaxW(calm) * sc, ann.Count > 0 ? MaxW(ann) * sa : 0));
        int bh = (int)Math.Ceiling(sitHeightPx * 1.55);
        int side = (int)(bh * 0.16) + 2, top = (int)(bw * 0.08) + 2;   // room to swing
        DW = bw + 2 * side; DH = bh + top + 2;
        HandY = top + (int)(bh * 0.2);

        DangleR = Held(calm, sc, top, out DangleL);
        if (ann.Count > 0) AnnoyR = Held(ann, sa, top, out AnnoyL);
        foreach (Piece x in d) x.Bmp.Dispose();
        foreach (Piece x in an) x.Bmp.Dispose();
        Info += "dangle: " + calm.Count + " calm, " + ann.Count + " annoyed, frame " + DW + "x" + DH + "\r\n";
    }

    // Every pose at every tilt, hanging from the hand point, plus the mirrored set.
    static Bitmap[][] Held(List<Bitmap> poses, double s, int top, out Bitmap[][] left)
    {
        Bitmap[][] right = new Bitmap[poses.Count][];
        left = new Bitmap[poses.Count][];
        for (int p = 0; p < poses.Count; p++)
        {
            Bitmap crop = poses[p];
            right[p] = new Bitmap[TILTS]; left[p] = new Bitmap[TILTS];
            for (int t = 0; t < TILTS; t++)
            {
                Bitmap o = new Bitmap(DW, DH, PixelFormat.Format32bppPArgb);
                using (Graphics g = Smooth(o))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.TranslateTransform(DW / 2f, HandY);
                    g.RotateTransform((t - TILTS / 2) * 2f);
                    g.TranslateTransform(-DW / 2f, -HandY);
                    int dw = (int)Math.Round(crop.Width * s), dh = (int)Math.Round(crop.Height * s);
                    g.DrawImage(crop, new Rectangle((DW - dw) / 2, top, dw, dh), 0, 0, crop.Width, crop.Height, GraphicsUnit.Pixel, ia);
                }
                right[p][t] = o;
            }
            for (int t = 0; t < TILTS; t++) left[p][t] = Flip(right[p][TILTS - 1 - t]);
        }
        return right;
    }

    // Loaf sitting: one loop cut from a video (art/loaf), so he is the same cat in every frame. Optional.
    public static int LoafFrames = 1, LoafFrameMs = 125;
    static void LoadLoaf(double sitHeightPx)
    {
        if (!Has("loaf")) return;
        if (Num("loaf_frames", 0) < 1) throw new Exception("art/loaf is there, but art/settings.txt does not say how many frames it has. Add a line like loaf_frames=54.");
        LoafFrames = (int)Num("loaf_frames", 1);
        LoafFrameMs = (int)Num("loaf_frame_ms", 125);
        List<Piece> strip = LoadStrip("loaf", LoafFrames);
        Bitmap first = strip[0].Bmp;
        double s = Math.Min(sitHeightPx * 0.8 / first.Height, (W - 2.0) / first.Width);
        LoafR = new Bitmap[strip.Count]; LoafL = new Bitmap[strip.Count];
        for (int i = 0; i < strip.Count; i++)
        {
            Bitmap crop = strip[i].Bmp;
            Bitmap o = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            using (Graphics g = Smooth(o))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                int dw = (int)Math.Round(crop.Width * s), dh = (int)Math.Round(crop.Height * s);
                g.DrawImage(crop, new Rectangle((W - dw) / 2, H - dh, dw, dh), 0, 0, crop.Width, crop.Height, GraphicsUnit.Pixel, ia);
            }
            crop.Dispose();
            LoafR[i] = o; LoafL[i] = Flip(o);
        }
        Info += "loaf: " + strip.Count + " frames\r\n";
    }

    static void DumpHeld(string file, Bitmap[][] r, Bitmap[][] l)
    {
        if (r == null) return;
        using (Bitmap sheet = new Bitmap(DW * TILTS, DH * r.Length * 2))
        {
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(40, 60, 90));
                for (int p = 0; p < r.Length; p++)
                    for (int t = 0; t < TILTS; t++)
                    {
                        g.DrawImage(r[p][t], t * DW, p * 2 * DH, DW, DH);
                        g.DrawImage(l[p][t], t * DW, (p * 2 + 1) * DH, DW, DH);
                    }
            }
            sheet.Save(file, ImageFormat.Png);
        }
    }

    // Writes every frame onto one picture, for checking the cut-outs by eye.
    public static void Dump(string dir)
    {
        Directory.CreateDirectory(dir);
        using (Bitmap sheet = new Bitmap(W * 8, H * 8))
        {
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(40, 60, 90));
                for (int r = 0; r < 8; r++)
                    for (int f = 0; f < Right[r].Length; f++)
                        g.DrawImage(Right[r][f], f * W, r * H, W, H);
            }
            sheet.Save(Path.Combine(dir, "frames.png"), ImageFormat.Png);
        }
        DumpHeld(Path.Combine(dir, "dangle.png"), DangleR, DangleL);
        DumpHeld(Path.Combine(dir, "annoyed.png"), AnnoyR, AnnoyL);
        if (LoafR != null)
            using (Bitmap sheet = new Bitmap(W * 4, H * 4))
            {
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    g.Clear(Color.FromArgb(40, 60, 90));
                    for (int i = 0; i < LoafR.Length; i += 7)
                    {
                        g.DrawImage(LoafR[i], (i / 7 % 4) * W, (i / 7 / 4) * H, W, H);
                        g.DrawImage(LoafL[i], (i / 7 % 4) * W, (i / 7 / 4 + 2) * H, W, H);
                    }
                }
                sheet.Save(Path.Combine(dir, "loaf.png"), ImageFormat.Png);
            }
        File.WriteAllText(Path.Combine(dir, "info.txt"), Info + "frame " + W + "x" + H + "\r\n");
    }
}

// The purr (art/purr.wav, optional), played quietly on a loop while he loafs.
static class Purr
{
    const double Loudness = 0.35;      // loudest moment, as a share of full volume
    static System.Media.SoundPlayer player;
    static bool playing;

    static void Load() { player = Make("purr", Loudness, 3, ref Pet.PurrInfo); }

    // Reads a 16-bit WAV that was built in, sets its loudness, fades its ends, and gets it ready to play.
    // fadePart: the fade lasts 1/fadePart of a second. Null if the sound is not there.
    public static System.Media.SoundPlayer Make(string resource, double loudness, int fadePart, ref string info)
    {
        using (Stream r = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        {
            if (r == null) return null;
            byte[] b = new byte[r.Length];
            int got = 0; while (got < b.Length) { int n = r.Read(b, got, b.Length - got); if (n <= 0) break; got += n; }
            // Find the format and the samples, turn the volume down, and fade both ends so the loop does not click.
            int pos = 12, bits = 16, ch = 2, rate = 44100, data = -1, len = 0;
            while (pos + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int sz = BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt ") { ch = BitConverter.ToInt16(b, pos + 10); rate = BitConverter.ToInt32(b, pos + 12); bits = BitConverter.ToInt16(b, pos + 22); }
                if (id == "data") { data = pos + 8; len = Math.Min(sz, b.Length - data); break; }
                pos += 8 + sz + (sz & 1);
            }
            if (data < 0 || bits != 16) { info = resource + ": not a 16-bit WAV"; return null; }
            int frames = len / (2 * ch), fade = Math.Max(1, rate / fadePart);
            // A sound can be very quiet or loud: bring its loudest moment to a set level.
            int peak = 1;
            for (int i = data; i + 1 < data + len; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(b, i)));
            double Volume = Math.Min(6, loudness * 32767 / peak);
            info = resource + ": " + ch + " ch, " + rate + " Hz, " + (frames / (double)rate).ToString("0.00") + " s, peak " + peak + ", gain x" + Volume.ToString("0.00");
            for (int f = 0; f < frames; f++)
            {
                double v = Volume;
                if (f < fade) v *= (double)f / fade;
                if (frames - 1 - f < fade) v *= (double)(frames - 1 - f) / fade;
                for (int c = 0; c < ch; c++)
                {
                    int i = data + (f * ch + c) * 2;
                    short smp = (short)(BitConverter.ToInt16(b, i) * v);
                    b[i] = (byte)smp; b[i + 1] = (byte)(smp >> 8);
                }
            }
            System.Media.SoundPlayer p = new System.Media.SoundPlayer(new MemoryStream(b));
            p.Load();
            return p;
        }
    }

    public static void Start()
    {
        try
        {
            if (player == null) Load();
            if (player == null || playing) return;
            player.PlayLooping(); playing = true;
        }
        catch { }
    }

    public static void Stop()
    {
        if (!playing) return;
        try { player.Stop(); } catch { }
        playing = false;
    }
}

// The sound he makes when clicked (art/click.wav, optional).
static class Meow
{
    static System.Media.SoundPlayer player;
    static bool tried;
    public static string Info = "click: not loaded";

    public static void Play()
    {
        try
        {
            if (!tried) { tried = true; player = Purr.Make("click", 0.5, 100, ref Info); }
            if (player != null) player.Play();
        }
        catch { }
    }
}

class Pet : Form
{
    enum St { Idle, Walk, Run, Sit, Loaf, Sleep, Jump, Play, Stretch, Drag, Fall, Land }

    static readonly int[] SeqIdle = { 0, 0, 0, 0, 0, 0, 1, 2, 3, 0, 0, 0 };
    static readonly int[] SeqSit = { 0, 0, 0, 1, 1, 1, 2, 2, 0, 3, 3, 0 };
    static readonly int[] SeqLoop = { 0, 1, 2, 3 };
    readonly int[] SeqWalk = Count(Sprites.WalkFrames);
    static int[] Count(int n) { int[] a = new int[n]; for (int i = 0; i < n; i++) a[i] = i; return a; }
    // Loaf: 0-3 = breathing out (eyes open, half, shut, open), 4-7 = the same breathing in.
    readonly int[] SeqLoaf = Count(Sprites.LoafFrames);
    const int AnnoyedAfterMs = 6000;   // held this long, he starts to struggle
    static readonly int[] SeqPlay = { 0, 1, 2, 1, 2, 1, 2, 3 };

    readonly Random rnd = new Random();
    readonly Timer timer = new Timer();
    readonly Dictionary<Bitmap, IntPtr> hbmps = new Dictionary<Bitmap, IntPtr>();
    readonly double k;                 // DPI factor
    St st = St.Idle;
    double x, y, vx, vy, targetX;
    int dir = 1;
    int step, stepMs, stateMs, lastJumpMs = 100000;
    bool chase, pressed, shown;
    Point downAt, grab, lastCur;
    double ang, angVel;                // pendulum sway while he is held
    int dPose, dTilt;
    bool dAnnoyed;
    Bitmap lastBmp; int lastX = int.MinValue, lastY;
    int topTick;
    readonly ToolStripMenuItem chaseItem, purrItem;
    long lastPowerMs;
    public static string PurrInfo = "purr: not loaded";

    public Pet(double dpi)
    {
        k = dpi;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Text = "Taskbar Cat";
        Size = new Size(Sprites.W, Sprites.H);

        ContextMenuStrip menu = new ContextMenuStrip();
        chaseItem = new ToolStripMenuItem("Chase cursor");
        chaseItem.Click += delegate { chase = !chase; chaseItem.Checked = chase; if (st == St.Sleep) Set(St.Stretch); };
        menu.Items.Add(chaseItem);
        purrItem = new ToolStripMenuItem("Sound");
        purrItem.Checked = true;
        purrItem.Click += delegate { purrItem.Checked = !purrItem.Checked; if (!purrItem.Checked) Purr.Stop(); else if (st == St.Loaf) Purr.Start(); };
        menu.Items.Add(purrItem);
        menu.Items.Add("Sleep", null, delegate { chase = false; chaseItem.Checked = false; if (OnGround()) Set(St.Sleep); });
        menu.Items.Add("Quit", null, delegate { Close(); });
        ContextMenuStrip = menu;

        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        x = wa.Left + (wa.Width - Sprites.W) * 0.7;
        y = Ground();
        timer.Interval = 15;
        timer.Tick += delegate { Tick(); };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x08000000;   // layered, topmost, tool window, no-activate
            return cp;
        }
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        shown = true;
        Set(St.Idle);
        Draw();
        timer.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();
        Purr.Stop();
        foreach (IntPtr hb in hbmps.Values) DeleteObject(hb);
        base.OnFormClosed(e);
    }

    double Ground() { return Screen.PrimaryScreen.WorkingArea.Bottom - Sprites.H; }
    double MinX() { return Screen.PrimaryScreen.WorkingArea.Left; }
    double MaxX() { return Screen.PrimaryScreen.WorkingArea.Right - Sprites.W; }
    bool OnGround() { return st != St.Drag && st != St.Fall && st != St.Jump; }

    void Set(St s)
    {
        if (st == St.Loaf && s != St.Loaf) Purr.Stop();
        if (s == St.Loaf && purrItem.Checked) Purr.Start();
        st = s; step = 0; stepMs = 0; stateMs = 0;
        if (s == St.Jump) { vx = 0; vy = 0; lastJumpMs = 0; }
    }

    // What the cat does next when left alone.
    void Next()
    {
        if (chase) { Set(St.Idle); return; }
        int r = rnd.Next(100);
        if (r < 34) { Set(St.Walk); PickTarget(0.15, 0.5); }
        else if (r < 44) { Set(St.Run); PickTarget(0.4, 0.9); }
        else if (r < 52) { Set(St.Jump); if (rnd.Next(2) == 0) dir = -dir; }
        else if (r < 60) Set(St.Play);
        else if (r < 67) Set(St.Sleep);
        else if (r < 79) Set(St.Sit);
        else if (r < 92 && Sprites.LoafR != null) Set(St.Loaf);
        else Set(St.Idle);
    }

    void PickTarget(double lo, double hi)
    {
        double span = (MaxX() - MinX()) * (lo + rnd.NextDouble() * (hi - lo));
        double t = x + (rnd.Next(2) == 0 ? -span : span);
        if (t < MinX() || t > MaxX()) t = x - (t - x);
        targetX = Math.Max(MinX(), Math.Min(MaxX(), t));
        dir = targetX >= x ? 1 : -1;
    }

    int row, frame, dtMs = 30;
    long lastTickMs;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

    // Advances a looping frame sequence; returns true each time it wraps.
    bool Anim(int r, int[] seq, int ms)
    {
        bool wrapped = false;
        stepMs += dtMs;
        if (stepMs >= ms) { stepMs -= ms; if (stepMs >= ms) stepMs = 0; step++; if (step >= seq.Length) { step = 0; wrapped = true; } }
        row = r; frame = seq[step];
        return wrapped;
    }

    void Tick()
    {
        // Real time since the last tick, so speeds and animation do not depend on how exact the timer is.
        long now = clock.ElapsedMilliseconds;
        dtMs = (int)Math.Max(1, Math.Min(100, now - lastTickMs));
        lastTickMs = now;

        // The cat is only out while the PC is on its charger. On battery he hides and the timer slows to once a second.
        if (now - lastPowerMs >= 1000 || lastPowerMs == 0)
        {
            lastPowerMs = now;
            bool plugged = SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline;
            if (!plugged && Visible)
            {
                Capture = false;
                y = Ground();
                Set(St.Idle);          // also stops the purr
                Purr.Stop();
                Hide();
                timer.Interval = 1000;
            }
            else if (plugged && !Visible)
            {
                timer.Interval = 15;
                Show();
                lastX = int.MinValue;
                Draw();
            }
        }
        if (!Visible) return;
        double f = dtMs / 30.0;         // the physics below was tuned for 30 ms steps
        stateMs += dtMs;
        lastJumpMs += dtMs;
        double ground = Ground();

        // While chasing, he also breaks off playing: otherwise he stops for two seconds every time the cursor passes over him.
        if (chase && (st == St.Idle || st == St.Sit || st == St.Walk || st == St.Run || st == St.Play))
        {
            Point c = Cursor.Position;
            double want = Math.Max(MinX(), Math.Min(MaxX(), c.X - Sprites.W / 2.0));
            double dx = want - x;
            if (Math.Abs(dx) > Sprites.W * 0.45)
            {
                if (st != St.Run) Set(St.Run);
                targetX = want; dir = dx > 0 ? 1 : -1;
            }
            else
            {
                dir = c.X >= x + Sprites.W / 2.0 ? 1 : -1;
                if (c.Y < y - Sprites.H * 0.3 && c.Y > y - Sprites.H * 3 && lastJumpMs > 1500) Set(St.Jump);
                else if (st == St.Run || st == St.Walk || (st != St.Play && stateMs > 1200)) Set(c.Y >= y - Sprites.H * 0.3 ? St.Play : St.Sit);
            }
        }

        switch (st)
        {
            case St.Idle:
                Anim(Sprites.IDLE, SeqIdle, 220);
                if (stateMs > 2500 + rnd.Next(3000)) Next();
                break;
            case St.Sit:
                Anim(Sprites.SIT, SeqSit, 300);
                if (stateMs > 3600 + rnd.Next(4000)) Next();
                break;
            case St.Loaf:
                Anim(Sprites.SIT, SeqLoaf, Sprites.LoafFrameMs);        // row is unused: Draw picks the loaf frames
                if (stateMs > 9000 + rnd.Next(12000)) Next();
                break;
            case St.Walk:
            case St.Run:
                bool run = st == St.Run;
                double sp;
                if (run) { Anim(Sprites.RUN, SeqLoop, 85); sp = 6.0 * k * f; }
                else
                {
                    // He moves exactly as far as the ground goes by in the video, so his paws do not slide.
                    Anim(Sprites.WALK, SeqWalk, Sprites.WalkFrameMs);
                    sp = Sprites.WalkStepPx / Sprites.WalkFrameMs * dtMs;
                }
                if (Math.Abs(targetX - x) <= sp) { x = targetX; if (!chase) Set(rnd.Next(3) == 0 ? St.Sit : St.Idle); }
                else x += dir * sp;
                break;
            case St.Sleep:
                Anim(Sprites.SLEEP, SeqLoop, 700);
                if (stateMs > 20000 + rnd.Next(25000)) Set(St.Stretch);
                break;
            case St.Stretch:
                if (Anim(Sprites.STRETCH, SeqLoop, 420)) Set(St.Idle);
                break;
            case St.Play:
                if (Anim(Sprites.PLAY, SeqPlay, 130) && stateMs > 1800) Set(St.Idle);
                break;
            case St.Jump:
                row = Sprites.JUMP;
                if (stateMs <= 210) { frame = 2; }                       // crouch
                else
                {
                    if (vy == 0 && vx == 0) { vy = -11.5 * k; vx = dir * 4.0 * k; }
                    vy += 1.0 * k * f; x += vx * f; y += vy * f;
                    frame = vy < 0 ? 0 : 1;
                    if (x < MinX()) x = MinX(); if (x > MaxX()) x = MaxX();
                    if (y >= ground) { y = ground; Set(St.Land); }
                }
                break;
            case St.Drag:
                Point p = Cursor.Position;
                if (Sprites.DangleR == null) { x = p.X - grab.X; y = p.Y - grab.Y; row = Sprites.SIT; frame = 0; break; }
                // He hangs from the hand and swings behind it like a pendulum.
                double want = Math.Max(-8, Math.Min(8, (p.X - lastCur.X) * 0.9 / k));
                lastCur = p;
                angVel = (angVel + (want - ang) * 0.12) * 0.82;
                ang = Math.Max(-8, Math.Min(8, ang + angVel));
                dTilt = (int)Math.Round(ang / 2) + Sprites.TILTS / 2;
                dAnnoyed = Sprites.AnnoyR != null && stateMs > AnnoyedAfterMs;
                dPose = dAnnoyed ? (stateMs / 170) % Sprites.AnnoyR.Length : (stateMs / 380) % Sprites.DangleR.Length;
                x = p.X - Sprites.DW / 2.0; y = p.Y - Sprites.HandY;
                break;
            case St.Fall:
                vy += 1.4 * k * f; y += vy * f;
                row = Sprites.JUMP; frame = 1;
                if (x < MinX()) x = MinX(); if (x > MaxX()) x = MaxX();
                if (y >= ground) { y = ground; Set(St.Land); }
                break;
            case St.Land:
                row = Sprites.JUMP; frame = 2;
                if (stateMs > 260) Set(St.Idle);
                break;
        }
        if (OnGround()) y = ground;     // follows the taskbar if it moves or auto-hides
        Draw();

        if (++topTick >= 200)           // every 3 s, stay above newly opened windows
        {
            topTick = 0;
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }
    }

    void Draw()
    {
        if (!shown) return;
        Bitmap[] frames = (dir > 0 ? Sprites.Right : Sprites.Left)[row];
        Bitmap bmp = frames[Math.Min(frame, frames.Length - 1)];
        if (st == St.Loaf) bmp = (dir > 0 ? Sprites.LoafR : Sprites.LoafL)[Math.Min(frame, Sprites.LoafR.Length - 1)];
        if (st == St.Drag && Sprites.DangleR != null)
            bmp = dAnnoyed ? (dir > 0 ? Sprites.AnnoyR : Sprites.AnnoyL)[dPose][dTilt]
                           : (dir > 0 ? Sprites.DangleR : Sprites.DangleL)[dPose][dTilt];
        int px = (int)Math.Round(x), py = (int)Math.Round(y);
        if (bmp == lastBmp && px == lastX && py == lastY) return;
        lastBmp = bmp; lastX = px; lastY = py;

        IntPtr hb;
        if (!hbmps.TryGetValue(bmp, out hb)) { hb = bmp.GetHbitmap(Color.FromArgb(0)); hbmps[bmp] = hb; }
        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr mem = CreateCompatibleDC(screen);
        IntPtr old = SelectObject(mem, hb);
        SIZE sz = new SIZE(); sz.cx = bmp.Width; sz.cy = bmp.Height;
        POINT src = new POINT();
        POINT dst = new POINT(); dst.x = px; dst.y = py;
        BLENDFUNCTION bf = new BLENDFUNCTION();
        bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
        UpdateLayeredWindow(Handle, screen, ref dst, ref sz, mem, ref src, 0, ref bf, 2);
        SelectObject(mem, old);
        DeleteDC(mem);
        ReleaseDC(IntPtr.Zero, screen);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { pressed = true; downAt = Cursor.Position; grab = e.Location; }
        else if (e.Button == MouseButtons.Right) SetForegroundWindow(Handle);   // so the menu closes on a click elsewhere
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (pressed && st != St.Drag)
        {
            Point p = Cursor.Position;
            if (Math.Abs(p.X - downAt.X) + Math.Abs(p.Y - downAt.Y) > 5)
            {
                Set(St.Drag);
                lastCur = p; ang = 0; angVel = 0; dTilt = Sprites.TILTS / 2; dPose = 0; dAnnoyed = false;
            }
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && pressed)
        {
            pressed = false;
            if (st == St.Drag)
            {
                if (Sprites.DangleR != null)
                {
                    // Swap the tall held-up frame for a normal one without him jumping sideways.
                    x += (Sprites.DW - Sprites.W) / 2.0;
                    y += Sprites.DH - Sprites.H;
                }
                Set(St.Fall); vy = 0;
            }
            else if (st == St.Sleep) { Set(St.Stretch); if (purrItem.Checked) Meow.Play(); }          // a click wakes him
            else if (OnGround()) { Set(St.Play); if (purrItem.Checked) Meow.Play(); }                 // a click makes him paw
        }
        base.OnMouseUp(e);
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int X, int Y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        double dpi;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96.0;
        try
        {
            Sprites.Load(0.32 * dpi);       // 0.32 = a cat about 95 px tall sitting, on a 100% display
            if (args.Length == 2 && args[0] == "--dump") { Sprites.Dump(args[1]); Purr.Start(); Purr.Stop(); Meow.Play(); System.Threading.Thread.Sleep(50); File.AppendAllText(Path.Combine(args[1], "info.txt"), Pet.PurrInfo + "\r\n" + Meow.Info + "\r\n"); return; }
            GC.Collect();                   // the full-size sheet is no longer needed
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Taskbar Cat");
            return;
        }
        Application.EnableVisualStyles();
        Application.Run(new Pet(dpi));
    }
}
