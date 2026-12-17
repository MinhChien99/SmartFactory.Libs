namespace SmartFactory.Plc
{
    /// <summary>
    /// Giao diện chuẩn hóa giao tiếp Đa PLC (6 giao thức) độc lập với ứng dụng.
    /// Mã trả về quy ước: 0 = thành công, khác 0 = lỗi / mất kết nối.
    /// </summary>
    public interface IPlcDriver
    {
        bool Connected { get; }
        bool Connect();
        void Disconnect();

        int GetSingleBit(string register, out bool value);
        int GetMultiBit(string register, int length, out bool[] values);
        int SetSingleBit(string register, bool value);

        int GetSingleRegister_Int16(string register, out int value);
        int GetSingleRegister_Int32(string register, out int value);
        int GetMultiRegister_Int16(string register, int length, out int[] values);
        int SetSingleRegister_Int16(string register, short value);
        int SetMultiRegister_Int16(string register, int[] values);

        int GetRegister_String(string register, int length, out string value);
        int SetRegister_String(string register, string value);
    }
}
