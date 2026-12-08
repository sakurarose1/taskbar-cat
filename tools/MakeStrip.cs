// Turns the frames of a video of your cat (walking on the spot, or loafing) into one clean, looping sprite strip.
//   MakeStrip.exe <folder of frame_000.png ...> <out.png> [frameStep] [dbg|x] [minLoop] [maxLoop] [shrink]
// It finds where the motion repeats, keeps exactly one cycle, cuts the magenta away, and writes
// the frames side by side with a transparent background. It prints the numbers for art/settings.txt.
// Build it:  C:\Windows\Microsoft.NET\Framework644.0.30319\csc.exe /out:MakeStrip.exe /r:System.Drawing.dll MakeStrip.cs
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

static class MakeStrip
{
    static int W, H;

    static int[] Load(string path)
    {
        using (Bitmap raw = new Bitmap(path))
        using (Bitmap b = raw.Clone(new Rectangle(0, 0, raw.Width, raw.Height), PixelFormat.Format32bppArgb))
        {
            W = b.Width; H = b.Height;
            int[] px = new int[W * H];
            BitmapData d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            b.UnlockBits(d);
            return px;
        }
    }

    // Small grey thumbnail, for comparing frames.
    static byte[] Thumb(int[] px)
    {
        int tw = W / 8, th = H / 8;
        byte[] t = new byte[tw * th];
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                int sum = 0;
                for (int yy = 0; yy < 8; yy += 2)
                    for (int xx = 0; xx < 8; xx += 2)
                    {
                        int v = px[(y * 8 + yy) * W + x * 8 + xx];
                        sum += ((v >> 8) & 255);          // green: 0 on magenta, high on the cat
                    }
                t[y * tw + x] = (byte)(sum / 16);
            }
        return t;
    }

    static double Diff(byte[] a, byte[] b)
    {
        long s = 0;
        for (int i = 0; i < a.Length; i++) s += Math.Abs(a[i] - b[i]);
        return (double)s / a.Length;
    }

    // The cat only: magenta keyed out, edge shaved by one pixel, biggest blob kept.
    static bool[] Mask(int[] px)
    {
        bool[] fg = new bool[W * H];
        for (int i = 0; i < px.Length; i++)
        {
            int r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255;
            fg[i] = !(r - g > 60 && b - g > 60);
        }
        bool[] n = new bool[W * H];
        for (int y = 1; y < H - 1; y++)
            for (int x = 1; x < W - 1; x++)
            {
                int i = y * W + x;
                n[i] = fg[i] && fg[i - 1] && fg[i + 1] && fg[i - W] && fg[i + W];
            }
        fg = n;
        int[] lab = new int[W * H];
        int best = 0, bestArea = 0, id = 0;
        Stack<int> st = new Stack<int>();
        for (int i0 = 0; i0 < fg.Length; i0++)
        {
            if (!fg[i0] || lab[i0] != 0) continue;
            id++; int area = 0;
            lab[i0] = id; st.Push(i0);
            while (st.Count > 0)
            {
                int i = st.Pop(); int x = i % W, y = i / W; area++;
                if (x > 0 && fg[i - 1] && lab[i - 1] == 0) { lab[i - 1] = id; st.Push(i - 1); }
                if (x < W - 1 && fg[i + 1] && lab[i + 1] == 0) { lab[i + 1] = id; st.Push(i + 1); }
                if (y > 0 && fg[i - W] && lab[i - W] == 0) { lab[i - W] = id; st.Push(i - W); }
                if (y < H - 1 && fg[i + W] && lab[i + W] == 0) { lab[i + W] = id; st.Push(i + W); }
            }
            if (area > bestArea) { bestArea = area; best = id; }
        }
        for (int i = 0; i < fg.Length; i++) fg[i] = lab[i] == best;
        return fg;
    }

    static int Main(string[] args)
    {
        string dir = args[0], outPng = args[1];
        int step = args.Length > 2 ? int.Parse(args[2]) : 2;
        List<string> files = new List<string>(Directory.GetFiles(dir, "frame_*.png"));
        files.Sort(StringComparer.Ordinal);
        int n = files.Count;
        Console.WriteLine("frames: " + n);
        byte[][] th = new byte[n][];
        for (int i = 0; i < n; i++) th[i] = Thumb(Load(files[i]));

        // Where does the walk repeat? Compare every start with every later frame, three frames in a row.
        int bi = 0, bl = 0; double bs = 1e9;
        List<string> top = new List<string>();
        int minLen = args.Length > 4 ? int.Parse(args[4]) : 14, maxLen = args.Length > 5 ? int.Parse(args[5]) : 60;
        for (int len = minLen; len <= maxLen; len++)
            for (int i = 4; i + len + 3 < n; i++)
            {
                double s = Diff(th[i], th[i + len]) + Diff(th[i + 1], th[i + len + 1]) + Diff(th[i + 2], th[i + len + 2]);
                if (s < bs) { bs = s; bi = i; bl = len; }
            }
        // For scale: how different are two neighbouring frames, and two frames half a cycle apart.
        double near = 0, half = 0; int c = 0;
        for (int i = 4; i + bl < n; i++) { near += Diff(th[i], th[i + 1]); half += Diff(th[i], th[i + bl / 2]); c++; }
        Console.WriteLine("loop: start " + bi + ", length " + bl + " frames, seam score " + (bs / 3).ToString("0.00")
            + "  (neighbours " + (near / c).ToString("0.00") + ", half a cycle apart " + (half / c).ToString("0.00") + ")");

        int m = (int)Math.Round((double)bl / step);
        int[] pick = new int[m];
        for (int k = 0; k < m; k++) pick[k] = bi + (int)Math.Round(k * (double)bl / m);

        int[][] px = new int[m][]; bool[][] mask = new bool[m][];
        int x0 = W, y0 = H, x1 = 0, y1 = 0;
        for (int k = 0; k < m; k++)
        {
            px[k] = Load(files[pick[k]]); mask[k] = Mask(px[k]);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (mask[k][y * W + x]) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        }
        x0 = Math.Max(0, x0 - 2); x1 = Math.Min(W - 1, x1 + 2); y0 = Math.Max(0, y0 - 2);
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1;

        // How fast the ground goes by under him: follow the paws that are on the ground from frame to frame.
        List<int> shifts = new List<int>();
        bool[] prev = null;
        for (int f = bi; f < bi + bl; f++)
        {
            bool[] mk = Mask(Load(files[f]));
            bool[] row = new bool[W];
            for (int x = 0; x < W; x++)
                for (int y = y1 - 5; y <= y1; y++) if (mk[y * W + x]) { row[x] = true; break; }
            if (args.Length > 3 && args[3] == "dbg")
            {
                // debug: where the paws touch the ground in this frame
                System.Text.StringBuilder sb = new System.Text.StringBuilder("f" + f + ":");
                int run = -1;
                for (int x = 0; x < W; x++)
                {
                    if (row[x] && run < 0) run = x;
                    if (!row[x] && run >= 0) { sb.Append(" " + run + "-" + (x - 1)); run = -1; }
                }
                Console.WriteLine(sb.ToString());
            }
            if (prev != null)
            {
                int bestS = 0, bestO = -1;
                for (int s = -14; s <= 4; s++)
                {
                    int o = 0;
                    for (int x = 20; x < W - 20; x++) if (prev[x] && row[x + s]) o++;
                    if (o > bestO) { bestO = o; bestS = s; }
                }
                if (bestO > 8) shifts.Add(bestS);
            }
            prev = row;
        }
        shifts.Sort();
        double ground = shifts.Count > 0 ? -shifts[shifts.Count / 2] : 0;

        // Optional 7th argument: shrink the strip by this whole number (each output pixel = the average of a block).
        int dv = args.Length > 6 ? int.Parse(args[6]) : 1;
        int ow = cw / dv, oh = ch / dv;
        using (Bitmap strip = new Bitmap(ow * m, oh, PixelFormat.Format32bppArgb))
        {
            int[] o = new int[ow * m * oh];
            for (int k = 0; k < m; k++)
                for (int y = 0; y < oh; y++)
                    for (int x = 0; x < ow; x++)
                    {
                        int a = 0, r = 0, g = 0, b = 0;
                        for (int yy = 0; yy < dv; yy++)
                            for (int xx = 0; xx < dv; xx++)
                            {
                                int i = (y0 + y * dv + yy) * W + x0 + x * dv + xx;
                                if (!mask[k][i]) continue;
                                int v = px[k][i]; a++; r += (v >> 16) & 255; g += (v >> 8) & 255; b += v & 255;
                            }
                        if (a == 0) continue;
                        o[y * ow * m + k * ow + x] = ((255 * a / (dv * dv)) << 24) | ((r / a) << 16) | ((g / a) << 8) | (b / a);
                    }
            BitmapData d = strip.LockBits(new Rectangle(0, 0, ow * m, oh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(o, 0, d.Scan0, o.Length);
            strip.UnlockBits(d);
            strip.Save(outPng, ImageFormat.Png);
        }
        cw = ow; ch = oh;
        Console.WriteLine("picked frames: " + string.Join(",", pick));
        Console.WriteLine("strip: " + m + " frames of " + cw + "x" + ch + "  -> " + outPng);
        Console.WriteLine("ground speed: " + ground + " px per video frame (" + shifts.Count + " samples), = "
            + (ground * bl / m).ToString("0.00") + " px per strip frame");
        Console.WriteLine("for art/settings.txt:  walk_frames=" + m + "  (or loaf_frames=" + m + "),  frame time " + (1000 * step / 24) + " ms if the video is 24 a second");
        return 0;
    }
}
