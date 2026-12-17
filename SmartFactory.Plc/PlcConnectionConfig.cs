namespace SmartFactory.Plc
{
    /// <summary>
    /// Cấu hình kết nối PLC đầy đủ cho cả 6 giao thức (TCP/IP, Serial COM, MX Component).
    /// POCO thuần, không phụ thuộc WPF hay SQLite.
    /// </summary>
    public class PlcConnectionConfig
    {
        public int ID { get; set; }
        public string PLCName { get; set; } = "";
        public string ConnectionType { get; set; } = "MC_Protocol";
        public string PLCType { get; set; } = "Mitsubishi_Q";

        // Tham số TCP/IP (MC_Protocol, Mitsubishi_1E, Modbus_TCP, Omron_FINS)
        public string IP_PLC { get; set; } = "192.168.1.10";
        public int Port_PLC { get; set; } = 5000;

        // Tham số Trạm (MX_Component: Logical Station Number | Modbus_TCP: Slave/Unit ID)
        public int StationNo { get; set; } = 1;

        // Tham số Serial (FX_Serial)
        public string ComPort { get; set; } = "COM1";
        public int BaudRate { get; set; } = 9600;
        public int DataBits { get; set; } = 7;
        public string Parity { get; set; } = "Even";
        public string StopBits { get; set; } = "One";

        // Tham số chung & mở rộng (TimeoutMs | ExtraParam: MC3E/MC4E hoặc Password MX)
        public int TimeoutMs { get; set; } = 2000;
        public string ExtraParam { get; set; } = "";
    }
}
