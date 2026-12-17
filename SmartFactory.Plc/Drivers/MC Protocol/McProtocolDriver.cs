using MC_Protocol_NTT;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi dòng Q / iQ-R / L qua MC Protocol 3E/4E (TCP/IP).
    /// </summary>
    public class McProtocolDriver : IPlcDriver
    {
        private readonly MC_Protocol _plc;
        public string IP { get; set; }
        public int Port { get; set; }
        public string FrameType { get; set; }
        public int TimeoutMs { get; set; }

        public bool Connected
        {
            get
            {
                if (_plc == null)
                {
                    return false;
                }
                return _plc.Connected;
            }
        }

        /// <summary>
        /// Khởi tạo driver MC Protocol TCP mặc định (khung MC3E, timeout 2000ms).
        /// </summary>
        public McProtocolDriver(string ip, int port)
            : this(ip, port, "MC3E", 2000)
        {
        }

        /// <summary>
        /// Khởi tạo driver MC Protocol TCP với khung truyền (MC3E/MC4E) và thời gian chờ tùy chỉnh.
        /// </summary>
        public McProtocolDriver(string ip, int port, string frameType, int timeoutMs)
        {
            IP = ip;
            Port = port;
            FrameType = string.IsNullOrWhiteSpace(frameType) ? "MC3E" : frameType.Trim();
            TimeoutMs = timeoutMs >= 300 ? timeoutMs : 2000;
            _plc = new MC_Protocol(true);
            _plc.FrameType = FrameType;
            _plc.TimeoutMs = TimeoutMs;
        }

        /// <summary>
        /// Thiết lập kết nối TCP tới PLC Mitsubishi.
        /// </summary>
        public bool Connect()
        {
            _plc.IP_Adress = IP;
            _plc.Port = Port;
            _plc.FrameType = FrameType;
            _plc.TimeoutMs = TimeoutMs;
            _plc.Disconnect();
            _plc.Connect();
            return _plc.Connected;
        }

        public void Disconnect()
        {
            if (_plc != null)
            {
                _plc.Disconnect();
            }
        }

        public int GetSingleBit(string register, out bool value)
        {
            return _plc.GetSingleBit(register, out value);
        }

        public int GetMultiBit(string register, int length, out bool[] values)
        {
            return _plc.GetMultiBit(register, length, out values);
        }

        public int SetSingleBit(string register, bool value)
        {
            return _plc.SetSingleBit(register, value);
        }

        public int GetSingleRegister_Int16(string register, out int value)
        {
            return _plc.GetSingleRegister_Int16(register, out value);
        }

        public int GetSingleRegister_Int32(string register, out int value)
        {
            return _plc.GetSingleRegister_Int32(register, out value);
        }

        public int GetMultiRegister_Int16(string register, int length, out int[] values)
        {
            return _plc.GetMultiRegister_Int16(register, length, out values);
        }

        public int SetSingleRegister_Int16(string register, short value)
        {
            return _plc.SetSingleRegister_Int16(register, value);
        }

        public int SetMultiRegister_Int16(string register, int[] values)
        {
            return _plc.SetMultiRegister_Int16(register, values);
        }

        public int GetRegister_String(string register, int length, out string value)
        {
            return _plc.GetRegister_String(register, length, out value);
        }

        public int SetRegister_String(string register, string value)
        {
            return _plc.SetRegister_String(register, value);
        }
    }
}
