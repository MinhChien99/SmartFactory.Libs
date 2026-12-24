# SmartFactory.Gateway — Mục lục API Thư viện Đọc Đa Gateway

> Target: `.NET Framework 4.7.2` | `AnyCPU` (có fallback `x86`) | C# 7.3 | Độc lập hoàn toàn với UI, Database và logic hiệu chuẩn nghiệp vụ.

---

## 1. Models (`SmartFactory.Gateway.Models`)
- **`GatewayConfig`** (`Models\GatewayConfig.cs`):
  - Cấu hình 1 Gateway: `GatewayId`, `GatewayName`, `IpAddress`, `Port`, `SlaveId`, `StartRegister`, `EndRegister`, `CheckRegister`, `BlockSize` (mặc định `100`), `AddressOffset` (mặc định `1` tương thích 1-based), `TimeoutMs`, `ScanIntervalMs`, `FunctionCode` (`GatewayFunctionCode`).
  - `Clone()`: tạo bản sao cấu hình an toàn.
- **`GatewaySnapshot`**, **`GatewayConnectionState`**, **`GatewayBlock`**, **`GatewayTestResult`** (`Models\GatewaySnapshot.cs`):
  - `GatewayConnectionState`: `Init`, `Online`, `Offline`.
  - `GatewaySnapshot`: `GatewayId`, `GatewayName`, `IpAddress`, `Port`, `State`, `IsOnline`, `HeartbeatValue`, `LastReadDurationMs`, `LastUpdateTime`, `LastError`, `Registers` (`int[]`), `TryGetRegister(int registerIndex, out int value)`.

## 2. Drivers (`SmartFactory.Gateway.Drivers`)
- **`IGatewayClient`** (`Drivers\IGatewayClient.cs`):
  - `Connected`, `Connect()`, `Disconnect()`, `ReadHoldingRegisters`, `ReadInputRegisters`, `ReadCoils`, `ReadDiscreteInputs`, `WriteSingleRegister`, `ReadBlock`.
- **`ModbusTcpGatewayClient`** (`Drivers\ModbusTcpGatewayClient.cs`):
  - Cài đặt Modbus TCP/IP thuần (MBAP + PDU, không cần `EasyModbus.dll`), hỗ trợ FC01/FC02/FC03/FC04/FC06, đọc đủ byte chống cắt mảnh, thiết lập `LingerOption(true, 0)` gửi TCP RST chống treo port.

## 3. Core (`SmartFactory.Gateway.Core`)
- **`GatewayBlockPlanner`** (`Core\GatewayBlockPlanner.cs`):
  - `BuildRangeBlocks(GatewayConfig)` → chia dải `[StartRegister..EndRegister)` thành các block tối đa 125 thanh ghi.
  - `CalculateBufferLength(GatewayConfig)` → tính kích thước bộ đệm `Registers`.
- **`GatewayWorker`** (`Core\GatewayWorker.cs`):
  - 1 `async` worker độc lập cho 1 Gateway: tự quản lý kết nối, ghi & kiểm tra Heartbeat (`CheckRegister`), đọc tuần tự các block, backoff reconnect `2s → 4s → 8s`, `GetSnapshot(bool copyRegisters)`.
- **`GatewayManager`** (`Core\GatewayManager.cs`):
  - Điều phối đa Gateway: `SetLogger`, `LoadGateways`, `StartAll`, `StopAll`, `GetGatewayIds`, `TryGetSnapshot`, `GetAllSnapshots`, `TryReadCachedRegister`, event `SnapshotUpdated`.
  - `GatewayManager.TestConnectionAsync(GatewayConfig)` → kiểm tra kết nối & đọc thử thanh ghi (dùng cho màn hình Cài đặt).
