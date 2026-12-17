using SmartFactory.Plc;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi dòng FX qua cổng Serial (RS-232/RS-422 — 9600, 7-E-1).
    /// Chuẩn hóa từ FxPlc.cs của CR2 lên interface IPlcDriver.
    /// Quy ước trên PLCModel: IP_PLC = Tên cổng COM (VD: "COM3"), Port_PLC = BaudRate (mặc định 9600).
    /// </summary>
    public class FxSerialDriver : IPlcDriver
    {
        private enum RegisterType
        {
            RX,
            RY,
            RM,
            WY,
            WM,
            D
        }

        private const byte CMD_STX = 0x02;
        private const byte CMD_R = 0x30;
        private const byte CMD_W = 0x31;
        private const byte CMD_SET = 0x37;
        private const byte CMD_RST = 0x38;
        private const byte CMD_ETX = 0x03;
        private const byte CMD_ACK = 0x06;

        private readonly object _portLock = new object();
        private SerialPort _serialPort;

        public string PortName { get; set; }
        public int BaudRate { get; set; }
        public int DataBits { get; set; } = 7;
        public Parity Parity { get; set; } = Parity.Even;
        public StopBits StopBits { get; set; } = StopBits.One;
        public int TimeoutMs { get; set; } = 1500;

        public bool Connected
        {
            get
            {
                return _serialPort != null && _serialPort.IsOpen;
            }
        }

        public FxSerialDriver(
            string portName,
            int baudRate,
            int dataBits = 7,
            Parity parity = Parity.Even,
            StopBits stopBits = StopBits.One,
            int timeoutMs = 1500)
        {
            PortName = string.IsNullOrWhiteSpace(portName) ? "COM1" : portName.Trim().ToUpperInvariant();
            BaudRate = baudRate > 0 ? baudRate : 9600;
            DataBits = (dataBits == 7 || dataBits == 8) ? dataBits : 7;
            Parity = parity;
            StopBits = stopBits;
            TimeoutMs = timeoutMs >= 300 ? timeoutMs : 1500;
        }

        public bool Connect()
        {
            lock (_portLock)
            {
                DisconnectInternal();
                try
                {
                    SerialPort sp = new SerialPort();
                    sp.PortName = PortName;
                    sp.BaudRate = BaudRate;
                    sp.Parity = Parity;
                    sp.DataBits = DataBits;
                    sp.StopBits = StopBits;
                    sp.ReadTimeout = TimeoutMs;
                    sp.WriteTimeout = TimeoutMs;
                    sp.ReadBufferSize = 1024;
                    sp.WriteBufferSize = 1024;
                    sp.Open();

                    _serialPort = sp;
                    return _serialPort.IsOpen;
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
            lock (_portLock)
            {
                DisconnectInternal();
            }
        }

        private void DisconnectInternal()
        {
            try
            {
                if (_serialPort != null)
                {
                    if (_serialPort.IsOpen)
                    {
                        _serialPort.Close();
                    }
                    _serialPort.Dispose();
                    _serialPort = null;
                }
            }
            catch
            {
            }
        }

        private static void ComputeCheckSum(byte[] data, int startPos, int endPos, out byte sum0, out byte sum1)
        {
            int sum = 0;
            for (int i = startPos; i <= endPos; i++)
            {
                sum += data[i];
            }
            string hex = string.Format("{0:X2}", sum & 0xFF);
            sum1 = (byte)hex[0];
            sum0 = (byte)hex[1];
        }

        private static void Dec2Ascii(byte value, out byte ascii0, out byte ascii1)
        {
            string hex = string.Format("{0:X2}", value);
            ascii1 = (byte)hex[0];
            ascii0 = (byte)hex[1];
        }

        private static byte[] AddressToAscii(RegisterType regType, int address)
        {
            byte[] outAddr = new byte[4];
            string strAddr = "0000";

            switch (regType)
            {
                case RegisterType.RX:
                    strAddr = string.Format("{0:X4}", (address / 8) + 0x0080);
                    break;
                case RegisterType.RY:
                    strAddr = string.Format("{0:X4}", (address / 8) + 0x00A0);
                    break;
                case RegisterType.RM:
                    strAddr = string.Format("{0:X4}", (address / 8) + 0x0100);
                    break;
                case RegisterType.WY:
                    strAddr = string.Format("{0:X4}", address + 0x0500);
                    break;
                case RegisterType.WM:
                    strAddr = string.Format("{0:X4}", address + 0x0800);
                    break;
                case RegisterType.D:
                    strAddr = string.Format("{0:X4}", (address * 2) + 0x1000);
                    break;
            }

            for (int i = 0; i < 4; i++)
            {
                outAddr[3 - i] = (byte)strAddr[i];
            }
            return outAddr;
        }

        private static byte[] AppendCheckSum(byte[] frameWithoutChecksum)
        {
            byte sum0;
            byte sum1;
            ComputeCheckSum(frameWithoutChecksum, 1, frameWithoutChecksum.Length - 1, out sum0, out sum1);

            byte[] finalFrame = new byte[frameWithoutChecksum.Length + 2];
            Array.Copy(frameWithoutChecksum, 0, finalFrame, 0, frameWithoutChecksum.Length);
            finalFrame[frameWithoutChecksum.Length] = sum1;
            finalFrame[frameWithoutChecksum.Length + 1] = sum0;
            return finalFrame;
        }

        private bool ReadAckByte()
        {
            long startTicks = DateTime.Now.Ticks;
            while (true)
            {
                if (_serialPort.BytesToRead > 0)
                {
                    int ch = _serialPort.ReadByte();
                    return ch == CMD_ACK;
                }
                if (TimeSpan.FromTicks(DateTime.Now.Ticks - startTicks).TotalMilliseconds > 2000)
                {
                    return false;
                }
            }
        }

        private byte[] ReadStxToEtxFrame(int expectedPayloadChars)
        {
            long startTicks = DateTime.Now.Ticks;
            List<byte> buffer = new List<byte>();
            bool headerFound = false;
            int totalExpected = 1 + expectedPayloadChars + 1; // STX + payload + ETX

            while (true)
            {
                if (_serialPort.BytesToRead > 0)
                {
                    byte ch = (byte)_serialPort.ReadByte();
                    if (ch == CMD_STX)
                    {
                        headerFound = true;
                        buffer.Clear();
                    }
                    if (headerFound)
                    {
                        buffer.Add(ch);
                        if (buffer.Count == totalExpected && ch == CMD_ETX)
                        {
                            // Đọc bỏ 2 byte checksum cuối nếu có
                            return buffer.ToArray();
                        }
                    }
                }

                if (TimeSpan.FromTicks(DateTime.Now.Ticks - startTicks).TotalMilliseconds > 2000)
                {
                    return null;
                }
            }
        }

        public int GetSingleBit(string register, out bool value)
        {
            value = false;
            if (!Connected || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            string prefix = clean.Substring(0, 1);
            int addr;
            if (!int.TryParse(clean.Substring(1), out addr))
            {
                return 1;
            }

            RegisterType regType;
            if (prefix == "X")
            {
                regType = RegisterType.RX;
            }
            else if (prefix == "Y")
            {
                regType = RegisterType.RY;
            }
            else if (prefix == "M")
            {
                regType = RegisterType.RM;
            }
            else
            {
                return 1;
            }

            byte[] addrArr = AddressToAscii(regType, addr);
            byte[] rawFrame = new byte[] { CMD_STX, CMD_R, addrArr[3], addrArr[2], addrArr[1], addrArr[0], 0x30, 0x31, CMD_ETX };
            byte[] sendFrame = AppendCheckSum(rawFrame);

            lock (_portLock)
            {
                try
                {
                    _serialPort.DiscardInBuffer();
                    _serialPort.Write(sendFrame, 0, sendFrame.Length);
                    byte[] resp = ReadStxToEtxFrame(2);
                    if (resp == null)
                    {
                        return 1;
                    }

                    string hexStr = "" + (char)resp[1] + (char)resp[2];
                    int byteVal = Convert.ToInt32(hexStr, 16);
                    int bitPos = addr % 8;
                    value = ((byteVal >> bitPos) & 0x01) == 1;
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }
        }

        public int GetMultiBit(string register, int length, out bool[] values)
        {
            values = new bool[0];
            if (length <= 0 || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            string prefix = clean.Substring(0, 1);
            int baseAddr;
            if (!int.TryParse(clean.Substring(1), out baseAddr))
            {
                return 1;
            }

            bool[] result = new bool[length];
            for (int i = 0; i < length; i++)
            {
                bool bitVal;
                int st = GetSingleBit(prefix + (baseAddr + i).ToString(), out bitVal);
                if (st != 0)
                {
                    return st;
                }
                result[i] = bitVal;
            }

            values = result;
            return 0;
        }

        public int SetSingleBit(string register, bool value)
        {
            if (!Connected || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            string prefix = clean.Substring(0, 1);
            int addr;
            if (!int.TryParse(clean.Substring(1), out addr))
            {
                return 1;
            }

            RegisterType regType;
            if (prefix == "Y")
            {
                regType = RegisterType.WY;
            }
            else if (prefix == "M")
            {
                regType = RegisterType.WM;
            }
            else
            {
                return 1;
            }

            byte cmd = value ? CMD_SET : CMD_RST;
            byte[] addrArr = AddressToAscii(regType, addr);
            byte[] rawFrame = new byte[] { CMD_STX, cmd, addrArr[1], addrArr[0], addrArr[3], addrArr[2], CMD_ETX };
            byte[] sendFrame = AppendCheckSum(rawFrame);

            lock (_portLock)
            {
                try
                {
                    _serialPort.DiscardInBuffer();
                    _serialPort.Write(sendFrame, 0, sendFrame.Length);
                    bool ackOk = ReadAckByte();
                    return ackOk ? 0 : 1;
                }
                catch
                {
                    return 1;
                }
            }
        }

        public int GetSingleRegister_Int16(string register, out int value)
        {
            value = 0;
            if (!Connected || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            if (!clean.StartsWith("D"))
            {
                return 1;
            }

            int addr;
            if (!int.TryParse(clean.Substring(1), out addr))
            {
                return 1;
            }

            byte[] addrArr = AddressToAscii(RegisterType.D, addr);
            byte[] rawFrame = new byte[] { CMD_STX, CMD_R, addrArr[3], addrArr[2], addrArr[1], addrArr[0], 0x30, 0x32, CMD_ETX };
            byte[] sendFrame = AppendCheckSum(rawFrame);

            lock (_portLock)
            {
                try
                {
                    _serialPort.DiscardInBuffer();
                    _serialPort.Write(sendFrame, 0, sendFrame.Length);
                    byte[] resp = ReadStxToEtxFrame(4);
                    if (resp == null)
                    {
                        return 1;
                    }

                    string hex = "" + (char)resp[3] + (char)resp[4] + (char)resp[1] + (char)resp[2];
                    value = Convert.ToInt16(hex, 16);
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }
        }

        public int GetSingleRegister_Int32(string register, out int value)
        {
            value = 0;
            if (!Connected || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            if (!clean.StartsWith("D"))
            {
                return 1;
            }

            int addr;
            if (!int.TryParse(clean.Substring(1), out addr))
            {
                return 1;
            }

            byte[] addrArr = AddressToAscii(RegisterType.D, addr);
            byte[] rawFrame = new byte[] { CMD_STX, CMD_R, addrArr[3], addrArr[2], addrArr[1], addrArr[0], 0x30, 0x34, CMD_ETX };
            byte[] sendFrame = AppendCheckSum(rawFrame);

            lock (_portLock)
            {
                try
                {
                    _serialPort.DiscardInBuffer();
                    _serialPort.Write(sendFrame, 0, sendFrame.Length);
                    byte[] resp = ReadStxToEtxFrame(8);
                    if (resp == null)
                    {
                        return 1;
                    }

                    string hex = "" + (char)resp[7] + (char)resp[8] + (char)resp[5] + (char)resp[6]
                               + (char)resp[3] + (char)resp[4] + (char)resp[1] + (char)resp[2];
                    value = Convert.ToInt32(hex, 16);
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }
        }

        public int GetMultiRegister_Int16(string register, int length, out int[] values)
        {
            values = new int[0];
            if (length <= 0 || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            if (!clean.StartsWith("D"))
            {
                return 1;
            }

            int baseAddr;
            if (!int.TryParse(clean.Substring(1), out baseAddr))
            {
                return 1;
            }

            int[] result = new int[length];
            for (int i = 0; i < length; i++)
            {
                int val;
                int st = GetSingleRegister_Int16("D" + (baseAddr + i).ToString(), out val);
                if (st != 0)
                {
                    return st;
                }
                result[i] = val;
            }

            values = result;
            return 0;
        }

        public int SetSingleRegister_Int16(string register, short value)
        {
            if (!Connected || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            if (!clean.StartsWith("D"))
            {
                return 1;
            }

            int addr;
            if (!int.TryParse(clean.Substring(1), out addr))
            {
                return 1;
            }

            byte[] addrArr = AddressToAscii(RegisterType.D, addr);
            byte ascii0;
            byte ascii1;
            byte ascii2;
            byte ascii3;
            Dec2Ascii((byte)(value & 0xFF), out ascii0, out ascii1);
            Dec2Ascii((byte)((value >> 8) & 0xFF), out ascii2, out ascii3);

            byte[] rawFrame = new byte[]
            {
                CMD_STX, CMD_W,
                addrArr[3], addrArr[2], addrArr[1], addrArr[0],
                0x30, 0x32,
                ascii1, ascii0, ascii3, ascii2,
                CMD_ETX
            };
            byte[] sendFrame = AppendCheckSum(rawFrame);

            lock (_portLock)
            {
                try
                {
                    _serialPort.DiscardInBuffer();
                    _serialPort.Write(sendFrame, 0, sendFrame.Length);
                    bool ackOk = ReadAckByte();
                    return ackOk ? 0 : 1;
                }
                catch
                {
                    return 1;
                }
            }
        }

        public int SetMultiRegister_Int16(string register, int[] values)
        {
            if (values == null || values.Length == 0 || string.IsNullOrWhiteSpace(register) || register.Length < 2)
            {
                return 1;
            }

            string clean = register.Trim().ToUpperInvariant();
            if (!clean.StartsWith("D"))
            {
                return 1;
            }

            int baseAddr;
            if (!int.TryParse(clean.Substring(1), out baseAddr))
            {
                return 1;
            }

            for (int i = 0; i < values.Length; i++)
            {
                int st = SetSingleRegister_Int16("D" + (baseAddr + i).ToString(), (short)values[i]);
                if (st != 0)
                {
                    return st;
                }
            }
            return 0;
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
                words[i] = BitConverter.ToInt16(padded, i * 2);
            }

            return SetMultiRegister_Int16(register, words);
        }
    }
}
