# SmartFactory.Libs — Kho Thư viện Dùng chung (.NET Framework 4.7.2)

Kho lưu trữ tập trung các thư viện nền tảng dùng chung cho toàn bộ hệ thống phần mềm công nghiệp WPF / SCADA / MES / PLC Automation của **MinhChien99**.

## 1. Danh sách Thư viện

| Thư viện | Mục lục API | Vai trò chính |
| :--- | :--- | :--- |
| **`SmartFactory.Common`** | [`SmartFactory.Common/LIBRARY_API.md`](SmartFactory.Common/LIBRARY_API.md) | `ViewModelBase`, `RelayCommand`, `ConsoleBehavior`, `DataRowReader`, `Lib` (Excel `.xlsx` gốc không cần Office), `ApiService` / `MockApiService`. |
| **`SmartFactory.Plc`** | [`SmartFactory.Plc/LIBRARY_API.md`](SmartFactory.Plc/LIBRARY_API.md) | `IPlcDriver`, `PlcConnectionConfig`, `PlcDriverFactory` hỗ trợ 7 giao thức: `MC_Protocol` (TCP 3E/4E), `MC_Protocol_UDP` (UDP 3E/4E), `Mitsubishi_1E`, `Modbus_TCP`, `FX_Serial`, `Omron_FINS`, `MX_Component`. |

## 2. Quy trình Đồng bộ Thư viện

### Đẩy thay đổi từ 1 dự án ứng dụng lên GitHub
```powershell
.\Scripts\Sync-FromApp.ps1 -AppSolutionDir "D:\Chien\FilterManagement\FilterManagement" -CommitMessage "Mo ta thay doi" -Push
```

### Kéo bản thư viện mới nhất từ GitHub vào 1 dự án ứng dụng
```powershell
.\Scripts\Sync-ToApp.ps1 -AppSolutionDir "D:\Chien\<TenDuAn>" -Pull
```

## 3. Quy tắc Bảo trì
- Mọi thay đổi API public trong thư viện phải cập nhật song song file `LIBRARY_API.md` tương ứng.
- Build kiểm chứng `SmartFactory.Libs.sln` (`Debug|x86`) đạt 0 lỗi trước khi commit và push lên GitHub.
