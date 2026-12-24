using System;

namespace SmartFactory.Gateway.Models
{
    #region Cau hinh ket noi Gateway

    public enum GatewayFunctionCode
    {
        ReadCoils = 1,
        ReadDiscreteInputs = 2,
        ReadHoldingRegisters = 3,
        ReadInputRegisters = 4
    }

    public class GatewayConfig
    {
        private int _gatewayId;
        private string _gatewayName = "";
        private string _ipAddress = "127.0.0.1";
        private int _port = 502;
        private byte _slaveId = 1;
        private int _startRegister = 0;
        private int _endRegister = 200;
        private int _checkRegister = 600;
        private int _blockSize = 100;
        private int _addressOffset = 1;
        private int _timeoutMs = 2000;
        private int _scanIntervalMs = 100;
        private GatewayFunctionCode _functionCode = GatewayFunctionCode.ReadHoldingRegisters;

        public int GatewayId
        {
            get { return _gatewayId; }
            set { _gatewayId = value; }
        }

        public string GatewayName
        {
            get { return _gatewayName; }
            set { _gatewayName = value ?? ""; }
        }

        public string IpAddress
        {
            get { return _ipAddress; }
            set { _ipAddress = value ?? ""; }
        }

        public int Port
        {
            get { return _port; }
            set { _port = value; }
        }

        public byte SlaveId
        {
            get { return _slaveId; }
            set { _slaveId = value; }
        }

        public int StartRegister
        {
            get { return _startRegister; }
            set { _startRegister = value; }
        }

        public int EndRegister
        {
            get { return _endRegister; }
            set { _endRegister = value; }
        }

        public int CheckRegister
        {
            get { return _checkRegister; }
            set { _checkRegister = value; }
        }

        public int BlockSize
        {
            get { return _blockSize; }
            set { _blockSize = value; }
        }

        /// <summary>
        /// Do lech chi so khi ghi vao mang Registers (mac dinh = 1 de tuong thich he 1-based cua Epaper_register).
        /// </summary>
        public int AddressOffset
        {
            get { return _addressOffset; }
            set { _addressOffset = value; }
        }

        public int TimeoutMs
        {
            get { return _timeoutMs; }
            set { _timeoutMs = value; }
        }

        public int ScanIntervalMs
        {
            get { return _scanIntervalMs; }
            set { _scanIntervalMs = value; }
        }

        public GatewayFunctionCode FunctionCode
        {
            get { return _functionCode; }
            set { _functionCode = value; }
        }

        /// <summary>
        /// Tao ban sao cau hinh doc lap de tranh thay doi dong thoi khi dang quet.
        /// </summary>
        public GatewayConfig Clone()
        {
            GatewayConfig copy = new GatewayConfig();
            copy.GatewayId = _gatewayId;
            copy.GatewayName = _gatewayName;
            copy.IpAddress = _ipAddress;
            copy.Port = _port;
            copy.SlaveId = _slaveId;
            copy.StartRegister = _startRegister;
            copy.EndRegister = _endRegister;
            copy.CheckRegister = _checkRegister;
            copy.BlockSize = _blockSize;
            copy.AddressOffset = _addressOffset;
            copy.TimeoutMs = _timeoutMs;
            copy.ScanIntervalMs = _scanIntervalMs;
            copy.FunctionCode = _functionCode;
            return copy;
        }
    }

    #endregion
}
