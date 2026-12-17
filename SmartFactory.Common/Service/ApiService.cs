using SmartFactory.Models;
using SmartFactory.ViewModels;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SmartFactory.Service
{
    public class ApiService : IApiService
    {
        private static ApiService _instance;
        private static IApiService _customProvider;
        public static Func<string, string> UrlResolver { get; set; }
        private static readonly object _lock = new object();

        private readonly HttpClient _httpClient;
        private readonly JavaScriptSerializer _jsonSerializer;
        
       
        /// <summary>
        /// Cho biết hệ thống hiện đang dùng Provider tùy chỉnh (ví dụ MockApiService) hay ApiService thật.
        /// </summary>
        public static bool IsUsingCustomProvider
        {
            get
            {
                return _customProvider != null;
            }
        }

        /// <summary>
        /// Gắn một IApiService thay thế (ví dụ MockApiService khi không kết nối mạng công ty).
        /// Truyền null để quay lại dùng ApiService thật.
        /// </summary>
        public static void SetProvider(IApiService provider)
        {
            lock (_lock)
            {
                _customProvider = provider;
            }
        }

        /// <summary>
        /// Hủy bỏ Provider thay thế và quay về sử dụng ApiService thật.
        /// </summary>
        public static void ResetProvider()
        {
            lock (_lock)
            {
                _customProvider = null;
            }
        }

        public static IApiService Instance
        {
            get
            {
                if (_customProvider != null)
                {
                    return _customProvider;
                }

                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                        {
                            _instance = new ApiService();
                        }
                    }
                }
                return _instance;
            }
        }

        private ApiService()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(15);

            _jsonSerializer = new JavaScriptSerializer();
            _jsonSerializer.MaxJsonLength = int.MaxValue;
        }

        #region Core HTTP Engine (GET / POST với Class Request & ApiResponse<T>)

        private static string ResolveApiUrl(string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return "";
            }

            Func<string, string> resolver = UrlResolver;
            if (resolver != null)
            {
                string customUrl = resolver(apiKey);
                if (!string.IsNullOrWhiteSpace(customUrl))
                {
                    return customUrl;
                }
            }

            List<RegisterApiModel> defaults = ApiKeys.GetDefaults();
            foreach (RegisterApiModel item in defaults)
            {
                if (string.Equals(item.ApiKey, apiKey.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return item.FullUrl ?? "";
                }
            }

            return "";
        }

        private static string BuildQueryUrl<TRequest>(string baseUrl, TRequest queryModel)
        {
            if (queryModel == null)
            {
                return baseUrl;
            }

            PropertyInfo[] props = typeof(TRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance);
            List<string> pairs = new List<string>();

            for (int i = 0; i < props.Length; i++)
            {
                PropertyInfo p = props[i];
                object val = p.GetValue(queryModel);
                if (val != null)
                {
                    string encodedKey = Uri.EscapeDataString(p.Name);
                    string encodedValue = Uri.EscapeDataString(val.ToString());
                    pairs.Add($"{encodedKey}={encodedValue}");
                }
            }

            if (pairs.Count == 0)
            {
                return baseUrl;
            }

            string separator = "?";
            if (baseUrl.Contains("?"))
            {
                separator = "&";
            }

            string queryString = string.Join("&", pairs);
            return baseUrl + separator + queryString;
        }

        public async Task<ApiResponse<TResponse>> GetAsync<TRequest, TResponse>(string apiKey, TRequest queryModel)
        {
            try
            {
                string baseUrl = ResolveApiUrl(apiKey);
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    ApiResponse<TResponse> missingUrlRes = new ApiResponse<TResponse>();
                    missingUrlRes.code = -1;
                    missingUrlRes.msg = $"Chưa cấu hình URL cho API [{apiKey}]";
                    return missingUrlRes;
                }

                string fullUrl = BuildQueryUrl(baseUrl, queryModel);
                using (HttpResponseMessage response = await _httpClient.GetAsync(fullUrl).ConfigureAwait(false))
                {
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(json))
                    {
                        ApiResponse<TResponse> emptyRes = new ApiResponse<TResponse>();
                        emptyRes.code = (int)response.StatusCode;
                        emptyRes.msg = response.ReasonPhrase;
                        return emptyRes;
                    }

                    ApiResponse<TResponse> parsedResponse = _jsonSerializer.Deserialize<ApiResponse<TResponse>>(json);
                    return parsedResponse;
                }
            }
            catch (Exception ex)
            {
                ApiResponse<TResponse> errorRes = new ApiResponse<TResponse>();
                errorRes.code = 500;
                errorRes.msg = ex.Message;
                return errorRes;
            }
        }

        public async Task<ApiResponse<TResponse>> PostAsync<TRequest, TResponse>(string apiKey, TRequest requestBody)
        {
            try
            {
                string url = ResolveApiUrl(apiKey);
                if (string.IsNullOrWhiteSpace(url))
                {
                    ApiResponse<TResponse> missingUrlRes = new ApiResponse<TResponse>();
                    missingUrlRes.code = -1;
                    missingUrlRes.msg = $"Chưa cấu hình URL cho API [{apiKey}]";
                    return missingUrlRes;
                }

                string jsonBody = _jsonSerializer.Serialize(requestBody);
                using (StringContent content = new StringContent(jsonBody, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = await _httpClient.PostAsync(url, content).ConfigureAwait(false))
                {
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(json))
                    {
                        ApiResponse<TResponse> emptyRes = new ApiResponse<TResponse>();
                        emptyRes.code = (int)response.StatusCode;
                        emptyRes.msg = response.ReasonPhrase;
                        return emptyRes;
                    }

                    ApiResponse<TResponse> parsedResponse = _jsonSerializer.Deserialize<ApiResponse<TResponse>>(json);
                    return parsedResponse;
                }
            }
            catch (Exception ex)
            {
                ApiResponse<TResponse> errorRes = new ApiResponse<TResponse>();
                errorRes.code = 500;
                errorRes.msg = ex.Message;
                return errorRes;
            }
        }

        /// <summary>
        /// Gửi yêu cầu POST có tham số truyền qua Query String (body rỗng, dùng cho API Filter/ToolJig).
        /// </summary>
        public async Task<ApiResponse<TResponse>> PostWithQueryAsync<TRequest, TResponse>(string apiKey, TRequest queryModel)
        {
            try
            {
                string baseUrl = ResolveApiUrl(apiKey);
                if (string.IsNullOrWhiteSpace(baseUrl))
                {
                    ApiResponse<TResponse> missingUrlRes = new ApiResponse<TResponse>();
                    missingUrlRes.code = -1;
                    missingUrlRes.msg = $"Chưa cấu hình URL cho API [{apiKey}]";
                    return missingUrlRes;
                }

                string fullUrl = BuildQueryUrl(baseUrl, queryModel);
                using (StringContent content = new StringContent("null", Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = await _httpClient.PostAsync(fullUrl, content).ConfigureAwait(false))
                {
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(json))
                    {
                        ApiResponse<TResponse> emptyRes = new ApiResponse<TResponse>();
                        emptyRes.code = (int)response.StatusCode;
                        emptyRes.msg = response.ReasonPhrase;
                        return emptyRes;
                    }

                    ApiResponse<TResponse> parsedResponse = _jsonSerializer.Deserialize<ApiResponse<TResponse>>(json);
                    return parsedResponse;
                }
            }
            catch (Exception ex)
            {
                ApiResponse<TResponse> errorRes = new ApiResponse<TResponse>();
                errorRes.code = 500;
                errorRes.msg = ex.Message;
                return errorRes;
            }
        }

        #endregion

        #region 25 Phương thức Gọi API Định Kiểu Mạnh (Tường minh, dễ đặt Breakpoint Debug)

        // 1. API to upload 2DID data
        public Task<ApiResponse<string>> Upload2DIDAsync(List<Upload2DIDItemRequest> request)
        {
            return PostAsync<List<Upload2DIDItemRequest>, string>(ApiKeys.Upload2DID, request);
        }

        // 2. API to upload machine parameter in Bareflex
        public Task<ApiResponse<UploadMachineParameterRequest>> UploadMachineParameterAsync(UploadMachineParameterRequest request)
        {
            return PostAsync<UploadMachineParameterRequest, UploadMachineParameterRequest>(ApiKeys.UploadParameter, request);
        }

        // 3. API to get machine parameter master list without USL, LSL
        public Task<ApiResponse<Dictionary<string, string>>> GetParameterMasterListV1Async(GetParamMasterRequest request)
        {
            return GetAsync<GetParamMasterRequest, Dictionary<string, string>>(ApiKeys.GetListParamV1, request);
        }

        // 4. API to get machine parameter master list with USL, LSL
        public Task<ApiResponse<List<ParameterMasterV2Item>>> GetParameterMasterListV2Async(GetParamMasterRequest request)
        {
            return GetAsync<GetParamMasterRequest, List<ParameterMasterV2Item>>(ApiKeys.GetListParamV2, request);
        }

        // 5.1. API to get machine auto recipe (v1)
        public Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeV1Async(GetAutoRecipeRequest request)
        {
            return GetAsync<GetAutoRecipeRequest, List<AutoRecipeItem>>(ApiKeys.GetAutoRecipeV1, request);
        }

        // 5.2. API to get machine auto recipe - SMT (v2)
        public Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeSmtV2Async(GetAutoRecipeRequest request)
        {
            return GetAsync<GetAutoRecipeRequest, List<AutoRecipeItem>>(ApiKeys.GetAutoRecipeSmtV2, request);
        }

        // 5.3. API to get machine auto recipe (v3 - nokId & seqn)
        public Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeV3Async(GetAutoRecipeV3Request request)
        {
            return GetAsync<GetAutoRecipeV3Request, List<AutoRecipeItem>>(ApiKeys.GetAutoRecipeV3, request);
        }

        // 6. API to get list error code of a machine
        public Task<ApiResponse<List<MachineErrorMasterItem>>> GetMachineErrorListAsync(GetMachineErrorRequest request)
        {
            return GetAsync<GetMachineErrorRequest, List<MachineErrorMasterItem>>(ApiKeys.GetMachineErrorList, request);
        }

        // 7. API to upload machine error
        public Task<ApiResponse<object>> UploadMachineErrorAsync(UploadMachineErrorRequest request)
        {
            return PostAsync<UploadMachineErrorRequest, object>(ApiKeys.UploadMachineError, request);
        }

        // 8. API to upload machine status
        public Task<ApiResponse<object>> UploadMachineStatusAsync(UploadMachineStatusRequest request)
        {
            return PostAsync<UploadMachineStatusRequest, object>(ApiKeys.UploadMachineStatus, request);
        }

        // 9. API to get parameter of machine
        public Task<ApiResponse<MachineParameterDetailData>> GetMachineParameterAsync(GetMachineParameterRequest request)
        {
            return GetAsync<GetMachineParameterRequest, MachineParameterDetailData>(ApiKeys.GetMachineParameter, request);
        }

        // 10. API to get Model and MPN base on Lot
        public Task<ApiResponse<LotModelMpnData>> GetModelAndMpnByLotAsync(LotNoRequest request)
        {
            return GetAsync<LotNoRequest, LotModelMpnData>(ApiKeys.GetModelMpnByLot, request);
        }

        // 11. API to get Model base on Lot
        public Task<ApiResponse<string>> GetModelByLotAsync(LotNoRequest request)
        {
            return GetAsync<LotNoRequest, string>(ApiKeys.GetModelByLot, request);
        }

        // 12. API to check lock at SMT
        public Task<ApiResponse<List<ApiErrorItem>>> CheckLockSmtAsync(CheckLockSmtRequest request)
        {
            return GetAsync<CheckLockSmtRequest, List<ApiErrorItem>>(ApiKeys.CheckLockSmt, request);
        }

        // 13. API to check lock at Bareflex
        public Task<ApiResponse<List<ApiErrorItem>>> CheckLockBareflexAsync(CheckLockBareflexRequest request)
        {
            return GetAsync<CheckLockBareflexRequest, List<ApiErrorItem>>(ApiKeys.CheckLockBareflex, request);
        }

        // 14. API to send lock SMT
        public Task<ApiResponse<object>> SendLockSmtAsync(SendLockRequest request)
        {
            return PostAsync<SendLockRequest, object>(ApiKeys.SendLockSmt, request);
        }

        // 15. API to send lock Bareflex
        public Task<ApiResponse<object>> SendLockBareflexAsync(SendLockRequest request)
        {
            return PostAsync<SendLockRequest, object>(ApiKeys.SendLockBareflex, request);
        }

        // 16. API to send mail
        public Task<ApiResponse<object>> SendMailAsync(SendMailRequest request)
        {
            return PostAsync<SendMailRequest, object>(ApiKeys.SendMail, request);
        }

        // 17. API to get latest lot and staff buyoff
        public Task<ApiResponse<LatestLotStaffData>> GetLatestLotBuyoffAsync(GetLatestLotBuyoffRequest request)
        {
            return GetAsync<GetLatestLotBuyoffRequest, LatestLotStaffData>(ApiKeys.GetLatestLotBuyoff, request);
        }

        // 18. API to get tooljig status usage
        public Task<ApiResponse<List<ToolJigUsageItem>>> GetToolJigUsageAsync(GetToolJigUsageRequest request)
        {
            return GetAsync<GetToolJigUsageRequest, List<ToolJigUsageItem>>(ApiKeys.GetToolJigUsage, request);
        }

        // 19. API to update tooljig punch count (JSON body)
        public Task<ApiResponse<ToolJigPunchResultData>> UpdateToolJigPunchAsync(UpdateToolJigPunchRequest request)
        {
            return PostAsync<UpdateToolJigPunchRequest, ToolJigPunchResultData>(ApiKeys.UpdateToolJigPunch, request);
        }

        /// <summary>
        /// Cập nhật số ngày/lần sử dụng ToolJig/Filter bằng phương thức POST truyền Query String.
        /// </summary>
        public Task<ApiResponse<ToolJigPunchResultData>> UpdateToolJigPunchQueryAsync(UpdateToolJigPunchRequest request)
        {
            return PostWithQueryAsync<UpdateToolJigPunchRequest, ToolJigPunchResultData>(ApiKeys.UpdateToolJigPunch, request);
        }

        // 20. API to get all tooljig by deviceId
        public Task<ApiResponse<DeviceToolJigData>> GetAllToolJigByDeviceIdAsync(GetToolJigByDeviceRequest request)
        {
            return GetAsync<GetToolJigByDeviceRequest, DeviceToolJigData>(ApiKeys.GetAllToolJigByDevice, request);
        }

        // 21. API to check 2DID sheetbarcode exist data with router
        public Task<ApiResponse<string>> Check2DIDBarcodeAsync(Check2DIDBarcodeRequest request)
        {
            return GetAsync<Check2DIDBarcodeRequest, string>(ApiKeys.Check2DIDBarcode, request);
        }

        // 22. API to upload Bareflex AQL(OQC) data
        public Task<ApiResponse<object>> UploadBareflexAqlAsync(UploadBareflexAqlRequest request)
        {
            return PostAsync<UploadBareflexAqlRequest, object>(ApiKeys.UploadBareflexAql, request);
        }

        // 23. API to get Buyoff Baking result
        public Task<ApiResponse<BakingBuyoffResultData>> GetBakingBuyoffAsync(GetBakingBuyoffRequest request)
        {
            return GetAsync<GetBakingBuyoffRequest, BakingBuyoffResultData>(ApiKeys.GetBakingBuyoff, request);
        }

        /// <summary>
        /// Đánh dấu Filter đã đưa vào sử dụng theo filterId bằng phương thức POST Query String.
        /// </summary>
        public Task<ApiResponse<object>> MarkFilterUsedAsync(MarkFilterUsedRequest request)
        {
            return PostWithQueryAsync<MarkFilterUsedRequest, object>(ApiKeys.MarkFilterUsed, request);
        }

        #endregion
    }
}
