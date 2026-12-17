using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi dòng Q / iQ-R / L / FX5U qua MC Protocol Binary 3E/4E trên giao thức UDP.
    /// </summary>
    public class McProtocolUdpDriver : IPlcDriver
    {
        #region Hằng số & Enum Thiết bị MC Protocol

        private const uint CmdBatchRead = 0x0401U;
        private const uint CmdBatchWrite = 0x1401U;
        private const uint CmdSelfTest = 0x0619U;

        private const uint SubCmdWord = 0x0000U;
        private const uint SubCmdBit = 0x0001U;

        private const int MaxRetryAttempts = 2;

        /// <summary>
        /// Khung truyền MC Protocol hỗ trợ.
        /// </summary>
        public enum McUdpFrame
        {
            MC3E = 0,
            MC4E = 1
        }

        /// <summary>
        /// Mã loại thiết bị (Device Code) chuẩn MC Protocol Binary.
        /// </summary>
        private enum McDeviceCode : byte
        {
            M = 0x90,
            SM = 0x91,
            L = 0x92,
            F = 0x93,
            V = 0x94,
            S = 0x98,
            X = 0x9C,
            Y = 0x9D,
            B = 0xA0,
            SB = 0xA1,
            DX = 0xA2,
            DY = 0xA3,
            D = 0xA8,
            SD = 0xA9,
            R = 0xAF,
            ZR = 0xB0,
            W = 0xB4,
            SW = 0xB5,
            TC = 0xC0,
            TS = 0xC1,
            TN = 0xC2,
            CC = 0xC3,
            CS = 0xC4,
            CN = 0xC5,
            SC = 0xC6,
            SS = 0xC7,
            SN = 0xC8,
            Z = 0xCC,
            TT = 0xCD,
            TM = 0xCE,
            CT = 0xCF,
            CM = 0xD0,
            A = 0xD1
        }

        #endregion

        #region Trường nội bộ & Thuộc tính

        private readonly object _ioLock = new object();
        private readonly Action<string> _onLog;

        private UdpClient _udpClient;
        private IPEndPoint _remoteEndPoint;
        private bool _connected;
        private ushort _serialNumber = 1;

        private string _ip = "127.0.0.1";
        private int _port = 5000;
        private McUdpFrame _frameType = McUdpFrame.MC3E;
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
        /// Cổng UDP của PLC.
        /// </summary>
        public int Port
        {
            get { return _port; }
            set { _port = value > 0 ? value : 5000; }
        }

        /// <summary>
        /// Khung truyền MC Protocol (MC3E hoặc MC4E).
        /// </summary>
        public McUdpFrame FrameType
        {
            get { return _frameType; }
            set { _frameType = value; }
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
        /// Trạng thái kết nối logic của kênh UDP (được xác thực bằng gói thăm dò và đặt về false khi lỗi/timeout).
        /// </summary>
        public bool Connected
        {
            get { return _connected && _udpClient != null; }
        }

        #endregion

        #region Khởi tạo & Kết nối

        /// <summary>
        /// Khởi tạo driver MC Protocol UDP với đầy đủ tham số IP, Port, khung truyền (MC3E/MC4E) và Timeout.
        /// </summary>
        public McProtocolUdpDriver(string ip, int port, string frameType = "MC3E", int timeoutMs = 2000, Action<string> onLog = null)
        {
            IP = ip;
            Port = port;
            FrameType = ParseFrameType(frameType);
            TimeoutMs = timeoutMs;
            _onLog = onLog;
        }

        /// <summary>
        /// Phân tích chuỗi tên khung truyền sang enum McUdpFrame (mặc định MC3E).
        /// </summary>
        private static McUdpFrame ParseFrameType(string frameType)
        {
            if (!string.IsNullOrWhiteSpace(frameType))
            {
                string clean = frameType.Trim().ToUpperInvariant();
                if (clean.Contains("4E"))
                {
                    return McUdpFrame.MC4E;
                }
            }
            return McUdpFrame.MC3E;
        }

        /// <summary>
        /// Mở kênh UDP và gửi gói thăm dò thực tế để xác nhận PLC đang phản hồi.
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
                    _udpClient.Connect(_remoteEndPoint);

                    // UDP không có bắt tay TCP nên bắt buộc gửi gói thăm dò để xác nhận PLC online thật sự.
                    bool probeOk = ProbeConnectionInternal();
                    if (probeOk)
                    {
                        _connected = true;
                        return true;
                    }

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
        /// Gửi gói thăm dò kết nối PLC (thử Self-Test 0x0619 trước, fallback đọc thanh ghi D0).
        /// </summary>
        private bool ProbeConnectionInternal()
        {
            byte[] loopPayload = new byte[7];
            loopPayload[0] = 0x05;
            loopPayload[1] = 0x00;
            loopPayload[2] = (byte)'A';
            loopPayload[3] = (byte)'B';
            loopPayload[4] = (byte)'C';
            loopPayload[5] = (byte)'D';
            loopPayload[6] = (byte)'E';

            byte[] responsePayload;
            int endCode;
            bool received = ExecuteCommandInternal(CmdSelfTest, 0x0000U, loopPayload, out endCode, out responsePayload);
            if (received && endCode == 0)
            {
                return true;
            }

            // Fallback cho một số dòng PLC/Simulator không mở lệnh Self-Test: đọc thử 1 word D0.
            byte[] readD0 = BuildDeviceHeaderPayload(McDeviceCode.D, 0, 1);
            received = ExecuteCommandInternal(CmdBatchRead, SubCmdWord, readD0, out endCode, out responsePayload);
            if (received && endCode == 0)
            {
                return true;
            }

            return false;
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
                    McDeviceCode deviceCode;
                    int address;
                    if (!TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ Bit không hợp lệ: " + register);
                        return 4;
                    }

                    byte[] reqData = BuildDeviceHeaderPayload(deviceCode, address, length);
                    int endCode;
                    byte[] responseData;
                    bool received = ExecuteCommandInternal(CmdBatchRead, SubCmdBit, reqData, out endCode, out responseData);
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

                    int requiredBytes = (length + 1) / 2;
                    if (responseData == null || responseData.Length < requiredBytes)
                    {
                        return 1;
                    }

                    for (int i = 0; i < length; i++)
                    {
                        byte packed = responseData[i / 2];
                        int bitVal = (i % 2 == 0) ? ((packed >> 4) & 0x01) : (packed & 0x01);
                        values[i] = bitVal == 1;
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
                    McDeviceCode deviceCode;
                    int address;
                    if (!TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ Bit không hợp lệ: " + register);
                        return 4;
                    }

                    byte[] header = BuildDeviceHeaderPayload(deviceCode, address, 1);
                    byte[] reqData = new byte[header.Length + 1];
                    Buffer.BlockCopy(header, 0, reqData, 0, header.Length);
                    reqData[header.Length] = value ? (byte)0x10 : (byte)0x00;

                    int endCode;
                    byte[] responseData;
                    bool received = ExecuteCommandInternal(CmdBatchWrite, SubCmdBit, reqData, out endCode, out responseData);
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
                    McDeviceCode deviceCode;
                    int address;
                    if (!TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ thanh ghi không hợp lệ: " + register);
                        return 4;
                    }

                    byte[] reqData = BuildDeviceHeaderPayload(deviceCode, address, length);
                    int endCode;
                    byte[] responseData;
                    bool received = ExecuteCommandInternal(CmdBatchRead, SubCmdWord, reqData, out endCode, out responseData);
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

                    int requiredBytes = length * 2;
                    if (responseData == null || responseData.Length < requiredBytes)
                    {
                        return 1;
                    }

                    for (int i = 0; i < length; i++)
                    {
                        values[i] = BitConverter.ToInt16(responseData, i * 2);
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
                    McDeviceCode deviceCode;
                    int address;
                    if (!TryParseDeviceAddress(register, out deviceCode, out address))
                    {
                        WriteLog("Địa chỉ thanh ghi không hợp lệ: " + register);
                        return 4;
                    }

                    byte[] header = BuildDeviceHeaderPayload(deviceCode, address, values.Length);
                    byte[] reqData = new byte[header.Length + values.Length * 2];
                    Buffer.BlockCopy(header, 0, reqData, 0, header.Length);

                    int offset = header.Length;
                    for (int i = 0; i < values.Length; i++)
                    {
                        int wordVal = values[i];
                        reqData[offset++] = (byte)(wordVal & 0xFF);
                        reqData[offset++] = (byte)((wordVal >> 8) & 0xFF);
                    }

                    int endCode;
                    byte[] responseData;
                    bool received = ExecuteCommandInternal(CmdBatchWrite, SubCmdWord, reqData, out endCode, out responseData);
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

        #region Đóng gói / Giải mã Khung tin MC 3E & 4E và Truyền nhận UDP

        /// <summary>
        /// Tạo 6 byte đầu dữ liệu thiết bị (3 byte địa chỉ đầu + 1 byte mã thiết bị + 2 byte số lượng điểm).
        /// </summary>
        private static byte[] BuildDeviceHeaderPayload(McDeviceCode deviceCode, int address, int count)
        {
            byte[] payload = new byte[6];
            payload[0] = (byte)(address & 0xFF);
            payload[1] = (byte)((address >> 8) & 0xFF);
            payload[2] = (byte)((address >> 16) & 0xFF);
            payload[3] = (byte)deviceCode;
            payload[4] = (byte)(count & 0xFF);
            payload[5] = (byte)((count >> 8) & 0xFF);
            return payload;
        }

        /// <summary>
        /// Đóng gói khung lệnh Binary chuẩn MC3E hoặc MC4E.
        /// </summary>
        private byte[] BuildMcFrame(uint mainCommand, uint subCommand, byte[] payload, ushort serialNo)
        {
            int payloadLen = payload != null ? payload.Length : 0;
            uint dataLength = (uint)(payloadLen + 6);
            List<byte> frame = new List<byte>(payloadLen + 22);

            if (_frameType == McUdpFrame.MC4E)
            {
                frame.Add(0x54);
                frame.Add(0x00);
                frame.Add((byte)(serialNo & 0xFF));
                frame.Add((byte)((serialNo >> 8) & 0xFF));
                frame.Add(0x00);
                frame.Add(0x00);
            }
            else
            {
                frame.Add(0x50);
                frame.Add(0x00);
            }

            // Network No (0x00), PC No (0xFF), Module I/O No (0x03FF), Station No (0x00)
            frame.Add(0x00);
            frame.Add(0xFF);
            frame.Add(0xFF);
            frame.Add(0x03);
            frame.Add(0x00);

            // Request Data Length (LE)
            frame.Add((byte)(dataLength & 0xFF));
            frame.Add((byte)((dataLength >> 8) & 0xFF));

            // CPU Monitoring Timer = 0x0010 (16 x 250ms = 4s)
            frame.Add(0x10);
            frame.Add(0x00);

            // Command & Subcommand (LE)
            frame.Add((byte)(mainCommand & 0xFF));
            frame.Add((byte)((mainCommand >> 8) & 0xFF));
            frame.Add((byte)(subCommand & 0xFF));
            frame.Add((byte)((subCommand >> 8) & 0xFF));

            if (payloadLen > 0)
            {
                frame.AddRange(payload);
            }
            return frame.ToArray();
        }

        /// <summary>
        /// Thực thi gửi gói lệnh UDP và nhận phản hồi hợp lệ (có xả gói cũ và thử lại nhẹ khi rớt gói).
        /// </summary>
        private bool ExecuteCommandInternal(uint mainCommand, uint subCommand, byte[] payload, out int endCode, out byte[] responseData)
        {
            endCode = -1;
            responseData = null;

            if (_udpClient == null)
            {
                return false;
            }

            for (int attempt = 0; attempt < MaxRetryAttempts; attempt++)
            {
                try
                {
                    DrainPendingPacketsInternal();

                    ushort serialNo = NextSerialNumber();
                    byte[] requestBytes = BuildMcFrame(mainCommand, subCommand, payload, serialNo);
                    _udpClient.Send(requestBytes, requestBytes.Length);

                    IPEndPoint senderEp = new IPEndPoint(IPAddress.Any, 0);
                    byte[] responseBytes = _udpClient.Receive(ref senderEp);

                    if (TryParseResponseFrame(responseBytes, serialNo, out endCode, out responseData))
                    {
                        return true;
                    }
                }
                catch (SocketException ex)
                {
                    if (attempt == MaxRetryAttempts - 1)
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
        /// Kiểm tra tính hợp lệ và tách mã lỗi EndCode cùng dữ liệu phản hồi từ gói tin MC3E/MC4E.
        /// </summary>
        private bool TryParseResponseFrame(byte[] raw, ushort expectedSerialNo, out int endCode, out byte[] responseData)
        {
            endCode = -1;
            responseData = null;

            int headerLen = (_frameType == McUdpFrame.MC4E) ? 15 : 11;
            if (raw == null || raw.Length < headerLen)
            {
                return false;
            }

            if (_frameType == McUdpFrame.MC4E)
            {
                if (raw[0] != 0xD4 || raw[1] != 0x00)
                {
                    return false;
                }
                ushort respSerial = BitConverter.ToUInt16(raw, 2);
                if (respSerial != expectedSerialNo)
                {
                    return false;
                }
            }
            else
            {
                if (raw[0] != 0xD0 || raw[1] != 0x00)
                {
                    return false;
                }
            }

            int responseLen = BitConverter.ToUInt16(raw, headerLen - 4);
            endCode = BitConverter.ToUInt16(raw, headerLen - 2);

            if (responseLen < 2)
            {
                return false;
            }

            int dataLen = responseLen - 2;
            if (endCode == 0 && raw.Length - headerLen < dataLen)
            {
                return false;
            }

            int availableLen = raw.Length - headerLen;
            int copyLen = dataLen < availableLen ? dataLen : availableLen;
            if (copyLen < 0)
            {
                copyLen = 0;
            }

            responseData = new byte[copyLen];
            if (copyLen > 0)
            {
                Buffer.BlockCopy(raw, headerLen, responseData, 0, copyLen);
            }
            return true;
        }

        #endregion

        #region Phân tích Địa chỉ Thiết bị PLC & Log

        /// <summary>
        /// Tách chuỗi địa chỉ thiết bị Mitsubishi (VD: D5004, M100, X1A, ZR100) thành DeviceCode và số thứ tự địa chỉ.
        /// </summary>
        private static bool TryParseDeviceAddress(string deviceName, out McDeviceCode deviceCode, out int address)
        {
            deviceCode = McDeviceCode.D;
            address = 0;

            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            string upper = deviceName.Trim().ToUpperInvariant();
            if (upper.Length < 2)
            {
                return false;
            }

            string prefix;
            string numberPart;

            // Tách prefix 2 ký tự trước, sau đó mới tới prefix 1 ký tự
            string twoChars = upper.Substring(0, 2);
            if (IsTwoCharPrefix(twoChars))
            {
                prefix = twoChars;
                numberPart = upper.Substring(2);
            }
            else
            {
                prefix = upper.Substring(0, 1);
                numberPart = upper.Substring(1);
            }

            if (string.IsNullOrWhiteSpace(numberPart))
            {
                return false;
            }

            if (!TryMapDeviceCode(prefix, out deviceCode))
            {
                return false;
            }

            try
            {
                int numberBase = IsHexDevice(deviceCode) ? 16 : 10;
                address = Convert.ToInt32(numberPart, numberBase);
                return address >= 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Kiểm tra tiền tố 2 ký tự hợp lệ của thiết bị Mitsubishi.
        /// </summary>
        private static bool IsTwoCharPrefix(string twoChars)
        {
            switch (twoChars)
            {
                case "SM":
                case "SD":
                case "SB":
                case "SW":
                case "DX":
                case "DY":
                case "ZR":
                case "TC":
                case "TS":
                case "TN":
                case "TT":
                case "TM":
                case "CC":
                case "CS":
                case "CN":
                case "CT":
                case "CM":
                case "SC":
                case "SS":
                case "SN":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Ánh xạ tiền tố thiết bị sang mã nhị phân McDeviceCode.
        /// </summary>
        private static bool TryMapDeviceCode(string prefix, out McDeviceCode code)
        {
            switch (prefix)
            {
                case "M": code = McDeviceCode.M; return true;
                case "SM": code = McDeviceCode.SM; return true;
                case "L": code = McDeviceCode.L; return true;
                case "F": code = McDeviceCode.F; return true;
                case "V": code = McDeviceCode.V; return true;
                case "S": code = McDeviceCode.S; return true;
                case "X": code = McDeviceCode.X; return true;
                case "Y": code = McDeviceCode.Y; return true;
                case "B": code = McDeviceCode.B; return true;
                case "SB": code = McDeviceCode.SB; return true;
                case "DX": code = McDeviceCode.DX; return true;
                case "DY": code = McDeviceCode.DY; return true;
                case "D": code = McDeviceCode.D; return true;
                case "SD": code = McDeviceCode.SD; return true;
                case "R": code = McDeviceCode.R; return true;
                case "ZR": code = McDeviceCode.ZR; return true;
                case "W": code = McDeviceCode.W; return true;
                case "SW": code = McDeviceCode.SW; return true;
                case "TC": code = McDeviceCode.TC; return true;
                case "TS": code = McDeviceCode.TS; return true;
                case "TN": code = McDeviceCode.TN; return true;
                case "CC": code = McDeviceCode.CC; return true;
                case "CS": code = McDeviceCode.CS; return true;
                case "CN": code = McDeviceCode.CN; return true;
                case "SC": code = McDeviceCode.SC; return true;
                case "SS": code = McDeviceCode.SS; return true;
                case "SN": code = McDeviceCode.SN; return true;
                case "Z": code = McDeviceCode.Z; return true;
                case "TT": code = McDeviceCode.TT; return true;
                case "TM": code = McDeviceCode.TM; return true;
                case "CT": code = McDeviceCode.CT; return true;
                case "CM": code = McDeviceCode.CM; return true;
                case "A": code = McDeviceCode.A; return true;
                default:
                    code = McDeviceCode.D;
                    return false;
            }
        }

        /// <summary>
        /// Kiểm tra loại thiết bị đánh địa chỉ theo hệ thập lục phân (Hex).
        /// </summary>
        private static bool IsHexDevice(McDeviceCode code)
        {
            return code == McDeviceCode.X
                || code == McDeviceCode.Y
                || code == McDeviceCode.B
                || code == McDeviceCode.SB
                || code == McDeviceCode.DX
                || code == McDeviceCode.DY
                || code == McDeviceCode.W
                || code == McDeviceCode.SW;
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
