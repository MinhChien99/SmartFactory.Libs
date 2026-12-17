# SmartFactory.Common — Mục lục API Thư viện Dùng chung

> Target: `.NET Framework 4.7.2` | `AnyCPU` (có fallback `x86`) | C# 7.3 | Không phụ thuộc ngược vào ứng dụng chính.

---

## 1. MVVM Base (`SmartFactory.ViewModels` — `ViewModels\ViewModelBase.cs`)
- **`ViewModelBase`**: triển khai `INotifyPropertyChanged`, cung cấp `SetProperty<T>(ref T field, T value, [CallerMemberName] string propName)` và `OnPropertyChanged(string propName)`.
- **`RelayCommand`**, **`RelayCommand<T>`**: triển khai `ICommand`, hỗ trợ `RaiseCanExecuteChanged()`.

## 2. Console WPF (`SmartFactory.Behaviors`, `SmartFactory.Models`)
- **`ConsoleBehavior`** (`Behaviors\ConsoleBehavior.cs`): Attached properties `Logs` (`ObservableCollection<ConsoleLogModel>`), `MaxLines` (`int`), và `GetLevelColor(ConsoleLogLevel)`.
- **`ConsoleLogModel`**, **`ConsoleLogLevel`** (`Models\ConsoleLogModel.cs`): `Debug`, `Info`, `Success`, `Warning`, `Error`.

## 3. Đọc DataRow An toàn (`SmartFactory.Models` — `Models\DataRowReader.cs`)
- `DataRowReader.GetString(DataRow, string, string)`
- `DataRowReader.GetInt(DataRow, string, int)`
- `DataRowReader.GetDouble(DataRow, string, double)`
- `DataRowReader.GetBool(DataRow, string, bool)`

## 4. Tiện ích Chuyển đổi, File & Excel `.xlsx` Gốc (`SmartFactory.Extension` — `Extension\Lib.cs`)
- **Excel `.xlsx` gốc (không cần Office, an toàn `FileShare.ReadWrite` qua `MemoryStream`):**
  - `ReadExcelSheets(string filePath)` → `DataSet`
  - `ReadExcelFile(string filePath)` → `DataTable`
  - `ExportDataTableToXlsx(DataTable dt, string filePath)`
  - `ExportDataSetToXlsx(DataSet ds, string filePath)`
  - `DatatableToCSV(DataTable dt, string filePath)`
- **Chuyển đổi & Hệ thống:** `ToString`, `ToInt`, `ToInt64`, `ToFloat`, `ToDecimal`, `ToDouble`, `ToBoolean`, `ToBit`, `ToDate*`, `DateToStringVN`, `DateDiff`, `IsFile`, `IsFolder`, `CreateFolder`, `CopyDirectory`, `DeleteFolder`, `WriteLog`, `IsEmail`, `GetHostName`, `EndProcess`.

## 5. REST API Định kiểu mạnh & Mock (`SmartFactory.Service`, `SmartFactory.Models`)
- **Cấu hình & Provider Swap (`Service\ApiService.cs`):**
  - `ApiService.Configure(Func<string, string> urlResolver, Action<string, bool> logger)`
  - `ApiService.SetProvider(IApiService provider)` / `ApiService.ResetProvider()`
  - `ApiService.Instance` (`IApiService`)
  - `GetAsync<TReq, TRes>(apiKey, queryModel)`
  - `PostAsync<TReq, TRes>(apiKey, requestBody)`
  - `PostWithQueryAsync<TReq, TRes>(apiKey, queryModel)` *(mới — cho API POST truyền Query String)*
- **Các nhóm API chuẩn (`IApiService` — 27 phương thức):**
  - 2DID (`Upload2DIDAsync`, `Check2DIDBarcodeAsync`)
  - Parameter (`UploadMachineParameterAsync`, `GetParameterMasterListV1Async`, `GetParameterMasterListV2Async`, `GetMachineParameterAsync`)
  - AutoRecipe (`GetAutoRecipeV1Async`, `GetAutoRecipeSmtV2Async`, `GetAutoRecipeV3Async`)
  - SCADA & Error (`GetMachineErrorListAsync`, `UploadMachineErrorAsync`, `UploadMachineStatusAsync`)
  - Production / Lock / Mail / Buyoff / AQL (`GetModelAndMpnByLotAsync`, `GetModelByLotAsync`, `CheckLockSmtAsync`, `CheckLockBareflexAsync`, `SendLockSmtAsync`, `SendLockBareflexAsync`, `SendMailAsync`, `GetLatestLotBuyoffAsync`, `UploadBareflexAqlAsync`, `GetBakingBuyoffAsync`)
  - **ToolJig & Filter:**
    - `GetToolJigUsageAsync(GetToolJigUsageRequest)`
    - `UpdateToolJigPunchAsync(UpdateToolJigPunchRequest)` *(POST JSON body)*
    - `UpdateToolJigPunchQueryAsync(UpdateToolJigPunchRequest)` *(POST Query String — dùng cho Filter)*
    - `GetAllToolJigByDeviceIdAsync(GetToolJigByDeviceRequest)` *(`ToolJigUsageItem` hỗ trợ đầy đủ `isFilterUsed`, `isFilterOK`, `lastResetTime`)*
    - `MarkFilterUsedAsync(MarkFilterUsedRequest)` *(POST Query String `/api/v1/tooljig/mark-filter-used?filterId=...`)*
- **`MockApiService`** (`Service\MockApiService.cs`): hỗ trợ `SimulatedDelayMs`, `MockDataFolder` (đọc file mẫu `{deviceId}.txt`/`{deviceId}.json` hoặc tự sinh dữ liệu Filter), `ClearMockLocks()`.
