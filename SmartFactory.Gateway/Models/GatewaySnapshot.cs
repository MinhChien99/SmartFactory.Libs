using System;

namespace SmartFactory.Gateway.Models
{
    #region Trang thai va anh chup du lieu Gateway

    public enum GatewayConnectionState
    {
        Init = 0,
        Online = 1,
        Offline = 2
    }

    public class GatewayBlock
    {
        public int StartAddress { get; set; }
        public int Quantity { get; set; }
        public GatewayFunctionCode FunctionCode { get; set; }

        /// <summary>
        /// Khoi tao mot khoi thanh ghi can doc tu Gateway.
        /// </summary>
        public GatewayBlock(int startAddress, int quantity, GatewayFunctionCode functionCode)
        {
            StartAddress = startAddress;
            Quantity = quantity;
            FunctionCode = functionCode;
        }
    }

    public class GatewaySnapshot
    {
        public int GatewayId { get; set; }
        public string GatewayName { get; set; }
        public string IpAddress { get; set; }
        public int Port { get; set; }
        public GatewayConnectionState State { get; set; }
        public int HeartbeatValue { get; set; }
        public long LastReadDurationMs { get; set; }
        public DateTime LastUpdateTime { get; set; }
        public string LastError { get; set; }
        public int[] Registers { get; set; }

        /// <summary>
        /// Tra ve true neu Gateway dang Online va co du lieu thanh ghi hop le.
        /// </summary>
        public bool IsOnline
        {
            get
            {
                return State == GatewayConnectionState.Online && HeartbeatValue >= 0 && Registers != null;
            }
        }

        /// <summary>
        /// Doc an toan gia tri thanh ghi theo chi so mang (co kiem tra bien).
        /// </summary>
        public bool TryGetRegister(int registerIndex, out int value)
        {
            value = 0;
            if (Registers == null)
            {
                return false;
            }
            if (registerIndex < 0 || registerIndex >= Registers.Length)
            {
                return false;
            }
            value = Registers[registerIndex];
            return true;
        }
    }

    public class GatewayTestResult
    {
        public bool IsSuccess { get; set; }
        public int HeartbeatValue { get; set; }
        public long ElapsedMs { get; set; }
        public string Message { get; set; }
    }

    #endregion
}
