using SmartFactory.Plc;
using System;
using System.Net.Sockets;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp Modbus TCP/IP thuần (MBAP + PDU trên TcpClient/Socket, không cần EasyModbus.dll).
    /// Hỗ trợ FC01 (Read Coils), FC03 (Read Holding Registers), FC05 (Write Single Coil),
    /// FC06 (Write Single Register), FC16 (Write Multiple Registers).
    /// Giữ nguyên thứ tự byte Big-Endian khi đọc/ghi chuỗi giống Modbus_TCP.cs của CR2.
    /// </summary>
    public class ModbusTcpDriver : IPlcDriver
    {
        private readonly object _commLock = new object();
        private TcpClient _client;
        private NetworkStream _stream;
        private bool _connected;
        private ushort _transactionId = 1;

        public string IP { get; set; }
        public int Port { get; set; }
        public byte UnitId { get; set; } = 1;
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

        public ModbusTcpDriver(string ip, int port)
        {
            IP = ip;
            Port = port > 0 ? port : 502;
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

        /// <summary>
        /// Phân tích địa chỉ thanh ghi Modbus: hỗ trợ số thuần ("100") hoặc tiền tố ("HR100", "D100", "C10", "M10").
        /// Nếu dùng tiền tố "HRC" (Holding Register Coil kiểu CR2 cũ: 1000 + addr) sẽ tự cộng 1000.
        /// </summary>
        private static bool TryParseAddress(string register, out ushort address, out bool isHoldingRegisterCoil)
        {
            address = 0;
            isHoldingRegisterCoil = false;

            if (string.IsNullOrWhiteSpace(register))
            {
                return false;
            }

            string clean = register.Trim().ToUpperInvariant();
            string numPart = clean;

            if (clean.StartsWith("HRC"))
            {
                isHoldingRegisterCoil = true;
                numPart = clean.Substring(3);
            }
            else if (clean.StartsWith("HR"))
            {
                numPart = clean.Substring(2);
            }
            else if (clean.StartsWith("D") || clean.StartsWith("C") || clean.StartsWith("M") || clean.StartsWith("R"))
            {
                numPart = clean.Substring(1);
            }

            ushort parsed;
            if (!ushort.TryParse(numPart, out parsed))
            {
                return false;
            }

            if (isHoldingRegisterCoil)
            {
                address = (ushort)(parsed + 1000);
            }
            else
            {
                address = parsed;
            }
            return true;
        }

        private byte[] SendPdu(byte[] pdu)
        {
            if (_stream == null || !Connected)
            {
                return null;
            }

            try
            {
                _transactionId++;
                if (_transactionId == 0)
                {
                    _transactionId = 1;
                }

                ushort lengthField = (ushort)(1 + pdu.Length);
                byte[] frame = new byte[7 + pdu.Length];
                frame[0] = (byte)(_transactionId >> 8);
                frame[1] = (byte)(_transactionId & 0xFF);
                frame[2] = 0x00;
                frame[3] = 0x00;
                frame[4] = (byte)(lengthField >> 8);
                frame[5] = (byte)(lengthField & 0xFF);
                frame[6] = UnitId;
                Array.Copy(pdu, 0, frame, 7, pdu.Length);

                _stream.Write(frame, 0, frame.Length);
                _stream.Flush();

                byte[] mbap = ReadExact(7);
                if (mbap == null)
                {
                    _connected = false;
                    return null;
                }

                int respLen = ((mbap[4] << 8) | mbap[5]) - 1;
                if (respLen <= 0 || respLen > 512)
                {
                    _connected = false;
                    return null;
                }

                byte[] respPdu = ReadExact(respLen);
                if (respPdu == null)
                {
                    _connected = false;
                    return null;
                }

                // Kiểm tra cờ ngoại lệ Modbus (FunctionCode | 0x80)
                if ((respPdu[0] & 0x80) != 0)
                {
                    return null;
                }

                return respPdu;
            }
            catch
            {
                _connected = false;
                return null;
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

        public int GetSingleBit(string register, out bool value)
        {
            value = false;
            ushort addr;
            bool isHrCoil;
            if (!TryParseAddress(register, out addr, out isHrCoil))
            {
                return 1;
            }

            if (isHrCoil)
            {
                int regVal;
                int hrStatus = GetSingleRegister_Int16(addr.ToString(), out regVal);
                if (hrStatus == 0)
                {
                    value = (regVal > 0);
                    return 0;
                }
                return hrStatus;
            }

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
            if (length <= 0 || length > 2000)
            {
                return 1;
            }

            ushort addr;
            bool isHrCoil;
            if (!TryParseAddress(register, out addr, out isHrCoil))
            {
                return 1;
            }

            // FC01: Read Coils
            byte[] pdu = new byte[5];
            pdu[0] = 0x01;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)(length >> 8);
            pdu[4] = (byte)(length & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu);
            }

            if (resp == null || resp.Length < 2)
            {
                return 1;
            }

            bool[] result = new bool[length];
            for (int i = 0; i < length; i++)
            {
                int byteIdx = 2 + (i / 8);
                int bitIdx = i % 8;
                if (byteIdx < resp.Length)
                {
                    result[i] = ((resp[byteIdx] >> bitIdx) & 0x01) != 0;
                }
            }

            values = result;
            return 0;
        }

        public int SetSingleBit(string register, bool value)
        {
            ushort addr;
            bool isHrCoil;
            if (!TryParseAddress(register, out addr, out isHrCoil))
            {
                return 1;
            }

            if (isHrCoil)
            {
                return SetSingleRegister_Int16(addr.ToString(), value ? (short)1 : (short)0);
            }

            // FC05: Write Single Coil
            byte[] pdu = new byte[5];
            pdu[0] = 0x05;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = value ? (byte)0xFF : (byte)0x00;
            pdu[4] = 0x00;

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu);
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
                ushort highWord = (ushort)words[0];
                ushort lowWord = (ushort)words[1];
                value = (highWord << 16) | lowWord;
                return 0;
            }
            return status == 0 ? 1 : status;
        }

        public int GetMultiRegister_Int16(string register, int length, out int[] values)
        {
            values = new int[0];
            if (length <= 0 || length > 125)
            {
                return 1;
            }

            ushort addr;
            bool isHrCoil;
            if (!TryParseAddress(register, out addr, out isHrCoil))
            {
                return 1;
            }

            // FC03: Read Holding Registers
            byte[] pdu = new byte[5];
            pdu[0] = 0x03;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)(length >> 8);
            pdu[4] = (byte)(length & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu);
            }

            if (resp == null || resp.Length < 2 + (length * 2))
            {
                return 1;
            }

            int[] result = new int[length];
            for (int i = 0; i < length; i++)
            {
                int offset = 2 + (i * 2);
                short regVal = (short)((resp[offset] << 8) | resp[offset + 1]);
                result[i] = regVal;
            }

            values = result;
            return 0;
        }

        public int SetSingleRegister_Int16(string register, short value)
        {
            ushort addr;
            bool isHrCoil;
            if (!TryParseAddress(register, out addr, out isHrCoil))
            {
                return 1;
            }

            // FC06: Write Single Register
            byte[] pdu = new byte[5];
            pdu[0] = 0x06;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)((value >> 8) & 0xFF);
            pdu[4] = (byte)(value & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu);
            }

            return resp != null ? 0 : 1;
        }

        public int SetMultiRegister_Int16(string register, int[] values)
        {
            if (values == null || values.Length == 0 || values.Length > 123)
            {
                return 1;
            }

            ushort addr;
            bool isHrCoil;
            if (!TryParseAddress(register, out addr, out isHrCoil))
            {
                return 1;
            }

            int byteCount = values.Length * 2;
            byte[] pdu = new byte[6 + byteCount];
            // FC16: Write Multiple Registers
            pdu[0] = 0x10;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)(values.Length >> 8);
            pdu[4] = (byte)(values.Length & 0xFF);
            pdu[5] = (byte)byteCount;

            for (int i = 0; i < values.Length; i++)
            {
                short w = (short)values[i];
                pdu[6 + (i * 2)] = (byte)((w >> 8) & 0xFF);
                pdu[6 + (i * 2) + 1] = (byte)(w & 0xFF);
            }

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu);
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

            // Giữ đúng Big-Endian per Word giống Modbus_TCP.ReadString trong CR2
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

            // Giữ đúng Big-Endian per Word giống Modbus_TCP.WriteString trong CR2
            int[] words = new int[wordCount];
            for (int i = 0; i < wordCount; i++)
            {
                words[i] = (ushort)((padded[i * 2] << 8) | padded[i * 2 + 1]);
            }

            return SetMultiRegister_Int16(register, words);
        }
    }
}
