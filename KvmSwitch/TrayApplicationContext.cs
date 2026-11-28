using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Win32;

namespace KvmSwitch;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private const int MaximumBalloonTextLength = 250;

    private readonly NotifyIcon trayIcon;
    private readonly ContextMenuStrip trayMenu = new();
    private readonly HotkeyManager hotkeyManager = new();
    private readonly SemaphoreSlim switchGate = new(1, 1);
    private AppSettings settings;
    private MonitorInputSwitcher inputSwitcher;
    private SettingsForm? openSettingsForm;

    public TrayApplicationContext()
    {
        trayIcon = new NotifyIcon
        {
            Icon = TrayIconFactory.Create(),
            Text = "KVM Switch",
            ContextMenuStrip = trayMenu,
            Visible = true,
        };
        trayIcon.DoubleClick += (_, _) => ShowSettings();
        trayMenu.Opening += (_, _) => _ = RefreshCurrentInputCheckmarksAsync();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        Log.Write("KVM Switch started");
        LoadAndApplySettings();
    }

    [MemberNotNull(nameof(settings), nameof(inputSwitcher))]
    private void LoadAndApplySettings()
    {
        settings = AppSettings.Load(out var problems);
        inputSwitcher = new MonitorInputSwitcher(settings);
        BuildMenu();
        problems.AddRange(RegisterHotkeys());

        foreach (var problem in problems)
            Log.Write(problem);

        if (problems.Count > 0)
            ShowWarning(string.Join(Environment.NewLine, problems));
    }

    private List<string> RegisterHotkeys()
    {
        hotkeyManager.UnregisterAll();

        var problems = new List<string>();
        foreach (var input in settings.Inputs.Where(input => !string.IsNullOrWhiteSpace(input.Hotkey)))
        {
            if (!HotkeyBinding.TryParse(input.Hotkey!, out var binding))
                problems.Add($"Can't understand hotkey \"{input.Hotkey}\" for {input.Name}");
            else if (!hotkeyManager.Register(binding, () => SwitchInput(input)))
                problems.Add($"{input.Hotkey} is already taken by another app (Dell Display and Peripheral Manager?)");
        }

        return problems;
    }

    private void BuildMenu()
    {
        foreach (var existingItem in trayMenu.Items.Cast<ToolStripItem>().ToList())
            existingItem.Dispose();

        foreach (var input in settings.Inputs)
        {
            var inputItem = new ToolStripMenuItem(input.Name) { Tag = input, ShortcutKeyDisplayString = input.Hotkey };
            inputItem.Click += (_, _) => SwitchInput(input);
            trayMenu.Items.Add(inputItem);
        }

        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Settings…", null, (_, _) => ShowSettings());
        trayMenu.Items.Add("Open log", null, (_, _) => OpenFile(Log.FilePath));

        var startWithWindowsItem = new ToolStripMenuItem("Start with Windows") { Checked = StartupRegistration.IsEnabled, CheckOnClick = true };
        // Click rather than CheckedChanged, so only the user clicking it changes the registry, never code setting the tick.
        startWithWindowsItem.Click += (_, _) => StartupRegistration.SetEnabled(startWithWindowsItem.Checked);
        trayMenu.Items.Add(startWithWindowsItem);

        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Exit", null, (_, _) => ExitThread());
    }

    private void ShowSettings()
    {
        if (openSettingsForm is not null)
        {
            openSettingsForm.Activate();
            return;
        }

        // Registered hotkeys reach us before any text box sees them, so recording Ctrl+Alt+1 would switch the monitor instead.
        hotkeyManager.UnregisterAll();

        openSettingsForm = new SettingsForm(trayIcon.Icon!);
        openSettingsForm.FormClosed += OnSettingsFormClosed;
        openSettingsForm.Show();
        openSettingsForm.Activate();
    }

    private void OnSettingsFormClosed(object? sender, FormClosedEventArgs eventArguments)
    {
        openSettingsForm = null;

        // Re-reading from disk covers both Save and Cancel, and brings the hotkeys back either way.
        LoadAndApplySettings();
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs eventArguments)
    {
        // WinForms only checks the Windows light/dark setting when told to, so re-check whenever preferences change.
        // Windows created afterwards (the settings form, the tray menu) then pick up the new theme.
        Application.SetColorMode(SystemColorMode.System);
    }

    private async void SwitchInput(InputSourceSetting input)
    {
        // Ignore presses while a switch is still being sent and verified, so mashing the hotkey can't queue up switches.
        if (!switchGate.Wait(0))
        {
            Log.Write($"Ignored switch to {input.Name}: another switch is still in progress");
            return;
        }

        try
        {
            var switcher = inputSwitcher;
            var outcome = await Task.Run(() => switcher.SwitchTo(input));
            if (!outcome.Succeeded)
                ShowWarning(outcome.Message);
        }
        catch (Exception exception)
        {
            Log.Write($"Switch to {input.Name} threw: {exception}");
            ShowWarning($"Switch to {input.Name} failed: {exception.Message}");
        }
        finally
        {
            switchGate.Release();
        }
    }

    private async Task RefreshCurrentInputCheckmarksAsync()
    {
        var switcher = inputSwitcher;
        byte? currentInputValue = await Task.Run(switcher.ReadCurrentInput);

        // Only touch the input items; the same menu holds the "Start with Windows" toggle, whose tick isn't ours to clear.
        foreach (var menuItem in trayMenu.Items.OfType<ToolStripMenuItem>())
        {
            if (menuItem.Tag is InputSourceSetting input)
                menuItem.Checked = input.VcpValue == currentInputValue;
        }
    }

    private void ShowWarning(string message)
    {
        var balloonText = message.Length > MaximumBalloonTextLength ? message[..MaximumBalloonTextLength] + "…" : message;
        trayIcon.ShowBalloonTip(5000, "KVM Switch", balloonText, ToolTipIcon.Warning);
    }

    private static void OpenFile(string filePath)
    {
        try
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // No app is associated with the file type.
            Process.Start("notepad.exe", $"\"{filePath}\"");
        }
    }

    protected override void ExitThreadCore()
    {
        Log.Write("KVM Switch exiting");
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        if (openSettingsForm is not null)
        {
            openSettingsForm.FormClosed -= OnSettingsFormClosed;
            openSettingsForm.Close();
        }

        hotkeyManager.Dispose();
        trayIcon.Visible = false;
        trayIcon.Icon?.Dispose();
        trayIcon.Dispose();
        trayMenu.Dispose();
        base.ExitThreadCore();
    }
}
