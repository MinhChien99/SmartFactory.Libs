using SmartFactory.Gateway.Drivers;
using SmartFactory.Gateway.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace SmartFactory.Gateway.Core
{
    /// <summary>
    /// Bo dieu phoi da Modbus Gateway: quan ly tap GatewayWorker doc lap,
    /// cung cap Snapshot tong hop va ham TestConnectionAsync cho man hinh Cai dat.
    /// </summary>
    public class GatewayManager : IDisposable
    {
        #region Truong du lieu va Su kien

        private readonly ConcurrentDictionary<int, GatewayWorker> _workers = new ConcurrentDictionary<int, GatewayWorker>();
        private readonly object _lifecycleLock = new object();
        private Action<string, bool> _logger;

        public event Action<GatewaySnapshot> SnapshotUpdated;

        #endregion

        #region Khoi tao va Cau hinh

        /// <summary>
        /// Khoi tao GatewayManager voi callback ghi log tuy chon.
        /// </summary>
        public GatewayManager(Action<string, bool> logger = null)
        {
            _logger = logger;
        }

        /// <summary>
        /// Cap nhat ham ghi log cho GatewayManager.
        /// </summary>
        public void SetLogger(Action<string, bool> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Nap danh sach cau hinh Gateway moi (dung cac worker cu neu dang chay).
        /// </summary>
        public void LoadGateways(IEnumerable<GatewayConfig> configs)
        {
            lock (_lifecycleLock)
            {
                StopAllInternal();
                _workers.Clear();

                if (configs == null)
                {
                    return;
                }

                foreach (GatewayConfig cfg in configs)
                {
                    if (cfg == null)
                    {
                        continue;
                    }

                    GatewayWorker worker = new GatewayWorker(cfg, HandleWorkerSnapshotUpdated, _logger);
                    _workers[cfg.GatewayId] = worker;
                }
            }
        }

        /// <summary>
        /// Khoi dong tat ca cac GatewayWorker (lech pha nhe 20ms tranh nghẽn mang cung luc).
        /// </summary>
        public void StartAll()
        {
            lock (_lifecycleLock)
            {
                int index = 0;
                foreach (GatewayWorker worker in _workers.Values)
                {
                    worker.Start();
                    index++;
                }
            }
        }

        /// <summary>
        /// Dung toan bo cac GatewayWorker va dong sach socket.
        /// </summary>
        public void StopAll()
        {
            lock (_lifecycleLock)
            {
                StopAllInternal();
            }
        }

        /// <summary>
        /// Dung song song tat ca worker ben trong vung khoa.
        /// </summary>
        private void StopAllInternal()
        {
            List<GatewayWorker> list = new List<GatewayWorker>(_workers.Values);
            Parallel.ForEach(list, worker =>
            {
                try
                {
                    worker.Stop();
                }
                catch
                {
                }
            });
        }

        /// <summary>
        /// Giai phong toan bo tai nguyen GatewayManager.
        /// </summary>
        public void Dispose()
        {
            StopAll();
            _workers.Clear();
        }

        #endregion

        #region Truy van Snapshot va Du lieu

        /// <summary>
        /// Lay danh sach GatewayId dang duoc quan ly.
        /// </summary>
        public List<int> GetGatewayIds()
        {
            List<int> ids = new List<int>(_workers.Keys);
            ids.Sort();
            return ids;
        }

        /// <summary>
        /// Lay Snapshot cua mot Gateway theo GatewayId.
        /// </summary>
        public bool TryGetSnapshot(int gatewayId, out GatewaySnapshot snapshot, bool copyRegisters = false)
        {
            snapshot = null;
            GatewayWorker worker;
            if (!_workers.TryGetValue(gatewayId, out worker))
            {
                return false;
            }

            snapshot = worker.GetSnapshot(copyRegisters);
            return true;
        }

        /// <summary>
        /// Lay Snapshot cua tat ca cac Gateway dang quan ly.
        /// </summary>
        public List<GatewaySnapshot> GetAllSnapshots(bool copyRegisters = false)
        {
            List<GatewaySnapshot> result = new List<GatewaySnapshot>();
            List<int> ids = GetGatewayIds();
            for (int i = 0; i < ids.Count; i++)
            {
                GatewayWorker worker;
                if (_workers.TryGetValue(ids[i], out worker))
                {
                    result.Add(worker.GetSnapshot(copyRegisters));
                }
            }
            return result;
        }

        /// <summary>
        /// Doc nhanh 1 gia tri thanh ghi tu Gateway dang Online.
        /// </summary>
        public bool TryReadCachedRegister(int gatewayId, int registerIndex, out int value)
        {
            value = 0;
            GatewaySnapshot snap;
            if (!TryGetSnapshot(gatewayId, out snap, false))
            {
                return false;
            }
            if (!snap.IsOnline)
            {
                return false;
            }
            return snap.TryGetRegister(registerIndex, out value);
        }

        /// <summary>
        /// Chuyen tiep su kien SnapshotUpdated tu tung GatewayWorker.
        /// </summary>
        private void HandleWorkerSnapshotUpdated(GatewaySnapshot snapshot)
        {
            Action<GatewaySnapshot> handler = SnapshotUpdated;
            if (handler != null)
            {
                handler(snapshot);
            }
        }

        #endregion

        #region Kiem tra ket noi doc lap (Test Connection)

        /// <summary>
        /// Kiem tra ket noi va doc thu Heartbeat/1 thanh ghi toi mot Gateway (dung cho man hinh Cai dat).
        /// </summary>
        public static Task<GatewayTestResult> TestConnectionAsync(GatewayConfig config)
        {
            return Task.Run(() => TestConnectionInternal(config));
        }

        /// <summary>
        /// Thuc thi dong bo viec kiem tra ket noi TCP va Heartbeat toi Gateway.
        /// </summary>
        private static GatewayTestResult TestConnectionInternal(GatewayConfig config)
        {
            GatewayTestResult result = new GatewayTestResult();
            if (config == null || string.IsNullOrWhiteSpace(config.IpAddress))
            {
                result.IsSuccess = false;
                result.Message = "Cau hinh IP Gateway khong hop le.";
                return result;
            }

            Stopwatch sw = Stopwatch.StartNew();
            using (ModbusTcpGatewayClient client = new ModbusTcpGatewayClient(
                config.IpAddress,
                config.Port,
                config.SlaveId,
                config.TimeoutMs > 0 ? config.TimeoutMs : 2000))
            {
                if (!client.Connect())
                {
                    sw.Stop();
                    result.IsSuccess = false;
                    result.ElapsedMs = sw.ElapsedMilliseconds;
                    result.Message = "Khong the ket noi TCP toi " + config.IpAddress + ":" + config.Port;
                    return result;
                }

                string err;
                int[] readValues;
                int testAddr = config.CheckRegister >= 0 ? config.CheckRegister : config.StartRegister;
                bool readOk = client.ReadHoldingRegisters(testAddr, 1, out readValues, out err);
                sw.Stop();

                result.ElapsedMs = sw.ElapsedMilliseconds;
                if (!readOk || readValues == null || readValues.Length == 0)
                {
                    result.IsSuccess = false;
                    result.Message = "Ket noi TCP OK nhung doc thanh ghi " + testAddr + " that bai: " + err;
                    return result;
                }

                result.IsSuccess = true;
                result.HeartbeatValue = readValues[0];
                result.Message = "Ket noi thanh cong (" + result.ElapsedMs + " ms) | Reg " + testAddr + " = " + readValues[0];
                return result;
            }
        }

        #endregion
    }
}
