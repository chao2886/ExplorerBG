// ExplorerBG — 给 Windows 11 资源管理器的每个文件夹铺上不同的背景图
// 原理：为每个资源管理器窗口创建一个“点击穿透”的分层透明窗口，覆盖在文件列表区域上方，
//       按当前文件夹路径读取配置里的图片，按比例铺满（cover）并半透明混合。
// 编译：csc /target:winexe /out:ExplorerBG.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll Program.cs
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace ExplorerBG
{
    static class Native
    {
        public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateWindowEx(int exStyle, string cls, string title, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int flags);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);

        public struct RECT { public int Left, Top, Right, Bottom; }
        public struct POINT { public int X, Y; }
        public struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }

        public static string ClassOf(IntPtr h) { StringBuilder sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
        public static string TitleOf(IntPtr h) { StringBuilder sb = new StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }
    }

    class OverlayWindow : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) { m.Result = (IntPtr)(-1); return; }   // WM_NCHITTEST -> HTTRANSPARENT
            if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; }      // WM_MOUSEACTIVATE -> MA_NOACTIVATE
            base.WndProc(ref m);
        }
    }

    class Settings
    {
        public float Opacity = 0.30f;
        public string DefaultImage;
        public Dictionary<string, string> Folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, float> FolderOpacity = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public string BaseDir;
    }

    class AnimState
    {
        public Image Img;
        public MemoryStream Stream;
        public int FrameCount;
        public int[] Delays;
        public int Cur;
        public DateTime NextDue = DateTime.MinValue;

        public void Dispose()
        {
            try { if (Img != null) Img.Dispose(); } catch { }
            try { if (Stream != null) Stream.Dispose(); } catch { }
            Img = null; Stream = null;
        }
    }

    class Overlay
    {
        public IntPtr Owner;
        public IntPtr Hwnd;
        public OverlayWindow Wrap;
        public string Title = "";
        public string Folder;
        public DateTime LastQuery = DateTime.MinValue;
        public Native.RECT Rect;
        public string ImgPath;
        public float Opacity;
        public int BmpW, BmpH;
        public bool Visible;
        public AnimState Anim;
        public Bitmap Scratch;

        public void Dispose()
        {
            try { if (Hwnd != IntPtr.Zero) Native.DestroyWindow(Hwnd); } catch { }
            try { if (Wrap != null) Wrap.ReleaseHandle(); } catch { }
            Hwnd = IntPtr.Zero;
            if (Anim != null) { Anim.Dispose(); Anim = null; }
            if (Scratch != null) { try { Scratch.Dispose(); } catch { } Scratch = null; }
        }
    }

    static class Program
    {
        static string exeDir;
        static string configPath;
        static string logPath;
        static bool logging;
        static Settings settings;
        static DateTime cfgStamp = DateTime.MinValue;
        static Dictionary<IntPtr, Overlay> overlays = new Dictionary<IntPtr, Overlay>();
        static readonly string[] AutoNames = new string[] { "bg.jpg", "bg.jpeg", "bg.png", "bg.bmp", "bg.gif", ".bg.jpg", ".bg.jpeg", ".bg.png", ".bg.gif", "background.jpg", "background.png", "background.gif" };

        [STAThread]
        static void Main(string[] args)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { try { Native.SetProcessDPIAware(); } catch { } }

            bool createdNew;
            using (Mutex mtx = new Mutex(true, "Local\\ExplorerBG_SingleInstance", out createdNew))
            {
                if (!createdNew) return;

                exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                configPath = Path.Combine(exeDir, "config.json");
                logPath = Path.Combine(exeDir, "ExplorerBG.log");
                foreach (string a in args) if (a == "--log") logging = true;

                Log("start " + exeDir);
                try { ReloadSettings(true); } catch (Exception ex) { Log("cfg init: " + ex.Message); }

                var timer = new System.Windows.Forms.Timer();
                timer.Interval = 300;
                timer.Tick += delegate { try { Tick(); } catch (Exception ex) { Log("tick: " + ex.ToString()); } };
                timer.Start();

                // 动图（GIF）专用高频计时器
                var animTimer = new System.Windows.Forms.Timer();
                animTimer.Interval = 40;
                animTimer.Tick += delegate { try { AnimTick(); } catch (Exception ex) { Log("anim: " + ex.Message); } };
                animTimer.Start();

                Application.Run(new ApplicationContext());
            }
        }

        static void Log(string s)
        {
            if (!logging) return;
            try { File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n", Encoding.UTF8); } catch { }
        }

        static float ToFloat(object o, float def)
        {
            try { return Convert.ToSingle(o); } catch { return def; }
        }

        static float Clamp01(float v) { if (v < 0f) return 0f; if (v > 1f) return 1f; return v; }

        static string Norm(string p)
        {
            if (String.IsNullOrEmpty(p)) return p;
            p = p.Trim();
            try { p = Path.GetFullPath(p); } catch { }
            while (p.Length > 3 && p.EndsWith("\\")) p = p.Substring(0, p.Length - 1);
            return p;
        }

        static string ResolvePath(string baseDir, string p)
        {
            if (String.IsNullOrEmpty(p)) return null;
            p = p.Trim().Replace('/', '\\');
            if (!Path.IsPathRooted(p)) p = Path.Combine(baseDir, p);
            return p;
        }

        static void ReloadSettings(bool force)
        {
            DateTime st = File.GetLastWriteTimeUtc(configPath);
            if (!force && st == cfgStamp) return;
            cfgStamp = st;
            var s = new Settings();
            s.BaseDir = Path.GetDirectoryName(configPath);
            if (File.Exists(configPath))
            {
                var ser = new JavaScriptSerializer();
                var d = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(configPath, Encoding.UTF8));
                if (d != null)
                {
                    if (d.ContainsKey("opacity")) s.Opacity = Clamp01(ToFloat(d["opacity"], 0.30f));
                    if (d.ContainsKey("default")) s.DefaultImage = ResolvePath(s.BaseDir, d["default"] as string);
                    if (d.ContainsKey("folders"))
                    {
                        var m = d["folders"] as Dictionary<string, object>;
                        if (m != null)
                        {
                            foreach (var kv in m)
                            {
                                string key = Norm(ResolvePath(s.BaseDir, kv.Key));
                                string img = null; float op = -1f;
                                if (kv.Value is string) img = kv.Value as string;
                                else
                                {
                                    var o = kv.Value as Dictionary<string, object>;
                                    if (o != null)
                                    {
                                        if (o.ContainsKey("image")) img = o["image"] as string;
                                        if (o.ContainsKey("opacity")) op = ToFloat(o["opacity"], -1f);
                                    }
                                }
                                if (img != null) { s.Folders[key] = ResolvePath(s.BaseDir, img); if (op >= 0f) s.FolderOpacity[key] = Clamp01(op); }
                            }
                        }
                    }
                }
            }
            settings = s;
            Log("config loaded, folders=" + s.Folders.Count + " default=" + s.DefaultImage);
        }

        static void Tick()
        {
            ReloadSettings(false);

            List<IntPtr> cabinets = new List<IntPtr>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (Native.ClassOf(h) == "CabinetWClass") cabinets.Add(h);
                return true;
            }, IntPtr.Zero);

            if (overlays.Count > 0)
            {
                List<IntPtr> dead = new List<IntPtr>();
                foreach (var kv in overlays)
                {
                    if (!Native.IsWindow(kv.Key) || kv.Value.Hwnd == IntPtr.Zero) dead.Add(kv.Key);
                }
                foreach (IntPtr k in dead) { overlays[k].Dispose(); overlays.Remove(k); }
            }

            foreach (IntPtr cab in cabinets)
            {
                Overlay o;
                if (!overlays.TryGetValue(cab, out o))
                {
                    o = CreateOverlay(cab);
                    if (o == null) continue;
                    overlays[cab] = o;
                }
                UpdateOverlay(o, cab);
            }
        }

        static Overlay CreateOverlay(IntPtr cab)
        {
            int ex = 0x00080000 /*WS_EX_LAYERED*/ | 0x00000020 /*WS_EX_TRANSPARENT*/ | 0x08000000 /*WS_EX_NOACTIVATE*/ | 0x00000080 /*WS_EX_TOOLWINDOW*/;
            IntPtr h = Native.CreateWindowEx(ex, "STATIC", "", unchecked((int)0x80000000) /*WS_POPUP*/, 0, 0, 10, 10, cab, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
            if (h == IntPtr.Zero) { Log("CreateWindowEx failed " + Marshal.GetLastWin32Error()); return null; }
            var o = new Overlay();
            o.Owner = cab; o.Hwnd = h;
            o.Wrap = new OverlayWindow();
            o.Wrap.AssignHandle(h);
            return o;
        }

        static IntPtr FindShellView(IntPtr cab)
        {
            IntPtr found = IntPtr.Zero;
            Native.EnumChildWindows(cab, delegate(IntPtr h, IntPtr l)
            {
                if (Native.ClassOf(h) == "SHELLDLL_DefView" && Native.IsWindowVisible(h))
                {
                    Native.RECT rr;
                    if (Native.GetWindowRect(h, out rr) && (rr.Right - rr.Left) > 120 && (rr.Bottom - rr.Top) > 120)
                    {
                        found = h;
                        return false;
                    }
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        static string GetFolderPath(IntPtr cab)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                if (t == null) return null;
                dynamic shell = Activator.CreateInstance(t);
                string res = null;
                try
                {
                    dynamic wins = shell.Windows();
                    foreach (dynamic w in wins)
                    {
                        try
                        {
                            long h = Convert.ToInt64(w.HWND);
                            if (h != cab.ToInt64()) continue;
                            string p = null;
                            try
                            {
                                string url = (string)w.LocationURL;
                                if (!String.IsNullOrEmpty(url) && url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                                {
                                    try { p = new Uri(url).LocalPath; } catch { }
                                }
                            }
                            catch { }
                            if (String.IsNullOrEmpty(p))
                            {
                                try { dynamic doc = w.Document; if (doc != null) p = (string)doc.FullName; } catch { }
                            }
                            if (!String.IsNullOrEmpty(p) && Directory.Exists(p)) { res = p; break; }
                        }
                        catch { }
                    }
                }
                catch { }
                try { Marshal.FinalReleaseComObject(shell); } catch { }
                return res;
            }
            catch (Exception ex) { Log("COM err " + ex); return null; }
        }

        static void ResolveImage(Settings s, string folder, out string img, out float op)
        {
            img = null; op = s.Opacity;
            if (s == null) return;
            string key = Norm(folder);
            if (key != null && s.Folders.ContainsKey(key))
            {
                img = s.Folders[key];
                float fo;
                if (s.FolderOpacity.TryGetValue(key, out fo)) op = fo;
                return;
            }
            if (key != null && Directory.Exists(key))
            {
                foreach (string n in AutoNames)
                {
                    try
                    {
                        string f = Path.Combine(key, n);
                        if (File.Exists(f)) { img = f; return; }
                    }
                    catch { }
                }
            }
            img = s.DefaultImage;
        }

        static void Hide(Overlay o)
        {
            if (o.Visible) { Native.ShowWindow(o.Hwnd, 0); o.Visible = false; }
            if (o.ImgPath == null) o.ImgPath = "";
        }

        static void UpdateOverlay(Overlay o, IntPtr cab)
        {
            if (!Native.IsWindowVisible(cab) || Native.IsIconic(cab)) { Hide(o); return; }

            IntPtr view = FindShellView(cab);
            if (view == IntPtr.Zero) { Hide(o); return; }
            Native.RECT r;
            if (!Native.GetWindowRect(view, out r)) { Hide(o); return; }
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w < 8 || h < 8) { Hide(o); return; }

            string title = Native.TitleOf(cab);
            if (title != o.Title || (DateTime.UtcNow - o.LastQuery).TotalMilliseconds > 2000)
            {
                o.Title = title;
                o.LastQuery = DateTime.UtcNow;
                string p = GetFolderPath(cab);
                if (p != null) o.Folder = p;
                Log("title='" + title + "' folder='" + o.Folder + "'");
            }

            string img; float op;
            ResolveImage(settings, o.Folder, out img, out op);
            if (img == null || !File.Exists(img)) { Hide(o); return; }

            if (img != o.ImgPath)
            {
                Log("image -> " + img + " (folder " + o.Folder + ")");
                o.ImgPath = img;
                LoadAnim(o, img);
                o.Opacity = op;
                if (!Render(o, op, w, h, r.Left, r.Top)) { Hide(o); return; }
            }
            else if (Math.Abs(o.Opacity - op) > 0.001f || o.BmpW != w || o.BmpH != h)
            {
                o.Opacity = op;
                if (!Render(o, op, w, h, r.Left, r.Top)) { Hide(o); return; }
            }
            else if (o.Rect.Left != r.Left || o.Rect.Top != r.Top)
            {
                Native.SetWindowPos(o.Hwnd, IntPtr.Zero, r.Left, r.Top, w, h, 0x0010 /*NOACTIVATE*/ | 0x0004 /*NOZORDER*/);
            }
            o.Rect = r;
            if (!o.Visible)
            {
                Native.ShowWindow(o.Hwnd, 4 /*SW_SHOWNOACTIVATE*/);
                o.Visible = true;
            }
            EnsureZOrder(o);
        }

        // 让背景层始终紧贴在它所属的资源管理器窗口上方、而在其他任何窗口之下
        static void EnsureZOrder(Overlay o)
        {
            IntPtr prev = Native.GetWindow(o.Owner, 3 /*GW_HWNDPREV*/);
            if (prev == o.Hwnd) return;
            Native.SetWindowPos(o.Hwnd, prev, 0, 0, 0, 0,
                0x0001 /*SWP_NOSIZE*/ | 0x0002 /*SWP_NOMOVE*/ | 0x0010 /*SWP_NOACTIVATE*/);
        }

        static Bitmap LoadImage(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var tmp = Image.FromStream(fs))
            {
                return new Bitmap(tmp);
            }
        }

        static void LoadAnim(Overlay o, string img)
        {
            if (o.Anim != null) { o.Anim.Dispose(); o.Anim = null; }
            if (!img.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                byte[] data = File.ReadAllBytes(img);
                var ms = new MemoryStream(data);
                var im = Image.FromStream(ms);
                int n = im.GetFrameCount(FrameDimension.Time);
                if (n <= 1) { im.Dispose(); ms.Dispose(); return; }
                int[] delays = new int[n];
                try
                {
                    var pi = im.GetPropertyItem(0x5100);
                    for (int i = 0; i < n; i++)
                    {
                        int d = BitConverter.ToInt32(pi.Value, i * 4) * 10;
                        if (d < 30) d = 30;
                        if (d > 2000) d = 2000;
                        delays[i] = d;
                    }
                }
                catch { for (int i = 0; i < n; i++) delays[i] = 100; }
                var a = new AnimState();
                a.Img = im; a.Stream = ms; a.FrameCount = n; a.Delays = delays; a.Cur = 0;
                a.NextDue = DateTime.UtcNow.AddMilliseconds(delays[0]);
                im.SelectActiveFrame(FrameDimension.Time, 0);
                o.Anim = a;
                Log("animated gif: " + n + " frames, " + img);
            }
            catch (Exception ex) { Log("gif load err: " + ex.Message); }
        }

        // 高频动画计时：只给“前台那个资源管理器窗口”里的 GIF 逐帧换图
        static void AnimTick()
        {
            if (overlays.Count == 0) return;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            IntPtr fgRoot = Native.GetAncestor(fg, 2 /*GA_ROOT*/);
            DateTime now = DateTime.UtcNow;
            foreach (var kv in overlays)
            {
                Overlay o = kv.Value;
                AnimState a = o.Anim;
                if (a == null || !o.Visible) continue;
                if (o.Owner != fgRoot) continue;
                if (now < a.NextDue) continue;
                int w = o.Rect.Right - o.Rect.Left, h = o.Rect.Bottom - o.Rect.Top;
                if (w < 8 || h < 8) continue;
                a.Cur = (a.Cur + 1) % a.FrameCount;
                try { a.Img.SelectActiveFrame(FrameDimension.Time, a.Cur); } catch { }
                Render(o, o.Opacity, w, h, o.Rect.Left, o.Rect.Top);
                a.NextDue = now.AddMilliseconds(a.Delays[a.Cur]);
            }
        }

        static bool Render(Overlay o, float op, int w, int h, int x, int y)
        {
            Image src = null;
            bool own = false;
            try
            {
                if (o.Anim != null) src = o.Anim.Img;
                else { src = LoadImage(o.ImgPath); own = true; }
                if (src == null) return false;

                if (o.Scratch == null || o.Scratch.Width != w || o.Scratch.Height != h)
                {
                    if (o.Scratch != null) o.Scratch.Dispose();
                    o.Scratch = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                }
                using (Graphics g = Graphics.FromImage(o.Scratch))
                {
                    g.Clear(Color.FromArgb(0, 0, 0, 0));
                    g.CompositingMode = CompositingMode.SourceOver;
                    if (o.Anim != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    }
                    else
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    }
                    float s = Math.Max((float)w / src.Width, (float)h / src.Height);
                    float dw = src.Width * s, dh = src.Height * s;
                    float dx = (w - dw) / 2f, dy = (h - dh) / 2f;
                    var cm = new ColorMatrix();
                    cm.Matrix33 = op;
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(cm);
                        g.DrawImage(src, new Rectangle((int)Math.Round(dx), (int)Math.Round(dy), (int)Math.Round(dw), (int)Math.Round(dh)),
                            0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    }
                }

                IntPtr hdcScreen = Native.GetDC(IntPtr.Zero);
                IntPtr hdcMem = Native.CreateCompatibleDC(hdcScreen);
                IntPtr hBmp = o.Scratch.GetHbitmap(Color.FromArgb(0));
                IntPtr old = Native.SelectObject(hdcMem, hBmp);
                var ptDst = new Native.POINT(); ptDst.X = x; ptDst.Y = y;
                var sz = new Native.SIZE(); sz.cx = w; sz.cy = h;
                var ptSrc = new Native.POINT();
                var bf = new Native.BLENDFUNCTION();
                bf.BlendOp = 0; bf.BlendFlags = 0; bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
                bool ok = Native.UpdateLayeredWindow(o.Hwnd, IntPtr.Zero, ref ptDst, ref sz, hdcMem, ref ptSrc, 0, ref bf, 2 /*ULW_ALPHA*/);
                if (!ok) Log("UpdateLayeredWindow failed " + Marshal.GetLastWin32Error());
                Native.SelectObject(hdcMem, old);
                Native.DeleteObject(hBmp);
                Native.DeleteDC(hdcMem);
                Native.ReleaseDC(IntPtr.Zero, hdcScreen);
                if (!ok) return false;
                o.BmpW = w; o.BmpH = h;
                return true;
            }
            catch (Exception ex)
            {
                Log("Render err: " + ex.Message);
                return false;
            }
            finally
            {
                if (own && src != null) { try { src.Dispose(); } catch { } }
            }
        }
    }
}
