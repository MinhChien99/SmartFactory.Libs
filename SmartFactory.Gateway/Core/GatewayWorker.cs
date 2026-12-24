using SmartFactory.Gateway.Drivers;
using SmartFactory.Gateway.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace SmartFactory.Gateway.Core
{
    /// <summary>
    /// Worker bat dong bo doc lap cho 1 Gateway: tu quan ly ket noi, Heartbeat (CheckRegister),
    /// doc block thanh ghi, backoff reconnect 2s -> 4s -> 8s va cap nhat Snapshot an toan da luong.
    /// </summary>
    public class GatewayWorker : IDisposable
    {
        #region Truong du lieu

        private readonly GatewayConfig _config;
        private readonly List<GatewayBlock> _blocks;
        private readonly int[] _registerBuffer;
        private readonly object _snapshotLock = new object();
        private readonly Action<string, bool> _logger;
        private readonly Action<GatewaySnapshot> _onSnapshotUpdated;

        private IGatewayClient _client;
        private CancellationTokenSource _cts;
        private Task _workerTask;

        private GatewayConnectionState _state = GatewayConnectionState.Init;
        private int _heartbeatExpected = -1;
        private long _lastReadDurationMs = 0;
        private DateTime _lastUpdateTime = DateTime.MinValue;
        private string _lastError = "";
        private int _reconnectAttempt = 0;

        public GatewayConfig Config
        {
            get { return _config; }
        }

        #endregion

        #region Khoi tao va Vong doi Worker

        /// <summary>
        /// Khoi tao GatewayWorker cho mot cau hinh Gateway cu the.
        /// </summary>
        public GatewayWorker(GatewayConfig config, Action<GatewaySnapshot> onSnapshotUpdated = null, Action<string, bool> logger = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _config = config.Clone();
            _blocks = GatewayBlockPlanner.BuildRangeBlocks(_config);
            int bufLen = GatewayBlockPlanner.CalculateBufferLength(_config);
            _registerBuffer = new int[bufLen];
            _onSnapshotUpdated = onSnapshotUpdated;
            _logger = logger;
        }

        /// <summary>
        /// Khoi chay vong quet bat dong bo cho Gateway nay.
        /// </summary>
        public void Start()
        {
            Stop();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _workerTask = Task.Run(() => RunLoopAsync(token), token);
        }

        /// <summary>
        /// Dung vong quet va dong ket noi socket ngay lap tuc.
        /// </summary>
        public void Stop()
        {
            try
            {
                if (_cts != null)
                {
                    _cts.Cancel();
                }
            }
            catch
            {
            }

            DisconnectClient();

            try
            {
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Giai phong tai nguyen cua Worker.
        /// </summary>
        public void Dispose()
        {
            Stop();
        }

        #endregion

        #region Vong quet va xu ly Heartbeat

        /// <summary>
        /// Vong lap quet chinh doc lap cho 1 Gateway (khong bi anh huong boi Gateway khac).
        /// </summary>
        private async Task RunLoopAsync(CancellationToken token)
        {
            int scanDelayMs = _config.ScanIntervalMs > 20 ? _config.ScanIntervalMs : 100;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_client == null || !_client.Connected)
                    {
                        bool connectedOk = TryConnectAndInitHeartbeat();
                        NotifySnapshot();

                        if (!connectedOk)
                        {
                            int backoffMs = GetBackoffDelayMs(_reconnectAttempt);
                            _reconnectAttempt++;
                            await Task.Delay(backoffMs, token).ConfigureAwait(false);
                            continue;
                        }

                        _reconnectAttempt = 0;
                    }

                    bool readOk = PollOnce();
                    NotifySnapshot();

                    if (!readOk)
                    {
                        int backoffMs = GetBackoffDelayMs(_reconnectAttempt);
                        _reconnectAttempt++;
                        await Task.Delay(backoffMs, token).ConfigureAwait(false);
                        continue;
                    }

                    _reconnectAttempt = 0;
                    await Task.Delay(scanDelayMs, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    MarkOffline("Loi vong quet Gateway: " + ex.Message);
                    NotifySnapshot();
                    try
                    {
                        await Task.Delay(2000, token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }

            DisconnectClient();
        }

        /// <summary>
        /// Ket noi toi Gateway va ghi gia tri Heartbeat ban dau xuong CheckRegister.
        /// </summary>
        private bool TryConnectAndInitHeartbeat()
        {
            DisconnectClient();

            IGatewayClient client = new ModbusTcpGatewayClient(
                _config.IpAddress,
                _config.Port,
                _config.SlaveId,
                _config.TimeoutMs);

            if (!client.Connect())
            {
                client.Dispose();
                MarkOffline("Khong the ket noi TCP toi " + _config.IpAddress + ":" + _config.Port);
                return false;
            }

            int seed = DateTime.Now.Millisecond;
            if (seed <= 0)
            {
                seed = 1;
            }

            if (_config.CheckRegister >= 0)
            {
                string writeErr;
                bool writeOk = client.WriteSingleRegister(_config.CheckRegister, seed, out writeErr);
                if (!writeOk)
                {
                    client.Dispose();
                    MarkOffline("Loi ghi CheckRegister (" + _config.CheckRegister + "): " + writeErr);
                    return false;
                }
            }

            _client = client;
            lock (_snapshotLock)
            {
                _heartbeatExpected = seed;
                _state = GatewayConnectionState.Online;
                _lastError = "";
                _lastUpdateTime = DateTime.Now;
            }

            LogMessage("Ket noi thanh cong Gateway [" + _config.GatewayName + "] " + _config.IpAddress + ":" + _config.Port + " (HB=" + seed + ")", false);
            return true;
        }

        /// <summary>
        /// Thuc hien 1 chu ky kiem tra Heartbeat va doc toan bo cac block thanh ghi.
        /// </summary>
        private bool PollOnce()
        {
            if (_client == null || !_client.Connected)
            {
                MarkOffline("Mat ket noi socket.");
                return false;
            }

            Stopwatch sw = Stopwatch.StartNew();

            if (_config.CheckRegister >= 0)
            {
                int[] hbValues;
                string hbErr;
                bool hbOk = _client.ReadHoldingRegisters(_config.CheckRegister, 1, out hbValues, out hbErr);
                if (!hbOk || hbValues == null || hbValues.Length == 0)
                {
                    MarkOffline("Loi doc Heartbeat (Reg " + _config.CheckRegister + "): " + hbErr);
                    return false;
                }

                if (hbValues[0] != _heartbeatExpected)
                {
                    MarkOffline("Sai Heartbeat (ky vong " + _heartbeatExpected + ", doc duoc " + hbValues[0] + ").");
                    return false;
                }
            }

            int offset = _config.AddressOffset >= 0 ? _config.AddressOffset : 0;

            for (int i = 0; i < _blocks.Count; i++)
            {
                GatewayBlock block = _blocks[i];
                int[] blockValues;
                string readErr;
                bool ok = _client.ReadBlock(block, out blockValues, out readErr);
                if (!ok || blockValues == null)
                {
                    MarkOffline("Loi doc block [" + block.StartAddress + "+" + block.Quantity + "]: " + readErr);
                    return false;
                }

                int destIndex = block.StartAddress + offset;
                if (destIndex >= 0 && destIndex + blockValues.Length <= _registerBuffer.Length)
                {
                    lock (_snapshotLock)
                    {
                        Array.Copy(blockValues, 0, _registerBuffer, destIndex, blockValues.Length);
                    }
                }
            }

            sw.Stop();
            lock (_snapshotLock)
            {
                _state = GatewayConnectionState.Online;
                _lastReadDurationMs = sw.ElapsedMilliseconds;
                _lastUpdateTime = DateTime.Now;
                _lastError = "";
            }

            return true;
        }

        /// <summary>
        /// Danh dau Gateway Offline, dong ket noi va ghi log loi.
        /// </summary>
        private void MarkOffline(string errorMessage)
        {
            DisconnectClient();

            bool shouldLog = false;
            lock (_snapshotLock)
            {
                if (_state != GatewayConnectionState.Offline || _lastError != errorMessage)
                {
                    shouldLog = true;
                }
                _state = GatewayConnectionState.Offline;
                _heartbeatExpected = -1;
                _lastError = errorMessage ?? "";
                _lastUpdateTime = DateTime.Now;
            }

            if (shouldLog)
            {
                LogMessage("Gateway [" + _config.GatewayName + " - " + _config.IpAddress + ":" + _config.Port + "] | " + errorMessage, true);
            }
        }

        /// <summary>
        /// Dong client hien tai an toan.
        /// </summary>
        private void DisconnectClient()
        {
            IGatewayClient client = _client;
            _client = null;
            if (client != null)
            {
                try
                {
                    client.Disconnect();
                    client.Dispose();
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// Tinh thoi gian cho reconnect theo Backoff 2s -> 4s -> 8s.
        /// </summary>
        private static int GetBackoffDelayMs(int attempt)
        {
            if (attempt <= 0)
            {
                return 2000;
            }
            if (attempt == 1)
            {
                return 4000;
            }
            return 8000;
        }

        #endregion

        #region Snapshot va Log

        /// <summary>
        /// Lay anh chup trang thai va mang thanh ghi hien tai cua Gateway.
        /// </summary>
        public GatewaySnapshot GetSnapshot(bool copyRegisters = false)
        {
            lock (_snapshotLock)
            {
                int[] regs = _registerBuffer;
                if (copyRegisters && _registerBuffer != null)
                {
                    regs = new int[_registerBuffer.Length];
                    Array.Copy(_registerBuffer, regs, _registerBuffer.Length);
                }

                GatewaySnapshot snap = new GatewaySnapshot();
                snap.GatewayId = _config.GatewayId;
                snap.GatewayName = _config.GatewayName;
                snap.IpAddress = _config.IpAddress;
                snap.Port = _config.Port;
                snap.State = _state;
                snap.HeartbeatValue = _heartbeatExpected;
                snap.LastReadDurationMs = _lastReadDurationMs;
                snap.LastUpdateTime = _lastUpdateTime;
                snap.LastError = _lastError;
                snap.Registers = regs;
                return snap;
            }
        }

        /// <summary>
        /// Phat su kien cap nhat Snapshot neu co ben lang nghe.
        /// </summary>
        private void NotifySnapshot()
        {
            Action<GatewaySnapshot> handler = _onSnapshotUpdated;
            if (handler != null)
            {
                handler(GetSnapshot(false));
            }
        }

        /// <summary>
        /// Gui thong diep log ra callback logger ben ngoai.
        /// </summary>
        private void LogMessage(string message, bool isError)
        {
            Action<string, bool> log = _logger;
            if (log != null)
            {
                log(message, isError);
            }
        }

        #endregion
    }
}
