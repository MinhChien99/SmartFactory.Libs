using SmartFactory.Extension;
using SmartFactory.ViewModels;
using System;
using System.Collections.Generic;
using System.Data;

namespace SmartFactory.Models
{
    #region 1. Model Cấu hình Địa chỉ API (Bảng RegisterAPI)

    public static class ApiKeys
    {
        public const string Upload2DID = "Upload2DID";
        public const string UploadParameter = "UploadParameter";
        public const string GetListParamV1 = "GetListParamV1";
        public const string GetListParamV2 = "GetListParamV2";
        public const string GetAutoRecipeV1 = "GetAutoRecipeV1";
        public const string GetAutoRecipeSmtV2 = "GetAutoRecipeSmtV2";
        public const string GetAutoRecipeV3 = "GetAutoRecipeV3";
        public const string GetMachineErrorList = "GetMachineErrorList";
        public const string UploadMachineError = "UploadMachineError";
        public const string UploadMachineStatus = "UploadMachineStatus";
        public const string GetMachineParameter = "GetMachineParameter";
        public const string GetModelMpnByLot = "GetModelMpnByLot";
        public const string GetModelByLot = "GetModelByLot";
        public const string CheckLockSmt = "CheckLockSmt";
        public const string CheckLockBareflex = "CheckLockBareflex";
        public const string SendLockSmt = "SendLockSmt";
        public const string SendLockBareflex = "SendLockBareflex";
        public const string SendMail = "SendMail";
        public const string GetLatestLotBuyoff = "GetLatestLotBuyoff";
        public const string GetToolJigUsage = "GetToolJigUsage";
        public const string UpdateToolJigPunch = "UpdateToolJigPunch";
        public const string GetAllToolJigByDevice = "GetAllToolJigByDevice";
        public const string Check2DIDBarcode = "Check2DIDBarcode";
        public const string UploadBareflexAql = "UploadBareflexAql";
        public const string GetBakingBuyoff = "GetBakingBuyoff";
        public const string MarkFilterUsed = "MarkFilterUsed";

