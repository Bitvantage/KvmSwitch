namespace KvmSwitch;

internal sealed class SettingsForm : Form
{
    private const string HotkeyInstructions = "Click the box, then press the key combination. Backspace clears it.";

    // Reading capabilities takes a few seconds per monitor, so start as soon as the window is created.
    private Task<List<DiscoveredMonitor>> monitorDiscovery = Task.Run(MonitorDiscovery.Discover);
    private List<DiscoveredMonitor> discoveredMonitors = [];

    private readonly ComboBox monitorModelComboBox = new() { Dock = DockStyle.Fill };
    private readonly Label monitorStatusLabel = CreateHintLabel("Looking for monitors…");
    private readonly ListView inputsListView = new()
    {
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
        Dock = DockStyle.Fill,
    };
    private readonly Button removeInputButton = CreateButton("Remove");
    private readonly Button addInputsFromMonitorButton = CreateButton("Add from monitor");
    private readonly TableLayoutPanel inputEditor = CreateFormLayout();
    private readonly TextBox inputNameTextBox = new() { Dock = DockStyle.Fill };
    private readonly NumberTextBox vcpValueBox = new(minimum: 1, maximum: 0xFF, increment: 1, hexadecimal: true) { Width = 40 };
    private readonly Label vcpValueDescriptionLabel = CreateFieldLabel("");
    private readonly HotkeyTextBox hotkeyTextBox = new() { Width = 200 };
    private readonly Label hotkeyHintLabel = CreateHintLabel(HotkeyInstructions);
    private readonly NumberTextBox maximumAttemptsBox = CreateNumberBox(1, 10, 1);
    private readonly NumberTextBox verificationDelayBox = CreateNumberBox(0, 10_000, 100);
    private readonly NumberTextBox retryDelayBox = CreateNumberBox(0, 10_000, 50);
    private readonly CheckBox startWithWindowsCheckBox = new() { Text = "Start with Windows", AutoSize = true };
    private readonly Font sectionHeaderFont = new("Segoe UI Semibold", 10.5F);
    private bool isPopulatingEditor;

