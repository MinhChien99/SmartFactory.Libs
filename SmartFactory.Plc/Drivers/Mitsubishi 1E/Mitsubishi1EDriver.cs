using SmartFactory.Plc;
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi dòng FX qua Ethernet 1E Frame (TCP/IP thuần, không cần SimpleTCP.dll).
    /// Tương thích khung byte 1E của Mitsubishi_Enet_1E trong CR2.
    /// </summary>
    public class Mitsubishi1EDriver : IPlcDriver
    {
        private const byte SubHeader_ReadBit = 0x00;
        private const byte SubHeader_ReadWord = 0x01;
        private const byte SubHeader_WriteBit = 0x02;
        private const byte SubHeader_WriteWord = 0x03;
        private const byte SubHeader_SetBit = 0x04;

        private const byte PcNumber = 0xFF;
        private const byte EndFrame = 0x00;

        private readonly object _commLock = new object();
        private TcpClient _client;
        private NetworkStream _stream;
        private bool _connected;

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

        public Mitsubishi1EDriver(string ip, int port)
        {
            IP = ip;
            Port = port;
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

        private static bool ParseDevice(string register, out byte[] deviceCode, out int address)
        {
            deviceCode = new byte[] { 0x20, 0x44 };
            address = 0;

            if (string.IsNullOrWhiteSpace(register))
            {
                return false;
            }

            string clean = register.Trim().ToUpperInvariant();
            string prefix = "";
            string numPart = "";

            if (clean.StartsWith("TC") || clean.StartsWith("TS") || clean.StartsWith("CC") || clean.StartsWith("CS"))
            {
                prefix = clean.Substring(0, 2);
                numPart = clean.Substring(2);
            }
            else if (clean.Length >= 2)
            {
                prefix = clean.Substring(0, 1);
                numPart = clean.Substring(1);
            }
            else
            {
                return false;
            }

            if (!int.TryParse(numPart, out address))
            {
                return false;
            }

            switch (prefix)
            {
                case "X":
                    deviceCode = new byte[] { 0x20, 0x58 };
                    return true;
                case "Y":
                    deviceCode = new byte[] { 0x20, 0x59 };
                    return true;
                case "M":
                    deviceCode = new byte[] { 0x20, 0x4D };
                    return true;
                case "S":
                    deviceCode = new byte[] { 0x20, 0x53 };
                    return true;
                case "TC":
                    deviceCode = new byte[] { 0x4E, 0x54 };
                    return true;
                case "TS":
                    deviceCode = new byte[] { 0x53, 0x54 };
                    return true;
                case "CC":
                    deviceCode = new byte[] { 0x4E, 0x43 };
                    return true;
                case "CS":
                    deviceCode = new byte[] { 0x53, 0x43 };
                    return true;
                case "D":
                    deviceCode = new byte[] { 0x20, 0x44 };
                    return true;
                case "R":
                    deviceCode = new byte[] { 0x20, 0x52 };
                    return true;
                default:
                    return false;
            }
        }

        private byte[] SendAndReceive(byte[] request, int expectedMinBytes)
        {
            if (_stream == null || !Connected)
            {
                return null;
            }

            try
            {
                _stream.Write(request, 0, request.Length);
                _stream.Flush();

                byte[] header = ReadExact(2);
                if (header == null)
                {
                    _connected = false;
                    return null;
                }

                // header[0] = SubHeader | 0x80, header[1] = Completion code (0x00 = OK)
                if (header[1] != 0x00)
                {
                    return null;
                }

                int remaining = expectedMinBytes - 2;
                if (remaining <= 0)
                {
                    return header;
                }

                byte[] payload = ReadExact(remaining);
                if (payload == null)
                {
                    _connected = false;
                    return null;
                }

                byte[] fullResponse = new byte[2 + payload.Length];
                fullResponse[0] = header[0];
                fullResponse[1] = header[1];
                Array.Copy(payload, 0, fullResponse, 2, payload.Length);
                return fullResponse;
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
            if (length <= 0 || length > 255)
            {
                return 1;
            }

            byte[] devCode;
            int addr;
            if (!ParseDevice(register, out devCode, out addr))
            {
                return 1;
            }

            List<byte> frame = new List<byte>();
            frame.Add(SubHeader_ReadBit);
            frame.Add(PcNumber);
            frame.Add(0x0A);
            frame.Add(0x00);
            frame.AddRange(BitConverter.GetBytes(addr));
            frame.AddRange(devCode);
            frame.Add((byte)length);
            frame.Add(EndFrame);

            int bytePayloadLen = (length + 1) / 2;
            byte[] response;
            lock (_commLock)
            {
                response = SendAndReceive(frame.ToArray(), 2 + bytePayloadLen);
            }

            if (response == null)
            {
                return 1;
            }

            bool[] result = new bool[length];
            int bitIdx = 0;
            for (int i = 2; i < response.Length && bitIdx < length; i++)
            {
                byte b = response[i];
                result[bitIdx] = ((b >> 4) & 0x0F) != 0;
                bitIdx++;
                if (bitIdx < length)
                {
                    result[bitIdx] = (b & 0x0F) != 0;
                    bitIdx++;
                }
            }

            values = result;
            return 0;
        }

        public int SetSingleBit(string register, bool value)
        {
            byte[] devCode;
            int addr;
            if (!ParseDevice(register, out devCode, out addr))
            {
                return 1;
            }

            List<byte> frame = new List<byte>();
            frame.Add(SubHeader_SetBit);
            frame.Add(PcNumber);
            frame.Add(0x0A);
            frame.Add(0x00);
            frame.Add(0x01);
            frame.Add(EndFrame);
            frame.AddRange(BitConverter.GetBytes(addr));
            frame.AddRange(devCode);
            frame.Add(value ? (byte)0x01 : (byte)0x00);

            byte[] response;
            lock (_commLock)
            {
                response = SendAndReceive(frame.ToArray(), 2);
            }

            return response != null ? 0 : 1;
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
            return status == 0 ? 1 : status;
        }

        public int GetMultiRegister_Int16(string register, int length, out int[] values)
        {
            values = new int[0];
            if (length <= 0 || length > 64)
            {
                return 1;
            }

            byte[] devCode;
            int addr;
            if (!ParseDevice(register, out devCode, out addr))
            {
                return 1;
            }

            List<byte> frame = new List<byte>();
            frame.Add(SubHeader_ReadWord);
            frame.Add(PcNumber);
            frame.Add(0x0A);
            frame.Add(0x00);
            frame.AddRange(BitConverter.GetBytes(addr));
            frame.AddRange(devCode);
            frame.Add((byte)length);
            frame.Add(EndFrame);

            byte[] response;
            lock (_commLock)
            {
                response = SendAndReceive(frame.ToArray(), 2 + (length * 2));
            }

            if (response == null)
            {
                return 1;
            }

            int[] result = new int[length];
            for (int i = 0; i < length; i++)
            {
                int offset = 2 + (i * 2);
                short wordVal = BitConverter.ToInt16(response, offset);
                result[i] = wordVal;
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
            if (values == null || values.Length == 0 || values.Length > 64)
            {
                return 1;
            }

            byte[] devCode;
            int addr;
            if (!ParseDevice(register, out devCode, out addr))
            {
                return 1;
            }

            List<byte> frame = new List<byte>();
            frame.Add(SubHeader_WriteWord);
            frame.Add(PcNumber);
            frame.Add(0x0A);
            frame.Add(0x00);
            frame.AddRange(BitConverter.GetBytes(addr));
            frame.AddRange(devCode);
            frame.Add((byte)values.Length);
            frame.Add(EndFrame);

            for (int i = 0; i < values.Length; i++)
            {
                byte[] wordBytes = BitConverter.GetBytes((short)values[i]);
                frame.Add(wordBytes[0]);
                frame.Add(wordBytes[1]);
            }

            byte[] response;
            lock (_commLock)
            {
                response = SendAndReceive(frame.ToArray(), 2);
            }

            return response != null ? 0 : 1;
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
                byte[] w = BitConverter.GetBytes((short)words[i]);
                bytes[i * 2] = w[0];
                bytes[i * 2 + 1] = w[1];
            }

            string decoded = Encoding.ASCII.GetString(bytes);
            if (decoded.Length > length)
            {
                decoded = decoded.Substring(0, length);
            }
            value = decoded.Replace("\0", "").Replace("\r", "").Replace("\n", "");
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
                words[i] = BitConverter.ToInt16(padded, i * 2);
            }

            return SetMultiRegister_Int16(register, words);
        }
    }
}
