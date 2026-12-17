using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi dòng Q / iQ-R / L / FX5U qua MC Protocol (SLMP) 3E/4E trên giao thức TCP/IP.
    /// Chuẩn hóa đọc TCP theo đúng chiều dài gói (chống cắt mảnh stream), hỗ trợ cả Binary và ASCII (MC3E, MC4E, MC3E_ASCII, MC4E_ASCII).
    /// </summary>
    public class McProtocolDriver : IPlcDriver
    {
        #region Trường nội bộ & Thuộc tính

        private const int MaxResponseBodyLength = 65536;

        private readonly object _ioLock = new object();
        private readonly Action<string> _onLog;

        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private bool _connected;
        private ushort _serialNumber = 1;

        private string _ip = "127.0.0.1";
        private int _port = 5000;
        private string _frameTypeText = "MC3E";
        private McFrameType _frameType = McFrameType.MC3E;
        private McDataCode _dataCode = McDataCode.Binary;
        private int _timeoutMs = 2000;

        /// <summary>
        /// Địa chỉ IP của PLC.
        /// </summary>
        public string IP
        {
            get { return _ip; }
            set { _ip = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim(); }
        }

        /// <summary>
        /// Cổng TCP cấu hình trên PLC.
        /// </summary>
        public int Port
        {
            get { return _port; }
            set { _port = value > 0 ? value : 5000; }
        }

        /// <summary>
        /// Chuỗi cấu hình khung truyền & mã hóa dữ liệu (MC3E, MC4E, MC3E_ASCII, MC4E_ASCII).
        /// </summary>
        public string FrameType
        {
            get { return _frameTypeText; }
            set
            {
                _frameTypeText = string.IsNullOrWhiteSpace(value) ? "MC3E" : value.Trim();
                McProtocolCodec.ParseFrameOption(_frameTypeText, out _frameType, out _dataCode);
            }
        }

        /// <summary>
        /// Thời gian chờ kết nối và nhận phản hồi TCP (ms).
        /// </summary>
        public int TimeoutMs
        {
            get { return _timeoutMs; }
            set { _timeoutMs = value >= 300 ? value : 2000; }
        }

        /// <summary>
        /// Kiểm tra trạng thái kết nối thực tế của socket TCP (kèm kiểm tra Poll phát hiện PLC ngắt kết nối).
        /// </summary>
        public bool Connected
        {
            get
            {
                try
                {
                    if (!_connected || _tcpClient == null || _tcpClient.Client == null || !_tcpClient.Connected)
                    {
                        return false;
                    }
                    if (_tcpClient.Client.Poll(0, SelectMode.SelectRead) && _tcpClient.Client.Available == 0)
                    {
                        return false;
                    }
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        #endregion

        #region Khởi tạo & Quản lý Kết nối

        /// <summary>
        /// Khởi tạo driver MC Protocol TCP mặc định (khung MC3E Binary, timeout 2000ms).
        /// </summary>
        public McProtocolDriver(string ip, int port)
            : this(ip, port, "MC3E", 2000, null)
        {
        }

        /// <summary>
        /// Khởi tạo driver MC Protocol TCP với khung truyền (MC3E/MC4E/MC3E_ASCII/MC4E_ASCII) và thời gian chờ tùy chỉnh.
        /// </summary>
        public McProtocolDriver(string ip, int port, string frameType, int timeoutMs)
            : this(ip, port, frameType, timeoutMs, null)
        {
        }

        /// <summary>
        /// Khởi tạo driver MC Protocol TCP đầy đủ kèm callback ghi log.
        /// </summary>
        public McProtocolDriver(string ip, int port, string frameType, int timeoutMs, Action<string> onLog)
        {
            IP = ip;
            Port = port;
            FrameType = frameType;
            TimeoutMs = timeoutMs;
            _onLog = onLog;
        }

        /// <summary>
        /// Thiết lập kết nối TCP tới PLC Mitsubishi với timeout chuẩn, TCP_NODELAY, KeepAlive và đóng socket sạch khi lỗi.
        /// </summary>
        public bool Connect()
        {
            lock (_ioLock)
            {
                CloseSocketInternal();

                TcpClient client = null;
                try
                {
                    IPAddress address = ResolveIpAddress(_ip);
                    if (address == null)
                    {
                        WriteLog("Không thể phân giải địa chỉ IP PLC: " + _ip);
                        return false;
                    }

                    client = new TcpClient(address.AddressFamily);
                    client.NoDelay = true;
                    client.SendTimeout = _timeoutMs;
                    client.ReceiveTimeout = _timeoutMs;
                    ConfigureKeepAlive(client.Client);

                    IAsyncResult ar = client.BeginConnect(address, _port, null, null);
                    bool signaled = ar.AsyncWaitHandle.WaitOne(_timeoutMs, false);
                    if (!signaled)
                    {
                        SafeDisposeTcpClient(client);
                        WriteLog("TCP connect timeout (" + _ip + ":" + _port + ", " + _timeoutMs + "ms).");
                        return false;
                    }

                    client.EndConnect(ar);
                    if (!client.Connected)
                    {
                        SafeDisposeTcpClient(client);
                        return false;
                    }

                    _tcpClient = client;
                    _stream = _tcpClient.GetStream();
                    _stream.ReadTimeout = _timeoutMs;
                    _stream.WriteTimeout = _timeoutMs;
                    _connected = true;
                    return true;
                }
                catch (Exception ex)
                {
                    SafeDisposeTcpClient(client);
                    WriteLog("Lỗi kết nối MC TCP (" + _ip + ":" + _port + "): " + ex.Message);
                    CloseSocketInternal();
                    return false;
                }
            }
        }

        /// <summary>
        /// Ngắt kết nối TCP và giải phóng tài nguyên socket sạch sẽ.
        /// </summary>
        public void Disconnect()
        {
            lock (_ioLock)
            {
                CloseSocketInternal();
            }
        }

        /// <summary>
        /// Đóng và giải phóng nội bộ NetworkStream và TcpClient.
        /// </summary>
        private void CloseSocketInternal()
        {
            _connected = false;
            if (_stream != null)
            {
                try
                {
                    _stream.Close();
                }
                catch
                {
                }
                try
                {
                    _stream.Dispose();
                }
                catch
                {
                }
                _stream = null;
            }
            if (_tcpClient != null)
            {
                SafeDisposeTcpClient(_tcpClient);
                _tcpClient = null;
            }
        }

        /// <summary>
        /// Đóng an toàn một thể hiện TcpClient tránh rò rỉ socket.
        /// </summary>
        private static void SafeDisposeTcpClient(TcpClient client)
        {
            if (client == null)
            {
                return;
            }
            try
            {
                client.Close();
            }
            catch
            {
            }
            try
            {
                client.Dispose();
            }
            catch
            {
            }
        }

        /// <summary>
        /// Cấu hình TCP KeepAlive ở tầng hệ điều hành (5s idle, 2s probe) để sớm phát hiện đứt dây mạng.
        /// </summary>
        private static void ConfigureKeepAlive(Socket socket)
        {
            if (socket == null)
            {
                return;
            }
            try
            {
                byte[] keepAlive = new byte[12];
                Buffer.BlockCopy(BitConverter.GetBytes(1U), 0, keepAlive, 0, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(5000U), 0, keepAlive, 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(2000U), 0, keepAlive, 8, 4);
                socket.IOControl(IOControlCode.KeepAliveValues, keepAlive, null);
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
                if (!Connected || _stream == null)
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
                    ushort serialNo = NextSerialNumber();
                    byte[] req = McProtocolCodec.BuildBatchReadFrame(_frameType, _dataCode, serialNo, cpuTimer, deviceCode, address, length, true);

                    int endCode;
                    byte[] payload;
                    if (!ExecuteTcpFrameInternal(req, serialNo, out endCode, out payload))
                    {
                        CloseSocketInternal();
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
                    CloseSocketInternal();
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
                if (!Connected || _stream == null)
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
                    ushort serialNo = NextSerialNumber();
                    byte[] req = McProtocolCodec.BuildBatchWriteBitsFrame(_frameType, _dataCode, serialNo, cpuTimer, deviceCode, address, bits);

                    int endCode;
                    byte[] payload;
                    if (!ExecuteTcpFrameInternal(req, serialNo, out endCode, out payload))
                    {
                        CloseSocketInternal();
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
                    CloseSocketInternal();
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
                if (!Connected || _stream == null)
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
                    ushort serialNo = NextSerialNumber();
                    byte[] req = McProtocolCodec.BuildBatchReadFrame(_frameType, _dataCode, serialNo, cpuTimer, deviceCode, address, length, false);

                    int endCode;
                    byte[] payload;
                    if (!ExecuteTcpFrameInternal(req, serialNo, out endCode, out payload))
                    {
                        CloseSocketInternal();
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
                    CloseSocketInternal();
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
                if (!Connected || _stream == null)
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
                    ushort serialNo = NextSerialNumber();
                    byte[] req = McProtocolCodec.BuildBatchWriteWordsFrame(_frameType, _dataCode, serialNo, cpuTimer, deviceCode, address, values);

                    int endCode;
                    byte[] payload;
                    if (!ExecuteTcpFrameInternal(req, serialNo, out endCode, out payload))
                    {
                        CloseSocketInternal();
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
                    CloseSocketInternal();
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

        #region Truyền nhận Stream TCP theo Đúng Chiều dài Gói (Chống Cắt mảnh)

        /// <summary>
        /// Gửi khung lệnh qua TCP, đọc đủ Header + Body theo trường Response Data Length để chống cắt mảnh TCP.
        /// </summary>
        private bool ExecuteTcpFrameInternal(byte[] requestBytes, ushort serialNo, out int endCode, out byte[] payload)
        {
            endCode = -1;
            payload = null;

            if (_stream == null)
            {
                return false;
            }

            try
            {
                DrainStreamBufferInternal();

                _stream.Write(requestBytes, 0, requestBytes.Length);
                _stream.Flush();

                int headerLen = McProtocolCodec.GetResponseHeaderLength(_frameType, _dataCode);
                byte[] header = new byte[headerLen];
                if (!ReadExactInternal(_stream, header, 0, headerLen))
                {
                    return false;
                }

                int bodyLen;
                if (!McProtocolCodec.TryReadResponseDataLength(header, _frameType, _dataCode, out bodyLen))
                {
                    WriteLog("TCP nhận header không hợp lệ (" + _frameTypeText + "). Kiểm tra khớp chế độ Binary/ASCII trên PLC.");
                    return false;
                }
                if (bodyLen <= 0 || bodyLen > MaxResponseBodyLength)
                {
                    WriteLog("TCP nhận độ dài gói bất thường: " + bodyLen);
                    return false;
                }

                byte[] fullResponse = new byte[headerLen + bodyLen];
                Buffer.BlockCopy(header, 0, fullResponse, 0, headerLen);
                if (!ReadExactInternal(_stream, fullResponse, headerLen, bodyLen))
                {
                    return false;
                }

                return McProtocolCodec.TryParseResponse(fullResponse, _frameType, _dataCode, serialNo, out endCode, out payload);
            }
            catch (IOException ex)
            {
                WriteLog("TCP IO/Timeout error (" + _ip + ":" + _port + "): " + ex.Message);
                return false;
            }
            catch (SocketException ex)
            {
                WriteLog("TCP Socket error (" + _ip + ":" + _port + "): " + ex.Message);
                return false;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        /// <summary>
        /// Đọc chính xác đủ số byte yêu cầu từ NetworkStream (không thoát sớm khi gói TCP bị chia mảnh).
        /// </summary>
        private static bool ReadExactInternal(NetworkStream stream, byte[] buffer, int offset, int count)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = stream.Read(buffer, offset + totalRead, count - totalRead);
                if (read <= 0)
                {
                    return false;
                }
                totalRead += read;
            }
            return true;
        }

        /// <summary>
        /// Xả sạch dữ liệu dư thừa còn tồn trong NetworkStream trước khi gửi gói yêu cầu mới.
        /// </summary>
        private void DrainStreamBufferInternal()
        {
            if (_stream == null || !_stream.DataAvailable)
            {
                return;
            }

            byte[] junk = new byte[256];
            int guard = 0;
            while (_stream.DataAvailable && guard < 16)
            {
                int n = _stream.Read(junk, 0, junk.Length);
                if (n <= 0)
                {
                    break;
                }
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
                _onLog("[MC_TCP] " + message);
            }
        }

        #endregion
    }
}
