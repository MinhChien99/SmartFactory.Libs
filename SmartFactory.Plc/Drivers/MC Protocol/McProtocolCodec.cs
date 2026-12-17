using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartFactory.Plc.Drivers
{
    /// <summary>
    /// Khung truyền MC Protocol hỗ trợ (3E / 4E).
    /// </summary>
    public enum McFrameType
    {
        MC3E = 0,
        MC4E = 1
    }

    /// <summary>
    /// Chế độ mã hóa dữ liệu chuẩn Mitsubishi (Binary hoặc ASCII).
    /// </summary>
    public enum McDataCode
    {
        Binary = 0,
        Ascii = 1
    }

    /// <summary>
    /// Bộ đóng gói & giải mã khung lệnh chuẩn Mitsubishi MELSEC MC Protocol / SLMP (SH-080008).
    /// Dùng chung cho cả tầng TCP và UDP, hỗ trợ đầy đủ MC3E / MC4E và Binary / ASCII.
    /// </summary>
    internal static class McProtocolCodec
    {
        #region Hằng số Lệnh & Enum Thiết bị

        public const ushort CmdBatchRead = 0x0401;
        public const ushort CmdBatchWrite = 0x1401;
        public const ushort SubCmdWord = 0x0000;
        public const ushort SubCmdBit = 0x0001;

        /// <summary>
        /// Mã loại thiết bị (Device Code) chuẩn MC Protocol Binary.
        /// </summary>
        public enum McDeviceCode : byte
        {
            M = 0x90,
            SM = 0x91,
            L = 0x92,
            F = 0x93,
            V = 0x94,
            S = 0x98,
            X = 0x9C,
            Y = 0x9D,
            B = 0xA0,
            SB = 0xA1,
            DX = 0xA2,
            DY = 0xA3,
            D = 0xA8,
            SD = 0xA9,
            R = 0xAF,
            ZR = 0xB0,
            W = 0xB4,
            SW = 0xB5,
            TC = 0xC0,
            TS = 0xC1,
            TN = 0xC2,
            CC = 0xC3,
            CS = 0xC4,
            CN = 0xC5,
            SC = 0xC6,
            SS = 0xC7,
            SN = 0xC8,
            Z = 0xCC,
            TT = 0xCD,
            TM = 0xCE,
            CT = 0xCF,
            CM = 0xD0,
            A = 0xD1
        }

        #endregion

        #region Phân tích Cấu hình Khung truyền & Monitoring Timer

        /// <summary>
        /// Phân tích chuỗi ExtraParam (VD: MC3E, MC4E, MC3E_ASCII, MC4E_ASCII) thành loại khung và mã hóa dữ liệu.
        /// </summary>
        public static void ParseFrameOption(string extraParam, out McFrameType frameType, out McDataCode dataCode)
        {
            frameType = McFrameType.MC3E;
            dataCode = McDataCode.Binary;

            if (string.IsNullOrWhiteSpace(extraParam))
            {
                return;
            }

            string clean = extraParam.Trim().ToUpperInvariant();
            if (clean.Contains("4E"))
            {
                frameType = McFrameType.MC4E;
            }
            if (clean.Contains("ASCII"))
            {
                dataCode = McDataCode.Ascii;
            }
        }

        /// <summary>
        /// Tính CPU Monitoring Timer (đơn vị 250ms) luôn nhỏ hơn Socket ReceiveTimeout theo khuyến cáo Mitsubishi.
        /// </summary>
        public static ushort ComputeCpuTimerUnits(int timeoutMs)
        {
            int effective = timeoutMs >= 300 ? timeoutMs : 2000;
            // Dành khoảng đệm tối thiểu 500ms để PLC kịp trả lỗi timeout nội bộ trước khi socket PC cắt.
            int plcWaitMs = effective - 500;
            if (plcWaitMs < 500)
            {
                plcWaitMs = 500;
            }
            int units = plcWaitMs / 250;
            if (units < 2)
            {
                units = 2;
            }
            if (units > 60)
            {
                units = 60;
            }
            return (ushort)units;
        }

        /// <summary>
        /// Trả về độ dài phần Header Response trước trường EndCode (để TCP đọc đúng chiều dài gói).
        /// </summary>
        public static int GetResponseHeaderLength(McFrameType frameType, McDataCode dataCode)
        {
            if (dataCode == McDataCode.Ascii)
            {
                return frameType == McFrameType.MC4E ? 26 : 18;
            }
            return frameType == McFrameType.MC4E ? 13 : 9;
        }

        /// <summary>
        /// Đọc trường Response Data Length (số byte/ký tự theo sau header, bao gồm EndCode + Payload) từ header.
        /// </summary>
        public static bool TryReadResponseDataLength(byte[] header, McFrameType frameType, McDataCode dataCode, out int dataLength)
        {
            dataLength = 0;
            int expectedHeaderLen = GetResponseHeaderLength(frameType, dataCode);
            if (header == null || header.Length < expectedHeaderLen)
            {
                return false;
            }

            if (dataCode == McDataCode.Ascii)
            {
                string lenHex = Encoding.ASCII.GetString(header, expectedHeaderLen - 4, 4);
                int parsed;
                if (!int.TryParse(lenHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed))
                {
                    return false;
                }
                dataLength = parsed;
                return dataLength >= 4;
            }

            dataLength = BitConverter.ToUInt16(header, expectedHeaderLen - 2);
            return dataLength >= 2;
        }

        #endregion

        #region Đóng gói Khung Lệnh Đọc / Ghi (Binary & ASCII)

        /// <summary>
        /// Đóng gói khung lệnh đọc khối thiết bị (Word hoặc Bit) theo đúng chuẩn MC3E/MC4E và Binary/ASCII.
        /// </summary>
        public static byte[] BuildBatchReadFrame(
            McFrameType frameType,
            McDataCode dataCode,
            ushort serialNo,
            ushort cpuTimerUnits,
            McDeviceCode deviceCode,
            int address,
            int count,
            bool isBit)
        {
            ushort subCmd = isBit ? SubCmdBit : SubCmdWord;
            if (dataCode == McDataCode.Ascii)
            {
                string body = BuildAsciiDeviceHeader(deviceCode, address, count);
                return BuildAsciiFrame(frameType, serialNo, cpuTimerUnits, CmdBatchRead, subCmd, body);
            }

            byte[] payload = BuildBinaryDeviceHeader(deviceCode, address, count);
            return BuildBinaryFrame(frameType, serialNo, cpuTimerUnits, CmdBatchRead, subCmd, payload);
        }

        /// <summary>
        /// Đóng gói khung lệnh ghi khối Word (Int16) theo đúng chuẩn MC3E/MC4E và Binary/ASCII.
        /// </summary>
        public static byte[] BuildBatchWriteWordsFrame(
            McFrameType frameType,
            McDataCode dataCode,
            ushort serialNo,
            ushort cpuTimerUnits,
            McDeviceCode deviceCode,
            int address,
            int[] values)
        {
            if (dataCode == McDataCode.Ascii)
            {
                StringBuilder sb = new StringBuilder(12 + values.Length * 4);
                sb.Append(BuildAsciiDeviceHeader(deviceCode, address, values.Length));
                for (int i = 0; i < values.Length; i++)
                {
                    ushort word = (ushort)(values[i] & 0xFFFF);
                    sb.Append(word.ToString("X4", CultureInfo.InvariantCulture));
                }
                return BuildAsciiFrame(frameType, serialNo, cpuTimerUnits, CmdBatchWrite, SubCmdWord, sb.ToString());
            }

            byte[] header = BuildBinaryDeviceHeader(deviceCode, address, values.Length);
            byte[] payload = new byte[header.Length + values.Length * 2];
            Buffer.BlockCopy(header, 0, payload, 0, header.Length);
            int offset = header.Length;
            for (int i = 0; i < values.Length; i++)
            {
                int w = values[i];
                payload[offset++] = (byte)(w & 0xFF);
                payload[offset++] = (byte)((w >> 8) & 0xFF);
            }
            return BuildBinaryFrame(frameType, serialNo, cpuTimerUnits, CmdBatchWrite, SubCmdWord, payload);
        }

        /// <summary>
        /// Đóng gói khung lệnh ghi khối Bit theo đúng chuẩn MC3E/MC4E và Binary/ASCII.
        /// </summary>
        public static byte[] BuildBatchWriteBitsFrame(
            McFrameType frameType,
            McDataCode dataCode,
            ushort serialNo,
            ushort cpuTimerUnits,
            McDeviceCode deviceCode,
            int address,
            bool[] bits)
        {
            if (dataCode == McDataCode.Ascii)
            {
                StringBuilder sb = new StringBuilder(12 + bits.Length);
                sb.Append(BuildAsciiDeviceHeader(deviceCode, address, bits.Length));
                for (int i = 0; i < bits.Length; i++)
                {
                    sb.Append(bits[i] ? '1' : '0');
                }
                return BuildAsciiFrame(frameType, serialNo, cpuTimerUnits, CmdBatchWrite, SubCmdBit, sb.ToString());
            }

            byte[] header = BuildBinaryDeviceHeader(deviceCode, address, bits.Length);
            int bitByteCount = (bits.Length + 1) / 2;
            byte[] payload = new byte[header.Length + bitByteCount];
            Buffer.BlockCopy(header, 0, payload, 0, header.Length);

            for (int i = 0; i < bits.Length; i++)
            {
                if (!bits[i])
                {
                    continue;
                }
                int byteIdx = header.Length + (i / 2);
                if (i % 2 == 0)
                {
                    payload[byteIdx] |= 0x10;
                }
                else
                {
                    payload[byteIdx] |= 0x01;
                }
            }
            return BuildBinaryFrame(frameType, serialNo, cpuTimerUnits, CmdBatchWrite, SubCmdBit, payload);
        }

        /// <summary>
        /// Tạo 6 byte đầu dữ liệu thiết bị dạng Binary (3 byte địa chỉ LE + 1 byte DeviceCode + 2 byte số lượng LE).
        /// </summary>
        private static byte[] BuildBinaryDeviceHeader(McDeviceCode deviceCode, int address, int count)
        {
            byte[] payload = new byte[6];
            payload[0] = (byte)(address & 0xFF);
            payload[1] = (byte)((address >> 8) & 0xFF);
            payload[2] = (byte)((address >> 16) & 0xFF);
            payload[3] = (byte)deviceCode;
            payload[4] = (byte)(count & 0xFF);
            payload[5] = (byte)((count >> 8) & 0xFF);
            return payload;
        }

        /// <summary>
        /// Tạo chuỗi 12 ký tự đầu dữ liệu thiết bị dạng ASCII (2 ký tự Device + 6 ký tự địa chỉ + 4 ký tự Hex số lượng).
        /// </summary>
        private static string BuildAsciiDeviceHeader(McDeviceCode deviceCode, int address, int count)
        {
            string devStr = GetAsciiDeviceSymbol(deviceCode);
            string addrStr = IsHexDevice(deviceCode)
                ? address.ToString("X6", CultureInfo.InvariantCulture)
                : address.ToString("D6", CultureInfo.InvariantCulture);
            string countStr = ((ushort)(count & 0xFFFF)).ToString("X4", CultureInfo.InvariantCulture);
            return devStr + addrStr + countStr;
        }

        /// <summary>
        /// Đóng gói hoàn chỉnh khung Binary MC3E hoặc MC4E.
        /// </summary>
        private static byte[] BuildBinaryFrame(
            McFrameType frameType,
            ushort serialNo,
            ushort cpuTimerUnits,
            ushort mainCommand,
            ushort subCommand,
            byte[] payload)
        {
            int payloadLen = payload != null ? payload.Length : 0;
            ushort dataLength = (ushort)(payloadLen + 6);
            List<byte> frame = new List<byte>(payloadLen + 22);

            if (frameType == McFrameType.MC4E)
            {
                frame.Add(0x54);
                frame.Add(0x00);
                frame.Add((byte)(serialNo & 0xFF));
                frame.Add((byte)((serialNo >> 8) & 0xFF));
                frame.Add(0x00);
                frame.Add(0x00);
            }
            else
            {
                frame.Add(0x50);
                frame.Add(0x00);
            }

            // Network No (0x00), PC No (0xFF), Module I/O No (0x03FF LE), Station No (0x00)
            frame.Add(0x00);
            frame.Add(0xFF);
            frame.Add(0xFF);
            frame.Add(0x03);
            frame.Add(0x00);

            // Request Data Length (LE)
            frame.Add((byte)(dataLength & 0xFF));
            frame.Add((byte)((dataLength >> 8) & 0xFF));

            // CPU Monitoring Timer (LE)
            frame.Add((byte)(cpuTimerUnits & 0xFF));
            frame.Add((byte)((cpuTimerUnits >> 8) & 0xFF));

            // Command & Subcommand (LE)
            frame.Add((byte)(mainCommand & 0xFF));
            frame.Add((byte)((mainCommand >> 8) & 0xFF));
            frame.Add((byte)(subCommand & 0xFF));
            frame.Add((byte)((subCommand >> 8) & 0xFF));

            if (payloadLen > 0)
            {
                frame.AddRange(payload);
            }
            return frame.ToArray();
        }

        /// <summary>
        /// Đóng gói hoàn chỉnh khung ASCII MC3E hoặc MC4E.
        /// </summary>
        private static byte[] BuildAsciiFrame(
            McFrameType frameType,
            ushort serialNo,
            ushort cpuTimerUnits,
            ushort mainCommand,
            ushort subCommand,
            string body)
        {
            string safeBody = body ?? "";
            int dataLenChars = 12 + safeBody.Length;
            StringBuilder sb = new StringBuilder(36 + safeBody.Length);

            if (frameType == McFrameType.MC4E)
            {
                sb.Append("5400");
                sb.Append(serialNo.ToString("X4", CultureInfo.InvariantCulture));
                sb.Append("0000");
            }
            else
            {
                sb.Append("5000");
            }

            // Network (00), PC (FF), Module I/O (03FF), Station (00)
            sb.Append("00FF03FF00");
            sb.Append(((ushort)dataLenChars).ToString("X4", CultureInfo.InvariantCulture));
            sb.Append(cpuTimerUnits.ToString("X4", CultureInfo.InvariantCulture));
            sb.Append(mainCommand.ToString("X4", CultureInfo.InvariantCulture));
            sb.Append(subCommand.ToString("X4", CultureInfo.InvariantCulture));
            sb.Append(safeBody);

            return Encoding.ASCII.GetBytes(sb.ToString());
        }

        #endregion

        #region Giải mã Khung Phản hồi (Binary & ASCII)

        /// <summary>
        /// Kiểm tra tính hợp lệ của gói phản hồi MC3E/MC4E (Binary hoặc ASCII) và tách EndCode + Payload.
        /// </summary>
        public static bool TryParseResponse(
            byte[] raw,
            McFrameType frameType,
            McDataCode dataCode,
            ushort expectedSerialNo,
            out int endCode,
            out byte[] payload)
        {
            endCode = -1;
            payload = null;

            int headerLen = GetResponseHeaderLength(frameType, dataCode);
            int endCodeLen = dataCode == McDataCode.Ascii ? 4 : 2;
            int minTotal = headerLen + endCodeLen;

            if (raw == null || raw.Length < minTotal)
            {
                return false;
            }

            if (dataCode == McDataCode.Ascii)
            {
                string headerText = Encoding.ASCII.GetString(raw, 0, minTotal);
                if (frameType == McFrameType.MC4E)
                {
                    if (!headerText.StartsWith("D400", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                    ushort respSerial;
                    if (!ushort.TryParse(headerText.Substring(4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out respSerial))
                    {
                        return false;
                    }
                    if (respSerial != expectedSerialNo)
                    {
                        return false;
                    }
                }
                else
                {
                    if (!headerText.StartsWith("D000", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                int respDataLen;
                if (!TryReadResponseDataLength(raw, frameType, dataCode, out respDataLen))
                {
                    return false;
                }

                string endCodeHex = headerText.Substring(headerLen, 4);
                int parsedEndCode;
                if (!int.TryParse(endCodeHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsedEndCode))
                {
                    return false;
                }
                endCode = parsedEndCode;

                int expectedPayloadLen = respDataLen - 4;
                int availableLen = raw.Length - minTotal;
                if (endCode == 0 && availableLen < expectedPayloadLen)
                {
                    return false;
                }

                int copyLen = expectedPayloadLen < availableLen ? expectedPayloadLen : availableLen;
                if (copyLen < 0)
                {
                    copyLen = 0;
                }
                payload = new byte[copyLen];
                if (copyLen > 0)
                {
                    Buffer.BlockCopy(raw, minTotal, payload, 0, copyLen);
                }
                return true;
            }

            // Chế độ Binary
            if (frameType == McFrameType.MC4E)
            {
                if (raw[0] != 0xD4 || raw[1] != 0x00)
                {
                    return false;
                }
                ushort respSerial = BitConverter.ToUInt16(raw, 2);
                if (respSerial != expectedSerialNo)
                {
                    return false;
                }
            }
            else
            {
                if (raw[0] != 0xD0 || raw[1] != 0x00)
                {
                    return false;
                }
            }

            int binDataLen;
            if (!TryReadResponseDataLength(raw, frameType, dataCode, out binDataLen))
            {
                return false;
            }

            endCode = BitConverter.ToUInt16(raw, headerLen);
            int binPayloadLen = binDataLen - 2;
            int binAvailable = raw.Length - minTotal;
            if (endCode == 0 && binAvailable < binPayloadLen)
            {
                return false;
            }

            int binCopyLen = binPayloadLen < binAvailable ? binPayloadLen : binAvailable;
            if (binCopyLen < 0)
            {
                binCopyLen = 0;
            }
            payload = new byte[binCopyLen];
            if (binCopyLen > 0)
            {
                Buffer.BlockCopy(raw, minTotal, payload, 0, binCopyLen);
            }
            return true;
        }

        /// <summary>
        /// Giải mã mảng Word Int16 từ payload phản hồi (hỗ trợ cả Binary và ASCII).
        /// </summary>
        public static bool TryDecodeWords(byte[] payload, McDataCode dataCode, int count, int[] output)
        {
            if (payload == null || output == null || output.Length < count)
            {
                return false;
            }

            if (dataCode == McDataCode.Ascii)
            {
                if (payload.Length < count * 4)
                {
                    return false;
                }
                string hexText = Encoding.ASCII.GetString(payload, 0, count * 4);
                for (int i = 0; i < count; i++)
                {
                    ushort uVal;
                    if (!ushort.TryParse(hexText.Substring(i * 4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uVal))
                    {
                        return false;
                    }
                    output[i] = (short)uVal;
                }
                return true;
            }

            if (payload.Length < count * 2)
            {
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                output[i] = BitConverter.ToInt16(payload, i * 2);
            }
            return true;
        }

        /// <summary>
        /// Giải mã mảng Bit từ payload phản hồi (hỗ trợ cả Binary và ASCII).
        /// </summary>
        public static bool TryDecodeBits(byte[] payload, McDataCode dataCode, int count, bool[] output)
        {
            if (payload == null || output == null || output.Length < count)
            {
                return false;
            }

            if (dataCode == McDataCode.Ascii)
            {
                if (payload.Length < count)
                {
                    return false;
                }
                for (int i = 0; i < count; i++)
                {
                    output[i] = payload[i] == (byte)'1';
                }
                return true;
            }

            int requiredBytes = (count + 1) / 2;
            if (payload.Length < requiredBytes)
            {
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                byte packed = payload[i / 2];
                int bitVal = (i % 2 == 0) ? ((packed >> 4) & 0x01) : (packed & 0x01);
                output[i] = bitVal == 1;
            }
            return true;
        }

        #endregion

        #region Phân tích Địa chỉ Thiết bị Mitsubishi

        /// <summary>
        /// Tách chuỗi địa chỉ thiết bị Mitsubishi (VD: D5004, M100, X1A, ZR100) thành DeviceCode và số thứ tự địa chỉ.
        /// </summary>
        public static bool TryParseDeviceAddress(string deviceName, out McDeviceCode deviceCode, out int address)
        {
            deviceCode = McDeviceCode.D;
            address = 0;

            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            string upper = deviceName.Trim().ToUpperInvariant();
            if (upper.Length < 2)
            {
                return false;
            }

            string prefix;
            string numberPart;

            string twoChars = upper.Substring(0, 2);
            if (IsTwoCharPrefix(twoChars))
            {
                prefix = twoChars;
                numberPart = upper.Substring(2);
            }
            else
            {
                prefix = upper.Substring(0, 1);
                numberPart = upper.Substring(1);
            }

            if (string.IsNullOrWhiteSpace(numberPart))
            {
                return false;
            }

            if (!TryMapDeviceCode(prefix, out deviceCode))
            {
                return false;
            }

            try
            {
                int numberBase = IsHexDevice(deviceCode) ? 16 : 10;
                address = Convert.ToInt32(numberPart, numberBase);
                return address >= 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Kiểm tra tiền tố 2 ký tự hợp lệ của thiết bị Mitsubishi.
        /// </summary>
        private static bool IsTwoCharPrefix(string twoChars)
        {
            switch (twoChars)
            {
                case "SM":
                case "SD":
                case "SB":
                case "SW":
                case "DX":
                case "DY":
                case "ZR":
                case "TC":
                case "TS":
                case "TN":
                case "TT":
                case "TM":
                case "CC":
                case "CS":
                case "CN":
                case "CT":
                case "CM":
                case "SC":
                case "SS":
                case "SN":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Ánh xạ tiền tố thiết bị sang mã nhị phân McDeviceCode.
        /// </summary>
        private static bool TryMapDeviceCode(string prefix, out McDeviceCode code)
        {
            switch (prefix)
            {
                case "M": code = McDeviceCode.M; return true;
                case "SM": code = McDeviceCode.SM; return true;
                case "L": code = McDeviceCode.L; return true;
                case "F": code = McDeviceCode.F; return true;
                case "V": code = McDeviceCode.V; return true;
                case "S": code = McDeviceCode.S; return true;
                case "X": code = McDeviceCode.X; return true;
                case "Y": code = McDeviceCode.Y; return true;
                case "B": code = McDeviceCode.B; return true;
                case "SB": code = McDeviceCode.SB; return true;
                case "DX": code = McDeviceCode.DX; return true;
                case "DY": code = McDeviceCode.DY; return true;
                case "D": code = McDeviceCode.D; return true;
                case "SD": code = McDeviceCode.SD; return true;
                case "R": code = McDeviceCode.R; return true;
                case "ZR": code = McDeviceCode.ZR; return true;
                case "W": code = McDeviceCode.W; return true;
                case "SW": code = McDeviceCode.SW; return true;
                case "TC": code = McDeviceCode.TC; return true;
                case "TS": code = McDeviceCode.TS; return true;
                case "TN": code = McDeviceCode.TN; return true;
                case "CC": code = McDeviceCode.CC; return true;
                case "CS": code = McDeviceCode.CS; return true;
                case "CN": code = McDeviceCode.CN; return true;
                case "SC": code = McDeviceCode.SC; return true;
                case "SS": code = McDeviceCode.SS; return true;
                case "SN": code = McDeviceCode.SN; return true;
                case "Z": code = McDeviceCode.Z; return true;
                case "TT": code = McDeviceCode.TT; return true;
                case "TM": code = McDeviceCode.TM; return true;
                case "CT": code = McDeviceCode.CT; return true;
                case "CM": code = McDeviceCode.CM; return true;
                case "A": code = McDeviceCode.A; return true;
                default:
                    code = McDeviceCode.D;
                    return false;
            }
        }

        /// <summary>
        /// Chuyển mã thiết bị sang ký hiệu 2 ký tự chuẩn ASCII của Mitsubishi (VD: D*, M*, X*, ZR, SD).
        /// </summary>
        private static string GetAsciiDeviceSymbol(McDeviceCode code)
        {
            switch (code)
            {
                case McDeviceCode.M: return "M*";
                case McDeviceCode.SM: return "SM";
                case McDeviceCode.L: return "L*";
                case McDeviceCode.F: return "F*";
                case McDeviceCode.V: return "V*";
                case McDeviceCode.S: return "S*";
                case McDeviceCode.X: return "X*";
                case McDeviceCode.Y: return "Y*";
                case McDeviceCode.B: return "B*";
                case McDeviceCode.SB: return "SB";
                case McDeviceCode.DX: return "DX";
                case McDeviceCode.DY: return "DY";
                case McDeviceCode.D: return "D*";
                case McDeviceCode.SD: return "SD";
                case McDeviceCode.R: return "R*";
                case McDeviceCode.ZR: return "ZR";
                case McDeviceCode.W: return "W*";
                case McDeviceCode.SW: return "SW";
                case McDeviceCode.TC: return "TC";
                case McDeviceCode.TS: return "TS";
                case McDeviceCode.TN: return "TN";
                case McDeviceCode.CC: return "CC";
                case McDeviceCode.CS: return "CS";
                case McDeviceCode.CN: return "CN";
                case McDeviceCode.SC: return "SC";
                case McDeviceCode.SS: return "SS";
                case McDeviceCode.SN: return "SN";
                case McDeviceCode.Z: return "Z*";
                case McDeviceCode.TT: return "TT";
                case McDeviceCode.TM: return "TM";
                case McDeviceCode.CT: return "CT";
                case McDeviceCode.CM: return "CM";
                case McDeviceCode.A: return "A*";
                default: return "D*";
            }
        }

        /// <summary>
        /// Kiểm tra loại thiết bị đánh địa chỉ theo hệ thập lục phân (Hex).
        /// </summary>
        public static bool IsHexDevice(McDeviceCode code)
        {
            return code == McDeviceCode.X
                || code == McDeviceCode.Y
                || code == McDeviceCode.B
                || code == McDeviceCode.SB
                || code == McDeviceCode.DX
                || code == McDeviceCode.DY
                || code == McDeviceCode.W
                || code == McDeviceCode.SW;
        }

        #endregion
    }
}
