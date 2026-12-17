using SmartFactory.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SmartFactory.Service
{
    /// <summary>
    /// Giao diện chuẩn hóa 25 phương thức gọi API của hệ thống SmartFactory.
    /// Cho phép hoán đổi linh hoạt giữa ApiService thật và MockApiService khi offline.
    /// </summary>
    public interface IApiService
    {
        // 1. API to upload 2DID data
        Task<ApiResponse<string>> Upload2DIDAsync(List<Upload2DIDItemRequest> request);

        // 2. API to upload machine parameter in Bareflex
        Task<ApiResponse<UploadMachineParameterRequest>> UploadMachineParameterAsync(UploadMachineParameterRequest request);

        // 3. API to get machine parameter master list without USL, LSL
        Task<ApiResponse<Dictionary<string, string>>> GetParameterMasterListV1Async(GetParamMasterRequest request);

        // 4. API to get machine parameter master list with USL, LSL
        Task<ApiResponse<List<ParameterMasterV2Item>>> GetParameterMasterListV2Async(GetParamMasterRequest request);

        // 5.1. API to get machine auto recipe (v1)
        Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeV1Async(GetAutoRecipeRequest request);

        // 5.2. API to get machine auto recipe - SMT (v2)
        Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeSmtV2Async(GetAutoRecipeRequest request);

        // 5.3. API to get machine auto recipe (v3 - nokId & seqn)
        Task<ApiResponse<List<AutoRecipeItem>>> GetAutoRecipeV3Async(GetAutoRecipeV3Request request);

        // 6. API to get list error code of a machine
        Task<ApiResponse<List<MachineErrorMasterItem>>> GetMachineErrorListAsync(GetMachineErrorRequest request);

        // 7. API to upload machine error
        Task<ApiResponse<object>> UploadMachineErrorAsync(UploadMachineErrorRequest request);

        // 8. API to upload machine status
        Task<ApiResponse<object>> UploadMachineStatusAsync(UploadMachineStatusRequest request);

        // 9. API to get parameter of machine
        Task<ApiResponse<MachineParameterDetailData>> GetMachineParameterAsync(GetMachineParameterRequest request);

        // 10. API to get Model and MPN base on Lot
        Task<ApiResponse<LotModelMpnData>> GetModelAndMpnByLotAsync(LotNoRequest request);

        // 11. API to get Model base on Lot
        Task<ApiResponse<string>> GetModelByLotAsync(LotNoRequest request);

        // 12. API to check lock at SMT
        Task<ApiResponse<List<ApiErrorItem>>> CheckLockSmtAsync(CheckLockSmtRequest request);

        // 13. API to check lock at Bareflex
        Task<ApiResponse<List<ApiErrorItem>>> CheckLockBareflexAsync(CheckLockBareflexRequest request);

        // 14. API to send lock SMT
        Task<ApiResponse<object>> SendLockSmtAsync(SendLockRequest request);

        // 15. API to send lock Bareflex
        Task<ApiResponse<object>> SendLockBareflexAsync(SendLockRequest request);

        // 16. API to send mail
        Task<ApiResponse<object>> SendMailAsync(SendMailRequest request);

        // 17. API to get latest lot and staff buyoff
        Task<ApiResponse<LatestLotStaffData>> GetLatestLotBuyoffAsync(GetLatestLotBuyoffRequest request);

        // 18. API to get tooljig status usage
        Task<ApiResponse<List<ToolJigUsageItem>>> GetToolJigUsageAsync(GetToolJigUsageRequest request);

        // 19. API to update tooljig punch count (JSON body)
        Task<ApiResponse<ToolJigPunchResultData>> UpdateToolJigPunchAsync(UpdateToolJigPunchRequest request);

        // 19b. API to update tooljig/filter punch count (POST query string: ?jigId=...&punchCount=...)
        Task<ApiResponse<ToolJigPunchResultData>> UpdateToolJigPunchQueryAsync(UpdateToolJigPunchRequest request);

        // 20. API to get all tooljig by deviceId
        Task<ApiResponse<DeviceToolJigData>> GetAllToolJigByDeviceIdAsync(GetToolJigByDeviceRequest request);

        // 21. API to check 2DID sheetbarcode exist data with router
        Task<ApiResponse<string>> Check2DIDBarcodeAsync(Check2DIDBarcodeRequest request);

        // 22. API to upload Bareflex AQL(OQC) data
        Task<ApiResponse<object>> UploadBareflexAqlAsync(UploadBareflexAqlRequest request);

        // 23. API to get Buyoff Baking result
        Task<ApiResponse<BakingBuyoffResultData>> GetBakingBuyoffAsync(GetBakingBuyoffRequest request);

        // 24. API to mark filter as used (POST query string: ?filterId=...)
        Task<ApiResponse<object>> MarkFilterUsedAsync(MarkFilterUsedRequest request);
    }
}
