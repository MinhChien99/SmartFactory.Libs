using SmartFactory.Gateway.Models;
using System.Collections.Generic;

namespace SmartFactory.Gateway.Core
{
    /// <summary>
    /// Bo chia dai thanh ghi Gateway thanh cac block toi uu (toi da 125 word/goi theo chuan Modbus).
    /// </summary>
    public static class GatewayBlockPlanner
    {
        public const int MaxModbusRegisterBlock = 125;
        public const int DefaultBlockSize = 100;

        /// <summary>
        /// Chia dai [StartRegister..EndRegister) thanh danh sach cac GatewayBlock lien tiep.
        /// </summary>
        public static List<GatewayBlock> BuildRangeBlocks(GatewayConfig config)
        {
            List<GatewayBlock> blocks = new List<GatewayBlock>();
            if (config == null)
            {
                return blocks;
            }

            int start = config.StartRegister;
            int end = config.EndRegister;
            if (end <= start)
            {
                return blocks;
            }

            int step = config.BlockSize;
            if (step <= 0 || step > MaxModbusRegisterBlock)
            {
                step = DefaultBlockSize;
            }

            for (int addr = start; addr < end; addr += step)
            {
                int remaining = end - addr;
                int length = remaining >= step ? step : remaining;
                GatewayBlock block = new GatewayBlock(addr, length, config.FunctionCode);
                blocks.Add(block);
            }

            return blocks;
        }

        /// <summary>
        /// Tinh kich thuoc mang bo dem Registers can cap phat dua tren EndRegister va AddressOffset.
        /// </summary>
        public static int CalculateBufferLength(GatewayConfig config)
        {
            if (config == null)
            {
                return 0;
            }

            int offset = config.AddressOffset >= 0 ? config.AddressOffset : 0;
            int minLength = config.EndRegister + offset + 2;
            return minLength > 0 ? minLength : 0;
        }
    }
}
