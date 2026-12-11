using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using TrayDictate.App;
using TrayDictate.Platform;
using TrayDictate.Stt;

namespace TrayDictate.Ui;

/// <summary>Enter, test and store the ElevenLabs key. The key is only ever kept in Credential Manager.</summary>
sealed class ApiKeyForm : Form
{
    const string KeysPage = "https://elevenlabs.io/app/settings/api-keys";
    readonly TextBox _key = new() { UseSystemPasswordChar = true, Width = 380 };
    readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(380, 0) };
    readonly Button _save = new() { Text = "Test && save", AutoSize = true };
    readonly Button _remove = new() { Text = "Remove", AutoSize = true };
    readonly Button _close = new() { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };

    public ApiKeyForm()
    {
        Text = "TrayDictate: ElevenLabs API key";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        TopMost = true;
        Icon = TrayIcons.For(TrayState.Idle);
        CancelButton = _close;
        AcceptButton = _save;

        var intro = new Label { AutoSize = true, MaximumSize = new Size(380, 0), Text = "Paste an ElevenLabs API key with Speech-to-Text access. It is stored encrypted in Windows Credential Manager (as \"TrayDictate/ElevenLabs\"), never in the config file." };
        var link = new LinkLabel { AutoSize = true, Text = "Create a key on elevenlabs.io" };
        link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(KeysPage) { UseShellExecute = true });

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        buttons.Controls.AddRange([_save, _remove, _close]);
        var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        layout.Controls.AddRange([intro, link, _key, _status, buttons]);
        Controls.Add(layout);

        var (existing, source) = CredentialStore.Lookup();
        _status.Text = existing == null ? "No key stored yet." : $"Current key {CredentialStore.Mask(existing)} from {source}.";
        _remove.Enabled = CredentialStore.Read() != null;

        _save.Click += async (_, _) => await SaveAsync();
        _remove.Click += (_, _) =>
        {
            CredentialStore.Delete();
            Log.Info("API key removed from Credential Manager");
            _status.Text = "Key removed from Credential Manager.";
            _remove.Enabled = false;
        };
    }

    async Task SaveAsync()
    {
        var key = _key.Text.Trim();
        if (key.Length == 0) { _status.Text = "Paste a key first."; return; }
        _save.Enabled = false;
        _status.Text = "Checking the key with ElevenLabs…";
        var error = await ScribeRealtimeClient.ValidateKeyAsync(key, CancellationToken.None);
        _save.Enabled = true;
        if (error != null) { _status.Text = error; return; }
        CredentialStore.Write(key);
        Log.Info($"API key {CredentialStore.Mask(key)} saved to Credential Manager");
        _key.Clear();
        _status.Text = $"Saved key {CredentialStore.Mask(key)}. Press F7 to dictate.";
        _remove.Enabled = true;
        KeySaved = true;
    }

    public bool KeySaved { get; private set; }
}