    public SettingsForm(Icon windowIcon)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "KVM Switch Settings";
        Icon = windowIcon;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 640);
        MinimumSize = new Size(480, 560);
        Padding = new Padding(10);

        var saveButton = CreateButton("Save");
        saveButton.Click += (_, _) => SaveAndClose();
        var cancelButton = CreateButton("Cancel");
        cancelButton.Click += (_, _) => Close();
        AcceptButton = saveButton;
        CancelButton = cancelButton;

        var rootLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootLayout.Controls.Add(CreateMonitorSection(), 0, 0);
        rootLayout.Controls.Add(CreateInputsSection(), 0, 1);
        rootLayout.Controls.Add(CreateReliabilitySection(), 0, 2);
        rootLayout.Controls.Add(CreateFooter(saveButton, cancelButton), 0, 3);
        Controls.Add(rootLayout);
        DarkModeStyling.Apply(this);

        ResumeLayout(false);
        PerformLayout();

        PopulateFromSettings(AppSettings.Load(out _));
        ActiveControl = inputsListView;
        Shown += async (_, _) => await ShowDiscoveredMonitorsAsync();
    }

    private TableLayoutPanel CreateMonitorSection()
    {
        monitorModelComboBox.TextChanged += (_, _) => UpdateMonitorStatus();

        var layout = CreateFormLayout();
        AddFormRow(layout, "Model", monitorModelComboBox);
        AddFormRow(layout, "", monitorStatusLabel);
        return CreateSection("Monitor", layout, fillsRemainingSpace: false);
    }

    private TableLayoutPanel CreateInputsSection()
    {
        inputsListView.Columns.Add("Name");
        inputsListView.Columns.Add("Input");
        inputsListView.Columns.Add("Hotkey");
        inputsListView.Resize += (_, _) => ResizeInputColumns();
        inputsListView.SelectedIndexChanged += (_, _) => PopulateEditor();

        var addInputButton = CreateButton("Add");
        addInputButton.Click += (_, _) => AddInput(new InputSourceSetting { Name = "New input", VcpValue = 0x0F });
        removeInputButton.Click += (_, _) => RemoveSelectedInput();
        addInputsFromMonitorButton.Click += async (_, _) => await AddInputsFromMonitorAsync();
        var listButtons = CreateRow(addInputButton, removeInputButton, addInputsFromMonitorButton);
        listButtons.Margin = new Padding(0, 3, 0, 6);

        var clearHotkeyButton = CreateButton("Clear");
        clearHotkeyButton.Click += (_, _) => hotkeyTextBox.Hotkey = null;

        inputNameTextBox.TextChanged += (_, _) => UpdateSelectedInput(input => input.Name = inputNameTextBox.Text);
        vcpValueBox.ValueChanged += (_, _) => UpdateSelectedInput(input => input.VcpValue = vcpValueBox.Value);
        hotkeyTextBox.HotkeyChanged += (_, _) => UpdateSelectedInput(input => input.Hotkey = hotkeyTextBox.Hotkey);

        AddFormRow(inputEditor, "Name", inputNameTextBox);
        AddFormRow(inputEditor, "Input value", CreateRow(CreateFieldLabel("0x"), vcpValueBox, vcpValueDescriptionLabel));
        AddFormRow(inputEditor, "Hotkey", CreateRow(hotkeyTextBox, clearHotkeyButton));
        AddFormRow(inputEditor, "", hotkeyHintLabel);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(inputsListView, 0, 0);
        layout.Controls.Add(listButtons, 0, 1);
        layout.Controls.Add(inputEditor, 0, 2);
        return CreateSection("Inputs", layout, fillsRemainingSpace: true);
    }

    private TableLayoutPanel CreateReliabilitySection()
    {
        var layout = CreateFormLayout();
        AddFormRow(layout, "Attempts", CreateRow(maximumAttemptsBox, CreateHintLabel("times to send a switch before giving up")));
        AddFormRow(layout, "Check after", CreateRow(verificationDelayBox, CreateHintLabel("ms, to confirm the monitor really changed input")));
        AddFormRow(layout, "Retry after", CreateRow(retryDelayBox, CreateHintLabel("ms between attempts")));
        return CreateSection("Reliability", layout, fillsRemainingSpace: false);
    }

    private TableLayoutPanel CreateFooter(Button saveButton, Button cancelButton)
    {
        var options = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        options.Controls.Add(startWithWindowsCheckBox);
        options.Controls.Add(CreateHintLabel("Hotkeys are paused while this window is open."));

        var dialogButtons = CreateRow(saveButton, cancelButton);
        dialogButtons.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 6, 0, 0) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.Controls.Add(options, 0, 0);
        layout.Controls.Add(dialogButtons, 1, 0);
        return layout;
    }

    private void PopulateFromSettings(AppSettings settings)
    {
        monitorModelComboBox.Text = settings.MonitorModel;
        maximumAttemptsBox.Value = settings.MaximumAttempts;
        verificationDelayBox.Value = settings.VerificationDelayMilliseconds;
        retryDelayBox.Value = settings.RetryDelayMilliseconds;
        startWithWindowsCheckBox.Checked = StartupRegistration.IsEnabled;

        foreach (var input in settings.Inputs)
            inputsListView.Items.Add(CreateListItem(input));

        if (inputsListView.Items.Count > 0)
            inputsListView.Items[0].Selected = true;

        PopulateEditor();
    }

    private ListViewItem? SelectedListItem => inputsListView.SelectedItems.Count > 0 ? inputsListView.SelectedItems[0] : null;

    private List<InputSourceSetting> AllInputs() =>
        inputsListView.Items.Cast<ListViewItem>().Select(listItem => (InputSourceSetting)listItem.Tag!).ToList();

    private void PopulateEditor()
    {
        var input = SelectedListItem?.Tag as InputSourceSetting;

        isPopulatingEditor = true;
        inputEditor.Enabled = input is not null;
        removeInputButton.Enabled = input is not null;
        inputNameTextBox.Text = input?.Name ?? "";
        vcpValueBox.Value = input?.VcpValue ?? 1;
        hotkeyTextBox.Hotkey = input?.Hotkey;
        isPopulatingEditor = false;

        UpdateEditorHints(input);
    }

    private void UpdateSelectedInput(Action<InputSourceSetting> applyChange)
    {
        if (isPopulatingEditor || SelectedListItem is not { Tag: InputSourceSetting input } listItem)
            return;

        applyChange(input);
        RefreshListItem(listItem, input);
        UpdateEditorHints(input);
    }

    private void UpdateEditorHints(InputSourceSetting? input)
    {
        vcpValueDescriptionLabel.Text = input is null ? "" : DescribeInputValue(input.VcpValue);

        var (hotkeyHint, isWarning) = input is null ? (HotkeyInstructions, false) : DescribeHotkey(input);
        hotkeyHintLabel.Text = hotkeyHint;
        hotkeyHintLabel.ForeColor = isWarning ? WarningTextColor : SystemColors.GrayText;
    }

    // Firebrick is unreadable on a dark background, so use a lighter red there.
    private static Color WarningTextColor => Application.IsDarkModeEnabled ? Color.FromArgb(255, 128, 128) : Color.Firebrick;

    private string DescribeInputValue(int vcpValue)
    {
        var inputName = MonitorDiscovery.StandardInputName(vcpValue);
        var supportedValues = FindDiscoveredMonitor()?.SupportedInputValues;
        return supportedValues is { Count: > 0 } && !supportedValues.Contains((byte)vcpValue)
            ? $"{inputName} (the monitor doesn't list this one)"
            : inputName;
    }

    private (string Text, bool IsWarning) DescribeHotkey(InputSourceSetting input)
    {
        if (string.IsNullOrWhiteSpace(input.Hotkey))
            return (HotkeyInstructions, false);

        if (!HotkeyBinding.TryParse(input.Hotkey, out var binding))
            return ($"\"{input.Hotkey}\" isn't a hotkey this app understands.", true);

        var otherInput = AllInputs().FirstOrDefault(otherInput =>
            !ReferenceEquals(otherInput, input)
            && HotkeyBinding.TryParse(otherInput.Hotkey ?? "", out var otherBinding)
            && otherBinding == binding);
        if (otherInput is not null)
            return ($"Also assigned to {otherInput.Name}.", true);

        if (!HotkeyManager.IsAvailable(binding))
            return ("Another app already uses this hotkey, so it won't work.", true);

        return (HotkeyInstructions, false);
    }

    private static ListViewItem CreateListItem(InputSourceSetting input)
    {
        var listItem = new ListViewItem(["", "", ""]) { Tag = input };
        RefreshListItem(listItem, input);
        return listItem;
    }

    private static void RefreshListItem(ListViewItem listItem, InputSourceSetting input)
    {
        listItem.Text = input.Name;
        listItem.SubItems[1].Text = $"0x{input.VcpValue:X2}  {MonitorDiscovery.StandardInputName(input.VcpValue)}";
        listItem.SubItems[2].Text = input.Hotkey ?? "";
    }

    private void ResizeInputColumns()
    {
        int availableWidth = inputsListView.ClientSize.Width;
        inputsListView.Columns[0].Width = availableWidth * 40 / 100;
        inputsListView.Columns[1].Width = availableWidth * 32 / 100;
        inputsListView.Columns[2].Width = availableWidth - inputsListView.Columns[0].Width - inputsListView.Columns[1].Width;
    }

    private void AddInput(InputSourceSetting input)
    {
        var listItem = CreateListItem(input);
        inputsListView.Items.Add(listItem);
        listItem.Selected = true;
        listItem.EnsureVisible();
        inputNameTextBox.Focus();
        inputNameTextBox.SelectAll();
    }

    private void RemoveSelectedInput()
    {
        if (SelectedListItem is not { } listItem)
            return;

        int removedIndex = listItem.Index;
        inputsListView.Items.Remove(listItem);
        if (inputsListView.Items.Count > 0)
            inputsListView.Items[Math.Min(removedIndex, inputsListView.Items.Count - 1)].Selected = true;

        PopulateEditor();
    }

    private async Task<List<DiscoveredMonitor>> GetDiscoveredMonitorsAsync()
    {
        try
        {
            return await monitorDiscovery;
        }
        catch (Exception exception)
        {
            Log.Write($"Monitor discovery failed: {exception}");
            return [];
        }
    }

    private async Task ShowDiscoveredMonitorsAsync()
    {
        discoveredMonitors = await GetDiscoveredMonitorsAsync();
        if (IsDisposed)
            return;

        var discoveredModels = discoveredMonitors
            .Select(monitor => monitor.Model)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var model in discoveredModels)
            monitorModelComboBox.Items.Add(model);

        UpdateMonitorStatus();
        UpdateEditorHints(SelectedListItem?.Tag as InputSourceSetting);
    }

    private void UpdateMonitorStatus()
    {
        if (!monitorDiscovery.IsCompleted)
            return;

        var matchingMonitor = FindDiscoveredMonitor();
        if (discoveredMonitors.Count == 0)
            monitorStatusLabel.Text = "No monitors answered over DDC/CI.";
        else if (matchingMonitor is null)
            monitorStatusLabel.Text = $"No connected monitor matches. Found: {string.Join(", ", discoveredMonitors.Select(monitor => monitor.Model ?? monitor.Description))}";
        else if (matchingMonitor.SupportedInputValues.Count == 0)
            monitorStatusLabel.Text = $"Connected: {matchingMonitor.Description} (it didn't send its input list)";
        else
            monitorStatusLabel.Text = $"Connected: {matchingMonitor.Description}, inputs {string.Join(" ", matchingMonitor.SupportedInputValues.Select(inputValue => $"0x{inputValue:X2}"))}";
    }

    private DiscoveredMonitor? FindDiscoveredMonitor()
    {
        var model = monitorModelComboBox.Text.Trim();
        return discoveredMonitors.FirstOrDefault(monitor =>
            model.Length == 0
            || string.Equals(monitor.Model, model, StringComparison.OrdinalIgnoreCase)
            || monitor.Description.Contains(model, StringComparison.OrdinalIgnoreCase));
    }

    private async Task AddInputsFromMonitorAsync()
    {
        addInputsFromMonitorButton.Enabled = false;
        UseWaitCursor = true;
        monitorStatusLabel.Text = "Reading the input list from the monitor…";

        discoveredMonitors = await GetDiscoveredMonitorsAsync();
        if (FindDiscoveredMonitor() is not { SupportedInputValues.Count: > 0 })
        {
            // The read when the window opened came back garbled or found nothing, so ask again rather than reuse it.
            monitorDiscovery = Task.Run(MonitorDiscovery.Discover);
            discoveredMonitors = await GetDiscoveredMonitorsAsync();
        }

        if (IsDisposed)
            return;

        UseWaitCursor = false;
        addInputsFromMonitorButton.Enabled = true;
        UpdateMonitorStatus();

        var monitor = FindDiscoveredMonitor();
        if (monitor is null || monitor.SupportedInputValues.Count == 0)
        {
            MessageBox.Show(this, "The monitor didn't send its list of inputs. DDC/CI can be flaky, so give it another go.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var existingValues = AllInputs().Select(input => input.VcpValue).ToHashSet();
        var missingValues = monitor.SupportedInputValues.Where(inputValue => !existingValues.Contains(inputValue)).ToList();
        if (missingValues.Count == 0)
        {
            MessageBox.Show(this, "Every input the monitor reports is already in the list.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        foreach (var inputValue in missingValues)
            AddInput(new InputSourceSetting { Name = MonitorDiscovery.StandardInputName(inputValue), VcpValue = inputValue });
    }

    private void SaveAndClose()
    {
        var inputs = AllInputs();
        foreach (var input in inputs)
            input.Name = input.Name.Trim();

        var validationProblem = FindValidationProblem(inputs);
        if (validationProblem is not null)
        {
            MessageBox.Show(this, validationProblem, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var settings = new AppSettings
        {
            MonitorModel = monitorModelComboBox.Text.Trim(),
            MaximumAttempts = maximumAttemptsBox.Value,
            VerificationDelayMilliseconds = verificationDelayBox.Value,
            RetryDelayMilliseconds = retryDelayBox.Value,
            Inputs = inputs,
        };

        try
        {
            settings.Save();
            StartupRegistration.SetEnabled(startWithWindowsCheckBox.Checked);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Couldn't save the settings: {exception.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Close();
    }

    private static string? FindValidationProblem(List<InputSourceSetting> inputs)
    {
        if (inputs.Any(input => input.Name.Length == 0))
            return "Every input needs a name.";

        var duplicateNames = inputs
            .GroupBy(input => input.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(inputsWithSameName => inputsWithSameName.Count() > 1);
        if (duplicateNames is not null)
            return $"There's more than one input called \"{duplicateNames.Key}\".";

        var inputsByHotkey = new Dictionary<HotkeyBinding, InputSourceSetting>();
        foreach (var input in inputs.Where(input => !string.IsNullOrWhiteSpace(input.Hotkey)))
        {
            if (!HotkeyBinding.TryParse(input.Hotkey!, out var binding))
                return $"\"{input.Hotkey}\" on {input.Name} isn't a valid hotkey.";

            if (inputsByHotkey.TryGetValue(binding, out var otherInput))
                return $"{input.Hotkey} is assigned to both {otherInput.Name} and {input.Name}.";

            inputsByHotkey[binding] = input;
        }

        return null;
    }

    // A heading over borderless content, like Windows 11 Settings, rather than a GroupBox frame.
    private TableLayoutPanel CreateSection(string title, Control content, bool fillsRemainingSpace)
    {
        var section = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = !fillsRemainingSpace,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 12),
        };
        section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        section.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        section.RowStyles.Add(new RowStyle(fillsRemainingSpace ? SizeType.Percent : SizeType.AutoSize, 100));
        section.Controls.Add(new Label { Text = title, AutoSize = true, Font = sectionHeaderFont, Margin = new Padding(0, 0, 0, 4) }, 0, 0);
        section.Controls.Add(content, 0, 1);
        return section;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            sectionHeaderFont.Dispose();

        base.Dispose(disposing);
    }

    private static TableLayoutPanel CreateFormLayout()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return layout;
    }

    private static void AddFormRow(TableLayoutPanel layout, string labelText, Control field)
    {
        int rowIndex = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(CreateFieldLabel(labelText), 0, rowIndex);
        layout.Controls.Add(field, 1, rowIndex);
    }

    private static FlowLayoutPanel CreateRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Anchor = AnchorStyles.Left };
        row.Controls.AddRange(controls);
        return row;
    }

    private static Label CreateFieldLabel(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private static Label CreateHintLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText };

    private static Button CreateButton(string text) => new() { Text = text, AutoSize = true, MinimumSize = new Size(80, 0) };

    private static NumberTextBox CreateNumberBox(int minimum, int maximum, int increment) => new(minimum, maximum, increment) { Width = 70 };
}