        public static List<RegisterApiModel> GetDefaults()
        {
            List<RegisterApiModel> defaults = new List<RegisterApiModel>
            {
                new RegisterApiModel { ApiKey = Upload2DID, ApiName = "1. Upload 2DID data", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/2did", Description = "Upload danh sách 2DID barcode" },
                new RegisterApiModel { ApiKey = UploadParameter, ApiName = "2. Upload machine parameter (Bareflex)", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/machine/parameter", Description = "Upload thông số parameter máy" },
                new RegisterApiModel { ApiKey = GetListParamV1, ApiName = "3. Get parameter master list (no USL/LSL)", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/machine/get-list-param", Description = "Lấy danh sách parameter master v1" },
                new RegisterApiModel { ApiKey = GetListParamV2, ApiName = "4. Get parameter master list (with USL/LSL)", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v2/machine/get-list-param", Description = "Lấy danh sách parameter master v2 có USL/LSL" },
                new RegisterApiModel { ApiKey = GetAutoRecipeV1, ApiName = "5.1. Get machine auto recipe (v1)", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/machine/autorecipe", Description = "Lấy AutoRecipe theo machineCode, model, lot, route" },
                new RegisterApiModel { ApiKey = GetAutoRecipeSmtV2, ApiName = "5.2. Get machine auto recipe SMT (v2)", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v2/machine/autorecipe-smt", Description = "Lấy AutoRecipe SMT kèm CustomerCode" },
                new RegisterApiModel { ApiKey = GetAutoRecipeV3, ApiName = "5.3. Get machine auto recipe by seqn (v3)", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v3/machine/autorecipe", Description = "Lấy AutoRecipe theo nokId, processCode, seqn" },
                new RegisterApiModel { ApiKey = GetMachineErrorList, ApiName = "6. Get list error code of machine", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/machine/buyoff/machine/error", Description = "Lấy danh sách mã lỗi của máy" },
                new RegisterApiModel { ApiKey = UploadMachineError, ApiName = "7. Upload machine error", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/machine/error", Description = "Upload mã lỗi máy phát sinh" },
                new RegisterApiModel { ApiKey = UploadMachineStatus, ApiName = "8. Upload machine status", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/machine/status", Description = "Upload trạng thái hoạt động của máy" },
                new RegisterApiModel { ApiKey = GetMachineParameter, ApiName = "9. Get parameter of machine", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/machine/parameter", Description = "Lấy chi tiết parameter của máy" },
                new RegisterApiModel { ApiKey = GetModelMpnByLot, ApiName = "10. Get Model and MPN base on Lot", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/production/get-model-mpn-by-lot", Description = "Lấy Model và MPN theo số Lot" },
                new RegisterApiModel { ApiKey = GetModelByLot, ApiName = "11. Get Model base on Lot", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/production/get-model", Description = "Lấy Model theo số Lot" },
                new RegisterApiModel { ApiKey = CheckLockSmt, ApiName = "12. Check lock at SMT", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/lock/check-smt", Description = "Kiểm tra trạng thái khóa máy SMT" },
                new RegisterApiModel { ApiKey = CheckLockBareflex, ApiName = "13. Check lock at Bareflex", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/lock/check-smt", Description = "Kiểm tra trạng thái khóa máy Bareflex" },
                new RegisterApiModel { ApiKey = SendLockSmt, ApiName = "14. Send lock SMT", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/lock/send-smt", Description = "Gửi lệnh khóa máy SMT" },
                new RegisterApiModel { ApiKey = SendLockBareflex, ApiName = "15. Send lock Bareflex", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/lock/send-bare", Description = "Gửi lệnh khóa máy Bareflex" },
                new RegisterApiModel { ApiKey = SendMail, ApiName = "16. Send mail", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/mail/sendmail", Description = "Gửi email cảnh báo" },
                new RegisterApiModel { ApiKey = GetLatestLotBuyoff, ApiName = "17. Get latest lot and staff buyoff", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/machine/buyoff/get-latest-lot", Description = "Lấy Lot và nhân viên buyoff mới nhất" },
                new RegisterApiModel { ApiKey = GetToolJigUsage, ApiName = "18. Get tooljig status usage", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/tooljig/usage-info", Description = "Kiểm tra tình trạng sử dụng Tool/Jig" },
                new RegisterApiModel { ApiKey = UpdateToolJigPunch, ApiName = "19. Update tooljig punch count", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/tooljig/update-punch", Description = "Cập nhật số lần/ngày sử dụng Tool/Jig hoặc Filter" },
                new RegisterApiModel { ApiKey = GetAllToolJigByDevice, ApiName = "20. Get all tooljig by deviceId", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/tooljig/gettooljigbydeviceid", Description = "Lấy toàn bộ Tool/Jig hoặc Filter theo DeviceId" },
                new RegisterApiModel { ApiKey = Check2DIDBarcode, ApiName = "21. Check 2DID sheetbarcode exist with router", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/2did/check", Description = "Kiểm tra tồn tại 2DID sheetbarcode theo router" },
                new RegisterApiModel { ApiKey = UploadBareflexAql, ApiName = "22. Upload Bareflex AQL(OQC) data", Method = "POST", FullUrl = "http://10.80.1.65:8686/api/v1/production/bareflex/aql", Description = "Upload dữ liệu Bareflex AQL(OQC)" },
                new RegisterApiModel { ApiKey = GetBakingBuyoff, ApiName = "23. Get Buyoff Baking result", Method = "GET", FullUrl = "http://10.80.1.75:8080/api/v1/baking/buyoff", Description = "Lấy kết quả Buyoff Baking theo lotsmt" },
                new RegisterApiModel { ApiKey = MarkFilterUsed, ApiName = "24. Mark filter used", Method = "POST", FullUrl = "http://10.80.1.75:8080/api/v1/tooljig/mark-filter-used", Description = "Đánh dấu Filter đã đưa vào sử dụng theo filterId" }
            };
            return defaults;
        }
    }

    public class RegisterApiModel : ViewModelBase
    {
        private int _id = 0;
        private string _apiKey = "";
        private string _apiName = "";
        private string _method = "GET";
        private string _fullUrl = "";
        private string _description = "";
        private bool _isSelected = false;

        public int ID
        {
            get { return _id; }
            set { SetProperty(ref _id, value); }
        }

        public string ApiKey
        {
            get { return _apiKey; }
            set { SetProperty(ref _apiKey, value); }
        }

        public string ApiName
        {
            get { return _apiName; }
            set { SetProperty(ref _apiName, value); }
        }

        public string Method
        {
            get { return _method; }
            set { SetProperty(ref _method, value); }
        }

        public string FullUrl
        {
            get { return _fullUrl; }
            set { SetProperty(ref _fullUrl, value); }
        }

        public string Description
        {
            get { return _description; }
            set { SetProperty(ref _description, value); }
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { SetProperty(ref _isSelected, value); }
        }

        public RegisterApiModel Clone()
        {
            RegisterApiModel copy = new RegisterApiModel();
            copy.ID = 0;
            copy.ApiKey = this.ApiKey;
            copy.ApiName = this.ApiName;
            copy.Method = this.Method;
            copy.FullUrl = this.FullUrl;
            copy.Description = this.Description;
            copy.IsSelected = false;
            return copy;
        }

        public static RegisterApiModel FromDataRow(DataRow row)
        {
            string rawMethod = DataRowReader.GetString(row, "Method", "GET");
            if (string.IsNullOrWhiteSpace(rawMethod))
            {
                rawMethod = "GET";
            }

            RegisterApiModel model = new RegisterApiModel();
            model.ID = DataRowReader.GetInt(row, "ID", 0);
            model.ApiKey = DataRowReader.GetString(row, "ApiKey", "");
            model.ApiName = DataRowReader.GetString(row, "ApiName", "");
            model.Method = rawMethod.ToUpperInvariant();
            model.FullUrl = DataRowReader.GetString(row, "FullUrl", "");
            model.Description = DataRowReader.GetString(row, "Description", "");
            return model;
        }
    }

    #endregion

    #region 2. Lớp Phản hồi Chuẩn hóa Chung (ApiResponse<T>)

    public class ApiErrorItem
    {
        public string msg { get; set; }

        public string Message
        {
            get { return msg; }
            set { if (!string.IsNullOrEmpty(value)) { msg = value; } }
        }

        public string Time { get; set; }
    }

    public class ApiResponse<T>
    {
        public int code { get; set; }
        public string msg { get; set; }

        public string Message
        {
            get { return msg; }
            set { if (!string.IsNullOrEmpty(value)) { msg = value; } }
        }

        public string Time { get; set; }
        public T Data { get; set; }
        public List<ApiErrorItem> Error { get; set; }

        // IsSuccess giữ nguyên, không cần map vì JSON không trả về trường này
        public bool IsSuccess
        {
            get
            {
                if (code != 200) return false;
                if (Error != null && Error.Count > 0) return false;
                return true;
            }
        }
    }
    #endregion

    #region 3. Các Class Dữ liệu Truyền vào (Request) & Nhận về (Response Data)

    // --- API 1: Upload 2DID data ---
    public class Upload2DIDItemRequest
    {
        public string device_id { get; set; }
        public string route_id { get; set; }
        public string line_id { get; set; }
        public string lot_no { get; set; }
        public string mpn { get; set; }
        public string sheet_barcode { get; set; }
        public string enter_time { get; set; }
        public int state { get; set; }
        public string remark { get; set; }
        public string operator_id { get; set; }
        public string transferred_time { get; set; }
        public string process_seq { get; set; }
        public string process_code { get; set; }
        public string line_as { get; set; }
        public string machine_no { get; set; }
        public string original_time { get; set; }
        public string tooljig { get; set; }
    }

    // --- API 2: Upload machine parameter in Bareflex ---
    public class UploadMachineParameterRequest
    {
        public Dictionary<string, string> DictParametersResult { get; set; } = new Dictionary<string, string>();
        public string Area { get; set; }
        public string RouteID { get; set; }
        public string Model { get; set; }
        public string MPN { get; set; }
        public string LotNo { get; set; }
        public string Sheetbarcode { get; set; }
        public string StaffNo { get; set; }
        public string LineID { get; set; }
        public string DeviceID { get; set; }
        public int IsRunning { get; set; }
    }

    // --- API 3 & 4: Get machine parameter master list ---
    public class GetParamMasterRequest
    {
        public string model { get; set; }
        public string routeId { get; set; }
        public string deviceId { get; set; }
    }

    public class ParameterMasterV2Item
    {
        public string ParameterName { get; set; }
        public double? LSL { get; set; }
        public double? USL { get; set; }
        public string Unit { get; set; }
        public bool State { get; set; }
        public bool E_Buyoff { get; set; }
        public bool ParameterMonitoring { get; set; }
        public string StandardValue { get; set; }
    }

    // --- API 5.1, 5.2, 5.3: Get machine auto recipe ---
    public class GetAutoRecipeRequest
    {
        public string machineCode { get; set; }
        public string machineModel { get; set; }
        public string lotNo { get; set; }
        public string route { get; set; }
    }

    public class GetAutoRecipeV3Request
    {
        public string nokId { get; set; }
        public string machineModel { get; set; }
        public string lotNo { get; set; }
        public string processCode { get; set; }
        public string seqn { get; set; }
    }

    public class AutoRecipeItem
    {
        public int ID { get; set; }
        public string ParameterName { get; set; }
        public string Value { get; set; }
        public string ProgramName { get; set; }
        public string Type { get; set; }
        public string CustomerCode { get; set; }
    }

    // --- API 6: Get list error code of a machine ---
    public class GetMachineErrorRequest
    {
        public string deviceID { get; set; }
    }

    public class MachineErrorMasterItem
    {
        public int ID { get; set; }
        public string MachineModel { get; set; }
        public string MachineCode { get; set; }
        public string ErrorCode { get; set; }
        public string ErrorName { get; set; }
        public string CreatedDate { get; set; }
        public string CreatedBy { get; set; }
    }

    // --- API 7: Upload machine error ---
    public class UploadMachineErrorRequest
    {
        public string MachineCode { get; set; }
        public string ErrorCode { get; set; }
        public string Entertime { get; set; }
    }

    // --- API 8: Upload machine status ---
    public class UploadMachineStatusRequest
    {
        public string MachineCode { get; set; }
        public string StatusCode { get; set; }
        public string Entertime { get; set; }
    }

    // --- API 9: Get parameter of machine ---
    public class GetMachineParameterRequest
    {
        public string model { get; set; }
        public string deviceID { get; set; }
    }

    public class MachineParameterDetailItem
    {
        public int Id { get; set; }
        public string ParameterName { get; set; }
        public string Value { get; set; }
        public int Status { get; set; }
        public bool EBuyoff { get; set; }
        public string CollectType { get; set; }
        public double? LSL { get; set; }
        public double? USL { get; set; }
        public int Order { get; set; }
        public string Entertime { get; set; }
        public string EnterTimeStr { get; set; }
        public bool ParameterStatus { get; set; }
    }

    public class MachineParameterDetailData
    {
        public string parameterStatus { get; set; }
        public List<MachineParameterDetailItem> parameterList { get; set; }
    }

    // --- API 10 & 11: Get Model & MPN base on Lot ---
    public class LotNoRequest
    {
        public string lotNo { get; set; }
    }

    public class LotModelMpnData
    {
        public string MPN { get; set; }
        public string Model { get; set; }
    }

    // --- API 12 & 13: Check lock at SMT / Bareflex ---
    public class CheckLockSmtRequest
    {
        public string deviceId { get; set; }
        public int lockState { get; set; }
    }

    public class CheckLockBareflexRequest
    {
        public string deviceId { get; set; }
    }

    // --- API 14 & 15: Send lock SMT / Bareflex ---
    public class SendLockRequest
    {
        public int State { get; set; }
        public string DeviceID { get; set; }
        public string SysID { get; set; }
        public string SysName { get; set; }
        public string Lot { get; set; }
        public string LineID { get; set; }
        public string RouteID { get; set; }
        public string LockBy { get; set; }
    }

    // --- API 16: Send mail ---
    public class SendMailRequest
    {
        public string subject { get; set; }
        public string content { get; set; }
        public string from { get; set; }
        public string to { get; set; }
        public string cc { get; set; }
    }

    // --- API 17: Get latest lot and staff buyoff ---
    public class GetLatestLotBuyoffRequest
    {
        public string lineId { get; set; }
        public int area { get; set; }
    }

    public class LatestLotStaffData
    {
        public string Lot { get; set; }
        public string Staff { get; set; }
    }

    // --- API 18: Get tooljig status usage ---
    public class GetToolJigUsageRequest
    {
        public string jigId { get; set; }
    }

    public class ToolJigUsageDetailData
    {
        public object remainingDays { get; set; }
        public string expiryDate { get; set; }
        public int? remainingPunches { get; set; }
        public double? usagePercentage { get; set; }
    }

    public class ToolJigUsageItem
    {
        public int serialId { get; set; }
        public string jigId { get; set; }
        public string line { get; set; }
        public string type { get; set; }
        public int? currentUsage { get; set; }
        public int? maxLimit { get; set; }
        public int? warningThreshold { get; set; }
        public string startDate { get; set; }
        public string maintenanceStatus { get; set; }
        public string usageStatus { get; set; }
        public int? isFilterUsed { get; set; }
        public string isFilterOK { get; set; }
        public string lastResetTime { get; set; }
        public ToolJigUsageDetailData details { get; set; }
    }

    // --- API 24: Mark filter used ---
    public class MarkFilterUsedRequest
    {
        public string filterId { get; set; }
    }

    // --- API 19: Update tooljig punch count ---
    public class UpdateToolJigPunchRequest
    {
        public string jigId { get; set; }
        public int punchCount { get; set; }
    }

    public class ToolJigPunchResultData
    {
        public int serialId { get; set; }
        public string jigId { get; set; }
        public int currentPunch { get; set; }
        public int maxLimit { get; set; }
        public int warningThreshold { get; set; }
        public string status { get; set; }
        public int remainingPunches { get; set; }
    }

    // --- API 20: Get all tooljig by deviceId ---
    public class GetToolJigByDeviceRequest
    {
        public string deviceId { get; set; }
    }

    public class DeviceToolJigData
    {
        public List<ToolJigUsageItem> listJig { get; set; }
        public List<ApiErrorItem> errorJig { get; set; }
    }

    // --- API 21: Check 2DID sheetbarcode exist data with router ---
    public class Check2DIDBarcodeRequest
    {
        public string shtbarcode { get; set; }
        public string router { get; set; }
    }

    // --- API 22: Upload Bareflex AQL(OQC) data ---
    public class BareflexAqlBarcodeInfo
    {
        public string PcsBarcode { get; set; }
        public int PcsIndex { get; set; }
        public int ResultCode { get; set; }
    }

    public class UploadBareflexAqlRequest
    {
        public string ShtBarcode { get; set; }
        public List<BareflexAqlBarcodeInfo> BarcodeInfos { get; set; } = new List<BareflexAqlBarcodeInfo>();
        public string LineId { get; set; }
        public int DeviceId { get; set; }
        public int RouteId { get; set; }
        public int ResultCode { get; set; }
        public string StaffNo { get; set; }
        public string MPN { get; set; }
        public string LotNo { get; set; }
        public string ProgramNo { get; set; }
    }

    // --- API 23: Get Buyoff Baking result ---
    public class GetBakingBuyoffRequest
    {
        public string lotsmt { get; set; }
    }

    public class BakingTrayItem
    {
        public int ID { get; set; }
        public string ReportID { get; set; }
        public string ToolJigID { get; set; }
        public int Qualification { get; set; }
        public int Maintenance { get; set; }
        public string RouteID { get; set; }
        public string Entertime { get; set; }
        public string LineID { get; set; }
        public string MachineID { get; set; }
    }

    public class BakingParameterItem
    {
        public int ID { get; set; }
        public string MachineID { get; set; }
        public string ReportID { get; set; }
        public string ParameterName { get; set; }
        public string Value { get; set; }
        public string RouteID { get; set; }
        public string Entertime { get; set; }
        public int Status { get; set; }
    }

    public class BakingBuyoffResultData
    {
        public string Model { get; set; }
        public string MPN { get; set; }
        public string DeviceId { get; set; }
        public string StaffId { get; set; }
        public List<BakingTrayItem> ListTray { get; set; }
        public List<BakingParameterItem> ListParameter { get; set; }
    }

    #endregion
}
