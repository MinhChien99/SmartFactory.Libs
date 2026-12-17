using SmartFactory.Extension;
using System;
using System.Data;

namespace SmartFactory.Models
{
    /// <summary>
    /// Lớp hỗ trợ đọc dữ liệu tường minh từ DataRow, thuận tiện cho việc đặt Breakpoint Debug.
    /// </summary>
    public static class DataRowReader
    {
        public static string GetString(DataRow row, string columnName, string defaultValue = "")
        {
            if (row == null || row.Table == null)
            {
                return defaultValue;
            }
            if (!row.Table.Columns.Contains(columnName))
            {
                return defaultValue;
            }
            object cellValue = row[columnName];
            if (cellValue == null || cellValue == DBNull.Value)
            {
                return defaultValue;
            }
            return Lib.ToString(cellValue);
        }

        public static int GetInt(DataRow row, string columnName, int defaultValue = 0)
        {
            if (row == null || row.Table == null)
            {
                return defaultValue;
            }
            if (!row.Table.Columns.Contains(columnName))
            {
                return defaultValue;
            }
            object cellValue = row[columnName];
            if (cellValue == null || cellValue == DBNull.Value)
            {
                return defaultValue;
            }
            return Lib.ToInt(cellValue);
        }

        public static bool GetBool(DataRow row, string columnName)
        {
            string textValue = GetString(row, columnName, "");
            if (textValue == "1")
            {
                return true;
            }
            if (string.Equals(textValue, "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return false;
        }
    }
}
