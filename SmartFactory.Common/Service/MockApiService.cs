using SmartFactory.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SmartFactory.Service
{
    /// <summary>
    /// Service mô phỏng dữ liệu Server trả về cho toàn bộ 25 API theo tài liệu "APIs - Machine (5).docx".
    /// File này hoàn toàn tách biệt: khi kết nối lại mạng công ty, chỉ cần xóa file này và gỡ dòng
    /// ApiService.SetProvider(new MockApiService()) trong cConfig.cs.
    /// </summary>
    public class MockApiService : IApiService
    {
        private readonly object _stateLock = new object();
        private readonly Action<string> _onLog;

        public MockApiService(Action<string> onLog = null)
        {
            _onLog = onLog;
        }
        private readonly Dictionary<string, List<ApiErrorItem>> _smtLocks = new Dictionary<string, List<ApiErrorItem>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<ApiErrorItem>> _bareflexLocks = new Dictionary<string, List<ApiErrorItem>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _toolJigPunchCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _markedFilterUsed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly JavaScriptSerializer _jsonSerializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        private string _mockDataFolder = "";
        private int _simulatedDelayMs = 80;

        /// <summary>
        /// Thư mục chứa file JSON/TXT mẫu theo DeviceId (VD: 2018010.txt) cho chế độ giả lập offline.
        /// Nếu để trống hoặc không tìm thấy file, MockApiService sẽ tự sinh bộ Filter mẫu.
        /// </summary>
        public string MockDataFolder
        {
            get { return _mockDataFolder; }
            set { _mockDataFolder = value ?? ""; }
        }

        /// <summary>
        /// Độ trễ giả lập mạng (ms) cho mỗi lần gọi API. Đặt = 0 nếu muốn trả về tức thì.
        /// </summary>
        public int SimulatedDelayMs
        {
            get
            {
                return _simulatedDelayMs;
            }
            set
            {
                if (value < 0)
                {
                    _simulatedDelayMs = 0;
                }
                else
                {
                    _simulatedDelayMs = value;
                }
            }
        }

        /// <summary>
        /// Xóa toàn bộ trạng thái khóa máy giả lập trong bộ nhớ.
        /// </summary>
        public void ClearMockLocks()
        {
            lock (_stateLock)
            {
                _smtLocks.Clear();
                _bareflexLocks.Clear();
            }
            LogMock("ClearMockLocks", "Đã xóa toàn bộ trạng thái khóa máy giả lập.");
        }

        private async Task SimulateDelayAsync()
        {
            if (_simulatedDelayMs > 0)
            {
                await Task.Delay(_simulatedDelayMs).ConfigureAwait(false);
            }
        }

        private void LogMock(string apiName, string detail)
        {
            if (_onLog != null)
            {
                _onLog($"[MOCK API] {apiName}: {detail}");
            }
        }

        private static ApiResponse<T> BuildSuccess<T>(T data, string message = "Success")
        {
            ApiResponse<T> res = new ApiResponse<T>();
            res.code = 200;
            res.msg = message;
            res.Data = data;
            res.Error = null;
            return res;
        }

        private static ApiResponse<T> BuildFail<T>(int code, string message, List<ApiErrorItem> errors)
        {
            ApiResponse<T> res = new ApiResponse<T>();
            res.code = code;
            res.msg = message;
            res.Data = default(T);
            res.Error = errors;
            return res;
        }

        #region 25 Phương thức Mô phỏng API theo APIs - Machine (5).docx

        // 1. API to upload 2DID data
        public async Task<ApiResponse<string>> Upload2DIDAsync(List<Upload2DIDItemRequest> request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            int itemCount = 0;
            if (request != null)
            {
                itemCount = request.Count;
            }
            LogMock("1. Upload2DIDAsync", $"Nhận {itemCount} bản ghi 2DID -> trả OK.");

            ApiResponse<string> response = BuildSuccess<string>("OK", "Success");
            return response;
        }

        // 2. API to upload machine parameter in Bareflex
        public async Task<ApiResponse<UploadMachineParameterRequest>> UploadMachineParameterAsync(UploadMachineParameterRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string modelName = "";
            int paramCount = 0;
            if (request != null)
            {
                modelName = request.Model ?? "";
                if (request.DictParametersResult != null)
                {
                    paramCount = request.DictParametersResult.Count;
                }
            }
            LogMock("2. UploadMachineParameterAsync", $"Model={modelName}, Params={paramCount} -> echo input data.");

            ApiResponse<UploadMachineParameterRequest> response = BuildSuccess<UploadMachineParameterRequest>(request, "Success");
            return response;
        }

        // 3. API to get machine parameter master list without USL, LSL
        public async Task<ApiResponse<Dictionary<string, string>>> GetParameterMasterListV1Async(GetParamMasterRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string model = request != null ? (request.model ?? "") : "";
            string deviceId = request != null ? (request.deviceId ?? "") : "";
            LogMock("3. GetParameterMasterListV1Async", $"model={model}, deviceId={deviceId}");

            Dictionary<string, string> data = new Dictionary<string, string>();
            data["Program No "] = "0";
            data["Temperature"] = "0";
            data["Ram-up time ( Setting)"] = "0";
            data["Ram-up time ( Actual)"] = "0";
            data["Holding time (Setting)"] = "0";
            data["Holding time (Actual)"] = "0";
            data["Temperature (C1)"] = "0";
            data["Temperature rise time (T1)"] = "0";
            data["Temperature holding time  (H-T1)"] = "0";
            data["Program No ( PN-1 )"] = "0";
            data["Temperature (C2)"] = "0";
            data["Temperature rise time (T2)"] = "0";
            data["Temperature holding time  (H-T2)"] = "0";
            data["Program No ( PN-2)"] = "0";

            ApiResponse<Dictionary<string, string>> response = BuildSuccess<Dictionary<string, string>>(data, "Success");
            return response;
        }

        // 4. API to get machine parameter master list with USL, LSL
        public async Task<ApiResponse<List<ParameterMasterV2Item>>> GetParameterMasterListV2Async(GetParamMasterRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string model = request != null ? (request.model ?? "") : "";
            string routeId = request != null ? (request.routeId ?? "") : "";
            string deviceId = request != null ? (request.deviceId ?? "") : "";
            LogMock("4. GetParameterMasterListV2Async", $"model={model}, routeId={routeId}, deviceId={deviceId}");

            List<ParameterMasterV2Item> data = new List<ParameterMasterV2Item>();

            ParameterMasterV2Item item1 = new ParameterMasterV2Item();
            item1.ParameterName = "Program No ";
            item1.LSL = null;
            item1.USL = null;
            item1.Unit = null;
            item1.State = true;
            item1.E_Buyoff = false;
            item1.ParameterMonitoring = true;
            item1.StandardValue = "1";
            data.Add(item1);

            ParameterMasterV2Item item2 = new ParameterMasterV2Item();
            item2.ParameterName = "Temperature";
            item2.LSL = 115;
            item2.USL = 125;
            item2.Unit = "C";
            item2.State = true;
            item2.E_Buyoff = true;
            item2.ParameterMonitoring = true;
            item2.StandardValue = "120";
            data.Add(item2);

            ApiResponse<List<ParameterMasterV2Item>> response = BuildSuccess<List<ParameterMasterV2Item>>(data, "Success");
            return response;
        }

        // 5.1. API to get machine auto recipe (v1)
        public async Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeV1Async(GetAutoRecipeRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string machineCode = request != null ? (request.machineCode ?? "") : "";
            string lotNo = request != null ? (request.lotNo ?? "") : "";
            LogMock("5.1. GetAutoRecipeV1Async", $"machineCode={machineCode}, lotNo={lotNo}");

            List<AutoRecipeItem> data = new List<AutoRecipeItem>();

            AutoRecipeItem item1 = new AutoRecipeItem();
            item1.ID = 1093;
            item1.ParameterName = "Speed";
            item1.Value = "1.5";
            item1.ProgramName = "WV-J DFLAMDRY";
            item1.Type = "PLC";
            data.Add(item1);

            AutoRecipeItem item2 = new AutoRecipeItem();
            item2.ID = 1094;
            item2.ParameterName = "Upper Tension";
            item2.Value = "9";
            item2.ProgramName = "WV-J DFLAMDRY";
            item2.Type = "PLC";
            data.Add(item2);

            AutoRecipeItem item3 = new AutoRecipeItem();
            item3.ID = 1095;
            item3.ParameterName = "Lower Tension";
            item3.Value = "9";
            item3.ProgramName = "WV-J DFLAMDRY";
            item3.Type = "PLC";
            data.Add(item3);

            ApiResponse<List<AutoRecipeItem>> response = BuildSuccess<List<AutoRecipeItem>>(data, "OK");
            return response;
        }

        // 5.2. API to get machine auto recipe - SMT (v2)
        public async Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeSmtV2Async(GetAutoRecipeRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string machineCode = request != null ? (request.machineCode ?? "") : "";
            string lotNo = request != null ? (request.lotNo ?? "") : "";
            LogMock("5.2. GetAutoRecipeSmtV2Async", $"machineCode={machineCode}, lotNo={lotNo}");

            List<AutoRecipeItem> data = BuildAutoRecipeSmtSampleList();
            ApiResponse<List<AutoRecipeItem>> response = BuildSuccess<List<AutoRecipeItem>>(data, "OK");
            return response;
        }

        // 5.3. API to get machine auto recipe (v3 - nokId & seqn)
        public async Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeV3Async(GetAutoRecipeV3Request request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string nokId = request != null ? (request.nokId ?? "") : "";
            string lotNo = request != null ? (request.lotNo ?? "") : "";
            string seqn = request != null ? (request.seqn ?? "") : "";
            LogMock("5.3. GetAutoRecipeV3Async", $"nokId={nokId}, lotNo={lotNo}, seqn={seqn}");

            List<AutoRecipeItem> data = BuildAutoRecipeSmtSampleList();
            ApiResponse<List<AutoRecipeItem>> response = BuildSuccess<List<AutoRecipeItem>>(data, "OK");
            return response;
        }

        private static List<AutoRecipeItem> BuildAutoRecipeSmtSampleList()
        {
            List<AutoRecipeItem> data = new List<AutoRecipeItem>();

            AutoRecipeItem item1 = new AutoRecipeItem();
            item1.ID = 8696;
            item1.ParameterName = "Program name";
            item1.Value = "NZGK31-A";
            item1.ProgramName = "NZGK31-A";
            item1.Type = "PLC";
            item1.CustomerCode = "LGIT";
            data.Add(item1);

            AutoRecipeItem item2 = new AutoRecipeItem();
            item2.ID = 8697;
            item2.ParameterName = "Speed";
            item2.Value = "70";
            item2.ProgramName = "NZGK31-A";
            item2.Type = "PLC";
            item2.CustomerCode = "LGIT";
            data.Add(item2);

            return data;
        }

        // 6. API to get list error code of a machine
        public async Task<ApiResponse<List<MachineErrorMasterItem>>> GetMachineErrorListAsync(GetMachineErrorRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string deviceId = "20180101";
            if (request != null && !string.IsNullOrWhiteSpace(request.deviceID))
            {
                deviceId = request.deviceID.Trim();
            }
            LogMock("6. GetMachineErrorListAsync", $"deviceID={deviceId}");

            List<MachineErrorMasterItem> data = new List<MachineErrorMasterItem>();

            MachineErrorMasterItem item1 = new MachineErrorMasterItem();
            item1.ID = 8374;
            item1.MachineModel = "FC-0855-J";
            item1.MachineCode = deviceId;
            item1.ErrorCode = "15392";
            item1.ErrorName = "TH - spare";
            item1.CreatedDate = "2024-03-05T13:07:27.167";
            item1.CreatedBy = "machine_engineer";
            data.Add(item1);

            ApiResponse<List<MachineErrorMasterItem>> response = BuildSuccess<List<MachineErrorMasterItem>>(data, "Success");
            return response;
        }

        // 7. API to upload machine error
        public async Task<ApiResponse<object>> UploadMachineErrorAsync(UploadMachineErrorRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string machineCode = request != null ? (request.MachineCode ?? "") : "";
            string errorCode = request != null ? (request.ErrorCode ?? "") : "";
            LogMock("7. UploadMachineErrorAsync", $"MachineCode={machineCode}, ErrorCode={errorCode}");

            ApiResponse<object> response = BuildSuccess<object>(null, "Success");
            return response;
        }

        // 8. API to upload machine status
        public async Task<ApiResponse<object>> UploadMachineStatusAsync(UploadMachineStatusRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string machineCode = request != null ? (request.MachineCode ?? "") : "";
            string statusCode = request != null ? (request.StatusCode ?? "") : "";
            LogMock("8. UploadMachineStatusAsync", $"MachineCode={machineCode}, StatusCode={statusCode}");

            ApiResponse<object> response = BuildSuccess<object>(null, "Success");
            return response;
        }

        // 9. API to get parameter of machine
        public async Task<ApiResponse<MachineParameterDetailData>> GetMachineParameterAsync(GetMachineParameterRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string model = request != null ? (request.model ?? "") : "";
            string deviceId = request != null ? (request.deviceID ?? "") : "";
            LogMock("9. GetMachineParameterAsync", $"model={model}, deviceID={deviceId}");

            MachineParameterDetailItem detail = new MachineParameterDetailItem();
            detail.Id = 5122;
            detail.ParameterName = "L Coveyor speed PV";
            detail.Value = "3";
            detail.Status = 0;
            detail.EBuyoff = true;
            detail.CollectType = "Automatic";
            detail.LSL = 2.95;
            detail.USL = 3.05;
            detail.Order = 0;
            detail.Entertime = "2024-03-12T11:28:32.567";
            detail.EnterTimeStr = "2024-03-12 11:28:32";
            detail.ParameterStatus = true;

            List<MachineParameterDetailItem> list = new List<MachineParameterDetailItem>();
            list.Add(detail);

            MachineParameterDetailData data = new MachineParameterDetailData();
            data.parameterStatus = "OK";
            data.parameterList = list;

            ApiResponse<MachineParameterDetailData> response = BuildSuccess<MachineParameterDetailData>(data, "Success");
            return response;
        }

        // 10. API to get Model and MPN base on Lot
        public async Task<ApiResponse<LotModelMpnData>> GetModelAndMpnByLotAsync(LotNoRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string lotNo = request != null ? (request.lotNo ?? "") : "";
            LogMock("10. GetModelAndMpnByLotAsync", $"lotNo={lotNo}");

            LotModelMpnData data = new LotModelMpnData();
            data.MPN = "NT3336-72";
            data.Model = "D74HT-Q";

            ApiResponse<LotModelMpnData> response = BuildSuccess<LotModelMpnData>(data, "Success");
            return response;
        }

        // 11. API to get Model base on Lot
        public async Task<ApiResponse<string>> GetModelByLotAsync(LotNoRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string lotNo = request != null ? (request.lotNo ?? "") : "";
            LogMock("11. GetModelByLotAsync", $"lotNo={lotNo}");

            ApiResponse<string> response = BuildSuccess<string>("D74HT-Q", "Success");
            return response;
        }

        // 12. API to check lock at SMT
        public async Task<ApiResponse<List<ApiErrorItem>>> CheckLockSmtAsync(CheckLockSmtRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string deviceId = request != null ? (request.deviceId ?? "").Trim() : "";
            List<ApiErrorItem> lockList = new List<ApiErrorItem>();

            lock (_stateLock)
            {
                List<ApiErrorItem> storedLocks;
                if (!string.IsNullOrWhiteSpace(deviceId) && _smtLocks.TryGetValue(deviceId, out storedLocks))
                {
                    foreach (ApiErrorItem item in storedLocks)
                    {
                        ApiErrorItem copy = new ApiErrorItem();
                        copy.msg = item.msg;
                        lockList.Add(copy);
                    }
                }
            }

            LogMock("12. CheckLockSmtAsync", $"deviceId={deviceId}, LockCount={lockList.Count}");
            ApiResponse<List<ApiErrorItem>> response = BuildSuccess<List<ApiErrorItem>>(lockList, "Success");
            return response;
        }

        // 13. API to check lock at Bareflex
        public async Task<ApiResponse<List<ApiErrorItem>>> CheckLockBareflexAsync(CheckLockBareflexRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string deviceId = request != null ? (request.deviceId ?? "").Trim() : "";
            List<ApiErrorItem> lockList = new List<ApiErrorItem>();

            lock (_stateLock)
            {
                List<ApiErrorItem> storedLocks;
                if (!string.IsNullOrWhiteSpace(deviceId) && _bareflexLocks.TryGetValue(deviceId, out storedLocks))
                {
                    foreach (ApiErrorItem item in storedLocks)
                    {
                        ApiErrorItem copy = new ApiErrorItem();
                        copy.msg = item.msg;
                        lockList.Add(copy);
                    }
                }
            }

            //LogMock("13. CheckLockBareflexAsync", $"deviceId={deviceId}, LockCount={lockList.Count}");
            ApiResponse<List<ApiErrorItem>> response = BuildSuccess<List<ApiErrorItem>>(lockList, "Success");
            return response;
        }

        // 14. API to send lock SMT
        public async Task<ApiResponse<object>> SendLockSmtAsync(SendLockRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            if (request != null && !string.IsNullOrWhiteSpace(request.DeviceID))
            {
                string deviceId = request.DeviceID.Trim();
                string lineId = request.LineID ?? "";
                string routeId = request.RouteID ?? "";
                string sysName = string.IsNullOrWhiteSpace(request.SysName) ? "Parameter Monitoring" : request.SysName;

                ApiErrorItem lockRecord = new ApiErrorItem();
                lockRecord.msg = $"The DeviceID: {deviceId} - Router: {routeId} in Line {lineId} has been locked by SysName: {sysName}";

                lock (_stateLock)
                {
                    List<ApiErrorItem> list;
                    if (!_smtLocks.TryGetValue(deviceId, out list))
                    {
                        list = new List<ApiErrorItem>();
                        _smtLocks[deviceId] = list;
                    }
                    list.Add(lockRecord);
                }

                LogMock("14. SendLockSmtAsync", $"Đã lưu trạng thái lock SMT cho DeviceID={deviceId}");
            }

            ApiResponse<object> response = BuildSuccess<object>(null, "Success");
            return response;
        }

        // 15. API to send lock Bareflex
        public async Task<ApiResponse<object>> SendLockBareflexAsync(SendLockRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            if (request != null && !string.IsNullOrWhiteSpace(request.DeviceID))
            {
                string deviceId = request.DeviceID.Trim();
                string lineId = request.LineID ?? "";
                string routeId = request.RouteID ?? "";
                string sysName = string.IsNullOrWhiteSpace(request.SysName) ? "NMIS" : request.SysName;

                ApiErrorItem lockRecord = new ApiErrorItem();
                lockRecord.msg = $"The DeviceID: {deviceId} - Router: {routeId} in Line {lineId} has been locked by SysName: {sysName}";

                lock (_stateLock)
                {
                    List<ApiErrorItem> list;
                    if (!_bareflexLocks.TryGetValue(deviceId, out list))
                    {
                        list = new List<ApiErrorItem>();
                        _bareflexLocks[deviceId] = list;
                    }
                    list.Add(lockRecord);
                }

                LogMock("15. SendLockBareflexAsync", $"Đã lưu trạng thái lock Bareflex cho DeviceID={deviceId}");
            }

            ApiResponse<object> response = BuildSuccess<object>(null, "Success");
            return response;
        }

        // 16. API to send mail
        public async Task<ApiResponse<object>> SendMailAsync(SendMailRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            if (request == null || string.IsNullOrWhiteSpace(request.to))
            {
                List<ApiErrorItem> errors = new List<ApiErrorItem>();
                ApiErrorItem err = new ApiErrorItem();
                err.msg = "To Email can not empty or null";
                errors.Add(err);

                LogMock("16. SendMailAsync", "Thiếu địa chỉ 'to' -> trả lỗi 400.");
                ApiResponse<object> failRes = BuildFail<object>(
                    400,
                    "Send mail failed: The parameter 'addresses' cannot be an empty string. Parameter name: addresses",
                    errors);
                return failRes;
            }

            LogMock("16. SendMailAsync", $"To={request.to}, Subject={request.subject}");
            ApiResponse<object> response = BuildSuccess<object>(null, "Send mail successfully");
            return response;
        }

        // 17. API to get latest lot and staff buyoff
        public async Task<ApiResponse<LatestLotStaffData>> GetLatestLotBuyoffAsync(GetLatestLotBuyoffRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string lineId = request != null ? (request.lineId ?? "") : "";
            int area = request != null ? request.area : 0;
            LogMock("17. GetLatestLotBuyoffAsync", $"lineId={lineId}, area={area}");

            LatestLotStaffData data = new LatestLotStaffData();
            data.Lot = "54038741060";
            data.Staff = "210287";

            ApiResponse<LatestLotStaffData> response = BuildSuccess<LatestLotStaffData>(data, "Success");
            return response;
        }

        // 18. API to get tooljig status usage
        public async Task<ApiResponse<List<ToolJigUsageItem>>> GetToolJigUsageAsync(GetToolJigUsageRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string jigId = "FA0220ABH304606";
            if (request != null && !string.IsNullOrWhiteSpace(request.jigId))
            {
                jigId = request.jigId.Trim();
            }
            LogMock("18. GetToolJigUsageAsync", $"jigId={jigId}");

            List<ToolJigUsageItem> data = new List<ToolJigUsageItem>();

            if (string.Equals(jigId, "IT_TEST7", StringComparison.OrdinalIgnoreCase))
            {
                int currentPunch = 400;
                lock (_stateLock)
                {
                    int storedPunch;
                    if (_toolJigPunchCounts.TryGetValue(jigId, out storedPunch))
                    {
                        currentPunch = storedPunch;
                    }
                }

                int maxLimit = 1200;
                int remaining = maxLimit - currentPunch;
                if (remaining < 0)
                {
                    remaining = 0;
                }
                double percentage = Math.Round((double)currentPunch * 100.0 / (double)maxLimit, 2);

                ToolJigUsageDetailData detail = new ToolJigUsageDetailData();
                detail.remainingPunches = remaining;
                detail.usagePercentage = percentage;

                ToolJigUsageItem punchItem = new ToolJigUsageItem();
                punchItem.serialId = 3753;
                punchItem.jigId = jigId;
                punchItem.line = "0005";
                punchItem.type = "Times Punch";
                punchItem.currentUsage = currentPunch;
                punchItem.maxLimit = maxLimit;
                punchItem.warningThreshold = 1000;
                punchItem.startDate = null;
                punchItem.maintenanceStatus = "OK";
                punchItem.usageStatus = currentPunch >= 1000 ? "Warning" : "Normal";
                punchItem.details = detail;
                data.Add(punchItem);
            }
            else
            {
                ToolJigUsageDetailData detail = new ToolJigUsageDetailData();
                detail.remainingDays = 9;
                detail.expiryDate = "2025-01-01";

                ToolJigUsageItem timeItem = new ToolJigUsageItem();
                timeItem.serialId = 6784;
                timeItem.jigId = jigId;
                timeItem.line = "0002";
                timeItem.type = "Used Time";
                timeItem.currentUsage = null;
                timeItem.maxLimit = 90;
                timeItem.warningThreshold = 80;
                timeItem.startDate = "2024-10-03T00:00:00";
                timeItem.maintenanceStatus = "OK";
                timeItem.usageStatus = "Warning";
                timeItem.details = detail;
                data.Add(timeItem);
            }

            ApiResponse<List<ToolJigUsageItem>> response = BuildSuccess<List<ToolJigUsageItem>>(data, "Success");
            return response;
        }

        // 19. API to update tooljig punch count
        public async Task<ApiResponse<ToolJigPunchResultData>> UpdateToolJigPunchAsync(UpdateToolJigPunchRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string jigId = "IT_TEST7";
            int addPunch = 50;
            if (request != null)
            {
                if (!string.IsNullOrWhiteSpace(request.jigId))
                {
                    jigId = request.jigId.Trim();
                }
                addPunch = request.punchCount;
            }

            int currentPunch;
            lock (_stateLock)
            {
                int prevPunch = 0;
                if (_toolJigPunchCounts.TryGetValue(jigId, out prevPunch))
                {
                    currentPunch = prevPunch + addPunch;
                }
                else
                {
                    currentPunch = addPunch;
                }
                _toolJigPunchCounts[jigId] = currentPunch;
            }

            int maxLimit = 1200;
            int warningThreshold = 1000;
            int remaining = maxLimit - currentPunch;
            if (remaining < 0)
            {
                remaining = 0;
            }

            string status = "Normal";
            if (currentPunch >= maxLimit)
            {
                status = "OverLimit";
            }
            else if (currentPunch >= warningThreshold)
            {
                status = "Warning";
            }

            LogMock("19. UpdateToolJigPunchAsync", $"jigId={jigId}, +{addPunch} -> currentPunch={currentPunch}");

            ToolJigPunchResultData data = new ToolJigPunchResultData();
            data.serialId = 3753;
            data.jigId = jigId;
            data.currentPunch = currentPunch;
            data.maxLimit = maxLimit;
            data.warningThreshold = warningThreshold;
            data.status = status;
            data.remainingPunches = remaining;

            ApiResponse<ToolJigPunchResultData> response = BuildSuccess<ToolJigPunchResultData>(data, "Success");
            return response;
        }

        /// <summary>
        /// Mô phỏng API cập nhật số ngày/lần sử dụng Filter bằng POST Query String (gán trực tiếp giá trị punchCount).
        /// </summary>
        public async Task<ApiResponse<ToolJigPunchResultData>> UpdateToolJigPunchQueryAsync(UpdateToolJigPunchRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string jigId = "FILTER-MOCK";
            int newUsage = 0;
            if (request != null)
            {
                if (!string.IsNullOrWhiteSpace(request.jigId))
                {
                    jigId = request.jigId.Trim();
                }
                newUsage = request.punchCount;
            }

            lock (_stateLock)
            {
                _toolJigPunchCounts[jigId] = newUsage;
            }

            LogMock("19b. UpdateToolJigPunchQueryAsync", $"jigId={jigId}, punchCount={newUsage}");

            ToolJigPunchResultData data = new ToolJigPunchResultData();
            data.jigId = jigId;
            data.currentPunch = newUsage;
            data.status = "OK";

            ApiResponse<ToolJigPunchResultData> response = BuildSuccess<ToolJigPunchResultData>(data, "Success");
            return response;
        }

        // 20. API to get all tooljig by deviceId
        public async Task<ApiResponse<DeviceToolJigData>> GetAllToolJigByDeviceIdAsync(GetToolJigByDeviceRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string deviceId = request != null ? (request.deviceId ?? "").Trim() : "";
            LogMock("20. GetAllToolJigByDeviceIdAsync", $"deviceId={deviceId}");

            DeviceToolJigData fileData = TryLoadMockToolJigFromFile(deviceId);
            if (fileData != null && fileData.listJig != null)
            {
                ApplyMockFilterOverrides(fileData.listJig);
                ApiResponse<DeviceToolJigData> fileResponse = BuildSuccess<DeviceToolJigData>(fileData, "Success");
                return fileResponse;
            }

            List<ToolJigUsageItem> listJig = BuildSampleFiltersForDevice(deviceId);
            ApplyMockFilterOverrides(listJig);

            DeviceToolJigData data = new DeviceToolJigData();
            data.listJig = listJig;
            data.errorJig = new List<ApiErrorItem>();

            ApiResponse<DeviceToolJigData> response = BuildSuccess<DeviceToolJigData>(data, "Success");
            return response;
        }

        /// <summary>
        /// Thử nạp dữ liệu ToolJig/Filter từ file JSON/TXT trong thư mục MockDataFolder theo DeviceId.
        /// </summary>
        private DeviceToolJigData TryLoadMockToolJigFromFile(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(_mockDataFolder) || string.IsNullOrWhiteSpace(deviceId))
            {
                return null;
            }

            string[] candidates = new string[]
            {
                Path.Combine(_mockDataFolder, deviceId + ".txt"),
                Path.Combine(_mockDataFolder, deviceId + ".json"),
                Path.Combine(_mockDataFolder, "jig.txt")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                string path = candidates[i];
                if (!File.Exists(path))
                {
                    continue;
                }

                try
                {
                    string jsonText = File.ReadAllText(path);
                    if (string.IsNullOrWhiteSpace(jsonText))
                    {
                        continue;
                    }

                    ApiResponse<DeviceToolJigData> parsed = _jsonSerializer.Deserialize<ApiResponse<DeviceToolJigData>>(jsonText);
                    if (parsed != null && parsed.Data != null && parsed.Data.listJig != null)
                    {
                        return parsed.Data;
                    }
                }
                catch
                {
                }
            }

            return null;
        }

        /// <summary>
        /// Tạo danh sách Filter mẫu theo chuẩn mã MMCV ({DeviceId}{0/1/2}-{Limit}-{Len}-{Dia}-{Micron}-{Type}-{Chamber}) để kiểm thử offline.
        /// </summary>
        private static List<ToolJigUsageItem> BuildSampleFiltersForDevice(string deviceId)
        {
            string prefix = string.IsNullOrWhiteSpace(deviceId) ? "2018010" : deviceId;
            List<ToolJigUsageItem> list = new List<ToolJigUsageItem>();

            list.Add(CreateSampleFilter(prefix + "0-30-10-01-05-01-DI", "TH", 10, 25, 30, 1, DateTime.Now.AddDays(-10)));
            list.Add(CreateSampleFilter(prefix + "0-30-10-01-00-01-RO", "TH", 26, 25, 30, 1, DateTime.Now.AddDays(-26)));
            list.Add(CreateSampleFilter(prefix + "1-7-10-01-01-02-RN1_1", "TH", 8, 5, 7, 1, DateTime.Now.AddDays(-8)));
            list.Add(CreateSampleFilter(prefix + "1-7-10-01-05-01-RN2_1", "TH", 4, 5, 7, 1, DateTime.Now.AddDays(-4)));
            list.Add(CreateSampleFilter(prefix + "2-7-10-01-01-01-RN4_1", "TH", 6, 5, 7, 1, DateTime.Now.AddDays(-6)));
            list.Add(CreateSampleFilter(prefix + "2-7-20-02-00-03-CU1", "TH", 0, 5, 7, 0, DateTime.Now));

            return list;
        }

        /// <summary>
        /// Khởi tạo một bản ghi Filter mẫu dùng trong chế độ giả lập offline.
        /// </summary>
        private static ToolJigUsageItem CreateSampleFilter(string jigId, string line, int usage, int warn, int maxLimit, int isUsed, DateTime resetTime)
        {
            ToolJigUsageItem item = new ToolJigUsageItem();
            item.jigId = jigId;
            item.line = line;
            item.type = "Filter";
            item.currentUsage = usage;
            item.warningThreshold = warn;
            item.maxLimit = maxLimit;
            item.isFilterUsed = isUsed;
            item.isFilterOK = usage < maxLimit ? "OK" : "NG";
            item.lastResetTime = resetTime.ToString("yyyy-MM-dd HH:mm:ss");
            item.maintenanceStatus = "OK";
            item.usageStatus = usage >= maxLimit ? "OverTime" : (usage >= warn ? "Warning" : "Normal");
            return item;
        }

        /// <summary>
        /// Áp dụng các trạng thái PunchCount và MarkFilterUsed đã cập nhật trong phiên giả lập vào danh sách trả về.
        /// </summary>
        private void ApplyMockFilterOverrides(List<ToolJigUsageItem> items)
        {
            if (items == null)
            {
                return;
            }

            lock (_stateLock)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    ToolJigUsageItem item = items[i];
                    if (item == null || string.IsNullOrWhiteSpace(item.jigId))
                    {
                        continue;
                    }

                    int markedVal;
                    if (_markedFilterUsed.TryGetValue(item.jigId, out markedVal))
                    {
                        item.isFilterUsed = markedVal;
                    }

                    int updatedPunch;
                    if (_toolJigPunchCounts.TryGetValue(item.jigId, out updatedPunch))
                    {
                        item.currentUsage = updatedPunch;
                    }
                }
            }
        }

        // 21. API to check 2DID sheetbarcode exist data with router
        public async Task<ApiResponse<string>> Check2DIDBarcodeAsync(Check2DIDBarcodeRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string barcode = request != null ? (request.shtbarcode ?? "") : "";
            string router = request != null ? (request.router ?? "") : "";
            LogMock("21. Check2DIDBarcodeAsync", $"shtbarcode={barcode}, router={router} -> trả OK.");

            ApiResponse<string> response = BuildSuccess<string>("OK", "Success");
            return response;
        }

        // 22. API to upload Bareflex AQL(OQC) data
        public async Task<ApiResponse<object>> UploadBareflexAqlAsync(UploadBareflexAqlRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            List<ApiErrorItem> validationErrors = new List<ApiErrorItem>();
            if (request == null || string.IsNullOrWhiteSpace(request.ShtBarcode))
            {
                ApiErrorItem errBarcode = new ApiErrorItem();
                errBarcode.msg = "ShtBarcode is null or empty";
                validationErrors.Add(errBarcode);
            }
            if (request == null || string.IsNullOrWhiteSpace(request.ProgramNo))
            {
                ApiErrorItem errProgram = new ApiErrorItem();
                errProgram.msg = "ProgramNo is null or empty";
                validationErrors.Add(errProgram);
            }

            if (validationErrors.Count > 0)
            {
                LogMock("22. UploadBareflexAqlAsync", $"Validation fail ({validationErrors.Count} lỗi) -> trả 400.");
                ApiResponse<object> failRes = BuildFail<object>(400, "Fail", validationErrors);
                return failRes;
            }

            LogMock("22. UploadBareflexAqlAsync", $"ShtBarcode={request.ShtBarcode}, ProgramNo={request.ProgramNo} -> trả OK.");
            ApiResponse<object> response = BuildSuccess<object>(null, "Success");
            return response;
        }

        // 23. API to get Buyoff Baking result
        public async Task<ApiResponse<BakingBuyoffResultData>> GetBakingBuyoffAsync(GetBakingBuyoffRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string lotSmt = "55044739010";
            if (request != null && !string.IsNullOrWhiteSpace(request.lotsmt))
            {
                lotSmt = request.lotsmt.Trim();
            }
            LogMock("23. GetBakingBuyoffAsync", $"lotsmt={lotSmt}");

            BakingTrayItem tray = new BakingTrayItem();
            tray.ID = 27455;
            tray.ReportID = lotSmt + "_0004_4";
            tray.ToolJigID = lotSmt;
            tray.Qualification = 2;
            tray.Maintenance = 2;
            tray.RouteID = "40";
            tray.Entertime = "2025-07-23T11:40:00.797";
            tray.LineID = "0004";
            tray.MachineID = "40000401";

            List<BakingTrayItem> listTray = new List<BakingTrayItem>();
            listTray.Add(tray);

            BakingParameterItem param = new BakingParameterItem();
            param.ID = 480623;
            param.MachineID = "40000401";
            param.ReportID = lotSmt + "_0004_4";
            param.ParameterName = "Program No ( PN-1 )";
            param.Value = "1";
            param.RouteID = "40";
            param.Entertime = "2025-07-12T11:05:52.94";
            param.Status = 0;

            List<BakingParameterItem> listParameter = new List<BakingParameterItem>();
            listParameter.Add(param);

            BakingBuyoffResultData data = new BakingBuyoffResultData();
            data.Model = "Cen-K";
            data.MPN = "NT5789-26";
            data.DeviceId = "40000401";
            data.StaffId = "220770";
            data.ListTray = listTray;
            data.ListParameter = listParameter;

            ApiResponse<BakingBuyoffResultData> response = BuildSuccess<BakingBuyoffResultData>(data, "Success");
            return response;
        }

        /// <summary>
        /// Mô phỏng API đánh dấu Filter đã đưa vào sử dụng theo filterId.
        /// </summary>
        public async Task<ApiResponse<object>> MarkFilterUsedAsync(MarkFilterUsedRequest request)
        {
            await SimulateDelayAsync().ConfigureAwait(false);

            string filterId = request != null ? (request.filterId ?? "").Trim() : "";
            if (string.IsNullOrWhiteSpace(filterId))
            {
                List<ApiErrorItem> errs = new List<ApiErrorItem>();
                errs.Add(new ApiErrorItem { msg = "filterId is required" });
                ApiResponse<object> failRes = BuildFail<object>(400, "Fail", errs);
                return failRes;
            }

            lock (_stateLock)
            {
                _markedFilterUsed[filterId] = 1;
            }

            LogMock("24. MarkFilterUsedAsync", $"filterId={filterId} -> marked used.");
            ApiResponse<object> response = BuildSuccess<object>(null, "Success");
            return response;
        }

        #endregion
    }
}
