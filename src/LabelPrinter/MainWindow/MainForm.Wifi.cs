namespace LabelPrinter;

/// <summary>
/// The Wi-Fi form in the code card: with "Wi-Fi network" chosen as the code, the card asks for the network's
/// name, password and security instead of the code's raw text (<c>WIFI:T:WPA;S:…;P:…;;</c>), and writes that
/// text for the user. The code field stays the one place the code is kept, so saving, undo and templates
/// work as for any other code; the form only reads and writes it.
/// </summary>
public sealed partial class MainForm
{
    private readonly TableLayoutPanel _wifiPanel = new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Dock = DockStyle.Fill,
        Margin = Padding.Empty, Visible = false,
    };
    private readonly TextBox _wifiName = new();
    private readonly TextBox _wifiPassword = new();
    private readonly SearchDropDown _wifiSecurity = new() { Dock = DockStyle.Fill };
    private readonly CheckBox _wifiHidden = new() { AutoSize = true };
    private bool _syncingWifi;   // the form is being filled from the code: not a change by the user

    /// <summary>True when the code card's choice is the Wi-Fi network (a QR code shown as a form).</summary>
    private bool IsWifiChoice => (_codeType.SelectedItem as CodeChoice)?.Wifi == true;

    /// <summary>The form: a label over each field, the security choice, and "hidden network".</summary>
    private Control BuildWifiPanel()
    {
        _wifiSecurity.Items.AddRange([Strings.WifiWpa, Strings.WifiWep, Strings.WifiOpen]);
        _wifiSecurity.SelectedIndex = 0;
        _wifiSecurity.Font = Font;
        _wifiSecurity.Height = _wifiSecurity.FittingHeight;
        _wifiHidden.Text = Strings.WifiHidden;
        _wifiHidden.Margin = new Padding(0, Px(8), 0, 0);

        AddWifiRow(Strings.WifiName, new FieldFrame(_wifiName) { Dock = DockStyle.Fill });
        AddWifiRow(Strings.WifiPassword, new FieldFrame(_wifiPassword) { Dock = DockStyle.Fill });
        AddWifiRow(Strings.WifiSecurityLabel, _wifiSecurity);
        _wifiPanel.Controls.Add(_wifiHidden);
        _wifiPanel.Controls.Add(new Label
        {
            Text = Strings.WifiTip, AutoSize = true, ForeColor = Theme.TextSecondary, Margin = new Padding(0, Px(6), 0, 0),
        });
        _wifiPanel.Resize += (_, _) =>
        {
            foreach (var label in _wifiPanel.Controls.OfType<Label>())
                label.MaximumSize = new Size(Math.Max(50, _wifiPanel.ClientSize.Width), 0);
        };

        _wifiName.TextChanged += (_, _) => WifiFormChanged();
        _wifiPassword.TextChanged += (_, _) => WifiFormChanged();
        _wifiSecurity.SelectedIndexChanged += (_, _) => WifiFormChanged();
        _wifiHidden.CheckedChanged += (_, _) => WifiFormChanged();
        return _wifiPanel;
    }

    private void AddWifiRow(string caption, Control field)
    {
        bool first = _wifiPanel.Controls.Count == 0;
        _wifiPanel.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(0, first ? 0 : Px(8), 0, Px(3)) });
        _wifiPanel.Controls.Add(field);
    }

    /// <summary>Shows the form or the plain code field, and fills the form from the code.</summary>
    private void UpdateWifiForm()
    {
        bool wifi = IsWifiChoice;
        _wifiPanel.Visible = wifi;
        _codeFrame!.Visible = !wifi;
        if (!wifi) return;

        // A code that is not a Wi-Fi code yet (switched from another kind) starts as an empty form.
        var network = WifiCode.Parse(_codeData.Text) ?? new WifiNetwork("", "");
        _syncingWifi = true;
        _wifiName.Text = network.Name;
        _wifiPassword.Text = network.Password;
        _wifiSecurity.SelectedIndex = (int)network.Security;
        _wifiHidden.Checked = network.Hidden;
        _syncingWifi = false;
        _wifiPassword.Enabled = network.Security != WifiSecurity.None;
        if (!WifiCode.IsWifi(_codeData.Text)) WifiFormChanged();
    }

    /// <summary>The user changed the form: the code's text follows.</summary>
    private void WifiFormChanged()
    {
        if (_syncingWifi || !IsWifiChoice) return;
        var security = (WifiSecurity)Math.Max(0, _wifiSecurity.SelectedIndex);
        _wifiPassword.Enabled = security != WifiSecurity.None;
        string code = WifiCode.Build(new WifiNetwork(_wifiName.Text, _wifiPassword.Text, security, _wifiHidden.Checked));
        if (_codeData.Text != code) _codeData.Text = code; // the code field's change updates preview, title and undo
    }
}
