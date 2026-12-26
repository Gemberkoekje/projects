using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GpuStick.App.Shell;

/// <summary>
/// The icon by the clock: a green ring when the GPU is free, a blue triangle when a session has it,
/// and a person on amber when the user has it.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly ReminderControl reminder;
    private readonly LineControl line;
    private readonly SwitchControl control;
    private readonly MainWindow window;
    private readonly NotifyIcon icon = new();
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem openItem = new("Open");
    private readonly ToolStripMenuItem switchItem = new("I'm using my GPU");
    private readonly ToolStripSeparator separator = new();
    private readonly ToolStripMenuItem autoStartItem = new("Start with Windows");
    private readonly ToolStripMenuItem notMeItem = new("No reminder for");
    private readonly ToolStripMenuItem exitItem = new("Exit");
    private readonly Icon free = Draw(Holder.Free);
    private readonly Icon busy = Draw(Holder.Session);
    private readonly Icon yours = Draw(Holder.You);
    private Action clicked = () => { };
    private string notified = string.Empty;

    public TrayIcon(SwitchControl control, ReminderControl reminder, LineControl line, MainWindow window, Action exit)
    {
        this.control = control;
        this.line = line;
        this.reminder = reminder;
        this.window = window;
        switchItem.Click += (_, _) => control.Turn(!control.Current.IsOn);
        autoStartItem.Click += (_, _) => AutoStart.Turn(!AutoStart.IsOn);
        openItem.Click += (_, _) => window.Open();
        exitItem.Click += (_, _) => exit();
        menu.Items.AddRange(openItem, switchItem, separator, notMeItem, autoStartItem, exitItem);
        menu.Opening += (_, _) =>
        {
            switchItem.Checked = control.Current.IsOn;
            autoStartItem.Checked = AutoStart.IsAvailable && AutoStart.IsOn;
            autoStartItem.Enabled = AutoStart.IsAvailable;
            ListNotMe();
        };

        icon.ContextMenuStrip = menu;
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                window.Open();
            }
        };
        control.Changed += (_, _) => Show();
        line.Changed += (_, _) => Show();
        line.GpuIsYours += (_, _) => Notify("The GPU is yours", $"{line.LastUser} finished at {Words.Clock(line.LastUntil)}.", window.Open);
        icon.BalloonTipClicked += (_, _) => clicked();
        reminder.Changed += (_, _) => Remind();
        Show();
        icon.Visible = true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
        openItem.Dispose();
        switchItem.Dispose();
        separator.Dispose();
        notMeItem.Dispose();
        autoStartItem.Dispose();
        exitItem.Dispose();
        free.Dispose();
        busy.Dispose();
        yours.Dispose();
    }

    private void Notify(string title, string text, Action onClick)
    {
        clicked = onClick;
        icon.ShowBalloonTip(10_000, title, text, ToolTipIcon.None);
    }

    private void Show()
    {
        var (image, text) = line.Running.Count switch
        {
            0 when control.Current.IsOn => (yours, "you have the GPU"),
            0 => (free, "the GPU is free"),
            1 => (busy, $"{line.Running[0].Who} has the GPU, done ~{Words.Clock(line.Running[0].StartedAt + line.Running[0].Estimate)}"),
            _ => (busy, $"{line.Running.Count} sessions have the GPU"),
        };
        icon.Icon = image;

        // Windows refuses more than 127 characters.
        text = $"GPU Stick: {text}";
        icon.Text = text.Length > 127 ? text[..127] : text;
    }

    /// <summary>Asks in a notification, unless the window is open: that asks the same, and stays on top.</summary>
    private void Remind()
    {
        var program = reminder.Current.Program;
        if (program.Length > 0 && program != notified && !window.IsVisible)
        {
            var minutes = GpuMonitor.HeavySpan.TotalMinutes.ToString("0", CultureInfo.InvariantCulture);
            Notify("Did you forget the switch?", $"{program} has used the GPU heavily for {minutes} min. Click to turn it on.", reminder.TurnOn);
        }

        notified = program;
    }

    /// <summary>Lists the programs with the answer "Not me", so a wrong click can be taken back.</summary>
    private void ListNotMe()
    {
        foreach (var item in notMeItem.DropDownItems.Cast<ToolStripItem>().ToArray())
        {
            item.Dispose();
        }

        foreach (var program in reminder.NotMe.Order(StringComparer.CurrentCultureIgnoreCase))
        {
            var item = new ToolStripMenuItem(program) { Checked = true, ToolTipText = "Click to be reminded again" };
            item.Click += (_, _) => reminder.AskAgain(program);
            notMeItem.DropDownItems.Add(item);
        }

        notMeItem.Visible = reminder.NotMe.Count > 0;
    }

    private static Icon Draw(Holder holder)
    {
        var size = SystemInformation.SmallIconSize;
        using var bitmap = new Bitmap(size.Width, size.Height);
        using (var canvas = Graphics.FromImage(bitmap))
        {
            // The mock draws the icons on a grid of 18.
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(size.Width / 18f, size.Height / 18f);
            if (holder == Holder.You)
            {
                using var amber = new SolidBrush(Color.FromArgb(0xFB, 0xB3, 0x15));
                using var ink = new SolidBrush(Color.FromArgb(0x0B, 0x0B, 0x0B));
                canvas.FillEllipse(amber, 0.5f, 0.5f, 17, 17);
                canvas.FillEllipse(ink, 6.4f, 4, 5.2f, 5.2f);
                canvas.FillPie(ink, 4.4f, 9.8f, 9.2f, 8, 180, 180);
            }
            else if (holder == Holder.Session)
            {
                using var blue = new SolidBrush(Color.FromArgb(0x33, 0x8C, 0xED));
                canvas.FillEllipse(blue, 0.5f, 0.5f, 17, 17);
                canvas.FillPolygon(Brushes.White, new PointF(6.6f, 4.8f), new PointF(6.6f, 13.2f), new PointF(13.4f, 9));
            }
            else
            {
                using var green = new Pen(Color.FromArgb(0x0A, 0xAC, 0x23), 2.6f);
                canvas.DrawEllipse(green, 2, 2, 14, 14);
            }
        }

        var handle = bitmap.GetHicon();
        try
        {
            // The icon made from a handle doesn't own it, so hand out a copy that does.
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally
        {
            _ = NativeWindow.DestroyIcon(handle);
        }
    }
}
