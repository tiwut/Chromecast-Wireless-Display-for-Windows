using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sharpcaster.Models;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace ChromecastManager
{
    public partial class MainWindow : Window
    {
        private readonly ChromecastService _castService = new ChromecastService();
        private readonly LocalHttpServer _localServer = new LocalHttpServer();
        private CancellationTokenSource? _scanCts;
        private bool _isScreenCasting;
        private bool _isMuted;

        public MainWindow()
        {
            InitializeComponent();
            _castService.DevicesUpdated += OnDevicesUpdated;
            _castService.StatusUpdated += OnStatusUpdated;
            
            LoadAvailableScreens();
            UpdateUiState();
        }

        private void LoadAvailableScreens()
        {
            try
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                CboScreens.ItemsSource = screens;
                if (screens.Length > 0)
                {
                    CboScreens.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Failed to load displays: " + ex.Message;
            }
        }

        private void OnDevicesUpdated(System.Collections.Generic.List<ChromecastReceiver> devices)
        {
            Dispatcher.Invoke(() =>
            {
                LstDevices.ItemsSource = null;
                LstDevices.ItemsSource = devices;
                PnlNoDevices.Visibility = devices.Any() ? Visibility.Collapsed : Visibility.Visible;
                TxtStatus.Text = $"Scan finished. Found {devices.Count} devices.";
                BtnScan.IsEnabled = true;
            });
        }

        private void OnStatusUpdated(string status)
        {
            Dispatcher.Invoke(() =>
            {
                TxtStatus.Text = status;
                TxtPlaybackStatus.Text = "Status: " + status;
            });
        }

        private async void BtnScan_Click(object sender, RoutedEventArgs e)
        {
            BtnScan.IsEnabled = false;
            TxtStatus.Text = "Scanning network...";
            PnlNoDevices.Visibility = Visibility.Collapsed;

            _scanCts?.Cancel();
            _scanCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            await _castService.DiscoverDevicesAsync(_scanCts.Token);
        }

        private async void BtnItemConnect_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is ChromecastReceiver receiver)
            {
                TxtStatus.Text = $"Connecting to {receiver.Name}...";
                bool success = await _castService.ConnectAsync(receiver);
                if (success)
                {
                    TxtActiveDevice.Text = receiver.Name;
                    UpdateUiState();
                }
            }
        }

        private async void BtnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            await StopCastingInternal();
            await _castService.DisconnectAsync();
            TxtActiveDevice.Text = "No Connected Device";
            UpdateUiState();
        }

        private void UpdateUiState()
        {
            bool isConnected = _castService.IsConnected;
            PnlPlayback.IsEnabled = isConnected;
            PnlCastControls.IsEnabled = isConnected;
            
            if (_isScreenCasting)
            {
                BtnToggleCast.Content = "Stop Projecting Screen";
                BtnToggleCast.Background = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));
            }
            else
            {
                BtnToggleCast.Content = "Project Selected Screen";
                BtnToggleCast.Background = new LinearGradientBrush(
                    Color.FromRgb(0x8E, 0x2D, 0xE2),
                    Color.FromRgb(0x4A, 0x00, 0xE0),
                    new Point(0, 0),
                    new Point(1, 0)
                );
            }
        }

        private async void BtnToggleCast_Click(object sender, RoutedEventArgs e)
        {
            if (!_castService.IsConnected) return;

            if (_isScreenCasting)
            {
                await StopCastingInternal();
            }
            else
            {
                await StartCastingInternal();
            }
            UpdateUiState();
        }

        private async Task StartCastingInternal()
        {
            var selectedScreen = CboScreens.SelectedItem as System.Windows.Forms.Screen;
            var receiver = _castService.ConnectedDevice;
            
            if (selectedScreen == null || receiver == null) return;

            try
            {
                string targetIp = receiver.DeviceUri.Host;
                _localServer.StartScreenCast(selectedScreen.Bounds, targetIp);

                string? url = _localServer.Url;
                if (string.IsNullOrEmpty(url))
                {
                    TxtStatus.Text = "Failed to start streaming server";
                    return;
                }

                TxtStatus.Text = "Launching display receiver on TV...";
                bool success = await _castService.CastScreenAsync(url);
                if (success)
                {
                    _isScreenCasting = true;
                }
                else
                {
                    _localServer.Stop();
                }
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Projection error: " + ex.Message;
                _localServer.Stop();
            }
        }

        private async Task StopCastingInternal()
        {
            _localServer.Stop();
            await _castService.StopScreenAsync();
            _isScreenCasting = false;
        }

        private async void BtnMute_Click(object sender, RoutedEventArgs e)
        {
            _isMuted = !_isMuted;
            await _castService.SetMuteAsync(_isMuted);

            if (_isMuted)
            {
                MuteIcon.Data = Geometry.Parse("M12,4L9.91,6.09L12,8.18V4M4.27,3L3,4.27L7.73,9H3V15H7L12,20V13.27L16.25,17.53C15.58,18.04 14.83,18.44 14,18.71V20.77C15.38,20.44 16.63,19.78 17.68,18.95L20.73,22L22,20.73L4.27,3M19,12C19,12.94 18.8,13.82 18.46,14.64L19.97,16.15C20.62,14.91 21,13.5 21,12C21,7.72 18,4.14 14,3.23V5.29C16.89,6.15 19,8.83 19,12M16.5,12C16.5,10.23 15.5,8.71 14,7.97V16C15.5,15.29 16.5,13.77 16.5,12M3,9V15H7L12,20V4L7,9H3Z");
            }
            else
            {
                MuteIcon.Data = Geometry.Parse("M14,3.23V5.29C16.89,6.15 19,8.83 19,12C19,15.17 16.89,17.85 14,18.71V20.77C18,19.86 21,16.28 21,12C21,7.72 18,4.14 14,3.23M16.5,12C16.5,10.23 15.5,8.71 14,7.97V16C15.5,15.29 16.5,13.77 16.5,12M3,9V15H7L12,20V4L7,9H3Z");
            }
        }

        private async void SldVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_castService == null) return;
            float vol = (float)(e.NewValue / 100.0);
            await _castService.SetVolumeAsync(vol);
        }

        private void CboScreens_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        protected override void OnClosed(EventArgs e)
        {
            _localServer.Dispose();
            base.OnClosed(e);
        }
    }
}
