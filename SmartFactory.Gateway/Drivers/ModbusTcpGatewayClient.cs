using SmartFactory.Gateway.Models;
using System;
using System.Net.Sockets;

namespace SmartFactory.Gateway.Drivers
{
    /// <summary>
    /// Client giao tiep Modbus TCP/IP thuan (MBAP + PDU, khong phu thuoc EasyModbus),
    /// co co che LingerOption(true, 0) gui TCP RST chong treo port khi ngat ket noi.
    /// </summary>
    public class ModbusTcpGatewayClient : IGatewayClient
    {
        #region Truong du lieu va cau hinh

        private readonly object _commLock = new object();
        private readonly string _ipAddress;
        private readonly int _port;
        private readonly byte _slaveId;
        private readonly int _timeoutMs;

        private TcpClient _client;
        private NetworkStream _stream;
        private bool _connected;
        private ushort _transactionId = 1;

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

        #endregion

        #region Khoi tao va Ket noi

        /// <summary>
        /// Khoi tao ModbusTcpGatewayClient voi dia chi IP, Port, SlaveId va Timeout.
        /// </summary>
        public ModbusTcpGatewayClient(string ipAddress, int port, byte slaveId = 1, int timeoutMs = 2000)
        {
            _ipAddress = ipAddress ?? "";
            _port = port > 0 ? port : 502;
            _slaveId = slaveId;
            _timeoutMs = timeoutMs > 200 ? timeoutMs : 2000;
        }

        /// <summary>
        /// Mo ket noi TCP toi Gateway co gioi han thoi gian cho.
        /// </summary>
        public bool Connect()
        {
            lock (_commLock)
            {
                DisconnectInternal();
                try
                {
                    TcpClient tcp = new TcpClient();
                    tcp.ReceiveTimeout = _timeoutMs;
                    tcp.SendTimeout = _timeoutMs;
                    tcp.NoDelay = true;

                    IAsyncResult ar = tcp.BeginConnect(_ipAddress, _port, null, null);
                    bool signaled = ar.AsyncWaitHandle.WaitOne(_timeoutMs, false);
                    if (!signaled || !tcp.Connected)
                    {
                        try
                        {
                            tcp.Close();
                        }
                        catch
                        {
                        }
                        _connected = false;
                        return false;
                    }

                    tcp.EndConnect(ar);
                    tcp.LingerState = new LingerOption(true, 0);

                    _client = tcp;
                    _stream = tcp.GetStream();
                    _stream.ReadTimeout = _timeoutMs;
                    _stream.WriteTimeout = _timeoutMs;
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

        /// <summary>
        /// Dong ket noi TCP va gui RST de giai phong port ngay lap tuc.
        /// </summary>
        public void Disconnect()
        {
            lock (_commLock)
            {
                DisconnectInternal();
            }
        }

        /// <summary>
        /// Giai phong tai nguyen ket noi.
        /// </summary>
        public void Dispose()
        {
            Disconnect();
        }

        /// <summary>
        /// Dong stream va socket ben trong vung khoa.
        /// </summary>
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
            }
            catch
            {
            }

            try
            {
                if (_client != null)
                {
                    if (_client.Client != null)
                    {
                        _client.Client.LingerState = new LingerOption(true, 0);
                    }
                    _client.Close();
                    _client = null;
                }
            }
            catch
            {
            }
        }

        #endregion

        #region Giao tiep khung MBAP / PDU

        /// <summary>
        /// Gui khung Modbus TCP PDU va doc phan hoi chinh xac theo chieu dai MBAP.
        /// </summary>
        private byte[] SendPdu(byte[] pdu, out string error)
        {
            error = "";
            if (_stream == null || !Connected)
            {
                error = "Chua ket noi toi Gateway.";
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
                frame[6] = _slaveId;
                Array.Copy(pdu, 0, frame, 7, pdu.Length);

                _stream.Write(frame, 0, frame.Length);
                _stream.Flush();

                byte[] mbap = ReadExactBytes(7);
                if (mbap == null)
                {
                    error = "Mat ket noi khi doc header MBAP.";
                    DisconnectInternal();
                    return null;
                }

                int respLen = ((mbap[4] << 8) | mbap[5]) - 1;
                if (respLen <= 0 || respLen > 512)
                {
                    error = "Chieu dai goi phan hoi Modbus khong hop le: " + respLen;
                    DisconnectInternal();
                    return null;
                }

                byte[] respPdu = ReadExactBytes(respLen);
                if (respPdu == null)
                {
                    error = "Mat ket noi khi doc noi dung PDU.";
                    DisconnectInternal();
                    return null;
                }

                if ((respPdu[0] & 0x80) != 0)
                {
                    byte exCode = respPdu.Length > 1 ? respPdu[1] : (byte)0;
                    error = "Modbus Exception Code: 0x" + exCode.ToString("X2");
                    return null;
                }

                return respPdu;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                DisconnectInternal();
                return null;
            }
        }

        /// <summary>
        /// Doc du so byte yeu cau tu NetworkStream chong cat manh goi TCP.
        /// </summary>
        private byte[] ReadExactBytes(int count)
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

        #endregion

        #region Cac ham doc / ghi thanh ghi Modbus

        /// <summary>
        /// Doc mot block thanh ghi theo GatewayBlock.
        /// </summary>
        public bool ReadBlock(GatewayBlock block, out int[] values, out string error)
        {
            values = new int[0];
            error = "";
            if (block == null)
            {
                error = "Block rong.";
                return false;
            }

            switch (block.FunctionCode)
            {
                case GatewayFunctionCode.ReadCoils:
                    return ReadCoils(block.StartAddress, block.Quantity, out values, out error);
                case GatewayFunctionCode.ReadDiscreteInputs:
                    return ReadDiscreteInputs(block.StartAddress, block.Quantity, out values, out error);
                case GatewayFunctionCode.ReadInputRegisters:
                    return ReadInputRegisters(block.StartAddress, block.Quantity, out values, out error);
                case GatewayFunctionCode.ReadHoldingRegisters:
                default:
                    return ReadHoldingRegisters(block.StartAddress, block.Quantity, out values, out error);
            }
        }

        /// <summary>
        /// Doc Holding Registers (FC03) tra ve mang Int16 (luu trong int[]).
        /// </summary>
        public bool ReadHoldingRegisters(int startAddress, int quantity, out int[] values, out string error)
        {
            return ReadRegistersInternal(0x03, startAddress, quantity, out values, out error);
        }

        /// <summary>
        /// Doc Input Registers (FC04) tra ve mang Int16 (luu trong int[]).
        /// </summary>
        public bool ReadInputRegisters(int startAddress, int quantity, out int[] values, out string error)
        {
            return ReadRegistersInternal(0x04, startAddress, quantity, out values, out error);
        }

        /// <summary>
        /// Doc Coils (FC01) tra ve mang 0/1.
        /// </summary>
        public bool ReadCoils(int startAddress, int quantity, out int[] values, out string error)
        {
            return ReadBitsInternal(0x01, startAddress, quantity, out values, out error);
        }

        /// <summary>
        /// Doc Discrete Inputs (FC02) tra ve mang 0/1.
        /// </summary>
        public bool ReadDiscreteInputs(int startAddress, int quantity, out int[] values, out string error)
        {
            return ReadBitsInternal(0x02, startAddress, quantity, out values, out error);
        }

        /// <summary>
        /// Ghi mot thanh ghi Holding Register (FC06) dung cho Heartbeat hoac dieu khien.
        /// </summary>
        public bool WriteSingleRegister(int address, int value, out string error)
        {
            error = "";
            if (address < 0 || address > ushort.MaxValue)
            {
                error = "Dia chi ghi khong hop le: " + address;
                return false;
            }

            ushort addr = (ushort)address;
            short word = (short)value;

            byte[] pdu = new byte[5];
            pdu[0] = 0x06;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)((word >> 8) & 0xFF);
            pdu[4] = (byte)(word & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu, out error);
            }

