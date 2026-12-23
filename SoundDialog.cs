using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows.Forms;

internal sealed class SoundDialog : Form
{
    private readonly SoundSettings draft = SoundSettings.Load();
    private readonly Label name, info, percent;
    private readonly NumericUpDown start, length;
    private readonly TrackBar volume;
    private readonly Button preview;
    private readonly Timer timer = new Timer();
    private readonly Font heading = new Font("Segoe UI", 16, FontStyle.Bold);
    private readonly Font ui = new Font("Segoe UI", 10);
    private readonly Color ink = Color.FromArgb(26, 32, 43);
    private readonly Color muted = Color.FromArgb(88, 97, 112);
    private SoundPlayer player;
    private MemoryStream stream;
    private int totalMs;

    internal SoundDialog()
    {
        Text = "Celebration sound";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = ShowIcon = MinimizeBox = MaximizeBox = false;
        BackColor = Color.White;
        Font = ui;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(436, 390);

        name = Caption("", 22, 18, 390, 38);
        name.Font = heading;
        name.AutoEllipsis = true;
        name.UseMnemonic = false;
        info = Caption("", 24, 58, 390, 24);
        info.ForeColor = muted;
        Button select = Action("Choose MP3 or WAV", 24, 94, 186, false);
        select.Click += Choose;
        Button reset = Action("Use default", 226, 94, 186, false);
        reset.Click += delegate { LoadSource(null, "Crystal chime", 0, 2400); };
        Caption("Volume", 24, 155, 100, 24);
        percent = Caption("", 350, 155, 62, 24);
        percent.TextAlign = ContentAlignment.MiddleRight;
        volume = new TrackBar { Minimum = 0, Maximum = 100, Value = draft.Volume,
            TickStyle = TickStyle.None, AutoSize = false, Bounds = new Rectangle(16, 184, 404, 32),
            AccessibleName = "Volume", BackColor = BackColor };
        volume.ValueChanged += delegate { UpdateVolume(); Stop(); };
        Controls.Add(volume);
        UpdateVolume();
        start = Seconds("Start (seconds)", 24);
        length = Seconds("Length (seconds)", 226);
        start.ValueChanged += delegate { Stop(); LimitLength(); };
        length.ValueChanged += delegate { Stop(); };

        preview = Action("Preview", 24, 330, 114, false);
        preview.Click += Preview;
        timer.Tick += delegate { Stop(); };
        Button cancel = Action("Cancel", 205, 330, 94, false);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        Button save = Action("Save", 308, 330, 104, true);
        save.Click += SaveSound;
        AcceptButton = save;
        try { LoadSource(draft.Source, draft.Name, draft.StartMs, draft.LengthMs); }
        catch (Exception)
        {
            LoadSource(null, "Crystal chime", 0, 2400);
            info.Text = "Saved source unavailable. Save to use the default.";
        }
    }

    private Label Caption(string text, int x, int y, int width, int height)
    {
        Label label = new Label { Text = text, Bounds = new Rectangle(x, y, width, height),
            ForeColor = ink, TextAlign = ContentAlignment.MiddleLeft };
        Controls.Add(label);
        return label;
    }

    private Button Action(string text, int x, int y, int width, bool primary)
    {
        Button button = new DurationDialog.ActionButton(text, primary, new Rectangle(x,y,width,36), Controls.Count);
        button.BackColor = BackColor;
        Controls.Add(button);
        return button;
    }

    private NumericUpDown Seconds(string title, int x)
    {
        Caption(title, x, 224, 186, 24);
        NumericUpDown field = new NumericUpDown { Bounds = new Rectangle(x, 254, 186, 30),
            AccessibleName = title, DecimalPlaces = 2, Increment = .1M, TabIndex = Controls.Count };
        Controls.Add(field);
        return field;
    }

    private void UpdateVolume() { percent.Text = volume.Value + "%"; }

    private void Choose(object sender, EventArgs e)
    {
        Stop();
        using (OpenFileDialog picker = new OpenFileDialog())
        {
            picker.Filter = "Audio files (*.mp3, *.wav)|*.mp3;*.wav";
            picker.RestoreDirectory = true;
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            try { LoadSource(picker.FileName, Path.GetFileName(picker.FileName), 0, 10000); }
            catch (Exception) { Error("Choose a readable MP3 or PCM WAV file."); }
        }
    }

    private void LoadSource(string path, string title, int offset, int duration)
    {
        Stop();
        using (AudioSource source = new AudioSource(path))
        {
            if (source.Milliseconds < 10) throw new InvalidDataException();
            totalMs = source.Milliseconds;
        }
        draft.Source = path;
        draft.Name = name.Text = title;
        info.Text = string.Format("{0:0.00} s   ·   {1}", totalMs / 1000M,
            path == null ? "Built-in sound" : "Local audio");
        start.Maximum = (totalMs / 10 - 1) / 100M;
        start.Value = Math.Min(start.Maximum, offset / 1000M);
        LimitLength();
        length.Value = Math.Min(length.Maximum, duration / 1000M);
    }

    private void LimitLength()
    {
        length.Minimum = .01M;
        length.Maximum = Math.Min(300M, totalMs / 10 / 100M - start.Value);
    }

    private void ReadControls()
    {
        draft.Volume = volume.Value;
        draft.StartMs = decimal.ToInt32(start.Value * 1000);
        draft.LengthMs = decimal.ToInt32(length.Value * 1000);
    }

    private void Preview(object sender, EventArgs e)
    {
        if (player != null) { Stop(); return; }
        try
        {
            ReadControls();
            stream = new MemoryStream(draft.Render(), false);
            player = new SoundPlayer(stream);
            player.Load();
            player.Play();
            preview.Text = "Stop";
            timer.Interval = draft.LengthMs;
            timer.Start();
        }
        catch (Exception) { Stop(); Error("Cannot play this selection. Check the file and your audio device."); }
    }

    private void SaveSound(object sender, EventArgs e)
    {
        Stop();
        try
        {
            ReadControls();
            draft.Save();
            DialogResult = DialogResult.OK;
        }
        catch (Exception) { Error("Could not save. Check the audio file and available disk space."); }
    }

    private void Error(string text)
    {
        MessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void Stop()
    {
        timer.Stop();
        if (player != null) { player.Stop(); player.Dispose(); player = null; }
        if (stream != null) { stream.Dispose(); stream = null; }
        preview.Text = "Preview";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Stop();
            timer.Dispose();
            heading.Dispose();
            ui.Dispose();
        }
        base.Dispose(disposing);
    }
}
