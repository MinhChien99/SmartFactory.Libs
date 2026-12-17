using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi dòng Q / iQ-R / L / FX5U qua MC Protocol (SLMP) 3E/4E trên giao thức UDP.
    /// Hỗ trợ cả Binary và ASCII (MC3E, MC4E, MC3E_ASCII, MC4E_ASCII).
    /// </summary>
    public class McProtocolUdpDriver : IPlcDriver
    {
        #region Hằng số & Trường nội bộ

        private const int MaxRetryAttempts = 2;
        private const int SioUdpConnReset = -1744830452; // 0x9800000C (SIO_UDP_CONNRESET trên Windows)

        private readonly object _ioLock = new object();
        private readonly Action<string> _onLog;

        private UdpClient _udpClient;
        private IPEndPoint _remoteEndPoint;
        private bool _connected;
        private ushort _serialNumber = 1;

        private string _ip = "127.0.0.1";
        private int _port = 5000;
        private string _frameOption = "MC3E";
        private McFrameType _frameType = McFrameType.MC3E;
        private McDataCode _dataCode = McDataCode.Binary;
        private int _timeoutMs = 2000;

        #endregion

        #region Thuộc tính Cấu hình & Trạng thái

        /// <summary>
        /// Địa chỉ IP của PLC.
        /// </summary>
        public string IP
        {
            get { return _ip; }
            set { _ip = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim(); }
        }

        /// <summary>
        /// Cổng UDP cấu hình trên PLC.
        /// </summary>
        public int Port
        {
            get { return _port; }
            set { _port = value > 0 ? value : 5000; }
        }

        /// <summary>
        /// Chuỗi cấu hình khung truyền & mã hóa dữ liệu (MC3E, MC4E, MC3E_ASCII, MC4E_ASCII).
        /// </summary>
        public string FrameOption
        {
            get { return _frameOption; }
            set
            {
                _frameOption = string.IsNullOrWhiteSpace(value) ? "MC3E" : value.Trim();
                McProtocolCodec.ParseFrameOption(_frameOption, out _frameType, out _dataCode);
            }
        }

        /// <summary>
        /// Loại khung truyền MC Protocol (MC3E hoặc MC4E).
        /// </summary>
        public McFrameType FrameType
        {
            get { return _frameType; }
            set { _frameType = value; }
        }

        /// <summary>
        /// Chế độ mã hóa dữ liệu (Binary hoặc Ascii).
        /// </summary>
        public McDataCode DataCode
        {
            get { return _dataCode; }
            set { _dataCode = value; }
        }

        /// <summary>
        /// Thời gian chờ phản hồi UDP (ms).
        /// </summary>
        public int TimeoutMs
        {
            get { return _timeoutMs; }
            set { _timeoutMs = value >= 300 ? value : 2000; }
        }

        /// <summary>
        /// Trạng thái kết nối logic của kênh UDP (đã xác thực bằng gói thăm dò và đặt về false khi lỗi/timeout).
        /// </summary>
        public bool Connected
        {
            get { return _connected && _udpClient != null; }
        }

        #endregion

        #region Khởi tạo & Quản lý Kết nối

        /// <summary>
        /// Khởi tạo driver MC Protocol UDP với IP, Port, tùy chọn khung truyền (MC3E/MC4E/MC3E_ASCII/MC4E_ASCII) và Timeout.
        /// </summary>
        public McProtocolUdpDriver(string ip, int port, string frameType = "MC3E", int timeoutMs = 2000, Action<string> onLog = null)
        {
            IP = ip;
            Port = port;
            FrameOption = frameType;
            TimeoutMs = timeoutMs;
            _onLog = onLog;
        }

        /// <summary>
        /// Mở socket UDP (không khóa cứng source port) và gửi lệnh Batch Read chuẩn (0x0401) để xác nhận PLC đang phản hồi.
        /// </summary>
        public bool Connect()
        {
            lock (_ioLock)
            {
                CloseSocketInternal();

                try
                {
                    IPAddress address = ResolveIpAddress(_ip);
                    if (address == null)
                    {
                        WriteLog("Không thể phân giải địa chỉ IP PLC: " + _ip);
                        return false;
                    }

                    _remoteEndPoint = new IPEndPoint(address, _port);
                    _udpClient = new UdpClient(address.AddressFamily);
                    _udpClient.Client.SendTimeout = _timeoutMs;
                    _udpClient.Client.ReceiveTimeout = _timeoutMs;

                    // Tắt lỗi giả ICMP Port Unreachable (10054) trên Windows Socket khi PLC khởi động lại cổng UDP.
                    DisableUdpConnReset(_udpClient.Client);

                    bool probeOk = ProbeConnectionInternal();
                    if (probeOk)
                    {
                        _connected = true;
                        return true;
                    }

                    WriteLog("Không nhận được phản hồi MC UDP từ " + _ip + ":" + _port
                        + " (" + _frameOption + "). Kiểm tra: kết nối mạng/ping, mở port UDP trên PLC, hoặc chế độ Binary/ASCII.");
                    CloseSocketInternal();
                    return false;
                }
                catch (Exception ex)
                {
                    WriteLog("Lỗi kết nối MC UDP (" + _ip + ":" + _port + "): " + ex.Message);
                    CloseSocketInternal();
                    return false;
                }
            }
        }

        /// <summary>
        /// Đóng socket UDP và đặt trạng thái kết nối về Offline.
        /// </summary>
        public void Disconnect()
        {
            lock (_ioLock)
            {
                CloseSocketInternal();
            }
        }

        /// <summary>
        /// Giải phóng nội bộ UdpClient an toàn.
        /// </summary>
        private void CloseSocketInternal()
        {
            _connected = false;
            if (_udpClient != null)
            {
                try
                {
                    _udpClient.Close();
                }
                catch
                {
                }
                try
                {
                    _udpClient.Dispose();
                }
                catch
                {
                }
                _udpClient = null;
            }
        }

        /// <summary>
        /// Tắt cờ SIO_UDP_CONNRESET trên Windows để tránh lỗi SocketException 10054 khi nhận gói ICMP Unreachable.
        /// </summary>
        private static void DisableUdpConnReset(Socket socket)
        {
            if (socket == null)
            {
                return;
            }
            try
            {
                byte[] optionInValue = new byte[4];
                socket.IOControl(SioUdpConnReset, optionInValue, null);
            }
            catch
            {
            }
        }

        /// <summary>
        /// Phân giải chuỗi IP hoặc Hostname sang IPAddress (ưu tiên IPv4).
        /// </summary>
        private static IPAddress ResolveIpAddress(string hostOrIp)
        {
            IPAddress parsed;
            if (IPAddress.TryParse(hostOrIp, out parsed))
            {
                return parsed;
            }

            IPAddress[] addresses = Dns.GetHostAddresses(hostOrIp);
            for (int i = 0; i < addresses.Length; i++)
            {
                if (addresses[i].AddressFamily == AddressFamily.InterNetwork)
                {
                    return addresses[i];
                }
            }
            if (addresses.Length > 0)
            {
                return addresses[0];
            }
            return null;
        }

        /// <summary>
        /// Thăm dò kết nối thực tế bằng lệnh chuẩn Mitsubishi Batch Read (0x0401) đọc D0 (fallback M0).
        /// Hễ nhận được khung phản hồi MC hợp lệ từ PLC (kể cả mã lỗi địa chỉ) là xác nhận kết nối thành công.
        /// </summary>
        private bool ProbeConnectionInternal()
        {
            ushort cpuTimer = McProtocolCodec.ComputeCpuTimerUnits(_timeoutMs);
            int endCode;
            byte[] payload;

            // Thử đọc 1 word D0 (hỗ trợ 100% trên mọi dòng Q / L / iQ-R / FX5U).
            bool received = ExecuteFrameInternal(
                delegate (ushort serial)
                {
                    return McProtocolCodec.BuildBatchReadFrame(_frameType, _dataCode, serial, cpuTimer, McProtocolCodec.McDeviceCode.D, 0, 1, false);
                },
                1,
                out endCode,
                out payload);

            if (received)
            {
                return true;
            }

            // Fallback đọc 1 bit M0 nếu lần đầu bị mất gói.
            received = ExecuteFrameInternal(
                delegate (ushort serial)
                {
                    return McProtocolCodec.BuildBatchReadFrame(_frameType, _dataCode, serial, cpuTimer, McProtocolCodec.McDeviceCode.M, 0, 1, true);
                },
                1,
                out endCode,
                out payload);

            return received;
        }

        #endregion

        #region Triển khai IPlcDriver — Đọc / Ghi Bit

        /// <summary>
        /// Đọc giá trị 1 Bit từ thanh ghi PLC.
        /// </summary>
        public int GetSingleBit(string register, out bool value)
        {
            value = false;
            bool[] bits;
            int rc = GetMultiBit(register, 1, out bits);
            if (rc == 0 && bits != null && bits.Length > 0)
            {
                value = bits[0];
            }
            return rc;
        }

        /// <summary>
        /// Đọc liên tiếp nhiều Bit từ thanh ghi PLC.
        /// </summary>
        public int GetMultiBit(string register, int length, out bool[] values)
        {
            values = new bool[length > 0 ? length : 0];
            if (length <= 0)
            {
                return 0;
            }

            lock (_ioLock)
            {
                if (!Connected)
                {
                    return 2;
                }

                try
                {
                    McProtocolCodec.McDeviceCode deviceCode;
                    int address;
                    if (!McProtocolCodec.TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ Bit không hợp lệ: " + register);
                        return 4;
                    }

                    ushort cpuTimer = McProtocolCodec.ComputeCpuTimerUnits(_timeoutMs);
                    int endCode;
                    byte[] payload;
                    bool received = ExecuteFrameInternal(
                        delegate (ushort serial)
                        {
                            return McProtocolCodec.BuildBatchReadFrame(_frameType, _dataCode, serial, cpuTimer, deviceCode, address, length, true);
                        },
                        MaxRetryAttempts,
                        out endCode,
                        out payload);

                    if (!received)
                    {
                        _connected = false;
                        return 3;
                    }
                    if (endCode != 0)
                    {
                        WriteLog("PLC trả mã lỗi đọc Bit (" + register + "): 0x" + endCode.ToString("X4"));
                        return 1;
                    }

                    if (!McProtocolCodec.TryDecodeBits(payload, _dataCode, length, values))
                    {
                        return 1;
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    WriteLog("Lỗi GetMultiBit(" + register + "): " + ex.Message);
                    _connected = false;
                    return 3;
                }
            }
        }

        /// <summary>
        /// Ghi giá trị 1 Bit xuống thanh ghi PLC.
        /// </summary>
        public int SetSingleBit(string register, bool value)
        {
            lock (_ioLock)
            {
                if (!Connected)
                {
                    return 2;
                }

                try
                {
                    McProtocolCodec.McDeviceCode deviceCode;
                    int address;
                    if (!McProtocolCodec.TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ Bit không hợp lệ: " + register);
                        return 4;
                    }

                    bool[] bits = new bool[1];
                    bits[0] = value;
                    ushort cpuTimer = McProtocolCodec.ComputeCpuTimerUnits(_timeoutMs);
                    int endCode;
                    byte[] payload;
                    bool received = ExecuteFrameInternal(
                        delegate (ushort serial)
                        {
                            return McProtocolCodec.BuildBatchWriteBitsFrame(_frameType, _dataCode, serial, cpuTimer, deviceCode, address, bits);
                        },
                        MaxRetryAttempts,
                        out endCode,
                        out payload);

                    if (!received)
                    {
                        _connected = false;
                        return 3;
                    }
                    if (endCode != 0)
                    {
                        WriteLog("PLC trả mã lỗi ghi Bit (" + register + "): 0x" + endCode.ToString("X4"));
                        return 1;
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    WriteLog("Lỗi SetSingleBit(" + register + "): " + ex.Message);
                    _connected = false;
                    return 3;
                }
            }
        }

        #endregion

        #region Triển khai IPlcDriver — Đọc / Ghi Thanh ghi Số & Chuỗi

        /// <summary>
        /// Đọc 1 thanh ghi số nguyên 16-bit (Int16) từ PLC.
        /// </summary>
        public int GetSingleRegister_Int16(string register, out int value)
        {
            value = 0;
            int[] words;
            int rc = GetMultiRegister_Int16(register, 1, out words);
            if (rc == 0 && words != null && words.Length > 0)
            {
                value = words[0];
            }
            return rc;
        }

        /// <summary>
        /// Đọc 1 thanh ghi số nguyên 32-bit (Int32 — 2 word liên tiếp) từ PLC.
        /// </summary>
        public int GetSingleRegister_Int32(string register, out int value)
        {
            value = 0;
            int[] words;
            int rc = GetMultiRegister_Int16(register, 2, out words);
            if (rc != 0 || words == null || words.Length < 2)
            {
                return rc == 0 ? 1 : rc;
            }

            byte[] lowBytes = BitConverter.GetBytes((short)words[0]);
            byte[] highBytes = BitConverter.GetBytes((short)words[1]);
            byte[] combined = new byte[4];
            combined[0] = lowBytes[0];
            combined[1] = lowBytes[1];
            combined[2] = highBytes[0];
            combined[3] = highBytes[1];
            value = BitConverter.ToInt32(combined, 0);
            return 0;
        }

        /// <summary>
        /// Đọc khối nhiều thanh ghi Int16 liên tiếp từ PLC.
        /// </summary>
        public int GetMultiRegister_Int16(string register, int length, out int[] values)
        {
            values = new int[length > 0 ? length : 0];
            if (length <= 0)
            {
                return 0;
            }

            lock (_ioLock)
            {
                if (!Connected)
                {
                    return 2;
                }

                try
                {
                    McProtocolCodec.McDeviceCode deviceCode;
                    int address;
                    if (!McProtocolCodec.TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ thanh ghi không hợp lệ: " + register);
                        return 4;
                    }

                    ushort cpuTimer = McProtocolCodec.ComputeCpuTimerUnits(_timeoutMs);
                    int endCode;
                    byte[] payload;
                    bool received = ExecuteFrameInternal(
                        delegate (ushort serial)
                        {
                            return McProtocolCodec.BuildBatchReadFrame(_frameType, _dataCode, serial, cpuTimer, deviceCode, address, length, false);
                        },
                        MaxRetryAttempts,
                        out endCode,
                        out payload);

                    if (!received)
                    {
                        _connected = false;
                        return 3;
                    }
                    if (endCode != 0)
                    {
                        WriteLog("PLC trả mã lỗi đọc Word (" + register + "): 0x" + endCode.ToString("X4"));
                        return 1;
                    }

                    if (!McProtocolCodec.TryDecodeWords(payload, _dataCode, length, values))
                    {
                        return 1;
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    WriteLog("Lỗi GetMultiRegister_Int16(" + register + "): " + ex.Message);
                    _connected = false;
                    return 3;
                }
            }
        }

        /// <summary>
        /// Ghi 1 thanh ghi số nguyên 16-bit (Int16) xuống PLC.
        /// </summary>
        public int SetSingleRegister_Int16(string register, short value)
        {
            int[] data = new int[1];
            data[0] = value;
            return SetMultiRegister_Int16(register, data);
        }

        /// <summary>
        /// Ghi khối nhiều thanh ghi Int16 liên tiếp xuống PLC.
        /// </summary>
        public int SetMultiRegister_Int16(string register, int[] values)
        {
            if (values == null || values.Length == 0)
            {
                return 0;
            }

            lock (_ioLock)
            {
                if (!Connected)
                {
                    return 2;
                }

                try
                {
                    McProtocolCodec.McDeviceCode deviceCode;
                    int address;
                    if (!McProtocolCodec.TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ thanh ghi không hợp lệ: " + register);
                        return 4;
                    }

                    ushort cpuTimer = McProtocolCodec.ComputeCpuTimerUnits(_timeoutMs);
                    int endCode;
                    byte[] payload;
                    bool received = ExecuteFrameInternal(
                        delegate (ushort serial)
                        {
                            return McProtocolCodec.BuildBatchWriteWordsFrame(_frameType, _dataCode, serial, cpuTimer, deviceCode, address, values);
                        },
                        MaxRetryAttempts,
                        out endCode,
                        out payload);

                    if (!received)
                    {
                        _connected = false;
                        return 3;
                    }
                    if (endCode != 0)
                    {
                        WriteLog("PLC trả mã lỗi ghi Word (" + register + "): 0x" + endCode.ToString("X4"));
                        return 1;
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    WriteLog("Lỗi SetMultiRegister_Int16(" + register + "): " + ex.Message);
                    _connected = false;
                    return 3;
                }
            }
        }

        /// <summary>
        /// Đọc chuỗi ký tự ASCII từ khối thanh ghi Word liên tiếp trên PLC.
        /// </summary>
        public int GetRegister_String(string register, int length, out string value)
        {
            value = "";
            if (length <= 0)
            {
                return 0;
            }

            int wordCount = (length % 2 == 0) ? (length / 2) : (length / 2 + 1);
            int[] words;
            int rc = GetMultiRegister_Int16(register, wordCount, out words);
            if (rc != 0)
            {
                return rc;
            }

            byte[] rawBytes = new byte[wordCount * 2];
            for (int i = 0; i < wordCount; i++)
            {
                byte[] wb = BitConverter.GetBytes((short)words[i]);
                rawBytes[i * 2] = wb[0];
                rawBytes[i * 2 + 1] = wb[1];
            }

            string decoded = Encoding.Default.GetString(rawBytes);
            if (decoded.Length > length)
            {
                decoded = decoded.Substring(0, length);
            }
            value = decoded;
            return 0;
        }

        /// <summary>
        /// Ghi chuỗi ký tự ASCII xuống khối thanh ghi Word liên tiếp trên PLC.
        /// </summary>
        public int SetRegister_String(string register, string value)
        {
            string text = value ?? "";
            if (text.Length == 0)
            {
                return 0;
            }

            byte[] rawBytes = Encoding.Default.GetBytes(text);
            int wordCount = (rawBytes.Length % 2 == 0) ? (rawBytes.Length / 2) : (rawBytes.Length / 2 + 1);
            int[] words = new int[wordCount];

            for (int i = 0; i < wordCount; i++)
            {
                byte low = rawBytes[i * 2];
                byte high = (i * 2 + 1 < rawBytes.Length) ? rawBytes[i * 2 + 1] : (byte)0;
                words[i] = (short)(low | (high << 8));
            }

            return SetMultiRegister_Int16(register, words);
        }

        #endregion

        #region Truyền nhận Datagram UDP & Log

        /// <summary>
        /// Gửi khung lệnh qua UDP tới _remoteEndPoint và chờ nhận gói phản hồi hợp lệ từ đúng IP của PLC.
        /// </summary>
        private bool ExecuteFrameInternal(Func<ushort, byte[]> frameBuilder, int maxAttempts, out int endCode, out byte[] payload)
        {
            endCode = -1;
            payload = null;

            if (_udpClient == null || _remoteEndPoint == null)
            {
                return false;
            }

            int attempts = maxAttempts < 1 ? 1 : maxAttempts;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                try
                {
                    DrainPendingPacketsInternal();

                    ushort serialNo = NextSerialNumber();
                    byte[] requestBytes = frameBuilder(serialNo);
                    _udpClient.Send(requestBytes, requestBytes.Length, _remoteEndPoint);

                    Stopwatch sw = Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < _timeoutMs)
                    {
                        int remainingMs = _timeoutMs - (int)sw.ElapsedMilliseconds;
                        if (remainingMs <= 0)
                        {
                            break;
                        }
                        _udpClient.Client.ReceiveTimeout = remainingMs;

                        IPEndPoint senderEp = new IPEndPoint(IPAddress.Any, 0);
                        byte[] responseBytes = _udpClient.Receive(ref senderEp);

                        // Lọc theo IP PLC (không khóa cứng source port phòng trường hợp PLC/switch trả về từ port khác).
                        if (senderEp == null || !senderEp.Address.Equals(_remoteEndPoint.Address))
                        {
                            continue;
                        }

                        if (McProtocolCodec.TryParseResponse(responseBytes, _frameType, _dataCode, serialNo, out endCode, out payload))
                        {
                            return true;
                        }
                    }
                }
                catch (SocketException ex)
                {
                    if (attempt == attempts - 1)
                    {
                        WriteLog("UDP timeout/socket error (" + _ip + ":" + _port + "): " + ex.Message);
                        return false;
                    }
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Xả sạch các gói UDP tồn đọng trong buffer trước khi gửi yêu cầu mới để tránh đọc nhầm gói trễ.
        /// </summary>
        private void DrainPendingPacketsInternal()
        {
            if (_udpClient == null || _udpClient.Client == null)
            {
                return;
            }

            int guard = 0;
            while (_udpClient.Available > 0 && guard < 16)
            {
                IPEndPoint dummy = new IPEndPoint(IPAddress.Any, 0);
                _udpClient.Receive(ref dummy);
                guard++;
            }
        }

        /// <summary>
        /// Sinh số thứ tự gói tin tăng dần dùng cho khung truyền MC4E.
        /// </summary>
        private ushort NextSerialNumber()
        {
            _serialNumber++;
            if (_serialNumber == 0)
            {
                _serialNumber = 1;
            }
            return _serialNumber;
        }

        /// <summary>
        /// Ghi log nội bộ qua callback nếu có đăng ký.
        /// </summary>
        private void WriteLog(string message)
        {
            if (_onLog != null && !string.IsNullOrWhiteSpace(message))
            {
                _onLog("[MC_UDP] " + message);
            }
        }

        #endregion
    }
}
