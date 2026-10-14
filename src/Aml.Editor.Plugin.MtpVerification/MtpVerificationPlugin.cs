using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Aml.Editor.Plugin.Base;
using Aml.Editor.Plugin.Contracts;
using Aml.Editor.Plugin.Contracts.Commanding;
using Aml.Editor.Plugin.MtpVerification.Commands;
using Aml.Editor.Plugin.MtpVerification.Core.Auth;
using Aml.Editor.Plugin.MtpVerification.Core.Containers;
using Aml.Editor.Plugin.MtpVerification.Core.Settings;
using Aml.Editor.Plugin.MtpVerification.Core.Validation;
using Aml.Editor.Plugin.MtpVerification.Credentials;
using Aml.Engine.CAEX;
// The Commanding contract also exposes a RelayCommand type; alias ours explicitly so the two
// don't collide now that it lives in its own namespace instead of this file's own.
using RelayCommand = Aml.Editor.Plugin.MtpVerification.Commands.RelayCommand;

namespace Aml.Editor.Plugin.MtpVerification;

/// <summary>
/// The plugin has no docked view: it is a set of menu commands plus its own windows, which
/// is why it derives from PluginBase rather than PluginViewBase. See the SDK's
/// Aml.Editor.Plugin.Window example for the same shape.
/// </summary>
public sealed class MtpVerificationPlugin : PluginBase, IEditorCommanding, ISupportsThemes, INotifyAMLDocumentLoad, IToolBarIntegration
{
    // One HttpClient for the plugin's lifetime, which is the AML Editor's lifetime: a client per
    // call would exhaust sockets, but a long-lived one never re-resolves DNS on its own, so a
    // Semodia endpoint that moves would keep resolving to the dead address until the editor is
    // restarted. PooledConnectionLifetime bounds that — connections are retired after two minutes
    // and the next request resolves DNS again.
    private static readonly HttpClient Http = new(
        new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
    {
        BaseAddress = new Uri("https://api.mtp.semodia.com/v1/")
    };

    private readonly MtpPluginController _controller;
    private readonly WpfPluginUi _ui;
    private readonly RelayCommand _openCommand;
    private readonly AsyncRelayCommand _validateCommand;
    private readonly RelayCommand _settingsCommand;
    private readonly List<PluginCommand> _toolBarCommands;

    /// <summary>
    /// Builds the plugin's whole object graph. This is the composition root — the only place
    /// the concrete Windows credential store, HTTP clients and JSON settings store are named.
    /// </summary>
    public MtpVerificationPlugin()
    {
        DisplayName = "MTP Verification";

        _ui = new WpfPluginUi(this);

        var credentials = new WindowsCredentialManagerStore();
        var authClient = new SemodiaAuthClient(Http);
        var client = new SemodiaMtpClient(Http);
        var preflight = new LocalPreflightValidator();
        var orchestrator = new ValidationOrchestrator(preflight, authClient, client, credentials);

        _controller = new MtpPluginController(
            preflight, new MtpContainerReader(), orchestrator, credentials, authClient,
            new JsonPluginSettingsStore(), _ui);
        _ui.Controller = _controller;
        _controller.StateChanged += OnControllerStateChanged;

        _openCommand = new RelayCommand(() => _controller.OpenContainer(), () => _controller.CanOpen);
        _validateCommand = new AsyncRelayCommand(_controller.ValidateAsync, () => _controller.CanValidate);
        _settingsCommand = new RelayCommand(_ui.OpenSettings, () => _controller.CanOpen);

        commands.Add(new PluginCommand
        {
            CommandName = "Open MTP file",
            CommandToolTip = "Open an MTP container and load its AML into the editor",
            Command = _openCommand
        });

        commands.Add(new PluginCommand
        {
            CommandName = "Validate",
            CommandToolTip = "Validate the open MTP container against the Semodia MTP Platform",
            Command = _validateCommand
        });

        commands.Add(new PluginCommand
        {
            CommandName = "Settings",
            CommandToolTip = "Sign in to the Semodia MTP Platform and set plugin options",
            Command = _settingsCommand
        });

        commands.Add(new PluginCommand
        {
            CommandName = "About",
            CommandToolTip = "About MTP Verification",
            Command = new RelayCommand(_ui.OpenAbout)
        });

        _toolBarCommands = new List<PluginCommand>
        {
            new PluginCommand
            {
                CommandName = "Open MTP file",
                CommandToolTip = "Open an MTP container and load its AML into the editor",
                CommandButtonContent = new TextBlock { Text = "Open MTP file" },
                Command = _openCommand,
                CommandIcon = LoadIcon("Open_MTP.png")
            },
            new PluginCommand
            {
                CommandName = "Validate",
                CommandToolTip = "Validate the open MTP container against the Semodia MTP Platform",
                CommandButtonContent = new TextBlock { Text = "Validate" },
                Command = _validateCommand,
                CommandIcon = LoadIcon("Validate_MTP.png")
            }
        };
    }

    /// <summary>
    /// Loads a bundled toolbar icon PNG by pack URI — the same pattern AboutWindow.xaml already
    /// uses for Plugin.png/Semodia.png/Hochschule_Pforzheim.png, just invoked from code instead
    /// of XAML. PluginCommand.CommandIcon (Aml.Editor.Plugin.Contract 4.3.0) is declared as
    /// BitmapImage specifically, not the more general ImageSource — confirmed via reflection
    /// against the compiled contract DLL. An earlier version of this method tried to resolve
    /// icons directly out of Aml.Skins's Icons.xaml resource dictionary by key, but every entry
    /// there is a DrawingImage (a sibling of BitmapImage under ImageSource, not a subtype), so
    /// that cast always returned null. This loads pre-rendered PNGs bundled with the plugin
    /// itself instead (Assets/Open_MTP.png, Assets/Validate_MTP.png — picked up by the existing
    /// "Assets\*.png" Resource glob in the csproj). Returns null (rather than throwing) if the
    /// pack-URI resolution fails at runtime — e.g. EndInit() raising IOException or
    /// FileNotFoundException for a missing/corrupt asset — so a bad icon degrades one toolbar
    /// button (the host falls back to CommandButtonContent text) instead of failing the whole
    /// plugin's construction.
    /// </summary>
    private static BitmapImage? LoadIcon(string assetFileName)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(
                $"pack://application:,,,/Aml.Editor.Plugin.MtpVerification;component/Assets/{assetFileName}");
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// False: this plugin does not track the editor's selection. It listens through
    /// <see cref="INotifyAMLDocumentLoad"/> instead, which the host calls regardless.
    /// </summary>
    public override bool IsReactive => false;

    /// <summary>True: the plugin submits and reports on a document, never edits one.</summary>
    public override bool IsReadonly => true;

    /// <summary>The package identity the AML Editor's Plugin Manager lists this under.</summary>
    public override string PackageName => "Aml.Editor.Plugin.MtpVerification";

    /// <summary>The toolbar buttons the host renders for this plugin: Open and Validate.</summary>
    public List<PluginCommand> ToolBarCommands => _toolBarCommands;

    /// <summary>
    /// The host's command channel, assigned by the editor after construction — hence the
    /// null-forgiving initialiser. Used to ask the editor to open a document.
    /// </summary>
    public CommandExecution EditorCommand { get; set; } = null!;

    /// <summary>
    /// Per the SDK's own contract docs (Aml.Editor.Plugin.Contract.xml on
    /// IAMLEditorPlugin.ChangeAMLFilePath), the host only calls this when IsReactive is true.
    /// This plugin deliberately stays non-reactive, so the real AML Editor never calls this —
    /// confirmed via real-host evidence (debug.log showed zero calls across two separate
    /// repros, including the plugin's own OpenCAEXFile-triggered loads). DocumentLoaded below,
    /// from INotifyAMLDocumentLoad, is not IsReactive-gated and is the hook actually in use.
    /// This override is kept only because it's part of the base class surface.
    /// </summary>
    /// <param name="amlFilePath">The path the host reports as newly active.</param>
    public override void ChangeAMLFilePath(string amlFilePath) => _controller.OnEditorDocumentChanged(amlFilePath);

    /// <summary>Not used — this plugin does not track the editor's selection.</summary>
    /// <param name="selectedObject">The host's newly selected object; ignored.</param>
    public override void ChangeSelectedObject(CAEXBasicObject selectedObject) { }

    /// <summary>Not used — this plugin is driven by its own commands, not by host publications.</summary>
    /// <param name="amlFilePath">The host's published file path; ignored.</param>
    /// <param name="selectedObject">The host's published object; ignored.</param>
    public override void PublishAutomationMLFileAndObject(string amlFilePath, CAEXBasicObject selectedObject) { }

    /// <summary>Unused — DocumentUnLoaded is the hook this plugin actually needs.</summary>
#pragma warning disable CS0067 // required by INotifyAMLDocumentLoad; this plugin never raises it
    public event EventHandler<CAEXDocument>? IsDocumentLoaded;
#pragma warning restore CS0067

    /// <summary>
    /// Fires whenever a document is loaded into the editor, including a direct File > Open of a
    /// bare .aml file — the case this plugin actually needs it for, to adopt that file as the
    /// thing Validate will submit next. Unlike ChangeAMLFilePath, INotifyAMLDocumentLoad members
    /// are not gated by IsReactive, so — pending real-host confirmation — this should fire
    /// reliably where ChangeAMLFilePath did not.
    /// </summary>
    /// <param name="document">The document the editor has just loaded.</param>
    public void DocumentLoaded(CAEXDocument document) => _controller.OnEditorDocumentChanged(document?.FilePath);

    /// <summary>
    /// Fires whenever the editor's active document closes, independent of IsActive/IsReactive —
    /// the correct signal for "nothing is open in the editor any more" (see docs/manual-test.md #11).
    /// </summary>
    /// <returns>Nothing; the call is a notification.</returns>
    public void DocumentUnLoaded() => _controller.OnEditorDocumentClosed();

    /// <summary>Fires when the editor itself is closing, so temp files can be cleaned up.</summary>
    public void ApplicationClose() => _controller.OnApplicationClose();

    /// <summary>Runs when the user activates the plugin from the editor's plugin list.</summary>
    /// <param name="parameter">The host's command parameter; forwarded to the base implementation.</param>
    protected override void ActivateCommandExecute(object parameter)
    {
        base.ActivateCommandExecute(parameter);

        // Fire and forget: activation must not block the editor's call. But it must not be a
        // bare discard either — see ActivateSafeAsync.
        _ = ActivateSafeAsync();
    }

    /// <summary>Runs when the user deactivates the plugin, or the editor terminates it.</summary>
    /// <param name="parameter">The host's command parameter; forwarded to the base implementation.</param>
    protected override void TerminateCommandExecute(object parameter)
    {
        base.TerminateCommandExecute(parameter);
        _controller.Deactivate();
    }

    /// <summary>
    /// Activation must not block the editor's call, but a discarded Task would turn a
    /// settings-store or window-construction failure into a silently half-active plugin —
    /// menu enabled, nothing working, no message. Awaiting it behind a catch keeps the
    /// call non-blocking and still gives the user something to read.
    /// </summary>
    private async Task ActivateSafeAsync()
    {
        try
        {
            await _controller.ActivateAsync();
        }
        catch (Exception ex)
        {
            _ui.ShowError($"MTP Verification could not start: {ex.Message}");
        }
    }

    /// <summary>Repaints this plugin's open windows when the host's theme changes.</summary>
    /// <param name="theme">The host's new theme. The windows re-read it themselves.</param>
    public void OnThemeChanged(ApplicationTheme theme) => _ui.ApplyThemeToOpenWindows();

    private void OnControllerStateChanged(object? sender, EventArgs e)
    {
        _openCommand.RaiseCanExecuteChanged();
        _validateCommand.RaiseCanExecuteChanged();
        _settingsCommand.RaiseCanExecuteChanged();
    }
}
