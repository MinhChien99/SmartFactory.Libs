# SmartFactory.Plc — Mục lục API Tầng Đa PLC

> Target: `.NET Framework 4.7.2` | `AnyCPU` (có fallback `x86`) | C# 7.3 | Độc lập hoàn toàn với UI và Database.

---

## 1. Interface Chuẩn (`IPlcDriver.cs`)
- `bool Connected { get; }`
- `bool Connect()` / `void Disconnect()`
- **Bit:** `GetSingleBit`, `GetMultiBit`, `SetSingleBit`
- **Thanh ghi số:** `GetSingleRegister_Int16`, `GetSingleRegister_Int32`, `GetMultiRegister_Int16`, `SetSingleRegister_Int16`, `SetMultiRegister_Int16`
- **Chuỗi:** `GetRegister_String`, `SetRegister_String`
- Quy ước mã trả về: `0` = thành công, khác `0` = lỗi / mất kết nối.

## 2. Cấu hình & Factory (`PlcConnectionConfig.cs`, `PlcDriverFactory.cs`)
- **`PlcConnectionConfig`**: POCO chứa 14 tham số (`ID`, `PLCName`, `ConnectionType`, `PLCType`, `IP_PLC`, `Port_PLC`, `StationNo`, `ComPort`, `BaudRate`, `DataBits`, `Parity`, `StopBits`, `TimeoutMs`, `ExtraParam`).
- **`PlcDriverFactory.Create(PlcConnectionConfig config, Action<string> onLog = null)`**: Khởi tạo 7 giao thức:
  1. `MC_Protocol` (`McProtocolDriver` — MC 3E/4E qua TCP, đọc đúng chiều dài gói chống cắt mảnh, hỗ trợ `MC3E`/`MC4E`/`MC3E_ASCII`/`MC4E_ASCII` & `TimeoutMs`, tự tính `CPU Monitoring Timer`)
  2. `MC_Protocol_UDP` (`McProtocolUdpDriver` — MC 3E/4E qua UDP, không khóa cứng source port, tắt `SIO_UDP_CONNRESET`, thăm dò chuẩn `Batch Read 0x0401`, hỗ trợ `MC3E`/`MC4E`/`MC3E_ASCII`/`MC4E_ASCII` & `TimeoutMs`)
  3. `Mitsubishi_1E` (`Mitsubishi1EDriver`)
  4. `Modbus_TCP` (`ModbusTcpDriver`)
  5. `FX_Serial` (`FxSerialDriver`)
  6. `Omron_FINS` (`OmronFinsDriver`)
  7. `MX_Component` (`MxComponentDriver`)

## 3. Driver MC cấp thấp (`Drivers\MC Protocol\`)
- `McProtocolCodec` (bộ đóng gói/giải mã chuẩn Mitsubishi SH-080008 cho 3E/4E Binary & ASCII dùng chung TCP + UDP), `McProtocolDriver`, `McProtocolUdpDriver`, cùng lớp tương thích legacy `MC_Protocol`, `McProtocolTcp`, `Support_Convert`.
