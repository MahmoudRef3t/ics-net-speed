using System;
using System.ComponentModel;
using System.Windows;
using IcsNetSpeed.Core;
using IcsNetSpeed.Ui;

namespace IcsNetSpeed;

public partial class MainWindow : Window
{
    public MainViewModel? Vm => Root.DataContext as MainViewModel;
    public bool ForceClose { get; set; }

    public MainWindow()
    {
        InitializeComponent();
        Root.MinimizeRequested += () => WindowState = WindowState.Minimized;
        Root.CloseRequested += Close;
        Root.DragRequested += () =>
        {
            try { if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal; DragMove(); } catch { }
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ForceClose && Vm != null && Vm.KeepInTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }
}
