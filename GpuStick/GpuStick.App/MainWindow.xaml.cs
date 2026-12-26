using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace GpuStick.App;

/// <summary>The window. It stays on top until it is closed, and closing only hides it: the app lives in the tray.</summary>
public sealed partial class MainWindow : Window
{
    private const double Margin12 = 12;

    private bool moved;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Place(e.PreviousSize.Height);
    }

    /// <summary>Shows the window in front, by the clock unless the user has put it somewhere else.</summary>
    public void Open()
    {
        var screens = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        moved = moved && screens.Contains(new Rect(Left, Top, ActualWidth, ActualHeight));
        Show();
        Place(ActualHeight);
        Activate();
    }

    /// <inheritdoc />
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeWindow.RoundCorners(new WindowInteropHelper(this).Handle);
    }

    /// <inheritdoc />
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
        Hide();
    }

    /// <summary>
    /// Keeps the window on the screen while its list grows: never taller than the screen, and moved up when it grows past
    /// the bottom. Without this the switch ended up above the top of the screen.
    /// </summary>
    /// <param name="before">The height it had.</param>
    private void Place(double before)
    {
        var screen = moved ? CurrentScreen() : SystemParameters.WorkArea;
        MaxHeight = screen.Height - (2 * Margin12);
        if (!moved)
        {
            Left = screen.Right - ActualWidth - Margin12;
            Top = screen.Bottom - ActualHeight - Margin12;
        }
        else if (ActualHeight > before && Top + ActualHeight > screen.Bottom)
        {
            Top = Math.Max(screen.Top, screen.Bottom - ActualHeight);
        }
    }

    /// <summary>The part of the screen the window is on that isn't covered by the taskbar.</summary>
    private Rect CurrentScreen()
    {
        var area = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Rect(area.X / dpi.DpiScaleX, area.Y / dpi.DpiScaleY, area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        moved = true;
        DragMove();
        Place(ActualHeight);
    }

    private void OnClose(object sender, RoutedEventArgs e) => Hide();

    private void OnKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
        }
    }
}
