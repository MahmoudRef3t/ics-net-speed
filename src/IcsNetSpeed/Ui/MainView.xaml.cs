using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IcsNetSpeed.Core;

namespace IcsNetSpeed.Ui;

public partial class MainView : UserControl
{
    public event Action? MinimizeRequested;
    public event Action? CloseRequested;
    public event Action? DragRequested;

    public MainView()
    {
        InitializeComponent();
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    private void TestNow_Click(object sender, RoutedEventArgs e)
    {
        var vm = Vm;
        if (vm == null) return;
        if (vm.IsRunning) vm.StopTest();
        else _ = vm.RunTestAsync();
    }

    private void Theme_Click(object sender, RoutedEventArgs e) => Vm?.ToggleTheme();
    private void Lang_Click(object sender, RoutedEventArgs e) => Vm?.ToggleLanguage();
    private void Minimize_Click(object sender, RoutedEventArgs e) => MinimizeRequested?.Invoke();
    private void Close_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragRequested?.Invoke();
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e) => Vm?.SaveSettings();

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Settings.Home);
            Process.Start(new ProcessStartInfo { FileName = Settings.Home, UseShellExecute = true });
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(Settings.LogPath); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void SaveReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Settings.Home);
            File.WriteAllText(Settings.ReportPath, Vm?.ReportText ?? "");
            Process.Start(new ProcessStartInfo { FileName = Settings.Home, UseShellExecute = true });
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private static void ShowError(string msg)
    {
        try { MessageBox.Show(msg, "ICS NET SPEED", MessageBoxButton.OK, MessageBoxImage.Warning); } catch { }
    }
}
