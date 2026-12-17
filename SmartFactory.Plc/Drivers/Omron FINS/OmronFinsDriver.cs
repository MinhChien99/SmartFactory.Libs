using SmartFactory.Plc;
using System;
using System.Net.Sockets;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Omron (CJ2M / CP1H / CS / NJ) qua giao thức FINS/TCP thuần (mặc định Port 9600).
    /// Hỗ trợ đọc/ghi vùng nhớ DM/D (0x82), CIO (0xB0/0x30), WR/W (0xB1/0x31), HR/H (0xB2/0x32), AR/A (0xB3/0x33).
    /// </summary>
    public class OmronFinsDriver : IPlcDriver
    {
        private readonly object _commLock = new object();
        private TcpClient _client;
        private NetworkStream _stream;
        private bool _connected;

        private byte _clientNode = 0x00;
        private byte _serverNode = 0x00;
        private byte _sid = 0x01;

        public string IP { get; set; }
        public int Port { get; set; }
        public int TimeoutMs { get; set; } = 2000;

        public bool Connected
        {
            get
            {
                if (!_connected || _client == null || _client.Client == null)
                {
                    return false;
                }

                try
                {
                    Socket socket = _client.Client;
                    if (!socket.Connected)
                    {
                        _connected = false;
                        return false;
                    }

                    bool isReadReady = socket.Poll(1000, SelectMode.SelectRead);
                    bool noDataAvailable = (socket.Available == 0);
                    if (isReadReady && noDataAvailable)
                    {
                        _connected = false;
                        return false;
                    }
                    return true;
                }
                catch
                {
                    _connected = false;
                    return false;
                }
            }
        }

        public OmronFinsDriver(string ip, int port)
        {
            IP = ip;
            Port = port > 0 ? port : 9600;
        }

        public bool Connect()
        {
            lock (_commLock)
            {
                DisconnectInternal();
                try
                {
                    TcpClient tcp = new TcpClient();
                    tcp.ReceiveTimeout = TimeoutMs;
                    tcp.SendTimeout = TimeoutMs;

                    IAsyncResult ar = tcp.BeginConnect(IP, Port, null, null);
                    bool waitOk = ar.AsyncWaitHandle.WaitOne(TimeoutMs, false);
                    if (!waitOk || !tcp.Connected)
                    {
                        tcp.Close();
                        _connected = false;
                        return false;
                    }

                    tcp.EndConnect(ar);
                    _client = tcp;
                    _stream = tcp.GetStream();
                    _stream.ReadTimeout = TimeoutMs;
                    _stream.WriteTimeout = TimeoutMs;

                    // Thực hiện FINS/TCP Handshake (20 byte) để lấy Client Node & Server Node
                    byte[] handshake = new byte[20]
                    {
                        0x46, 0x49, 0x4E, 0x53, // "FINS"
                        0x00, 0x00, 0x00, 0x0C, // Length = 12
                        0x00, 0x00, 0x00, 0x00, // Command = 0 (Node address request)
                        0x00, 0x00, 0x00, 0x00, // Error code = 0
                        0x00, 0x00, 0x00, 0x00  // Client node = 0 (auto-assign)
                    };

                    _stream.Write(handshake, 0, handshake.Length);
                    _stream.Flush();

                    byte[] response = ReadExact(24);
                    if (response == null)
                    {
                        DisconnectInternal();
                        return false;
                    }

                    // Kiểm tra header "FINS" và mã lỗi = 0
                    if (response[0] != 0x46 || response[1] != 0x49 || response[2] != 0x4E || response[3] != 0x53)
                    {
                        DisconnectInternal();
                        return false;
                    }
                    if (response[12] != 0x00 || response[13] != 0x00 || response[14] != 0x00 || response[15] != 0x00)
                    {
                        DisconnectInternal();
                        return false;
                    }

                    _clientNode = response[19];
                    _serverNode = response[23];
                    _connected = true;
                    return true;
                }
                catch
                {
                    DisconnectInternal();
                    return false;
                }
            }
        }

        public void Disconnect()
        {
            lock (_commLock)
            {
                DisconnectInternal();
            }
        }

        private void DisconnectInternal()
        {
            _connected = false;
            try
            {
                if (_stream != null)
                {
                    _stream.Close();
                    _stream.Dispose();
                    _stream = null;
                }
                if (_client != null)
                {
                    _client.Close();
                    _client = null;
                }
            }
            catch
            {
            }
        }

        private byte[] ReadExact(int count)
        {
            byte[] buffer = new byte[count];
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = _stream.Read(buffer, totalRead, count - totalRead);
                if (read <= 0)
                {
                    return null;
                }
                totalRead += read;
            }
            return buffer;
        }

        private static bool ParseAddress(string register, bool isBitAccess, out byte areaCode, out ushort wordAddr, out byte bitOffset)
        {
            areaCode = 0x82;
            wordAddr = 0;
            bitOffset = 0;

            if (string.IsNullOrWhiteSpace(register))
            {
                return false;
            }

            string clean = register.Trim().ToUpperInvariant();
            string prefix = "";
            string body = "";

            if (clean.StartsWith("CIO"))
            {
                prefix = "CIO";
                body = clean.Substring(3);
            }
            else if (clean.StartsWith("DM") || clean.StartsWith("WR") || clean.StartsWith("HR") || clean.StartsWith("AR"))
            {
                prefix = clean.Substring(0, 2);
                body = clean.Substring(2);
            }
            else if (clean.StartsWith("D") || clean.StartsWith("W") || clean.StartsWith("H") || clean.StartsWith("A") || clean.StartsWith("C"))
            {
                prefix = clean.Substring(0, 1);
                body = clean.Substring(1);
            }
            else
            {
                prefix = "CIO";
                body = clean;
            }

            if (body.Contains("."))
            {
                string[] parts = body.Split('.');
                if (parts.Length != 2)
                {
                    return false;
                }
                if (!ushort.TryParse(parts[0], out wordAddr) || !byte.TryParse(parts[1], out bitOffset))
                {
                    return false;
                }
            }
            else
            {
                if (!ushort.TryParse(body, out wordAddr))
                {
                    return false;
                }
            }

            switch (prefix)
            {
                case "D":
                case "DM":
                    areaCode = isBitAccess ? (byte)0x02 : (byte)0x82;
                    return true;
                case "CIO":
                case "C":
                    areaCode = isBitAccess ? (byte)0x30 : (byte)0xB0;
                    return true;
                case "W":
                case "WR":
                    areaCode = isBitAccess ? (byte)0x31 : (byte)0xB1;
                    return true;
                case "H":
                case "HR":
                    areaCode = isBitAccess ? (byte)0x32 : (byte)0xB2;
                    return true;
                case "A":
                case "AR":
                    areaCode = isBitAccess ? (byte)0x33 : (byte)0xB3;
                    return true;
                default:
                    return false;
            }
        }

        private byte[] SendFinsCommand(byte[] finsBody)
        {
            if (_stream == null || !Connected)
            {
                return null;
            }

            try
            {
                _sid++;
                if (_sid == 0)
                {
                    _sid = 1;
                }

                // FINS header (10 bytes) + command body
                byte[] finsPacket = new byte[10 + finsBody.Length];
                finsPacket[0] = 0x80; // ICF
                finsPacket[1] = 0x00; // RSV
                finsPacket[2] = 0x02; // GCT
                finsPacket[3] = 0x00; // DNA
                finsPacket[4] = _serverNode; // DA1
                finsPacket[5] = 0x00; // DA2
                finsPacket[6] = 0x00; // SNA
                finsPacket[7] = _clientNode; // SA1
                finsPacket[8] = 0x00; // SA2
                finsPacket[9] = _sid; // SID
                Array.Copy(finsBody, 0, finsPacket, 10, finsBody.Length);

                // FINS/TCP wrapper (16 bytes)
                int tcpLen = 8 + finsPacket.Length;
                byte[] tcpFrame = new byte[16 + finsPacket.Length];
                tcpFrame[0] = 0x46; // 'F'
                tcpFrame[1] = 0x49; // 'I'
                tcpFrame[2] = 0x4E; // 'N'
                tcpFrame[3] = 0x53; // 'S'
                tcpFrame[4] = (byte)((tcpLen >> 24) & 0xFF);
                tcpFrame[5] = (byte)((tcpLen >> 16) & 0xFF);
                tcpFrame[6] = (byte)((tcpLen >> 8) & 0xFF);
                tcpFrame[7] = (byte)(tcpLen & 0xFF);
                tcpFrame[8] = 0x00;
                tcpFrame[9] = 0x00;
                tcpFrame[10] = 0x00;
                tcpFrame[11] = 0x02; // Command = 2 (FINS Frame Send)
                tcpFrame[12] = 0x00;
                tcpFrame[13] = 0x00;
                tcpFrame[14] = 0x00;
                tcpFrame[15] = 0x00;
                Array.Copy(finsPacket, 0, tcpFrame, 16, finsPacket.Length);

                _stream.Write(tcpFrame, 0, tcpFrame.Length);
                _stream.Flush();

                byte[] header = ReadExact(16);
                if (header == null)
                {
                    _connected = false;
                    return null;
                }

                int respTotalLen = (header[4] << 24) | (header[5] << 16) | (header[6] << 8) | header[7];
                int payloadLen = respTotalLen - 8;
                if (payloadLen < 14)
                {
                    _connected = false;
                    return null;
                }

                byte[] respPayload = ReadExact(payloadLen);
                if (respPayload == null)
                {
                    _connected = false;
                    return null;
                }

                // Kiểm tra End Code (byte 12 & 13 của FINS frame: 0x00, 0x00 = Normal completion)
                if (respPayload[12] != 0x00 || respPayload[13] != 0x00)
                {
                    return null;
                }

                int dataLen = respPayload.Length - 14;
                byte[] resultData = new byte[dataLen];
                if (dataLen > 0)
                {
                    Array.Copy(respPayload, 14, resultData, 0, dataLen);
                }
                return resultData;
            }
            catch
            {
                _connected = false;
                return null;
            }
        }

        public int GetSingleBit(string register, out bool value)
        {
            value = false;
            bool[] bits;
            int status = GetMultiBit(register, 1, out bits);
            if (status == 0 && bits != null && bits.Length > 0)
            {
                value = bits[0];
                return 0;
            }
            return status == 0 ? 1 : status;
        }

        public int GetMultiBit(string register, int length, out bool[] values)
        {
            values = new bool[0];
            if (length <= 0)
            {
                return 1;
            }

            byte areaCode;
            ushort wordAddr;
            byte bitOffset;
            if (!ParseAddress(register, true, out areaCode, out wordAddr, out bitOffset))
            {
                return 1;
            }

            byte[] cmd = new byte[8];
            cmd[0] = 0x01; // MRC: Memory Area Read
            cmd[1] = 0x01; // SRC
            cmd[2] = areaCode;
            cmd[3] = (byte)(wordAddr >> 8);
            cmd[4] = (byte)(wordAddr & 0xFF);
            cmd[5] = bitOffset;
            cmd[6] = (byte)(length >> 8);
            cmd[7] = (byte)(length & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendFinsCommand(cmd);
            }

            if (resp == null || resp.Length < length)
            {
                return 1;
            }

            bool[] result = new bool[length];
            for (int i = 0; i < length; i++)
            {
                result[i] = resp[i] != 0x00;
            }

            values = result;
            return 0;
        }

        public int SetSingleBit(string register, bool value)
        {
            byte areaCode;
            ushort wordAddr;
            byte bitOffset;
            if (!ParseAddress(register, true, out areaCode, out wordAddr, out bitOffset))
            {
                return 1;
            }

            byte[] cmd = new byte[9];
            cmd[0] = 0x01; // MRC: Memory Area Write
            cmd[1] = 0x02; // SRC
            cmd[2] = areaCode;
            cmd[3] = (byte)(wordAddr >> 8);
            cmd[4] = (byte)(wordAddr & 0xFF);
            cmd[5] = bitOffset;
            cmd[6] = 0x00;
            cmd[7] = 0x01;
            cmd[8] = value ? (byte)0x01 : (byte)0x00;

            byte[] resp;
            lock (_commLock)
            {
                resp = SendFinsCommand(cmd);
            }

            return resp != null ? 0 : 1;
        }

        public int GetSingleRegister_Int16(string register, out int value)
        {
            value = 0;
            int[] words;
            int status = GetMultiRegister_Int16(register, 1, out words);
            if (status == 0 && words != null && words.Length > 0)
            {
                value = words[0];
                return 0;
            }
            return status == 0 ? 1 : status;
        }

        public int GetSingleRegister_Int32(string register, out int value)
        {
            value = 0;
            int[] words;
            int status = GetMultiRegister_Int16(register, 2, out words);
            if (status == 0 && words != null && words.Length >= 2)
            {
                ushort lowWord = (ushort)words[0];
                ushort highWord = (ushort)words[1];
                value = (highWord << 16) | lowWord;
                return 0;
            }
            return status == 0 ? 1 : status;
        }

        public int GetMultiRegister_Int16(string register, int length, out int[] values)
        {
            values = new int[0];
            if (length <= 0)
            {
                return 1;
            }

            byte areaCode;
            ushort wordAddr;
            byte bitOffset;
            if (!ParseAddress(register, false, out areaCode, out wordAddr, out bitOffset))
            {
                return 1;
            }

            byte[] cmd = new byte[8];
            cmd[0] = 0x01;
            cmd[1] = 0x01;
            cmd[2] = areaCode;
            cmd[3] = (byte)(wordAddr >> 8);
            cmd[4] = (byte)(wordAddr & 0xFF);
            cmd[5] = 0x00;
            cmd[6] = (byte)(length >> 8);
            cmd[7] = (byte)(length & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendFinsCommand(cmd);
            }

            if (resp == null || resp.Length < length * 2)
            {
                return 1;
            }

            int[] result = new int[length];
            for (int i = 0; i < length; i++)
            {
                int offset = i * 2;
                result[i] = (short)((resp[offset] << 8) | resp[offset + 1]);
            }

            values = result;
            return 0;
        }

        public int SetSingleRegister_Int16(string register, short value)
        {
            int[] single = new int[1];
            single[0] = value;
            return SetMultiRegister_Int16(register, single);
        }

        public int SetMultiRegister_Int16(string register, int[] values)
        {
            if (values == null || values.Length == 0)
            {
                return 1;
            }

            byte areaCode;
            ushort wordAddr;
            byte bitOffset;
            if (!ParseAddress(register, false, out areaCode, out wordAddr, out bitOffset))
            {
                return 1;
            }

            int byteLen = values.Length * 2;
            byte[] cmd = new byte[8 + byteLen];
            cmd[0] = 0x01;
            cmd[1] = 0x02;
            cmd[2] = areaCode;
            cmd[3] = (byte)(wordAddr >> 8);
            cmd[4] = (byte)(wordAddr & 0xFF);
            cmd[5] = 0x00;
            cmd[6] = (byte)(values.Length >> 8);
            cmd[7] = (byte)(values.Length & 0xFF);

            for (int i = 0; i < values.Length; i++)
            {
                short w = (short)values[i];
                cmd[8 + (i * 2)] = (byte)((w >> 8) & 0xFF);
                cmd[8 + (i * 2) + 1] = (byte)(w & 0xFF);
            }

            byte[] resp;
            lock (_commLock)
            {
                resp = SendFinsCommand(cmd);
            }

            return resp != null ? 0 : 1;
        }

        public int GetRegister_String(string register, int length, out string value)
        {
            value = "";
            if (length <= 0)
            {
                return 0;
            }

            int wordCount = (length % 2 == 0) ? (length / 2) : ((length / 2) + 1);
            int[] words;
            int status = GetMultiRegister_Int16(register, wordCount, out words);
            if (status != 0)
            {
                return status;
            }

            byte[] bytes = new byte[wordCount * 2];
            for (int i = 0; i < words.Length; i++)
            {
                bytes[i * 2] = (byte)((words[i] >> 8) & 0xFF);
                bytes[i * 2 + 1] = (byte)(words[i] & 0xFF);
            }

            string decoded = Encoding.ASCII.GetString(bytes);
            if (decoded.Length > length)
            {
                decoded = decoded.Substring(0, length);
            }
            value = decoded.Replace("\0", "").Trim();
            return 0;
        }

        public int SetRegister_String(string register, string value)
        {
            string text = value ?? "";
            byte[] rawBytes = Encoding.ASCII.GetBytes(text);
            int wordCount = (rawBytes.Length % 2 == 0) ? (rawBytes.Length / 2) : ((rawBytes.Length / 2) + 1);
            if (wordCount == 0)
            {
                wordCount = 1;
            }

            byte[] padded = new byte[wordCount * 2];
            Array.Copy(rawBytes, 0, padded, 0, rawBytes.Length);

            int[] words = new int[wordCount];
            for (int i = 0; i < wordCount; i++)
            {
                words[i] = (short)((padded[i * 2] << 8) | padded[i * 2 + 1]);
            }

            return SetMultiRegister_Int16(register, words);
        }
    }
}
