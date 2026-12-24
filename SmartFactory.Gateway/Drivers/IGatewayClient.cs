using SmartFactory.Gateway.Models;
using System;

namespace SmartFactory.Gateway.Drivers
{
    /// <summary>
    /// Giao dien chuan giao tiep voi mot Modbus Gateway.
    /// </summary>
    public interface IGatewayClient : IDisposable
    {
        bool Connected { get; }
        bool Connect();
        void Disconnect();
        bool ReadHoldingRegisters(int startAddress, int quantity, out int[] values, out string error);
        bool ReadInputRegisters(int startAddress, int quantity, out int[] values, out string error);
        bool ReadCoils(int startAddress, int quantity, out int[] values, out string error);
        bool ReadDiscreteInputs(int startAddress, int quantity, out int[] values, out string error);
        bool WriteSingleRegister(int address, int value, out string error);
        bool ReadBlock(GatewayBlock block, out int[] values, out string error);
    }
}