            return resp != null;
        }

        /// <summary>
        /// Ham noi bo doc thanh ghi 16-bit (FC03 / FC04).
        /// </summary>
        private bool ReadRegistersInternal(byte functionCode, int startAddress, int quantity, out int[] values, out string error)
        {
            values = new int[0];
            error = "";
            if (startAddress < 0 || startAddress > ushort.MaxValue)
            {
                error = "Dia chi bat dau khong hop le: " + startAddress;
                return false;
            }
            if (quantity <= 0 || quantity > 125)
            {
                error = "So luong thanh ghi doc vuot gioi han (1..125): " + quantity;
                return false;
            }

            ushort addr = (ushort)startAddress;
            byte[] pdu = new byte[5];
            pdu[0] = functionCode;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)(quantity >> 8);
            pdu[4] = (byte)(quantity & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu, out error);
            }

            if (resp == null)
            {
                return false;
            }
            if (resp.Length < 2 + (quantity * 2))
            {
                error = "Du lieu phan hoi ngan hon ky vong.";
                return false;
            }

            int[] result = new int[quantity];
            for (int i = 0; i < quantity; i++)
            {
                int offset = 2 + (i * 2);
                short regVal = (short)((resp[offset] << 8) | resp[offset + 1]);
                result[i] = regVal;
            }

            values = result;
            return true;
        }

        /// <summary>
        /// Ham noi bo doc bit (FC01 / FC02) va tra ve mang 0/1.
        /// </summary>
        private bool ReadBitsInternal(byte functionCode, int startAddress, int quantity, out int[] values, out string error)
        {
            values = new int[0];
            error = "";
            if (startAddress < 0 || startAddress > ushort.MaxValue)
            {
                error = "Dia chi bat dau khong hop le: " + startAddress;
                return false;
            }
            if (quantity <= 0 || quantity > 2000)
            {
                error = "So luong bit vuot gioi han (1..2000): " + quantity;
                return false;
            }

            ushort addr = (ushort)startAddress;
            byte[] pdu = new byte[5];
            pdu[0] = functionCode;
            pdu[1] = (byte)(addr >> 8);
            pdu[2] = (byte)(addr & 0xFF);
            pdu[3] = (byte)(quantity >> 8);
            pdu[4] = (byte)(quantity & 0xFF);

            byte[] resp;
            lock (_commLock)
            {
                resp = SendPdu(pdu, out error);
            }

            if (resp == null || resp.Length < 2)
            {
                return false;
            }

            int[] result = new int[quantity];
            for (int i = 0; i < quantity; i++)
            {
                int byteIdx = 2 + (i / 8);
                int bitIdx = i % 8;
                if (byteIdx < resp.Length)
                {
                    bool bitOn = ((resp[byteIdx] >> bitIdx) & 0x01) != 0;
                    result[i] = bitOn ? 1 : 0;
                }
            }

            values = result;
            return true;
        }

        #endregion
    }
}
