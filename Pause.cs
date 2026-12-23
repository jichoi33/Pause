using System;
using System.Collections.Generic;
using System.Drawing;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("3.3.0.0")]

// Windows/.NET Framework 4.x. Installer registers a per-user logon task.
// No services or system policies are modified.
internal static class Program
{
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    internal const string SessionMutex = @"Local\Lock20.PersonalBreak";
    [STAThread]
    private static void Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveDecoder;
        if (args.Length == 4 && args[0] == "--apply-update")
        {
            Updates.Apply(args);
            return;
        }
        bool test = args.Length == 1 && args[0] == "--test";
        bool resume = args.Length == 1 && args[0] == "--resume";
        if (args.Length != 0 && !test && !resume) return;
        BreakLog.Write("launch mode=" + (test ? "test" : resume ? "resume" : "manual"));
        bool created;
        using (Mutex mutex = new Mutex(true, SessionMutex, out created))
        {
            if (!created) { BreakLog.Write("exit: already running"); return; }
            try
            {
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                double seconds = 5;
                int durationSeconds = 5;
                if (!test)
                {
                    DateTime? saved = BreakState.Read(out durationSeconds);
                    DateTime now = DateTime.UtcNow;
                    BreakLog.Write("saved end=" + (saved.HasValue ? saved.Value.ToString("o") : "none"));
                    if (saved.HasValue && saved.Value <= now)
                    {
                        BreakLog.Write("completed while away; opening celebration");
                        ShowCompletion(durationSeconds);
                        return;
                    }
                    if (!saved.HasValue)
                    {
                        if (resume) { BreakLog.Write("exit: no active block"); return; }
                        using (DurationDialog dialog = new DurationDialog())
                        {
                            if (dialog.ShowDialog() != DialogResult.OK) return;
                            test = dialog.IsTest;
                            durationSeconds = test ? 5 : dialog.Minutes * 60;
                        }
                        if (!test)
                        {
                            saved = DateTime.UtcNow.AddSeconds(durationSeconds);
                            BreakState.Save(saved.Value, durationSeconds);
                            BreakLog.Write("new end=" + saved.Value.ToString("o"));
                        }
                    }
                    if (saved.HasValue)
                    {
                        seconds = (saved.Value - DateTime.UtcNow).TotalSeconds;
                        if (seconds <= 0) { ShowCompletion(durationSeconds); return; }
                    }
                }
                using (BreakContext context = new BreakContext(seconds, test, durationSeconds))
                {
                    BreakLog.Write("input block ready; remaining seconds=" + seconds.ToString("F1", CultureInfo.InvariantCulture));
                    Application.Run(context);
                }
            }
            catch (Exception ex)
            {
                BreakLog.Write("error: " + ex.ToString());
                MessageBox.Show("Pause stopped.\n\n" + ex.Message,
                    "Pause", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    internal static System.Reflection.Assembly ResolveDecoder(object sender, ResolveEventArgs args)
    {
        if (new System.Reflection.AssemblyName(args.Name).Name != "NLayer") return null;
        using (Stream resource = typeof(Program).Assembly.GetManifestResourceStream("NLayer.dll"))
        using (MemoryStream data = new MemoryStream())
        {
            resource.CopyTo(data);
            return System.Reflection.Assembly.Load(data.ToArray());
        }
    }

    private static void ShowCompletion(int durationSeconds)
    {
        using (CompletionContext context = new CompletionContext(durationSeconds))
            Application.Run(context);
    }
}

internal sealed class DurationDialog : Form
{
    private const int DesignWidth = 456;
    private const int DesignHeight = 442;
    private const int TitleHeight = 40;
    private const int FooterTop = 382;
    private const int Columns = 3;
    private const int TileWidth = 128;

    private static readonly Color Surface = Color.White;
    private static readonly Color Chrome = Color.FromArgb(246, 247, 249);
    private static readonly Color Footer = Color.FromArgb(249, 250, 252);
    private static readonly Color Ink = Color.FromArgb(26, 32, 43);
    private static readonly Color Muted = Color.FromArgb(88, 97, 112);
    private static readonly Color Divider = Color.FromArgb(225, 229, 236);
    private static readonly Color Accent = Color.FromArgb(24, 97, 221);
    private static readonly int[] Durations = { 15, 30, 45, 60, 75, 90 };

    private readonly Font headingFont = new Font("Segoe UI", 22f, FontStyle.Bold);
    private readonly Font optionFont = new Font("Segoe UI", 13f, FontStyle.Regular);
    private readonly Font interfaceFont = new Font("Segoe UI", 10f, FontStyle.Regular);
    private readonly DurationOption[] options = new DurationOption[Durations.Length];
    private readonly CloseButton close;

    internal const int MaxMinutes = 1440;
    private readonly TextBox custom = new TextBox();
    private readonly Label customLabel = new Label();
    internal bool IsTest { get; private set; }
    internal int Minutes { get; private set; }

    internal DurationDialog()
    {
        Text = "Pause";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Surface;
        DoubleBuffered = true;
        Font = interfaceFont;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(DesignWidth, DesignHeight);

        close = new CloseButton();
        close.Click += delegate { DialogResult = DialogResult.Cancel; };
        Controls.Add(close);
        Controls.Add(new Label
        {
            Text = "Take a break",
            AutoSize = true,
            BackColor = Surface,
            ForeColor = Ink,
            Font = headingFont,
            Location = new Point(23, 65)
        });
        Controls.Add(new Label
        {
            Text = "Choose how long to lock your screen.",
            AutoSize = true,
            BackColor = Surface,
            ForeColor = Muted,
            Location = new Point(25, 111)
        });

        for (int i = 0; i < Durations.Length; i++)
        {
            int minutes = Durations[i];
            DurationOption option = new DurationOption(minutes, optionFont,
                new Rectangle(26 + i % Columns * 138, 152 + i / Columns * 72, TileWidth, 62), i);
            option.CheckedChanged += delegate
            {
                if (!option.Checked) return;
                custom.Clear();
                Minutes = minutes;
                customLabel.ForeColor = Muted;
                Invalidate();
            };
            options[i] = option;
            Controls.Add(option);
        }
        options[0].Checked = true;

        customLabel.Text = "Custom duration (1–1440 min)";
        customLabel.AutoSize = true;
        customLabel.ForeColor = Muted;
        customLabel.Location = new Point(24, 298);
        customLabel.Click += delegate { custom.Focus(); };
        Controls.Add(customLabel);
        custom.AccessibleName = "Custom duration in minutes";
        custom.BorderStyle = BorderStyle.None;
        custom.BackColor = Surface;
        custom.ForeColor = Ink;
        custom.Font = optionFont;
        custom.Bounds = new Rectangle(39, 329, 180, 25);
        custom.TabIndex = 6;
        custom.TextChanged += delegate
        {
            if (custom.TextLength > 0)
            {
                foreach (DurationOption option in options) option.Checked = false;
                Minutes = 0;
            }
            customLabel.ForeColor = Muted;
            Invalidate();
        };
        custom.GotFocus += delegate { Invalidate(); };
        custom.LostFocus += delegate { Invalidate(); };
        Controls.Add(custom);
        Label unit = new Label { Text = "min", AutoSize = true, ForeColor = Muted,
            Location = new Point(243, 332) };
        unit.Click += delegate { custom.Focus(); };
        Controls.Add(unit);

        ActionButton preview = new ActionButton("5-second test", false, new Rectangle(302, 321, 128, 42), 7);
        preview.BackColor = Surface;
        preview.Click += delegate { IsTest = true; DialogResult = DialogResult.OK; };
        Controls.Add(preview);
        ActionButton cancel = new ActionButton("Cancel", false, new Rectangle(221, 396, 88, 32), 8);
        cancel.DialogResult = DialogResult.Cancel;
        ActionButton start = new ActionButton("Start Break", true, new Rectangle(317, 396, 113, 32), 9);
        start.Click += delegate
        {
            int value;
            if (Minutes == 0)
            {
                if (!int.TryParse(custom.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value)
                    || value < 1 || value > MaxMinutes)
                {
                    customLabel.ForeColor = Color.FromArgb(184, 40, 40);
                    custom.Focus();
                    custom.SelectAll();
                    Invalidate();
                    return;
                }
                Minutes = value;
            }
            DialogResult = DialogResult.OK;
        };
        Controls.Add(cancel);
        Controls.Add(start);
        AcceptButton = start;
        CancelButton = cancel;
        ActionButton sound = new ActionButton("Sound", false, new Rectangle(340, 70, 90, 32), 11);
        sound.BackColor = Surface;
        sound.Click += delegate
        {
            using (SoundDialog dialog = new SoundDialog()) dialog.ShowDialog(this);
        };
        Controls.Add(sound);
        AddUpdateButton();
        ActiveControl = options[0];
    }

    private void AddUpdateButton()
    {
        Button check = new Button {
            Text = "Check for Updates", Bounds = new Rectangle(19, 396, 166, 32),
            FlatStyle = FlatStyle.Flat, ForeColor = Accent, BackColor = Footer,
            TextAlign = ContentAlignment.MiddleLeft, TabIndex = 10
        };
        check.FlatAppearance.BorderSize = 0;
        check.Click += delegate { RunUpdate(check, null); };
        Controls.Add(check);
    }

    private void RunUpdate(Button check, Updates pending)
    {
        check.Text = pending == null ? "Checking..." : "Downloading...";
        foreach (Control control in Controls) control.Enabled = false;
        FormClosingEventHandler hold = delegate(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        };
        FormClosing += hold;
        BackgroundWorker worker = new BackgroundWorker();
        worker.DoWork += delegate(object sender, DoWorkEventArgs e)
        {
            if (pending == null) e.Result = Updates.Check();
            else pending.Download();
        };
        worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
        {
            worker.Dispose();
            FormClosing -= hold;
            foreach (Control control in Controls) control.Enabled = true;
            check.Text = "Check for Updates";
            try
            {
                if (e.Error != null) throw e.Error;
                if (pending != null)
                {
                    pending.Install();
                    DialogResult = DialogResult.Cancel;
                    return;
                }
                Updates release = (Updates)e.Result;
                string current = Updates.Current.ToString(3);
                if (release.Version <= Updates.Current)
                {
                    MessageBox.Show(this, "Pause " + current + " is up to date.", "Pause");
                    return;
                }
                string question = "Update Pause from " + current + " to " + release.Version.ToString(3)
                    + "?\n\nPause will restart after installation.";
                if (MessageBox.Show(this, question, "Pause", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information) == DialogResult.Yes) RunUpdate(check, release);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not update Pause.\n\n" + ex.Message,
                    "Pause", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        worker.RunWorkerAsync();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int dropShadow = 0x00020000;
            CreateParams parameters = base.CreateParams;
            parameters.ClassStyle |= dropShadow;
            return parameters;
        }
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        DurationOption active = ActiveControl as DurationOption;
        if (active == null) return base.ProcessDialogKey(keyData);

        int offset;
        switch (keyData)
        {
            case Keys.Left: offset = -1; break;
            case Keys.Right: offset = 1; break;
            case Keys.Up: offset = -Columns; break;
            case Keys.Down: offset = Columns; break;
            default: return base.ProcessDialogKey(keyData);
        }

        int next = (active.TabIndex + offset + options.Length) % options.Length;
        options[next].Checked = true;
        options[next].Focus();
        return true;
    }

    protected override void WndProc(ref Message message)
    {
        const int ncHitTest = 0x0084;
        const int hitClient = 1;
        const int hitCaption = 2;
        base.WndProc(ref message);
        if (message.Msg != ncHitTest || message.Result.ToInt64() != hitClient) return;

        long coordinates = message.LParam.ToInt64();
        Point pointer = PointToClient(new Point(unchecked((short)coordinates), unchecked((short)(coordinates >> 16))));
        if (pointer.Y >= 0 && pointer.Y < ScaleY(TitleHeight) && (close == null || !close.Bounds.Contains(pointer)))
            message.Result = new IntPtr(hitCaption);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (ClientSize.Width < 2 || ClientSize.Height < 2) return;
        using (GraphicsPath outline = UiDrawing.RoundedPath(ClientRectangle, ScaleY(14)))
            Region = new Region(outline);
    }

    private int ScaleY(int value)
    {
        return (int)Math.Round(value * ClientSize.Height / (float)DesignHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ClientSize.Width < 2 || ClientSize.Height < 2) return;

        Graphics g = e.Graphics;
        int titleHeight = ScaleY(TitleHeight);
        int footerTop = ScaleY(FooterTop);
        g.Clear(Surface);
        using (SolidBrush top = new SolidBrush(Chrome))
        using (SolidBrush bottom = new SolidBrush(Footer))
        using (Pen divider = new Pen(Divider))
        {
            g.FillRectangle(top, 0, 0, ClientSize.Width, titleHeight);
            g.FillRectangle(bottom, 0, footerTop, ClientSize.Width, ClientSize.Height - footerTop);
            g.DrawLine(divider, 0, titleHeight, ClientSize.Width, titleHeight);
            g.DrawLine(divider, 0, footerTop, ClientSize.Width, footerTop);
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = ClientSize.Width / (float)DesignWidth;
        Color fieldEdge = customLabel.ForeColor != Muted ? customLabel.ForeColor :
            (custom.Focused || Minutes == 0 ? Accent : Divider);
        UiDrawing.FillRounded(g, new RectangleF(27 * scale, ScaleY(322), 264 * scale, ScaleY(40)),
            9 * scale, Surface, fieldEdge);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, ClientSize.Width, titleHeight), Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath outline = UiDrawing.RoundedPath(
            new RectangleF(.5f, .5f, ClientSize.Width - 1f, ClientSize.Height - 1f), ScaleY(14)))
        using (Pen edge = new Pen(Color.FromArgb(197, 203, 214)))
            g.DrawPath(edge, outline);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            headingFont.Dispose();
            optionFont.Dispose();
            interfaceFont.Dispose();
        }
    }

    private static void DrawButton(ButtonBase button, Graphics graphics, Color fill, Color edge,
        Color text, bool showFocus, float radius)
    {
        // Each button paints an opaque background matching the section around it.
        graphics.Clear(button.BackColor);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle bounds = Rectangle.Inflate(button.ClientRectangle, -1, -1);
        UiDrawing.FillRounded(graphics, bounds, radius, fill, edge);
        TextRenderer.DrawText(graphics, button.Text, button.Font, bounds, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (showFocus)
        {
            Rectangle ring = Rectangle.Inflate(bounds, -3, -3);
            using (GraphicsPath outline = UiDrawing.RoundedPath(ring, radius - 2))
            using (Pen pen = new Pen(text))
                graphics.DrawPath(pen, outline);
        }
    }

    private sealed class DurationOption : RadioButton
    {
        internal DurationOption(int minutes, Font font, Rectangle bounds, int tabIndex)
        {
            Text = minutes.ToString(CultureInfo.InvariantCulture) + " min";
            AccessibleName = minutes.ToString(CultureInfo.InvariantCulture) + " minutes";
            Font = font;
            AutoSize = false;
            Bounds = bounds;
            TabIndex = tabIndex;
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            BackColor = Surface;
            SetStyle(ControlStyles.Opaque | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color fill = hover ? Color.FromArgb(239, 242, 247) : Color.FromArgb(247, 248, 251);
            Color edge = Divider;
            Color text = Ink;
            if (Checked)
            {
                fill = hover ? Color.FromArgb(223, 235, 255) : Color.FromArgb(235, 243, 255);
                edge = Color.FromArgb(117, 165, 248);
                text = Color.FromArgb(23, 78, 171);
            }
            DrawButton(this, e.Graphics, fill, edge, text, Focused && ShowFocusCues, 10f * Width / TileWidth);

            if (Checked)
            {
                float scale = Width / (float)TileWidth;
                float x = Width - 20f * scale;
                float y = 14f * scale;
                using (Pen check = new Pen(Accent, 1.5f * scale))
                {
                    check.StartCap = LineCap.Round;
                    check.EndCap = LineCap.Round;
                    e.Graphics.DrawLines(check, new PointF[]
                    {
                        new PointF(x, y + 3f * scale),
                        new PointF(x + 3f * scale, y + 6f * scale),
                        new PointF(x + 8f * scale, y)
                    });
                }
            }
        }
    }

    internal sealed class ActionButton : Button
    {
        private readonly bool primary;
        private readonly int designWidth;

        internal ActionButton(string text, bool primary, Rectangle bounds, int tabIndex)
        {
            this.primary = primary;
            designWidth = bounds.Width;
            Text = text;
            Bounds = bounds;
            TabIndex = tabIndex;
            FlatStyle = FlatStyle.Flat;
            BackColor = Footer;
            SetStyle(ControlStyles.Opaque | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color fill = hover ? Color.FromArgb(242, 245, 249) : Surface;
            Color edge = Color.FromArgb(211, 217, 226);
            Color text = Ink;
            if (primary)
            {
                fill = hover ? Color.FromArgb(19, 84, 193) : Accent;
                edge = Color.FromArgb(22, 87, 197);
                text = Color.White;
            }
            DrawButton(this, e.Graphics, fill, edge, text, Focused && ShowFocusCues, 7f * Width / designWidth);
        }
    }

    private sealed class CloseButton : Button
    {
        internal CloseButton()
        {
            AccessibleName = "Close";
            AccessibleRole = AccessibleRole.PushButton;
            Bounds = new Rectangle(8, 6, 28, 28);
            TabStop = false;
            FlatStyle = FlatStyle.Flat;
            BackColor = Chrome;
            SetStyle(ControlStyles.Opaque | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Width / 28f;
            float center = 14f * scale;
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(255, 99, 91)))
            using (Pen edge = new Pen(Color.FromArgb(226, 76, 69)))
            {
                g.FillEllipse(fill, 7f * scale, 7f * scale, 14f * scale, 14f * scale);
                g.DrawEllipse(edge, 7f * scale, 7f * scale, 14f * scale, 14f * scale);
            }
            if (ClientRectangle.Contains(PointToClient(Cursor.Position)) || Focused)
            {
                using (Pen mark = new Pen(Color.FromArgb(116, 30, 32), 1.1f * scale))
                {
                    float half = 2.5f * scale;
                    g.DrawLine(mark, center - half, center - half, center + half, center + half);
                    g.DrawLine(mark, center + half, center - half, center - half, center + half);
                }
            }
        }
    }
}

internal static class UiDrawing
{
    internal static GraphicsPath RoundedPath(RectangleF bounds, float radius)
    {
        float diameter = Math.Max(1f, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        GraphicsPath path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void FillRounded(Graphics g, RectangleF bounds, float radius, Color fill, Color edge)
    {
        using (GraphicsPath path = RoundedPath(bounds, radius))
        using (SolidBrush brush = new SolidBrush(fill))
        using (Pen pen = new Pen(edge))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
    }
}

internal static class BreakLog
{
    internal static void Write(string message)
    {
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lock20");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "events.log"),
                DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine);
        }
        catch { } // Diagnostics must never prevent the timer from releasing input.
    }
}

internal static class BreakState
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lock20");
    private static readonly string StatePath = Path.Combine(Folder, "deadline.utc");

    internal static DateTime? Read(out int durationSeconds)
    {
        // Legacy sessions stored only the UTC deadline.
        durationSeconds = 0;
        if (!File.Exists(StatePath)) return null;
        string[] fields = File.ReadAllText(StatePath).Trim().Split('|');
        int duration;
        if (fields.Length == 2 && int.TryParse(fields[1], NumberStyles.None,
            CultureInfo.InvariantCulture, out duration) && duration > 0 && duration <= DurationDialog.MaxMinutes * 60 && duration % 60 == 0)
            durationSeconds = duration;
        long ticks;
        if (!long.TryParse(fields[0], NumberStyles.None,
            CultureInfo.InvariantCulture, out ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
            throw new InvalidDataException("Could not read the saved deadline.");
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    internal static void Save(DateTime endUtc, int durationSeconds)
    {
        Directory.CreateDirectory(Folder);
        string temporaryPath = StatePath + ".tmp";
        File.WriteAllText(temporaryPath, endUtc.Ticks.ToString(CultureInfo.InvariantCulture)
            + "|" + durationSeconds.ToString(CultureInfo.InvariantCulture));
        if (File.Exists(StatePath)) File.Replace(temporaryPath, StatePath, null);
        else File.Move(temporaryPath, StatePath);
    }

    internal static void Clear()
    {
        if (File.Exists(StatePath)) File.Delete(StatePath);
    }
}

internal sealed class BreakContext : ApplicationContext
{
    [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, InputProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    private delegate IntPtr InputProc(int code, IntPtr wParam, IntPtr lParam);
    private readonly InputProc keyboardProc;
    private readonly InputProc mouseProc;
    private IntPtr hook;
    private IntPtr mouseHook;
    private readonly ulong deadline;
    private readonly bool test;
    private readonly List<BreakWindow> windows = new List<BreakWindow>();
    private readonly System.Windows.Forms.Timer timer;
    private bool finished;

    private readonly int durationSeconds;

    internal BreakContext(double seconds, bool isTest, int durationSeconds)
    {
        this.durationSeconds = durationSeconds;
        deadline = GetTickCount64() + (ulong)Math.Ceiling(seconds * 1000);
        test = isTest;
        keyboardProc = FilterKeyboard;
        mouseProc = FilterMouse;
        timer = new System.Windows.Forms.Timer();
        timer.Interval = 200;
        timer.Tick += Tick;
        try
        {
            RefreshWindows();
            hook = SetWindowsHookEx(13, keyboardProc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero)
                throw new InvalidOperationException("Could not block the keyboard. Error: " + Marshal.GetLastWin32Error());
            mouseHook = SetWindowsHookEx(14, mouseProc, GetModuleHandle(null), 0);
            if (mouseHook == IntPtr.Zero)
                throw new InvalidOperationException("Could not block the mouse. Error: " + Marshal.GetLastWin32Error());
            Tick(this, EventArgs.Empty);
            timer.Start();
        }
        catch { Release(); throw; }
    }

    private IntPtr FilterKeyboard(int code, IntPtr wParam, IntPtr lParam)
    {
        // Never read or record key contents. The Windows security screen remains available.
        if (code >= 0 && !finished) return new IntPtr(1);
        return CallNextHookEx(hook, code, wParam, lParam);
    }

    private IntPtr FilterMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        // Swallow move, button and wheel events without reading or recording them.
        if (code >= 0 && !finished) return new IntPtr(1);
        return CallNextHookEx(mouseHook, code, wParam, lParam);
    }

    private void RefreshWindows()
    {
        Screen[] screens = Screen.AllScreens;
        bool same = screens.Length == windows.Count;
        if (same)
            for (int i = 0; i < screens.Length; i++)
                if (windows[i].Bounds != screens[i].Bounds) { same = false; break; }
        if (same) return;
        foreach (BreakWindow window in windows) window.Dispose();
        windows.Clear();
        foreach (Screen screen in screens)
        {
            BreakWindow window = new BreakWindow(screen.Bounds, durationSeconds);
            windows.Add(window);
            window.Show();
        }
    }

    private void Tick(object sender, EventArgs e)
    {
        if (finished) return;
        try
        {
            ulong now = GetTickCount64();
            if (now >= deadline)
            {
                ReleaseHooks();
                timer.Stop();
                BreakLog.Write("timer completed; celebration shown");
                foreach (BreakWindow window in windows)
                    window.ShowCompleted(delegate { Finish(); });
                return;
            }
            RefreshWindows();
            ulong seconds = (deadline - now + 999) / 1000;
            string text = (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            if (seconds >= 3600) text = (seconds / 3600).ToString("00") + ":" + text;
            foreach (BreakWindow window in windows) window.SetCountdown(text);
            if (windows.Count > 0 && Form.ActiveForm == null) windows[0].Activate();
        }
        catch
        {
            Release();
            ExitThread();
            MessageBox.Show("Pause encountered an error and released input.", "Pause");
        }
    }

    private void ReleaseHooks()
    {
        finished = true;
        if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        if (mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
    }

    private void Finish()
    {
        if (!test) BreakState.Clear();
        ExitThread();
    }

    private void Release()
    {
        timer.Stop();
        ReleaseHooks();
        foreach (BreakWindow window in windows) window.Dispose();
        windows.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Release(); timer.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed class CompletionContext : ApplicationContext
{
    private readonly List<BreakWindow> windows = new List<BreakWindow>();
    internal CompletionContext(int durationSeconds)
    {
        foreach (Screen screen in Screen.AllScreens)
        {
            BreakWindow window = new BreakWindow(screen.Bounds, durationSeconds);
            windows.Add(window);
            window.ShowCompleted(delegate { Finish(); });
            window.Show();
        }
    }
    private void Finish()
    {
        BreakState.Clear();
        ExitThread();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (BreakWindow window in windows) window.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class BreakWindow : Form
{
    private readonly string achievement;
    private readonly bool soundHost;
    private bool completed;
    private string timeText = "";
    private Action finish;
    private readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer();
    private readonly List<Particle> particles = new List<Particle>();
    private readonly Random rng = new Random();
    private CelebrationMusic music;
    private int frame;
    private readonly System.Diagnostics.Stopwatch motionClock = new System.Diagnostics.Stopwatch();
    private double lastMotionSeconds;
    private double confettiElapsed;
    private RectangleF buttonArea;
    private float canvasScale, canvasX, canvasY;
    private static readonly Color[] Colors = {
        Color.FromArgb(255,193,94), Color.FromArgb(125,211,252),
        Color.FromArgb(244,114,182), Color.FromArgb(167,139,250),
        Color.FromArgb(110,231,183), Color.FromArgb(251,146,60),
        Color.FromArgb(255,255,255)
    };

    private sealed class Particle
    {
        internal float X,Y,VX,VY,Life,Decay,Radius,Rotation,Spin;
        internal bool Paper;
        internal Color Color;
        internal float LastX,LastY;
    }

    internal BreakWindow(Rectangle bounds, int durationSeconds)
    {
        achievement = FormatAchievement(durationSeconds);
        soundHost = bounds == Screen.PrimaryScreen.Bounds;
        if (soundHost) music = new CelebrationMusic();
        Text = "Pause";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Bounds = bounds;
        TopMost = true;
        ShowInTaskbar = true;
        ControlBox = false;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(9,14,28);
        Cursor = Cursors.Default;

        animation.Interval = 33;
        animation.Tick += delegate {
            if (!completed) return;
            double now = motionClock.Elapsed.TotalSeconds;
            double elapsed = Math.Max(0.0, now - lastMotionSeconds);
            lastMotionSeconds = now;
            // Keep v2.7's 33 ms paint interval and native-resolution text rendering.
            // Limit large jumps after window focus changes, so particles do not teleport.
            double dt = Math.Min(0.066, elapsed);
            if (dt <= 0) return;
            frame++;
            confettiElapsed += dt;
            if (confettiElapsed >= 0.099)
            {
                Confetti();
                confettiElapsed %= 0.099;
            }
            float steps = (float)(dt / 0.033);
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                Particle p = particles[i];
                p.LastX = p.X; p.LastY = p.Y;
                p.X += p.VX * steps;
                p.Y += p.VY * steps;
                if (p.Paper) p.VY += 0.045f * steps;
                // Small linear approximation avoids per-particle Math.Pow calls.
                p.VX *= Math.Max(0f, 1f - (p.Paper ? 0.004f : 0.012f) * steps);
                if (!p.Paper) p.VY *= Math.Max(0f, 1f - 0.007f * steps);
                p.Rotation += p.Spin * steps;
                p.Life -= p.Decay * steps;
                if (p.Life <= 0 || p.Y > 1100) particles.RemoveAt(i);
            }
            Invalidate();
        };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (!completed && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        };
    }

    internal void SetCountdown(string value) { if (value != timeText) { timeText = value; Invalidate(); } }
    internal void ShowCompleted(Action onDone)
    {
        if (completed) return;
        completed = true;
        finish = onDone;
        if (music != null) music.Start();
        for (int i = 0; i < 10; i++) Confetti();
        motionClock.Restart();
        lastMotionSeconds = 0;
        confettiElapsed = 0;
        animation.Start();
        Invalidate();
        Activate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!completed || e.Button != MouseButtons.Left) return;
        float x = (e.X - canvasX) / canvasScale;
        float y = (e.Y - canvasY) / canvasScale;
        if (buttonArea.Contains(x,y) && finish != null) finish();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!completed) return;
        Cursor = buttonArea.Contains((e.X-canvasX)/canvasScale,(e.Y-canvasY)/canvasScale) ? Cursors.Hand : Cursors.Default;
    }

    private Font FontAt(float pt, FontStyle style)
    {
        // Windows falls back to Segoe UI on systems without the Variable family.
        return new Font("Segoe UI Variable Display", pt, style, GraphicsUnit.Pixel);
    }
    private void TextAt(Graphics g, string txt, float x, float y, float size, Color color, FontStyle style, StringAlignment alignment)
    {
        using (Font font = FontAt(size,style))
        using (SolidBrush brush = new SolidBrush(color))
        using (StringFormat format = new StringFormat())
        {
            format.Alignment = alignment;
            format.LineAlignment = StringAlignment.Center;
            format.FormatFlags = StringFormatFlags.NoWrap;
            g.DrawString(txt,font,brush,new PointF(x,y),format);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,
            Color.FromArgb(8,15,32), completed ? Color.FromArgb(27,19,55) : Color.FromArgb(14,27,47),
            System.Drawing.Drawing2D.LinearGradientMode.ForwardDiagonal)) g.FillRectangle(bg,ClientRectangle);
        canvasScale = Math.Min(ClientSize.Width / 1000f, ClientSize.Height / 680f);
        canvasScale = Math.Max(0.1f,canvasScale);
        canvasX = (ClientSize.Width - 1000f * canvasScale)/2;
        canvasY = (ClientSize.Height - 680f * canvasScale)/2;
        g.TranslateTransform(canvasX,canvasY);
        g.ScaleTransform(canvasScale,canvasScale);
        if (!completed)
        {
            DrawBreak(g);
            return;
        }
        DrawSuccessBackdrop(g);
        DrawSuccess(g);
        DrawParticles(g);
    }

    internal static string FormatAchievement(int seconds)
    {
        if (seconds <= 0) return "Break complete.";
        if (seconds == 60) return "1 minute away from your PC.";
        if (seconds == 5) return "5 seconds away from your PC.";
        return (seconds / 60).ToString(CultureInfo.InvariantCulture) + " minutes away from your PC.";
    }

    private void DrawBreak(Graphics g)
    {
        TextAt(g, timeText, 500, 340, 112, Color.FromArgb(239, 244, 255),
            FontStyle.Regular, StringAlignment.Center);
    }

    private void DrawSuccessBackdrop(Graphics g)
    {
        // Animated aurora glow and ambient stage lighting behind the award.
        float pulse = (float)(Math.Sin(frame * .035) * .5 + .5);
        using (var glow = new SolidBrush(Color.FromArgb(18 + (int)(pulse * 13), 255, 183, 93)))
        {
            g.FillEllipse(glow, 210, -195, 580, 440);
            g.FillEllipse(glow, 330, 25, 340, 330);
        }
        using (var blue = new SolidBrush(Color.FromArgb(13, 89, 155, 255)))
        {
            g.FillEllipse(blue, -280, 90, 640, 640);
            g.FillEllipse(blue, 660, 130, 640, 640);
        }
        // Light beams drift very slowly; no jitter or strobing.
        for (int i = 0; i < 9; i++)
        {
            float shift = (float)Math.Sin(frame * .008 + i * .82) * 16f;
            float x = 65 + i * 108 + shift;
            using (var beam = new Pen(Color.FromArgb(10, 249, 205, 130), 1.2f))
                g.DrawLine(beam, x - 90, 0, x + 65, 680);
        }
        // Tiny twinkling points, laid out deterministically to avoid per-frame flicker.
        for (int i = 0; i < 68; i++)
        {
            float x = (i * 347 + 71) % 1000;
            float y = (i * 193 + 37) % 680;
            float twinkle = (float)(.5 + .5 * Math.Sin(frame * .047 + i * 1.71));
            float r = 0.7f + twinkle * 1.45f;
            using (var star = new SolidBrush(Color.FromArgb(28 + (int)(twinkle * 93), 252, 232, 192)))
                g.FillEllipse(star, x-r, y-r, r*2, r*2);
        }
        // Decorative arc around the central award.
        using (var outer = new Pen(Color.FromArgb(55, 249, 200, 127), 1.5f))
            g.DrawArc(outer, 382, 54, 236, 236, 18 + frame*.16f, 290);
        using (var inner = new Pen(Color.FromArgb(36, 238, 190, 132), 1f))
            g.DrawArc(inner, 404, 76, 192, 192, -20 - frame*.12f, 258);
    }
    private void DrawSuccess(Graphics g)
    {
        GraphicsState medal = g.Save();
        g.TranslateTransform(0, 32);
        // Metallic award medallion: layered luminous rings and a five-point star.
        using (var shadow = new SolidBrush(Color.FromArgb(32, 255, 189, 100)))
            g.FillEllipse(shadow, 405, 45, 190, 190);
        using (var halo = new SolidBrush(Color.FromArgb(40, 255, 202, 129)))
            g.FillEllipse(halo, 425, 65, 150, 150);
        using (var medalBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
            new Rectangle(446, 86, 108, 108), Color.FromArgb(255, 246, 206, 126),
            Color.FromArgb(193, 107, 43), 80f))
        using (var medalPen = new Pen(Color.FromArgb(255, 255, 232, 168), 2.5f))
        {
            g.FillEllipse(medalBrush, 448, 88, 104, 104);
            g.DrawEllipse(medalPen, 448, 88, 104, 104);
        }
        using (var innerRing = new Pen(Color.FromArgb(185, 255, 245, 206), 1.2f))
            g.DrawEllipse(innerRing, 458, 98, 84, 84);
        DrawStar(g, 500, 140, 25, 11, Color.FromArgb(255, 255, 245, 204));
        DrawSparkle(g, 578, 95, 9, Color.FromArgb(248, 255, 216, 145));
        DrawSparkle(g, 406, 155, 6, Color.FromArgb(200, 181, 200, 255));

        g.Restore(medal);
        DrawTitle(g);
        TextAt(g, achievement, 500, 392, 30, Color.FromArgb(227, 230, 251),
            FontStyle.Regular, StringAlignment.Center);
        buttonArea = new RectangleF(410, 482, 180, 58);
        UiDrawing.FillRounded(g, buttonArea, 20, Color.FromArgb(253, 215, 153), Color.FromArgb(255, 245, 215));
        TextAt(g, "Done", 500, 511, 22, Color.FromArgb(45, 35, 49), FontStyle.Bold, StringAlignment.Center);
    }

    private void DrawTitle(Graphics g)
    {
        const string title = "You did it!";
        using (Font font = FontAt(86, FontStyle.Bold))
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        using (var format = new StringFormat())
        {
            format.FormatFlags = StringFormatFlags.NoWrap;
            path.AddString(title, font.FontFamily, (int)FontStyle.Bold, 86,
                new PointF(0, 0), format);
            RectangleF textBounds = path.GetBounds();
            using (var transform = new System.Drawing.Drawing2D.Matrix())
            {
                transform.Translate(500 - (textBounds.Left + textBounds.Width / 2),
                    304 - (textBounds.Top + textBounds.Height / 2));
                path.Transform(transform);
            }
            RectangleF bounds = path.GetBounds();
            // Static Apple-inspired gradient; no title color animation.
            // Cool, luminous pastel tones inspired by modern Apple-style UI.
            using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                new PointF(bounds.Left - 180, bounds.Top),
                new PointF(bounds.Left + 280, bounds.Top), Color.White, Color.White))
            {
                brush.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend {
                    Colors = new Color[] {
                        Color.FromArgb(173, 213, 255), // sky blue
                        Color.FromArgb(232, 225, 255), // soft lavender
                        Color.FromArgb(255, 202, 226), // soft pink
                        Color.FromArgb(255, 244, 224), // pearl
                        Color.FromArgb(173, 213, 255)  // seamless wrap
                    },
                    Positions = new float[] {0f, .25f, .50f, .75f, 1f}
                };
                brush.WrapMode = System.Drawing.Drawing2D.WrapMode.Tile;
                // Keep the gradient stationary across frames.
                using (var shadowPath = (System.Drawing.Drawing2D.GraphicsPath)path.Clone())
                using (var shadowMatrix = new System.Drawing.Drawing2D.Matrix())
                using (var shadow = new SolidBrush(Color.FromArgb(65, 105, 70, 150)))
                {
                    shadowMatrix.Translate(0, 5);
                    shadowPath.Transform(shadowMatrix);
                    g.FillPath(shadow, shadowPath);
                }
                g.FillPath(brush, path);
            }
        }
    }
    private void DrawStar(Graphics g, float x, float y, float outer, float inner, Color color)
    {
        PointF[] points = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double angle = -Math.PI / 2 + i * Math.PI / 5;
            float radius = (i % 2 == 0) ? outer : inner;
            points[i] = new PointF(x + (float)Math.Cos(angle)*radius, y + (float)Math.Sin(angle)*radius);
        }
        using (var brush = new SolidBrush(color)) g.FillPolygon(brush, points);
    }
    private void DrawSparkle(Graphics g, float x, float y, float radius, Color color)
    {
        using (var pen = new Pen(color, 1.8f))
        {
            g.DrawLine(pen, x-radius, y, x+radius, y);
            g.DrawLine(pen, x, y-radius, x, y+radius);
        }
    }
    private void DrawParticles(Graphics g)
    {
        // Drawn AFTER all typography and the button, so bursts naturally cross the text.
        foreach (Particle p in particles)
        {
            int alpha = Math.Max(0,Math.Min(245,(int)(p.Life * 230)));
            using (var b = new SolidBrush(Color.FromArgb(alpha,p.Color)))
            {
                if (p.Paper)
                {
                    var state = g.Save(); g.TranslateTransform(p.X,p.Y); g.RotateTransform(p.Rotation);
                    g.FillRectangle(b,-p.Radius/2,-p.Radius,p.Radius,p.Radius*2);
                    g.Restore(state);
                }

            }
        }
    }
    private void Confetti()
    {
        for(int i=0;i<6;i++)
            particles.Add(new Particle { X=rng.Next(1000),Y=-rng.Next(10,85),
                VX=(float)(rng.NextDouble()*2-1),VY=1.8f+(float)rng.NextDouble()*2.7f,
                Life=1f,Decay=.0030f,Radius=4+(float)rng.NextDouble()*5,
                Paper=true,Color=Colors[rng.Next(Colors.Length)],Spin=(float)(rng.NextDouble()*8-4) });
        // Limit particles on long-running celebration screens.
        if (particles.Count > 1800) particles.RemoveRange(0,particles.Count-1800);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) { animation.Stop(); animation.Dispose(); motionClock.Stop(); if (music != null) music.Dispose(); }
        base.Dispose(disposing);
    }
}
