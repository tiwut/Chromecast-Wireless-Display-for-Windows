using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Sharpcaster;
using Sharpcaster.Models;
using Sharpcaster.Models.ChromecastStatus;
using Sharpcaster.Models.Media;

namespace ChromecastManager
{
    public class ChromecastService
    {
        private readonly ChromecastLocator _locator = new ChromecastLocator();
        private ChromecastClient? _client;
        private ChromecastReceiver? _connectedDevice;

        public List<ChromecastReceiver> DiscoveredDevices { get; private set; } = new List<ChromecastReceiver>();
        public ChromecastReceiver? ConnectedDevice => _connectedDevice;
        public bool IsConnected => _client != null && _connectedDevice != null;

        public event Action<List<ChromecastReceiver>>? DevicesUpdated;
        public event Action<string>? StatusUpdated;

        public async Task DiscoverDevicesAsync(CancellationToken cancellationToken)
        {
            try
            {
                var devices = await _locator.FindReceiversAsync(TimeSpan.FromSeconds(5));
                DiscoveredDevices = devices.ToList();
                DevicesUpdated?.Invoke(DiscoveredDevices);
            }
            catch (Exception ex)
            {
                StatusUpdated?.Invoke("Discovery error: " + ex.Message);
            }
        }

        public async Task<bool> ConnectAsync(ChromecastReceiver receiver)
        {
            await DisconnectAsync();
            try
            {
                _client = new ChromecastClient();
                await _client.ConnectChromecast(receiver);
                _connectedDevice = receiver;
                
                StatusUpdated?.Invoke("Connected to " + receiver.Name);
                return true;
            }
            catch (Exception ex)
            {
                StatusUpdated?.Invoke("Connection failed: " + ex.Message);
                _client = null;
                _connectedDevice = null;
                return false;
            }
        }

        public async Task DisconnectAsync()
        {
            if (_client != null)
            {
                try
                {
                    await _client.ReceiverChannel.StopApplication();
                    await _client.DisconnectAsync();
                }
                catch { }
                _client = null;
                _connectedDevice = null;
                StatusUpdated?.Invoke("Disconnected");
            }
        }

        public async Task<bool> CastScreenAsync(string streamUrl)
        {
            if (_client == null) return false;
            try
            {
                await _client.LaunchApplicationAsync("5CB45E5A", false);
                await Task.Delay(2000);

                var app = _client.ChromecastStatus?.Applications?.FirstOrDefault(a => a.AppId == "5CB45E5A");
                if (app != null)
                {
                    string payload = "{\"url\":\"" + streamUrl + "\",\"force\":true,\"type\":\"loc\"}";
                    await _client.SendAsync(_client.ReceiverChannel.Logger, "urn:x-cast:com.url.cast", payload, app.TransportId);
                    StatusUpdated?.Invoke("Wireless display active");
                    return true;
                }

                StatusUpdated?.Invoke("Launch verification failed");
                return false;
            }
            catch (Exception ex)
            {
                StatusUpdated?.Invoke("Failed to start display: " + ex.Message);
                return false;
            }
        }

        public async Task StopScreenAsync()
        {
            if (_client == null) return;
            try
            {
                await _client.ReceiverChannel.StopApplication();
                StatusUpdated?.Invoke("Wireless display stopped");
            }
            catch (Exception ex)
            {
                StatusUpdated?.Invoke("Stop failed: " + ex.Message);
            }
        }

        public async Task SetVolumeAsync(float level)
        {
            if (_client == null) return;
            try
            {
                await _client.ReceiverChannel.SetVolume((double)level);
            }
            catch (Exception ex)
            {
                StatusUpdated?.Invoke("Volume change failed: " + ex.Message);
            }
        }

        public async Task SetMuteAsync(bool isMuted)
        {
            if (_client == null) return;
            try
            {
                await _client.ReceiverChannel.SetMute(isMuted);
            }
            catch (Exception ex)
            {
                StatusUpdated?.Invoke("Mute toggle failed: " + ex.Message);
            }
        }
    }
}
