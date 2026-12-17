using SmartFactory.Plc;
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Driver giao tiếp PLC Mitsubishi qua MX Component (ActUtlType COM Late-Binding).
    /// Không yêu cầu tham chiếu Interop.ActUtlTypeLib.dll lúc build; khi chạy trên máy đã cài MX Component
    /// sẽ tự động khởi tạo COM "ActUtlType.ActUtlType" với ActLogicalStationNumber = Port_PLC.
    /// </summary>
    public class MxComponentDriver : IPlcDriver
    {
        private readonly object _commLock = new object();
        private readonly Action<string> _onLog;
        private object _actUtlType;
        private Type _comType;
        private bool _connected;

        public int LogicalStationNumber { get; set; }
        public string Password { get; set; } = "";

        public bool Connected
        {
            get { return _connected && _actUtlType != null; }
        }

        public MxComponentDriver(int logicalStationNumber, string password = "", Action<string> onLog = null)
        {
            LogicalStationNumber = logicalStationNumber;
            Password = password ?? "";
            _onLog = onLog;
        }

        public MxComponentDriver(int logicalStationNumber, Action<string> onLog)
            : this(logicalStationNumber, "", onLog)
        {
        }

        private void WriteLog(string message)
        {
            if (_onLog != null)
            {
                _onLog(message);
            }
        }

        public bool Connect()
        {
            lock (_commLock)
            {
                DisconnectInternal();
                try
                {
                    _comType = Type.GetTypeFromProgID("ActUtlType.ActUtlType");
                    if (_comType == null)
                    {
                        WriteLog("[MX_Component] Máy chưa cài đặt Mitsubishi MX Component (ProgID: ActUtlType.ActUtlType).");
                        _connected = false;
                        return false;
                    }

                    _actUtlType = Activator.CreateInstance(_comType);
                    _comType.InvokeMember(
                        "ActLogicalStationNumber",
                        BindingFlags.SetProperty,
                        null,
                        _actUtlType,
                        new object[] { LogicalStationNumber });

                    if (!string.IsNullOrEmpty(Password))
                    {
                        _comType.InvokeMember(
                            "ActPassword",
                            BindingFlags.SetProperty,
                            null,
                            _actUtlType,
                            new object[] { Password });
                    }

                    object openRes = _comType.InvokeMember(
                        "Open",
                        BindingFlags.InvokeMethod,
                        null,
                        _actUtlType,
                        null);

                    int code = Convert.ToInt32(openRes);
                    if (code == 0)
                    {
                        _connected = true;
                        return true;
                    }

                    DisconnectInternal();
                    return false;
                }
                catch (Exception ex)
                {
                    WriteLog("[MX_Component] Connect Error: " + ex.Message);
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
                if (_actUtlType != null && _comType != null)
                {
                    _comType.InvokeMember("Close", BindingFlags.InvokeMethod, null, _actUtlType, null);
                    Marshal.ReleaseComObject(_actUtlType);
                }
            }
            catch
            {
            }
            finally
            {
                _actUtlType = null;
            }
        }

        public int GetSingleBit(string register, out bool value)
        {
            value = false;
            int intVal;
            int status = GetSingleRegister_Int16(register, out intVal);
            if (status == 0)
            {
                value = (intVal != 0);
                return 0;
            }
            return status;
        }

        public int GetMultiBit(string register, int length, out bool[] values)
        {
            values = new bool[0];
            if (length <= 0)
            {
                return 1;
            }

            int[] raw;
            int status = GetMultiRegister_Int16(register, length, out raw);
            if (status != 0)
            {
                return status;
            }

            bool[] result = new bool[length];
            for (int i = 0; i < length; i++)
            {
                result[i] = raw[i] != 0;
            }

            values = result;
            return 0;
        }

        public int SetSingleBit(string register, bool value)
        {
            return SetSingleRegister_Int16(register, value ? (short)1 : (short)0);
        }

        public int GetSingleRegister_Int16(string register, out int value)
        {
            value = 0;
            lock (_commLock)
            {
                if (!Connected)
                {
                    return 1;
                }

                try
                {
                    object[] args = new object[] { register, 0 };
                    ParameterModifier pmod = new ParameterModifier(2);
                    pmod[0] = false;
                    pmod[1] = true;

                    object res = _comType.InvokeMember(
                        "GetDevice",
                        BindingFlags.InvokeMethod,
                        null,
                        _actUtlType,
                        args,
                        new ParameterModifier[] { pmod },
                        null,
                        null);

                    int code = Convert.ToInt32(res);
                    if (code == 0)
                    {
                        value = Convert.ToInt32(args[1]);
                        return 0;
                    }
                    _connected = false;
                    return code;
                }
                catch
                {
                    _connected = false;
                    return 1;
                }
            }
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
            if (length <= 0)
            {
                return 1;
            }

            lock (_commLock)
            {
                if (!Connected)
                {
                    return 1;
                }

                try
                {
                    int[] readBuffer = new int[length];
                    object[] args = new object[] { register, length, readBuffer[0] };
                    // ReadDeviceBlock trong COM nhận ref int phần tử đầu cho mảng; dùng vòng GetDevice để đảm bảo ổn định Late-Binding
                    int[] result = new int[length];
                    string clean = register.Trim().ToUpperInvariant();
                    string prefix = clean.Substring(0, 1);
                    int baseAddr;
                    bool isNumeric = int.TryParse(clean.Substring(1), out baseAddr);

                    if (!isNumeric)
                    {
                        return 1;
                    }

                    for (int i = 0; i < length; i++)
                    {
                        int singleVal;
                        int st = GetSingleRegister_Int16(prefix + (baseAddr + i).ToString(), out singleVal);
                        if (st != 0)
                        {
                            return st;
                        }
                        result[i] = singleVal;
                    }

                    values = result;
                    return 0;
                }
                catch
                {
                    _connected = false;
                    return 1;
                }
            }
        }

        public int SetSingleRegister_Int16(string register, short value)
        {
            lock (_commLock)
            {
                if (!Connected)
                {
                    return 1;
                }

                try
                {
                    object res = _comType.InvokeMember(
                        "SetDevice",
                        BindingFlags.InvokeMethod,
                        null,
                        _actUtlType,
                        new object[] { register, (int)value });

                    int code = Convert.ToInt32(res);
                    if (code == 0)
                    {
                        return 0;
                    }
                    _connected = false;
                    return code;
                }
                catch
                {
                    _connected = false;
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
            string prefix = clean.Substring(0, 1);
            int baseAddr;
            if (!int.TryParse(clean.Substring(1), out baseAddr))
            {
                return 1;
            }

            for (int i = 0; i < values.Length; i++)
            {
                int st = SetSingleRegister_Int16(prefix + (baseAddr + i).ToString(), (short)values[i]);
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
