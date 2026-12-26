using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace GpuStick.App;

/// <summary>The window. It stays on top until it is closed, and closing only hides it: the app lives in the tray.</summary>
public sealed partial class MainWindow : Window
{
    private const double Margin12 = 12;

    private bool moved;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Place();
    }

    /// <summary>Shows the window in front, by the clock unless the user has put it somewhere else.</summary>
    public void Open()
    {
        var screens = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        moved = moved && screens.Contains(new Rect(Left, Top, ActualWidth, ActualHeight));
        Show();
        Place();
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

    private void Place()
    {
        if (!moved)
        {
            Left = SystemParameters.WorkArea.Right - ActualWidth - Margin12;
            Top = SystemParameters.WorkArea.Bottom - ActualHeight - Margin12;
        }
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        moved = true;
        DragMove();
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
