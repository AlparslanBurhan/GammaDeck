using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace GammaDeck;

public partial class MainWindow : Window
{
    private const int ResetHotkeyId = 1;
    private const int ProfileHotkeyBase = 100;
    private const uint MOD_NOREPEAT = 0x4000;

    private readonly GammaService _gamma;
    private readonly AppConfig _config;
    private readonly IntPtr _hwnd;
    private readonly Forms.NotifyIcon _tray;
    private readonly DispatcherTimer _reapplyTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private readonly Dictionary<int, Action> _hotkeys = new();

    /// <summary>Settings currently applied per display (device name). Re-applied by the timer.</summary>
    private readonly Dictionary<string, ColorSettings> _applied = new();

    /// <summary>What the sliders edit; applied to the display(s) selected in MonitorBox.</summary>
    private ColorSettings _current = new();
    private int _channel = -1; // -1 = all channels, 0/1/2 = R/G/B
    private bool _suppress = true; // ignore control events while filling controls from code
    private bool _rangeJustSet;

    public MainWindow(GammaService gamma, AppConfig config)
    {
        InitializeComponent();
        _gamma = gamma;
        _config = config;

        // The handle must exist even when starting hidden in the tray, for hotkeys.
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_hwnd).AddHook(WndProc);

        _tray = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream),
            Text = "GammaDeck",
            Visible = true,
        };
        _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) ShowFromTray(); };

        _reapplyTimer.Tick += (_, _) => Reapply();

        FillMonitors(0);
        FillProfiles(0);
        ReapplyCheck.IsChecked = _config.Reapply;
        StartupCheck.IsChecked = AutoStart.IsEnabled();
        ResetHotkeyBox.Text = _config.ResetHotkey;
        _suppress = false;

        LoadSliders();
        _reapplyTimer.IsEnabled = _config.Reapply;
        BuildTrayMenu();
        RegisterHotkeys();
        RefreshNotices();
    }

    // ---------------- Gamma ----------------

    private string SelectedMonitor => (MonitorBox.SelectedItem as MonitorInfo)?.DeviceName ?? "";

    private IEnumerable<string> Targets(string monitor) =>
        _gamma.Monitors.Any(m => m.DeviceName == monitor)
            ? new[] { monitor }
            : _gamma.Monitors.Select(m => m.DeviceName);

    private bool Apply(string monitor, ColorSettings settings)
    {
        var ramp = settings.BuildRamp();
        bool ok = true;
        foreach (var device in Targets(monitor))
        {
            _applied[device] = settings.Clone();
            ok &= _gamma.SetRamp(device, ramp);
        }
        return ok;
    }

    private void ApplyCurrent()
    {
        bool ok = Apply(SelectedMonitor, _current);
        SetStatus(ok ? "" : Loc.T("StatusRejected"));
        DrawCurve();
    }

    private void Reapply()
    {
        foreach (var (device, settings) in _applied) _gamma.SetRamp(device, settings.BuildRamp());
    }

    private void ResetAll()
    {
        _gamma.RestoreOriginal();
        _applied.Clear();
        _current = new ColorSettings();
        LoadSliders();
        SetStatus(Loc.T("StatusReset"));
        _tray.Text = "GammaDeck";
    }

    private void ApplyProfile(Profile profile)
    {
        string monitor = _gamma.Monitors.Any(m => m.DeviceName == profile.Monitor) ? profile.Monitor : "";
        bool ok = Apply(monitor, profile.Settings);
        _current = profile.Settings.Clone();

        _suppress = true;
        MonitorBox.SelectedItem = MonitorBox.Items.Cast<MonitorInfo>().First(m => m.DeviceName == monitor);
        _suppress = false;
        LoadSliders();

        SetStatus(ok ? string.Format(Loc.T("StatusApplied"), profile.Name) : Loc.T("StatusRejected"));
        string tip = "GammaDeck - " + profile.Name;
        _tray.Text = tip.Length > 63 ? tip[..63] : tip;
    }

    // ---------------- Color controls ----------------

    private void LoadSliders()
    {
        var ch = _current[_channel < 0 ? 0 : _channel];
        _suppress = true;
        GammaSlider.Value = ch.Gamma;
        BrightnessSlider.Value = ch.Brightness;
        ContrastSlider.Value = ch.Contrast;
        _suppress = false;
        DrawCurve();
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppress) return;
        int[] channels = _channel < 0 ? new[] { 0, 1, 2 } : new[] { _channel };
        foreach (int c in channels)
        {
            var ch = _current[c];
            if (sender == GammaSlider) ch.Gamma = Math.Round(e.NewValue, 2);
            else if (sender == BrightnessSlider) ch.Brightness = Math.Round(e.NewValue);
            else ch.Contrast = Math.Round(e.NewValue);
        }
        ApplyCurrent();
    }

    private void Channel_Checked(object sender, RoutedEventArgs e)
    {
        _channel = int.Parse((string)((RadioButton)sender).Tag);
        if (!_suppress) LoadSliders();
    }

    private void MonitorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress) return;
        string first = Targets(SelectedMonitor).FirstOrDefault() ?? "";
        _current = _applied.TryGetValue(first, out var s) ? s.Clone() : new ColorSettings();
        LoadSliders();
    }

    private void Reset_Click(object sender, RoutedEventArgs e) => ResetAll();

    private void CurveCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawCurve();

    private void DrawCurve()
    {
        double w = CurveCanvas.ActualWidth, h = CurveCanvas.ActualHeight;
        if (w <= 0 || h <= 0) return;

        IdentityLine.X1 = 0; IdentityLine.Y1 = h; IdentityLine.X2 = w; IdentityLine.Y2 = 0;

        bool uniform = _current.Red.SameAs(_current.Green) && _current.Red.SameAs(_current.Blue);
        var lines = new[] { CurveR, CurveG, CurveB };
        for (int c = 0; c < 3; c++)
        {
            lines[c].Visibility = uniform ? Visibility.Collapsed : Visibility.Visible;
            lines[c].Points = CurvePoints(_current[c], w, h);
        }
        CurveAll.Visibility = uniform ? Visibility.Visible : Visibility.Collapsed;
        CurveAll.Points = CurvePoints(_current.Red, w, h);
    }

    private static PointCollection CurvePoints(ChannelSettings ch, double w, double h)
    {
        var pts = new PointCollection(65);
        for (int i = 0; i <= 64; i++)
        {
            double x = i / 64.0;
            pts.Add(new Point(x * w, h - ch.Map(x) * h));
        }
        return pts;
    }

    // ---------------- Profiles ----------------

    private Profile? SelectedProfile => ProfileBox.SelectedItem as Profile;

    private void FillMonitors(int selectIndex)
    {
        var items = new List<MonitorInfo> { new("", Loc.T("AllMonitors")) };
        items.AddRange(_gamma.Monitors);
        bool old = _suppress;
        _suppress = true;
        MonitorBox.ItemsSource = items;
        MonitorBox.SelectedIndex = Math.Clamp(selectIndex, 0, items.Count - 1);
        _suppress = old;
    }

    private void FillProfiles(int selectIndex)
    {
        bool old = _suppress;
        _suppress = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = _config.Profiles;
        ProfileBox.SelectedIndex = Math.Min(selectIndex, _config.Profiles.Count - 1);
        _suppress = old;
        ShowSelectedProfile();
    }

    private void ShowSelectedProfile()
    {
        ProfileNameBox.Text = SelectedProfile?.Name ?? "";
        ProfileHotkeyBox.Text = SelectedProfile?.Hotkey ?? "";
    }

    /// <summary>Call after any profile change: persists, refreshes lists, tray menu and hotkeys.</summary>
    private void ProfilesChanged(int selectIndex)
    {
        _config.Save();
        FillProfiles(selectIndex);
        BuildTrayMenu();
        RegisterHotkeys();
    }

    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppress) ShowSelectedProfile();
    }

    private void ApplyProfile_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedProfile != null) ApplyProfile(SelectedProfile);
    }

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        var p = SelectedProfile;
        if (p == null) return;
        string name = ProfileNameBox.Text.Trim();
        if (name.Length > 0) p.Name = name;
        p.Monitor = SelectedMonitor;
        p.Settings = _current.Clone();
        ProfilesChanged(ProfileBox.SelectedIndex);
    }

    private void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        string name = ProfileNameBox.Text.Trim();
        if (name.Length == 0 || _config.Profiles.Any(p => p.Name == name))
            name = $"{Loc.T("NewProfile")} {_config.Profiles.Count + 1}";
        _config.Profiles.Add(new Profile { Name = name, Monitor = SelectedMonitor, Settings = _current.Clone() });
        ProfilesChanged(_config.Profiles.Count - 1);
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        int index = ProfileBox.SelectedIndex;
        if (index < 0) return;
        _config.Profiles.RemoveAt(index);
        ProfilesChanged(Math.Max(0, index - 1));
    }

    // ---------------- Hotkeys ----------------

    private void RegisterHotkeys()
    {
        UnregisterHotkeys();
        var failed = new List<string>();
        Register(ResetHotkeyId, _config.ResetHotkey, ResetAll, failed);
        for (int i = 0; i < _config.Profiles.Count; i++)
        {
            var profile = _config.Profiles[i];
            Register(ProfileHotkeyBase + i, profile.Hotkey, () => ApplyProfile(profile), failed);
        }
        if (failed.Count > 0) SetStatus(string.Format(Loc.T("StatusHotkeyFailed"), string.Join(", ", failed)));
    }

    private void Register(int id, string text, Action action, List<string> failed)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (Hotkey.TryParse(text, out uint mods, out uint vk) && Native.RegisterHotKey(_hwnd, id, mods | MOD_NOREPEAT, vk))
            _hotkeys[id] = action;
        else
            failed.Add(text);
    }

    private void UnregisterHotkeys()
    {
        foreach (int id in _hotkeys.Keys) Native.UnregisterHotKey(_hwnd, id);
        _hotkeys.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && _hotkeys.TryGetValue(wParam.ToInt32(), out var action))
        {
            action();
            handled = true;
        }
        return IntPtr.Zero;
    }

    // Global hotkeys would swallow the keys we want to capture, so they are off while a hotkey box has focus.
    private void HotkeyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => UnregisterHotkeys();

    private void HotkeyBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        string text = ((TextBox)sender).Text;
        if (sender == ResetHotkeyBox) _config.ResetHotkey = text;
        else if (SelectedProfile != null) SelectedProfile.Hotkey = text;
        _config.Save();
        RegisterHotkeys();
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var box = (TextBox)sender;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab) return;
        e.Handled = true;

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;

        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if (key is Key.Back or Key.Delete or Key.Escape) box.Text = "";
            return; // require at least one modifier
        }
        box.Text = Hotkey.Format(Keyboard.Modifiers, key);
    }

    // ---------------- Options / notices ----------------

    private void ReapplyCheck_Click(object sender, RoutedEventArgs e)
    {
        _config.Reapply = ReapplyCheck.IsChecked == true;
        _reapplyTimer.IsEnabled = _config.Reapply;
        _config.Save();
    }

    private void StartupCheck_Click(object sender, RoutedEventArgs e) => AutoStart.Set(StartupCheck.IsChecked == true);

    private void Unlock_Click(object sender, RoutedEventArgs e)
    {
        if (GammaRange.RequestUnlock()) _rangeJustSet = true;
        else SetStatus(Loc.T("RangeFailed"));
        RefreshNotices();
    }

    private void RefreshNotices()
    {
        bool unlocked = GammaRange.IsUnlocked();
        RangeNotice.Visibility = !unlocked || _rangeJustSet ? Visibility.Visible : Visibility.Collapsed;
        RangeText.Text = _rangeJustSet ? Loc.T("RangeDone") : Loc.T("RangeNotice");
        RangeButton.Visibility = unlocked ? Visibility.Collapsed : Visibility.Visible;

        var hdr = Hdr.EnabledDisplays();
        HdrNotice.Visibility = hdr.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HdrText.Text = string.Format(Loc.T("HdrNotice"), string.Join(", ", hdr.Select(d => d.Replace(@"\\.\DISPLAY", "#"))));
    }

    private void SetStatus(string text)
    {
        StatusText.Text = text;
        StatusText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---------------- Window / tray ----------------

    private void BuildTrayMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(Loc.T("TrayShow"), null, (_, _) => ShowFromTray());
        menu.Items.Add(new Forms.ToolStripSeparator());
        foreach (var profile in _config.Profiles)
        {
            var p = profile;
            menu.Items.Add(p.Name + (string.IsNullOrEmpty(p.Hotkey) ? "" : $"\t{p.Hotkey}"), null, (_, _) => ApplyProfile(p));
        }
        menu.Items.Add(Loc.T("TrayReset"), null, (_, _) => ResetAll());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Loc.T("TrayExit"), null, (_, _) => Close());

        var old = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = menu;
        old?.Dispose();
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void Lang_Click(object sender, RoutedEventArgs e)
    {
        _config.Language = Loc.Language == "tr" ? "en" : "tr";
        _config.Save();
        Loc.Apply(_config.Language);
        FillMonitors(MonitorBox.SelectedIndex);
        BuildTrayMenu();
        SetStatus("");
        RefreshNotices();
    }

    private void Window_Activated(object sender, EventArgs e) => RefreshNotices();

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Minimize_Click(object sender, RoutedEventArgs e) => Hide();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Root_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Clicking anywhere else ends hotkey capture (re-registers the hotkeys).
        if (Keyboard.FocusedElement is UIElement focused && !focused.IsMouseOver) Keyboard.ClearFocus();
    }

    protected override void OnClosed(EventArgs e)
    {
        _reapplyTimer.Stop();
        UnregisterHotkeys();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnClosed(e);
        Application.Current.Shutdown(); // App.OnExit restores the original ramps
    }
}
