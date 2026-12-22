// ExplorerBGSettings — 「文件夹背景」图形化设置界面（游戏设置风格）
// 一个窗口里完成：总开关（开启/关闭 + 开机自启）、不透明度滑块、各文件夹背景图的添加/更换/移除
// 编译：csc /target:winexe /out:ExplorerBGSettings.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Settings.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Web.Script.Serialization;

namespace ExplorerBGSettings
{
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(24, 25, 29);
        public static readonly Color Card = Color.FromArgb(32, 34, 41);
        public static readonly Color Text = Color.FromArgb(236, 238, 243);
        public static readonly Color Sub = Color.FromArgb(148, 153, 165);
        public static readonly Color Accent = Color.FromArgb(76, 154, 255);
        public static readonly Color Green = Color.FromArgb(62, 200, 142);
        public static readonly Color Track = Color.FromArgb(58, 62, 74);
        public static readonly Color Danger = Color.FromArgb(214, 66, 58);
    }

    static class Ui
    {
        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        public static readonly Font FTitle = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold);
        public static readonly Font FSubTitle = new Font("Microsoft YaHei UI", 9f);
        public static readonly Font FSection = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
        public static readonly Font FLabel = new Font("Microsoft YaHei UI", 10.5f);
        public static readonly Font FSmall = new Font("Microsoft YaHei UI", 8.5f);
        public static readonly Font FValue = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
        public static readonly Font FRowTitle = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
        public static readonly Font FRowSub = new Font("Microsoft YaHei UI", 8.5f);
        public static readonly Font FButton = new Font("Microsoft YaHei UI", 9f);

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            using (var p = RoundRect(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }
    }

    class ToggleSwitch : Control
    {
        bool _on;
        public bool On { get { return _on; } set { if (_on != value) { _on = value; Invalidate(); } } }
        public event EventHandler OnChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var track = new RectangleF(0, 0, Width, Height);
            Ui.FillRound(g, _on ? Theme.Accent : Theme.Track, track, Height / 2f);
            float pad = Math.Max(2f, Height * 0.07f);
            float kd = Height - pad * 2f;
            float kx = _on ? Width - kd - pad : pad;
            using (var b = new SolidBrush(Color.FromArgb(0, 0, 0, 60))) g.FillEllipse(b, kx, pad + 1, kd, kd);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, pad, kd, kd);
        }

        protected override void OnClick(EventArgs e)
        {
            _on = !_on;
            Invalidate();
            if (OnChanged != null) OnChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }
    }

    class PercentSlider : Control
    {
        int _value = 30;
        bool _drag;

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v != _value) { _value = v; Invalidate(); }
            }
        }
        public event EventHandler ValueChanged;

        public PercentSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        float PadPx() { return Ui.S(12); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);

            float pad = PadPx();
            float cy = Height / 2f;
            float th = Ui.S(6);
            var track = new RectangleF(pad, cy - th / 2f, Width - pad * 2f, th);
            Ui.FillRound(g, Theme.Track, track, th / 2f);

            float tx = pad + (_value / 100f) * (Width - pad * 2f);
            if (tx > pad + 1)
            {
                var fill = new RectangleF(pad, cy - th / 2f, tx - pad, th);
                Ui.FillRound(g, Theme.Accent, fill, th / 2f);
            }
            float r = Ui.S(9);
            using (var b = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillEllipse(b, tx - r, cy - r + Ui.S(1.5f), r * 2, r * 2);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, tx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(Theme.Accent, Math.Max(1.5f, Ui.S(2)))) g.DrawEllipse(pen, tx - r, cy - r, r * 2, r * 2);
        }

        void SetFromX(int x)
        {
            float pad = PadPx();
            float frac = (x - pad) / Math.Max(1f, (float)(Width - pad * 2f));
            int v = (int)Math.Round(frac * 100f);
            if (v < 0) v = 0;
            if (v > 100) v = 100;
            if (v != _value)
            {
                _value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _drag = true; Capture = true; SetFromX(e.X); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag) SetFromX(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_drag) { _drag = false; Capture = false; }
            base.OnMouseUp(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int v = _value + (e.Delta > 0 ? 2 : -2);
            Value = v;
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            base.OnMouseWheel(e);
        }
    }

    class FolderRow : Panel
    {
        public string TitleText, SubText;
        public Bitmap Thumb;
        public Button BtnChange, BtnRemove;

        public FolderRow(string title, string sub, Bitmap thumb, bool canRemove)
        {
            TitleText = title; SubText = sub; Thumb = thumb;
            BackColor = Theme.Card;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            BtnChange = MakeButton("更换图片", Theme.Text);
            Controls.Add(BtnChange);
            if (canRemove)
            {
                BtnRemove = MakeButton("移除", Color.FromArgb(255, 150, 140));
                Controls.Add(BtnRemove);
            }
        }

        static Button MakeButton(string text, Color fore)
        {
            var b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(66, 70, 84);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(52, 56, 68);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(64, 69, 84);
            b.BackColor = Color.FromArgb(42, 45, 55);
            b.ForeColor = fore;
            b.Font = Ui.FButton;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            b.UseMnemonic = false;
            return b;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int bh = Ui.S(30), bwC = Ui.S(88), bwR = Ui.S(62), gap = Ui.S(8), right = Ui.S(14);
            int y = (Height - bh) / 2;
            if (BtnChange != null)
            {
                BtnChange.Size = new Size(bwC, bh);
                if (BtnRemove != null)
                {
                    BtnRemove.Size = new Size(bwR, bh);
                    BtnRemove.Location = new Point(Width - right - bwR, y);
                    BtnChange.Location = new Point(BtnRemove.Left - gap - bwC, y);
                }
                else
                {
                    BtnChange.Location = new Point(Width - right - bwC, y);
                }
            }
            Region old = Region;
            using (var p = Ui.RoundRect(new RectangleF(0, 0, Width, Height), Ui.S(10)))
                Region = new Region(p);
            if (old != null) old.Dispose();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var tr = new RectangleF(Ui.S(14), Ui.S(11), Ui.S(96), Ui.S(54));
            using (var p = Ui.RoundRect(tr, Ui.S(6)))
            {
                g.SetClip(p);
                if (Thumb != null)
                {
                    g.DrawImage(Thumb, tr);
                }
                else
                {
                    using (var b = new SolidBrush(Color.FromArgb(48, 51, 62))) g.FillRectangle(b, tr);
                    using (var b = new SolidBrush(Color.FromArgb(120, 125, 140)))
                    using (var sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString("无图片", Ui.FRowSub, b, tr, sf);
                    }
                }
                g.ResetClip();
            }

            int textX = Ui.S(124);
            int textW = Math.Max(Ui.S(60), Width - textX - Ui.S(232));
            var titleRect = new Rectangle(textX, Ui.S(13), textW, Ui.S(26));
            var subRect = new Rectangle(textX, Ui.S(41), textW, Ui.S(22));
            TextRenderer.DrawText(g, TitleText, Ui.FRowTitle, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, SubText, Ui.FRowSub, subRect, Theme.Sub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
        }

        public void DisposeRow()
        {
            try { if (Thumb != null) Thumb.Dispose(); } catch { }
            Thumb = null;
        }
    }

    class CfgEntry
    {
        public string Path;
        public string ImageRel;
    }

    class SettingsForm : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "ExplorerBG";

        string root, cfgPath, imgDir, bgExe;
        List<CfgEntry> entries = new List<CfgEntry>();
        string defaultRel;
        int opacityPct = 30;

        ToggleSwitch sw;
        PercentSlider slider;
        Label lblTitle, lblSub, lblF1, lblF2, lblPct, lblStatus, lblSec, lblFoot;
        Button btnAdd, btnClose;
        Panel listHost;
        List<FolderRow> rows = new List<FolderRow>();
        Timer statusTimer;
        int scrollY = 0, contentH = 0, maxScroll = 0;
        bool sbDrag = false;
        int sbDragStartY = 0, sbDragStartScroll = 0;

        class WheelFilter : IMessageFilter
        {
            SettingsForm f;
            public WheelFilter(SettingsForm form) { f = form; }
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == 0x020A)
                {
                    Point lp = f.listHost.PointToClient(Cursor.Position);
                    if (lp.X >= 0 && lp.Y >= 0 && lp.X < f.listHost.ClientSize.Width && lp.Y < f.listHost.ClientSize.Height)
                    {
                        int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                        f.ScrollBy(-(delta / 120) * Ui.S(56));
                        return true;
                    }
                }
                return false;
            }
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000 /*CS_DROPSHADOW*/; return cp; }
        }

        public SettingsForm()
        {
            Text = "文件夹背景设置";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            KeyPreview = true;
            ShowInTaskbar = true;

            IntPtr h0 = Handle;
            uint dpi = 96;
            try { dpi = GetDpiForWindow(h0); } catch { }
            if (dpi < 48 || dpi > 480) dpi = 96;
            Ui.Scale = dpi / 96f;

            root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            cfgPath = Path.Combine(root, "config.json");
            imgDir = Path.Combine(root, "images");
            bgExe = Path.Combine(root, "ExplorerBG.exe");

            Font = Ui.FLabel;
            ClientSize = new Size(Ui.S(900), Ui.S(640));
            using (var p = Ui.RoundRect(new RectangleF(0, 0, Width, Height), Ui.S(14)))
                Region = new Region(p);

            LoadConfig();
            BuildUi();
            sw.On = IsBgRunning();
            slider.Value = opacityPct;
            lblPct.Text = opacityPct + "%";
            RebuildRows();
            UpdateStatus();

            statusTimer = new Timer();
            statusTimer.Interval = 1000;
            statusTimer.Tick += delegate { UpdateStatus(); };
            statusTimer.Start();
            Application.AddMessageFilter(new WheelFilter(this));
        }

        // ---------------- UI ----------------

        Label MakeLabel(string text, Font f, Color fore, Color back, int x, int y)
        {
            var l = new Label();
            l.AutoSize = true;
            l.Text = text;
            l.Font = f;
            l.ForeColor = fore;
            l.BackColor = back;
            l.Location = new Point(x, y);
            l.UseMnemonic = false;
            l.MouseDown += OnDragMouseDown;
            Controls.Add(l);
            return l;
        }

        void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1 /*WM_NCLBUTTONDOWN*/, (IntPtr)2 /*HTCAPTION*/, IntPtr.Zero);
            }
        }

        void BuildUi()
        {
            int W = ClientSize.Width, H = ClientSize.Height;

            lblTitle = MakeLabel("文件夹背景", Ui.FTitle, Theme.Text, Theme.Bg, Ui.S(28), Ui.S(12));
            lblSub = MakeLabel("给资源管理器的每个文件夹铺上自己的背景图", Ui.FSubTitle, Theme.Sub, Theme.Bg, Ui.S(30), Ui.S(49));

            btnClose = new Button();
            btnClose.Text = "✕";
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatAppearance.MouseOverBackColor = Theme.Danger;
            btnClose.FlatAppearance.MouseDownBackColor = Theme.Danger;
            btnClose.BackColor = Theme.Bg;
            btnClose.ForeColor = Theme.Sub;
            btnClose.Font = Ui.FLabel;
            btnClose.TabStop = false;
            btnClose.UseMnemonic = false;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Size = new Size(Ui.S(36), Ui.S(30));
            btnClose.Location = new Point(W - Ui.S(24) - Ui.S(36), Ui.S(16));
            btnClose.Click += delegate { Close(); };
            btnClose.MouseEnter += delegate { btnClose.BackColor = Theme.Danger; btnClose.ForeColor = Color.White; };
            btnClose.MouseLeave += delegate { btnClose.BackColor = Theme.Bg; btnClose.ForeColor = Theme.Sub; };
            Controls.Add(btnClose);

            // 卡片 1：总开关
            lblF1 = MakeLabel("启用文件夹背景", Ui.FLabel, Theme.Text, Theme.Card, Ui.S(42), Ui.S(88));
            lblStatus = MakeLabel("● 已关闭", Ui.FSmall, Theme.Sub, Theme.Card, Ui.S(42), Ui.S(115));

            sw = new ToggleSwitch();
            sw.BackColor = Theme.Card;
            sw.Size = new Size(Ui.S(54), Ui.S(30));
            sw.Location = new Point(W - Ui.S(24) - Ui.S(18) - Ui.S(54), Ui.S(80) + (Ui.S(60) - Ui.S(30)) / 2);
            sw.OnChanged += delegate { ApplySwitch(sw.On); };
            Controls.Add(sw);

            // 卡片 2：不透明度
            lblF2 = MakeLabel("背景不透明度", Ui.FLabel, Theme.Text, Theme.Card, Ui.S(42), Ui.S(161));
            lblPct = new Label();
            lblPct.AutoSize = false;
            lblPct.Size = new Size(Ui.S(110), Ui.S(34));
            lblPct.Location = new Point(W - Ui.S(42) - Ui.S(110), Ui.S(155));
            lblPct.TextAlign = ContentAlignment.MiddleRight;
            lblPct.Font = Ui.FValue;
            lblPct.ForeColor = Theme.Accent;
            lblPct.BackColor = Theme.Card;
            lblPct.UseMnemonic = false;
            lblPct.MouseDown += OnDragMouseDown;
            Controls.Add(lblPct);

            slider = new PercentSlider();
            slider.BackColor = Theme.Card;
            slider.Location = new Point(Ui.S(34), Ui.S(200));
            slider.Size = new Size(W - Ui.S(68), Ui.S(36));
            slider.Value = opacityPct;
            slider.ValueChanged += delegate
            {
                opacityPct = slider.Value;
                lblPct.Text = opacityPct + "%";
                SaveConfig();
            };
            Controls.Add(slider);

            // 列表
            lblSec = MakeLabel("已配置的文件夹", Ui.FSection, Theme.Text, Theme.Bg, Ui.S(28), Ui.S(268));

            btnAdd = new Button();
            btnAdd.Text = "＋ 添加文件夹";
            btnAdd.FlatStyle = FlatStyle.Flat;
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.FlatAppearance.MouseOverBackColor = Color.FromArgb(98, 168, 255);
            btnAdd.FlatAppearance.MouseDownBackColor = Color.FromArgb(58, 128, 228);
            btnAdd.BackColor = Theme.Accent;
            btnAdd.ForeColor = Color.White;
            btnAdd.Font = Ui.FButton;
            btnAdd.Cursor = Cursors.Hand;
            btnAdd.TabStop = false;
            btnAdd.UseMnemonic = false;
            btnAdd.Size = new Size(Ui.S(126), Ui.S(32));
            btnAdd.Location = new Point(W - Ui.S(24) - Ui.S(126), Ui.S(260));
            btnAdd.Click += delegate { AddFolder(); };
            Controls.Add(btnAdd);

            listHost = new Panel();
            listHost.Location = new Point(Ui.S(24), Ui.S(304));
            listHost.Size = new Size(W - Ui.S(48), H - Ui.S(304) - Ui.S(44));
            listHost.BackColor = Theme.Bg;
            listHost.AutoScroll = false;
            listHost.Resize += delegate { LayoutRows(); };
            listHost.Paint += OnListPaint;
            listHost.MouseDown += OnListMouseDown;
            listHost.MouseMove += OnListMouseMove;
            listHost.MouseUp += delegate { sbDrag = false; };
            Controls.Add(listHost);

            lblFoot = MakeLabel("改动即时生效 · 配置保存在 config.json", Ui.FSmall, Theme.Sub, Theme.Bg, Ui.S(28), H - Ui.S(30));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int W = ClientSize.Width;
            Ui.FillRound(g, Theme.Card, new RectangleF(Ui.S(24), Ui.S(80), W - Ui.S(48), Ui.S(60)), Ui.S(10));
            Ui.FillRound(g, Theme.Card, new RectangleF(Ui.S(24), Ui.S(152), W - Ui.S(48), Ui.S(98)), Ui.S(10));
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                MONITORINFO mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                IntPtr mon = MonitorFromWindow(Handle, 2 /*MONITOR_DEFAULTTONEAREST*/);
                if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi))
                {
                    int w = mi.rcWork.R - mi.rcWork.L, h = mi.rcWork.B - mi.rcWork.T;
                    Location = new Point(mi.rcWork.L + (w - Width) / 2, mi.rcWork.T + (h - Height) / 2);
                }
            }
            catch { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (statusTimer != null) statusTimer.Stop();
            base.OnFormClosed(e);
        }

        // ---------------- 行列表 ----------------

        void RebuildRows()
        {
            foreach (var r in rows)
            {
                listHost.Controls.Remove(r);
                r.DisposeRow();
                r.Dispose();
            }
            rows.Clear();

            int tw = Ui.S(96), th = Ui.S(54);

            {
                string sub = defaultRel == null ? "未设置 · 未单独设置的文件夹保持纯黑" : "未单独设置的文件夹使用 · " + defaultRel;
                var row = new FolderRow("默认背景", sub, MakeThumb(Resolve(defaultRel), tw, th), false);
                row.BtnChange.Click += delegate { string img = PickImage(); if (img != null) SetDefaultImage(img); };
                rows.Add(row);
            }
            foreach (var e0 in entries)
            {
                CfgEntry entry = e0;
                var row = new FolderRow(entry.Path, entry.ImageRel, MakeThumb(Resolve(entry.ImageRel), tw, th), true);
                row.BtnChange.Click += delegate { string img = PickImage(); if (img != null) SetFolderImage(entry.Path, img); };
                row.BtnRemove.Click += delegate { RemoveEntry(entry); };
                rows.Add(row);
            }
            foreach (var r in rows) listHost.Controls.Add(r);
            LayoutRows();
        }

        void LayoutRows()
        {
            int rowH = Ui.S(76), gap = Ui.S(8);
            int n = rows.Count;
            contentH = n * (rowH + gap);
            int viewH = listHost.ClientSize.Height;
            maxScroll = Math.Max(0, contentH - viewH + gap);
            if (scrollY > maxScroll) scrollY = maxScroll;
            if (scrollY < 0) scrollY = 0;
            int rw = Math.Max(Ui.S(300), listHost.ClientSize.Width - Ui.S(20));
            for (int i = 0; i < n; i++)
                rows[i].SetBounds(Ui.S(2), i * (rowH + gap) - scrollY, rw, rowH);
            listHost.Invalidate();
        }

        int ThumbHeight()
        {
            int viewH = listHost.ClientSize.Height;
            if (contentH <= 0) return viewH;
            return Math.Max(Ui.S(28), (int)((long)viewH * viewH / contentH));
        }

        void ScrollBy(int dy)
        {
            int ny = scrollY + dy;
            if (ny < 0) ny = 0;
            if (ny > maxScroll) ny = maxScroll;
            if (ny == scrollY) return;
            scrollY = ny;
            LayoutRows();
        }

        void OnListPaint(object sender, PaintEventArgs e)
        {
            if (maxScroll <= 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int viewH = listHost.ClientSize.Height;
            int w = Ui.S(6);
            int x = listHost.ClientSize.Width - w - Ui.S(2);
            Ui.FillRound(g, Color.FromArgb(36, 39, 48), new RectangleF(x, 0, w, viewH), w / 2f);
            int th = ThumbHeight();
            int ty = (int)((long)(viewH - th) * scrollY / maxScroll);
            Ui.FillRound(g, Color.FromArgb(96, 104, 124), new RectangleF(x, ty, w, th), w / 2f);
        }

        void OnListMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || maxScroll <= 0) return;
            int viewH = listHost.ClientSize.Height;
            int th = ThumbHeight();
            int ty = (int)((long)(viewH - th) * scrollY / maxScroll);
            if (e.X >= listHost.ClientSize.Width - Ui.S(16) && e.Y >= ty - Ui.S(4) && e.Y <= ty + th + Ui.S(4))
            {
                sbDrag = true;
                sbDragStartY = e.Y;
                sbDragStartScroll = scrollY;
            }
            else if (e.X >= listHost.ClientSize.Width - Ui.S(16))
            {
                int target = e.Y - th / 2;
                int range = Math.Max(1, viewH - th);
                ScrollBy((int)((long)target * maxScroll / range) - scrollY);
            }
        }

        void OnListMouseMove(object sender, MouseEventArgs e)
        {
            if (!sbDrag || maxScroll <= 0) return;
            int viewH = listHost.ClientSize.Height;
            int th = ThumbHeight();
            int range = Math.Max(1, viewH - th);
            int dy = e.Y - sbDragStartY;
            int ns = sbDragStartScroll + (int)((long)dy * maxScroll / range);
            if (ns < 0) ns = 0;
            if (ns > maxScroll) ns = maxScroll;
            if (ns != scrollY) { scrollY = ns; LayoutRows(); }
        }

        static Bitmap MakeThumb(string path, int w, int h)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var img = Image.FromStream(fs))
                {
                    var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float s = Math.Max((float)w / img.Width, (float)h / img.Height);
                        float dw = img.Width * s, dh = img.Height * s;
                        g.DrawImage(img, (w - dw) / 2f, (h - dh) / 2f, dw, dh);
                    }
                    return bmp;
                }
            }
            catch { return null; }
        }

        // ---------------- 开关 ----------------

        bool IsBgRunning()
        {
            var ps = Process.GetProcessesByName("ExplorerBG");
            bool any = ps.Length > 0;
            foreach (var p in ps) p.Dispose();
            return any;
        }

        void SetAutoStart(bool on)
        {
            // 首选：启动文件夹快捷方式（开始菜单 → 启动）
            try
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string lnk = Path.Combine(startup, "ExplorerBG.lnk");
                if (on)
                {
                    Type t = Type.GetTypeFromProgID("WScript.Shell");
                    dynamic sh = Activator.CreateInstance(t);
                    dynamic sc = sh.CreateShortcut(lnk);
                    sc.TargetPath = bgExe;
                    sc.WorkingDirectory = root;
                    sc.Description = "ExplorerBG folder background";
                    sc.Save();
                }
                else
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
            }
            catch { }
            // 备用：注册表 Run 项
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k != null)
                    {
                        if (on) k.SetValue(RunName, "\"" + bgExe + "\"");
                        else if (k.GetValue(RunName) != null) k.DeleteValue(RunName, false);
                    }
                }
            }
            catch { }
        }

        void ApplySwitch(bool on)
        {
            try
            {
                if (on)
                {
                    SetAutoStart(true);
                    if (!IsBgRunning() && File.Exists(bgExe))
                        Process.Start(new ProcessStartInfo(bgExe) { WorkingDirectory = root, UseShellExecute = true });
                }
                else
                {
                    foreach (var p in Process.GetProcessesByName("ExplorerBG"))
                    {
                        try { p.Kill(); } catch { }
                        try { p.Dispose(); } catch { }
                    }
                    SetAutoStart(false);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "切换失败：" + ex.Message, "文件夹背景");
            }
            UpdateStatus();
        }

        void UpdateStatus()
        {
            bool run = IsBgRunning();
            sw.On = run;
            lblStatus.Text = run ? "● 运行中" : "● 已关闭";
            lblStatus.ForeColor = run ? Theme.Green : Theme.Sub;
            sw.Invalidate();
        }

        // ---------------- 配置读写 ----------------

        void LoadConfig()
        {
            entries.Clear();
            defaultRel = null;
            opacityPct = 30;
            if (!File.Exists(cfgPath)) return;
            try
            {
                var ser = new JavaScriptSerializer();
                var d = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(cfgPath, Encoding.UTF8));
                if (d == null) return;
                object o;
                if (d.TryGetValue("opacity", out o) && o != null) opacityPct = (int)Math.Round(Convert.ToDouble(o) * 100.0);
                if (opacityPct < 0) opacityPct = 0;
                if (opacityPct > 100) opacityPct = 100;
                if (d.TryGetValue("default", out o)) defaultRel = o as string;
                if (d.TryGetValue("folders", out o))
                {
                    var fd = o as Dictionary<string, object>;
                    if (fd != null)
                    {
                        foreach (var kv in fd)
                        {
                            string img = null;
                            if (kv.Value is string) img = (string)kv.Value;
                            else
                            {
                                var dd = kv.Value as Dictionary<string, object>;
                                if (dd != null && dd.ContainsKey("image")) img = dd["image"] as string;
                            }
                            if (img != null) { var e = new CfgEntry(); e.Path = kv.Key; e.ImageRel = img; entries.Add(e); }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取 config.json 失败：" + ex.Message, "文件夹背景");
            }
        }

        static string JsonStr(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u" + ((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append("\"");
            return sb.ToString();
        }

        void SaveConfig()
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("{\n");
                sb.Append("  \"opacity\": " + (opacityPct / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + ",\n");
                sb.Append("  \"default\": " + (defaultRel == null ? "null" : JsonStr(defaultRel)) + ",\n");
                sb.Append("  \"folders\": {\n");
                for (int i = 0; i < entries.Count; i++)
                {
                    sb.Append("    " + JsonStr(entries[i].Path) + ": { \"image\": " + JsonStr(entries[i].ImageRel) + " }");
                    if (i < entries.Count - 1) sb.Append(",");
                    sb.Append("\n");
                }
                sb.Append("  }\n}\n");
                File.WriteAllText(cfgPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存 config.json 失败：" + ex.Message, "文件夹背景");
            }
        }

        // ---------------- 文件操作 ----------------

        string Resolve(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return null;
            string p = rel.Replace('/', '\\');
            if (!Path.IsPathRooted(p)) p = Path.Combine(root, p);
            return p;
        }

        static string SanitizeName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        string ImportImage(string srcPath, string folderPath)
        {
            try
            {
                Directory.CreateDirectory(imgDir);
                string leaf = Path.GetFileName(folderPath.TrimEnd('\\'));
                if (string.IsNullOrEmpty(leaf)) leaf = "default";
                leaf = SanitizeName(leaf);
                string ext = Path.GetExtension(srcPath).ToLowerInvariant();
                int idx = 0;
                while (true)
                {
                    string name = idx == 0 ? leaf + ext : leaf + "_" + (idx + 1) + ext;
                    string rel = "images/" + name;
                    bool usedByOther = entries.Exists(x =>
                        !string.Equals(x.Path, folderPath, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.ImageRel, rel, StringComparison.OrdinalIgnoreCase));
                    if (usedByOther) { idx++; continue; }
                    File.Copy(srcPath, Path.Combine(imgDir, name), true);
                    return rel;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "复制图片失败：" + ex.Message, "文件夹背景");
                return null;
            }
        }

        void CleanupUnused(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return;
            if (defaultRel != null && string.Equals(defaultRel, rel, StringComparison.OrdinalIgnoreCase)) return;
            if (entries.Exists(x => string.Equals(x.ImageRel, rel, StringComparison.OrdinalIgnoreCase))) return;
            try
            {
                string full = Resolve(rel);
                string d = Path.GetFullPath(imgDir) + "\\";
                if (full != null && Path.GetFullPath(full).StartsWith(d, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    File.Delete(full);
            }
            catch { }
        }

        void SetDefaultImage(string src)
        {
            string old = defaultRel;
            string rel = ImportImage(src, "default");
            if (rel == null) return;
            defaultRel = rel;
            CleanupUnused(old);
            SaveConfig();
            RebuildRows();
        }

        void SetFolderImage(string folder, string src)
        {
            CfgEntry e = entries.Find(x => string.Equals(x.Path, folder, StringComparison.OrdinalIgnoreCase));
            string old = e != null ? e.ImageRel : null;
            string rel = ImportImage(src, folder);
            if (rel == null) return;
            if (e == null) { e = new CfgEntry(); e.Path = folder; entries.Add(e); }
            e.ImageRel = rel;
            CleanupUnused(old);
            SaveConfig();
            RebuildRows();
        }

        void RemoveEntry(CfgEntry e)
        {
            if (!entries.Remove(e)) return;
            CleanupUnused(e.ImageRel);
            SaveConfig();
            RebuildRows();
        }

        string PickImage()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "选择背景图片";
                ofd.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif|所有文件|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK) return null;
                return ofd.FileName;
            }
        }

        void AddFolder()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择要设置背景图的文件夹";
                dlg.ShowNewFolderButton = false;
                try
                {
                    string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                    if (!String.IsNullOrEmpty(pics) && Directory.Exists(pics)) dlg.SelectedPath = pics;
                }
                catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string folder = dlg.SelectedPath.TrimEnd('\\');
                if (folder.Length == 2 && folder[1] == ':') folder += "\\";
                string img = PickImage();
                if (img == null) return;
                SetFolderImage(folder, img);
            }
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern IntPtr SetProcessDpiAwarenessContext(IntPtr v);

        [STAThread]
        static void Main()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SettingsForm());
        }
    }
}
