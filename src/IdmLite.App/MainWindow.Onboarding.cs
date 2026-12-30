using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IdmLite.Browser;
using static IdmLite.App.Presentation;

namespace IdmLite.App;

public partial class MainWindow
{
    // Instantiate only when the optional protocol assembly is available.
    private sealed class BrowserGuide(IdmLite.Core.AppSettings settings)
    {
        internal OnboardingState State { get; } = new(AboutDialog.AppVersion,
            settings.OnboardingShownVersion, settings.OnboardingPingVersion, settings.HideOnboarding);
    }

    private BrowserGuide? _guide;
    private OnboardingState Onboarding => (_guide ??= new BrowserGuide(_settings)).State;
    private BrowserSetupDialog? _setup;
    private Task _registrationTask = Task.CompletedTask;
    private bool _changingRegistration, _registered, _openFolderPending;
    private bool _probeNeeded;
    private DateTimeOffset _nextRegistrationCheck;

    private void OnTools(object sender, RoutedEventArgs e)
    {
        ToolsButton.ContextMenu.PlacementTarget = ToolsButton;
        ToolsButton.ContextMenu.IsOpen = true;
    }

    private void OnSetup(object sender, RoutedEventArgs e) => RequestBrowserSetup();

    internal void RequestBrowserSetup()
    {
        if (!OptionalBrowser.Available)
        {
            MessageBox.Show(this, BrowserNotice.Text, Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OpenBrowserGuide();
    }

    private void OpenBrowserGuide()
    {
        OptionalSetup.Visibility = Visibility.Collapsed;
        Onboarding.Request();
        UpdateOnboarding(_manager.GetAll().Any(Active));
    }

    internal void OnExtensionPing(bool openSetup = false)
    {
        OptionalSetup.Visibility = Visibility.Collapsed;
        Onboarding.Ping(DateTimeOffset.UtcNow);
        if (openSetup) Onboarding.Request();
        UpdateOnboarding(_manager.GetAll().Any(Active));
    }

    // Refresh also calls this after a transfer ends or the owner is restored from the tray.
    private void UpdateOnboarding(bool downloading)
    {
        if (_smoke || _stopping || !IsLoaded || !IsVisible || !IsEnabled) return;
        SetupPending.Visibility = downloading && (Onboarding.Requested || _openFolderPending)
            ? Visibility.Visible : Visibility.Collapsed;
        if (_setup != null) RefreshBrowserStatus();
        bool show = Onboarding.ShouldOpen(downloading && _setup == null);
        if (_busy || (!show && !_openFolderPending) ||
            OwnedWindows.Cast<Window>().Any(w => w != _setup && w is not TransferWindow && w.IsVisible)) return;

        if (show)
        {
            var prompt = SetupInvitation.Select(Onboarding.Requested, _items.Count == 0 && !InHistory,
                Onboarding.Status(false, DateTimeOffset.UtcNow).PingReceived);
            if (prompt == SetupPrompt.Window)
            {
                if (_setup == null) ShowBrowserSetup();
                else if (!downloading) _setup.Activate();
            }
            else if (prompt == SetupPrompt.Hint)
            {
                // The initial invitation belongs below Add URL. A heartbeat never opens a window.
                OptionalSetup.Visibility = Visibility.Visible;
            }
            Onboarding.MarkShown();
            SaveOnboarding();
        }
        if (_openFolderPending && !downloading)
        {
            _openFolderPending = false;
            try { BrowserSetupDialog.OpenFolder(); }
            catch (Exception ex) { ShowError(ex); }
        }
    }

    private void ShowBrowserSetup()
    {
        var guide = new BrowserSetupDialog(this, Onboarding.Hidden);
        _setup = guide;
        guide.InstallButton.Click += OnInstallExtension;
        guide.InstallButton.IsEnabled = !_changingRegistration;
        guide.DoNotShow.Click += (_, _) =>
        {
            Onboarding.Hidden = guide.DoNotShow.IsChecked == true;
            SaveOnboarding();
        };
        guide.Closed += (_, _) => _setup = null;
        RefreshBrowserStatus(force: true);
        guide.Show();
    }

    private void RefreshBrowserStatus(bool force = false)
    {
        if (_setup == null) return;
        var now = DateTimeOffset.UtcNow;
        if (force || now >= _nextRegistrationCheck)
        {
            try { _registered = PortableSetup.Enabled ? PortableSetup.Registered() : BrowserRegistration.IsRegistered(); }
            catch (TypeInitializationException) { _registered = false; }
            _nextRegistrationCheck = now.AddSeconds(2);
        }
        var status = Onboarding.Status(_registered, now);
        _setup.UpdateStatus(status);
        // Try once per disconnected period or setup/reinstallation, not once per timer tick.
        if (force || !status.Registered || status.Connected) _probeNeeded = true;
        if (_probeNeeded && !_changingRegistration && status.Registered && !status.Connected)
        {
            _probeNeeded = false;
            _setup.DiagnoseHost(_browserServer != null);
        }
    }

    private void SaveOnboarding()
    {
        var next = _settings with
        {
            OnboardingShownVersion = Onboarding.ShownVersion,
            OnboardingPingVersion = Onboarding.PingVersion,
            HideOnboarding = Onboarding.Hidden
        };
        if (next == _settings) return;
        try
        {
            _config.Save(next);
            _settings = next;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ShowError(ex); }
    }

    private async void OnInstallExtension(object sender, RoutedEventArgs e)
    {
        if (!OptionalBrowser.Available) return;
        RequestBrowserSetup();
        await ChangeRegistrationAsync(install: true);
    }

    // Only maintain an existing registration for this exact portable copy.
    // A missing host, denied registry read or locked file must not delay Add URL.
    private async void RefreshInstalledExtensions()
    {
        if (PortableSetup.Enabled)
        {
            _registrationTask = CheckPortableSetupAsync();
            await _registrationTask;
            return;
        }
        _changingRegistration = true;
        InstallExtension.IsEnabled = UninstallExtension.IsEnabled = false;
        var refresh = Task.Run(BrowserRegistration.RefreshOwned);
        _registrationTask = refresh;
        try
        {
            if (await refresh && !_stopping) ShowExtensionNotice("TxtExtensionRefreshed");
        }
        catch (Exception)
        {
            if (!_stopping) ShowExtensionNotice("TxtExtensionRefreshFailed");
        }
        finally
        {
            _changingRegistration = false;
            InstallExtension.IsEnabled = UninstallExtension.IsEnabled = true;
            if (_setup != null) _setup.InstallButton.IsEnabled = true;
        }
    }

    private async Task CheckPortableSetupAsync()
    {
        var notice = await Task.Run(() => PortableSetup.Check(repair: true));
        if (notice != null && !_stopping) ShowExtensionNotice(notice);
    }

    private void ShowExtensionNotice(string key)
    {
        BrowserNotice.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, key);
        BrowserNotice.Visibility = Visibility.Visible;
    }

    private async void OnUninstallExtension(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, Text("TxtUninstallPrompt"), Title, MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await ChangeRegistrationAsync(install: false);
    }

    private async Task ChangeRegistrationAsync(bool install)
    {
        if (_changingRegistration || _stopping) return;
        _changingRegistration = true;
        _setup?.CancelProbe();
        InstallExtension.IsEnabled = UninstallExtension.IsEnabled = false;
        if (_setup != null) _setup.InstallButton.IsEnabled = false;
        try
        {
            Action operation = install ? BrowserRegistration.Install : BrowserRegistration.Uninstall;
            _registrationTask = PortableSetup.Enabled ? PortableSetup.RunAsync(install) : Task.Run(operation);
            await _registrationTask;
            if (_stopping) return;
            if (OptionalBrowser.Available) BrowserNotice.Visibility = Visibility.Collapsed;
            if (install && PortableSetup.Enabled && PortableSetup.Check(false) is { } notice) ShowExtensionNotice(notice);
            _openFolderPending = install && !PortableSetup.Enabled;
            if (install) UpdateOnboarding(_manager.GetAll().Any(Active));
            else if (OptionalBrowser.Available) ResetOnboarding();
        }
        catch (Exception ex) { if (!_stopping) ShowError(ex); }
        finally
        {
            _changingRegistration = false;
            InstallExtension.IsEnabled = OptionalBrowser.Available;
            UninstallExtension.IsEnabled = true;
            if (_setup != null) _setup.InstallButton.IsEnabled = true;
            if (!_stopping && OptionalBrowser.Available) RefreshBrowserStatus(force: true);
        }
    }

    private void ResetOnboarding() => Onboarding.Unregistered();

    // Exercise the real window with synthetic state only. Do not register a host or save user settings.
    private async Task CheckSetupAsync(bool savePreview = false)
    {
        var guide = new BrowserSetupDialog(this, hidden: false) { Opacity = 0, ShowActivated = false };
        if (savePreview) guide.MaxHeight = 900;
        guide.Show();
        try
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if (!guide.IsLoaded || guide.DoNotShow.IsChecked != false || guide.HostStatus.Text != Text("TxtHostMissing")
                || guide.PingStatus.Text != Text("TxtPingMissing") || guide.LinkStatus.Text != Text("TxtLinkMissing"))
                throw new InvalidOperationException("Initial extension setup status failed.");
            if (savePreview)
            {
                var view = (FrameworkElement)guide.Content;
                var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight,
                    96, 96, PixelFormats.Pbgra32);
                bitmap.Render(view);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = new FileStream("idmLite-setup.png", FileMode.CreateNew);
                encoder.Save(file);
            }
            if (guide.SmartAppControlNotice.IsVisible != App.SmartAppControlEnabled)
                throw new InvalidOperationException("Smart App Control startup notice failed.");
            guide.ShowSmartAppControlNotice(true);
            if (!guide.SmartAppControlNotice.IsVisible || guide.SmartAppControlMessage.Text != Text("TxtSmartAppControlNotice"))
                throw new InvalidOperationException("Smart App Control warning missing.");
            guide.ShowSmartAppControlNotice(false);
            if (guide.SmartAppControlNotice.IsVisible)
                throw new InvalidOperationException("Unexpected Smart App Control warning.");
            guide.ShowDiagnostic(HostHealth.EarlyExit);
            if (guide.HostDiagnostic.Text != Text("TxtHostEarlyExit") || !guide.ManualHint.IsVisible)
                throw new InvalidOperationException("Missing early exit warning or manual fallback.");
            guide.ShowDiagnostic(HostHealth.Error);
            if (guide.HostDiagnostic.Text != Text("TxtHostFailed"))
                throw new InvalidOperationException("Host error was misclassified.");
            var state = new OnboardingState(AboutDialog.AppVersion);
            var now = DateTimeOffset.UtcNow;
            state.Ping(now);
            guide.UpdateStatus(state.Status(true, now));
            if (guide.HostStatus.Text != Text("TxtHostReady") || guide.PingStatus.Text != Text("TxtPingReady")
                || guide.LinkStatus.Text != Text("TxtLinkReady") || guide.LinkStatus.Foreground != Brush("Accent")
                || guide.HostDiagnostic.IsVisible)
                throw new InvalidOperationException("Extension setup heartbeat failed.");
        }
        finally { guide.Close(); }
    }
}
