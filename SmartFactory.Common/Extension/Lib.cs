using SmartFactory.Models;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace SmartFactory.Extension
{
    public static class Lib
    {
        #region Variables
        #region FORMAT
        public const string CurrencyFormat = "###,###,###.00";
        public const string CurrencyFormatVND = "###,###,###,###";
        public const string FomatShortDate = "dd/MM/yyyy";
        public const string FormatLongDate = "dd/MM/yyyy HH:mm";
        #endregion

        #region MESSAGE
        public static string Caption = "[RTC] - Thông báo";
        public static string LogBasePath = @"D:\AutoReFillSmartLogs";
        #endregion

        #region DATETIME
        public static DateTime MIN_DATE = new DateTime(1950, 1, 1);
        #endregion

        private static string[] Number_Patterns = new string[] { "{0:#,##0}", "{0:#,##0.0}", "{0:#,##0.00}", "{0:#,##0}.000", "{0:#,##0.0000}",
            "{0:#,##0.00000;#,##0.00000; }" };

        private static string[] Currency_Patterns = new string[] { "{0:$#,##0;($#,##0); }", "{0:$#,##0.0;($#,##0.0); }", "{0:$#,##0.00;($#,##0.00); }",
            "{0:$#,##0.000;($#,##0.000); }", "{0:$#,##0.0000;($#,##0.0000); }", "{0:$#,##0.00000;($#,##0.00000); }" };

        #endregion Variables

        #region Contructors

        #endregion Contructors
        #region Chuyển kiểu, ép kiểu
        public static string ToString(object x)
        {
            if (x != null)
            {
                return x.ToString().Trim();
            }
            return "";
        }

        /// <summary>
        /// Chuyển giá trị sang kiểu integer
        /// </summary>
        /// <param name="x">giá trị cần chuyển</param>
        /// <returns></returns>
        public static int ToInt(object x)
        {
            try
            {
                return Convert.ToInt32(x);
            }
            catch
            {
                return 0;
            }
        }
        public static int ToBit(bool result)
        {
            try
            {
                if (result) return 1; else return 0;
            }
            catch
            {
                return 0;
            }
        }
        /// <summary>
        /// Chuyển giá trị sang kiểu long
        /// </summary>
        /// <param name="x">giá trị cần chuyển</param>
        /// <returns></returns>
        public static Int64 ToInt64(object x)
        {
            try
            {
                return Convert.ToInt64(x);
            }
            catch
            {
                return 0;
            }
        }
        /// <summary>
        /// chuyển sang giá trị kiểu float
        /// </summary>
        /// <param name="x"></param>
        /// <returns></returns>
        public static float ToFloat(object x)
        {
            try
            {
                return Convert.ToSingle(x);
            }
            catch
            {
                return 0;
            }
        }
        /// <summary>
        /// Chuyển giá trị sang kiểu decimal
        /// </summary>
        /// <param name="x">giá trị cần chuyển</param>
        /// <returns></returns>
        public static Decimal ToDecimal(object x)
        {
            try
            {
                return Convert.ToDecimal(x);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Chuyển giá trị sang kiểu double
        /// </summary>
        /// <param name="x">giá trị cần chuyển</param>
        /// <returns></returns>
        public static Double ToDouble(object x)
        {
            try
            {
                return Convert.ToDouble(x);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Chuyển giá trị sang kiểu bool
        /// </summary>
        /// <param name="x">giá trị cần chuyển</param>
        /// <returns></returns>
        public static bool ToBoolean(object x)
        {
            try
            {
                return Convert.ToBoolean(x);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Chuyển giá trị chuỗi sang kiểu datetime
        /// </summary>
        /// <param name="date">chuỗi cần chuyển</param>
        /// <returns></returns>
        public static DateTime ToDate(string date)
        {
            try
            {
                try
                {
                    return DateTime.Parse(date, new CultureInfo("en-US", true));
                }
                catch
                {
                    return DateTime.Parse(date, new CultureInfo("fr-FR", true));
                }
            }
            catch
            {
                return Lib.MIN_DATE;
            }
        }

        public static DateTime ToDate1(string date)
        {
            try
            {
                try
                {
                    return DateTime.Parse(date, new CultureInfo("vi-VN", true));
                }
                catch
                {
                    return DateTime.Parse(date, new CultureInfo("fr-FR", true));
                }
            }
            catch
            {
                return Lib.MIN_DATE;
            }
        }

        public static DateTime? ToDate2(object x)
        {
            string date = "";
            if (x != null)
            {
                date = x.ToString();
            }
            try
            {
                try
                {
                    return DateTime.Parse(date, new CultureInfo("en-US", true));
                }
                catch
                {
                    return DateTime.Parse(date, new CultureInfo("fr-FR", true));
                }
            }
            catch
            {
                return null;
            }
        }

        public static DateTime ToDate3(object x)
        {
            string date = "";
            if (x != null)
            {
                date = x.ToString();
            }
            try
            {
                try
                {
                    return DateTime.Parse(date, new CultureInfo("en-US", true));
                }
                catch
                {
                    return DateTime.Parse(date, new CultureInfo("fr-FR", true));
                }
            }
            catch
            {
                return Lib.MIN_DATE;
            }
        }

        /// <summary>
        /// Chuyển giá trị datetime sang kiểu chuỗi ngày tháng định dạng Việt Nam
        /// </summary>
        /// <param name="date">Ngày cần chuyển</param>
        /// <returns></returns>
        public static string DateToStringVN(DateTime date)
        {
            return date.ToString("dd/MM/yyyy");
        }

        /// <summary>
        /// Chuyển dạng số thành dạng %
        /// </summary>
        /// <param name="x"></param>
        /// <returns></returns>
        public static string FormatPercentNumber(Decimal x)
        {
            return String.Format("{0:#0.00}%", x);
        }

        #endregion Các hàm chuyển kiểu
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        #region Xử lý Chuỗi

        /// <summary>
        /// Viết hoa chữ cái đầu của một chuỗi
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        public static string ToUpperFC(string str)
        {
            return str.Substring(0, 1).ToUpper() + str.Substring(1);
        }

        public static string MaxLengthString(string str, int maxLength)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            return str.Length <= maxLength ? str : str.Substring(0, maxLength);
        }

        /// <summary>
        /// Thao
        /// Đổi từ số sang chữ tiếng việt
        /// </summary>
        /// <param name="Num">Giá trị số cần chuyển</param>
        /// <returns></returns>
        public static string NumericToString(decimal Num)
        {
            string[] Dvi = { "", "ngàn", "triệu", "tỷ", "ngàn" };
            string Result = "";
            long IntNum = (long)Num;
            for (int i = 0; i < 5; i++)
            {
                long Doc = (long)IntNum % 1000;
                if (Doc > 0) Result = NumericToString(Doc, IntNum < 1000) + " " + Dvi[i] + "" + Result;
                IntNum = (long)IntNum / 1000;
            }
            Result += " đồng" + ((((long)Num) % 1000 == 0) ? " chẵn" : "");
            if (Result.ToString().Trim().Substring(0, 1) == "m" && Result.ToString().Trim().Substring(3, 1) == "i")
                Result = "Mười " + Result.Remove(0, 5);
            return Result.Length == 4 ? "..." : Result;
        }

        /// <summary>
        /// Đổi từ số sang chữ Tiếng Anh
        /// </summary>
        /// <param name="number">Giá trị số cần chuyển</param>
        /// <returns></returns>
        public static string NumberToWordsENG(int number)
        {
            if (number == 0)
                return "zero";

            if (number < 0)
                return "minus " + NumberToWordsENG(Math.Abs(number));

            string words = "";

            if ((number / 1000000) > 0)
            {
                words += NumberToWordsENG(number / 1000000) + " million ";
                number %= 1000000;
            }

            if ((number / 1000) > 0)
            {
                words += NumberToWordsENG(number / 1000) + " thousand ";
                number %= 1000;
            }

            if ((number / 100) > 0)
            {
                words += NumberToWordsENG(number / 100) + " hundred ";
                number %= 100;
            }

            if (number > 0)
            {
                if (words != "")
                    words += "and ";

                var unitsMap = new[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen" };
                var tensMap = new[] { "zero", "ten", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };

                if (number < 20)
                    words += unitsMap[number];
                else
                {
                    words += tensMap[number / 10];
                    if ((number % 10) > 0)
                        words += "-" + unitsMap[number % 10];
                }
            }

            return words;
        }
        /// <summary>
        /// Dùng dể Xuất Excel
        /// </summary>
        /// <param path="path">Chọn nơi lưu file </param>
        /// <param moduleCode="moduleCode"> Tên file </param>
        /// <returns></returns>

     
        /// 
        /// <summary>
        /// Thao
        /// Dùng để đổi dấu phân biệt hàng nghìn, hàng đơn vị trong các câu lệnh UPDATE
        /// </summary>
        /// <param name="strNumber">Giá trị số cần chuyển theo dạng chuỗi</param>
        /// <returns></returns>
        public static string DoiDau(string strNumber)
        {
            int length = 0; int pos = 0; string st = ""; string DoiDau1 = "";
            st = strNumber;
            pos = st.IndexOf(".", 0);
            while (pos > 0)
            {
                st = st.Substring(0, pos) + st.Remove(0, pos);
                pos = st.IndexOf(".", 0);
            }
            length = st.Length;
            pos = st.IndexOf(",", 0);
            if (pos > 0)
                DoiDau1 = st.Substring(0, pos) + "." + st.Remove(0, pos + 1);
            else
                DoiDau1 = st;

            return DoiDau1;
        }

        public static string ArrayToString(string separator, string[] arr)
        {
            if (arr.Length > 0)
            {
                return string.Join(separator, arr);
            }
            else
            {
                return "";
            }

        }
        #endregion
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        #region Xử lý thời gian     

        /// <summary>
        /// Lấy giá trị chênh lệch giữa 2 mốc thời gian
        /// </summary>
        /// <param name="Interval">dạng giá trị cần lấy h: Số giờ, day: số ngày, month: số tháng, year: số năm</param>
        /// <param name="Date1">Ngày bắt đầu</param>
        /// <param name="Date2">Ngày kết thúc</param>
        /// <returns></returns>
        public static int DateDiff(string Interval, DateTime Date1, DateTime Date2)
        {
            int intDateDiff = 0;
            TimeSpan time = Date1 - Date2;
            int timeHours = Math.Abs(time.Hours);
            int timeDays = Math.Abs(time.Days);

            switch (Interval.ToLower())
            {
                case "h": // hours
                    intDateDiff = timeHours;
                    break;
                case "d": // days
                    time = Date1.Date - Date2.Date;
                    intDateDiff = Math.Abs(time.Days);
                    //intDateDiff = timeDays;
                    break;
                case "w": // weeks
                    intDateDiff = timeDays / 7;
                    break;
                case "bw": // bi-weekly
                    intDateDiff = (timeDays / 7) / 2;
                    break;
                case "m": // monthly
                    timeDays = timeDays - ((timeDays / 365) * 5);
                    intDateDiff = timeDays / 30;
                    break;
                case "bm": // bi-monthly
                    timeDays = timeDays - ((timeDays / 365) * 5);
                    intDateDiff = (timeDays / 30) / 2;
                    break;
                case "q": // quarterly
                    timeDays = timeDays - ((timeDays / 365) * 5);
                    intDateDiff = (timeDays / 90);
                    break;
                case "y": // yearly
                    intDateDiff = (timeDays / 365);
                    break;
            }

            return intDateDiff;
        }

        /// <summary>
        /// Thao
        /// Lấy số tuần của 1 năm
        /// </summary>
        /// <param name="Year">Năm cần lấy</param>
        /// <returns></returns>
        public static List<string> LoadAllWeekOfYear(int Year)
        {
            List<DateTime[]> weeks = new List<DateTime[]>();
            List<string> str = new List<string>();

            DateTime beginDate = new DateTime(Year, 01, 01);
            DateTime endDate = new DateTime(Year, 12, 31);

            DateTime monday = DateTime.Today;
            DateTime satday = DateTime.Today;

            while (beginDate < endDate)
            {
                beginDate = beginDate.AddDays(1);

                if (beginDate.DayOfWeek == DayOfWeek.Monday)
                {
                    monday = beginDate;
                }
                else if (beginDate.DayOfWeek == DayOfWeek.Saturday)
                {
                    satday = beginDate;
                }
                else if (beginDate.DayOfWeek == DayOfWeek.Sunday)
                {
                    weeks.Add(new DateTime[] { monday, satday });
                }
            }
            int count = 0;
            for (int x = 1; x < weeks.Count; x++)
            {
                if (x == 1)
                {
                    int startDay = weeks[x][0].Date.Day;
                    if (startDay >= 4)
                    {
                        str.Add("Tuần 1: " + "02/01/" + Year + " - 0" + (startDay - 2) + "/01/" + Year);
                        count = 1;
                    }
                }

                str.Add("Tuần " + (x + count) + ": " + (weeks[x][0]).ToString("dd/MM/yyyy") + " - " + (weeks[x][1]).ToString("dd/MM/yyyy"));

                if (x == weeks.Count - 1)
                {
                    int endDay = weeks[x][1].Date.Day;
                    if (endDay <= 29)
                    {
                        str.Add("Tuần " + (weeks.Count + count) + ": " + (endDay + 2) + "/01/" + Year + " - 31/01/" + Year);
                    }
                }
            }
            return str;
        }

        #endregion Cac ham xu li thoi gian
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////        
        #region Xứ lý với File, Folder

        /// <summary>
        /// Lưu trũ một file dựa trên giao diện lưu trữ của window
        /// </summary>
        /// <param name="title"></param>
        /// <param name="filter">Kiểu file (.doc,xls,...)</param>
        /// <param name="FileName">Tên file</param>
        /// <returns></returns>
       

        /// <summary>
        /// Kiểm tra xem đường dẫn có phải là 1 file không
        /// </summary>
        /// <param name="filePath">Đường dẫn</param>
        /// <returns></returns>
        public static bool IsFile(string filePath)
        {
            if (File.Exists(filePath))
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        /// <summary>
        /// Kiểm tra xem đường dẫn có phải là 1 thư mục không
        /// </summary>
        /// <param name="filePath">Đường dẫn</param>
        /// <returns></returns>
        public static bool IsFolder(string filePath)
        {
            if (Directory.Exists(filePath))
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        /// <summary>
        /// Copy file nhưng không ghi đề file trùng tên mà tạo ra một phiên bản mới. VD: a(1).txt
        /// </summary>
        /// <param name="sourceFile">Đường dẫn file nguồn</param>
        /// <param name="fileName">Tên file</param>
        /// <param name="destinationPath">Thư mục chứa file</param>
        /// <returns></returns>
        public static bool FileCopyWithoutOverwriting(string sourceFile, string fileName, string destinationPath)
        {
            // if destinationPath doesn't add with a slash, add one
            if ((destinationPath.EndsWith("\\") || destinationPath.EndsWith("/")) == false)
                destinationPath += "\\";

            try
            {
                // if file already exists in destination
                if (File.Exists(destinationPath + fileName))
                {
                    // counter
                    int count = 1;

                    // extract extension
                    FileInfo info = new FileInfo(sourceFile);
                    string ext = info.Extension;
                    string prefix;

                    // if it has an extension, append it to a .
                    if (ext.Length > 0)
                    {
                        // get filename without extension
                        prefix = fileName.Substring(0, fileName.Length - ext.Length);
                        //ext = "." + ext;
                    }
                    else
                        prefix = fileName;

                    // while not found an valid destination file name, increase counter
                    while (File.Exists(destinationPath + fileName))
                    {
                        fileName = prefix + "(" + count.ToString() + ")" + ext;
                        count++;
                    }
                    // copy file
                    File.Copy(sourceFile, destinationPath + fileName);
                }
                else
                {
                    File.Copy(sourceFile, destinationPath + fileName);
                }
                return true;
            }
            catch
            {
                return false;
            }

        }
        public static double StringToDouble(string str)
        {
            try
            {
                return Convert.ToDouble(str.Trim());
            }
            catch
            {
                return 0;
            }
        }
        /// <summary>
        /// CreateFolder(Server.MapPath("Album/Folder1″)); sẽ tạo thư mục Folder1 trong thư mục Album của webroot
        /// </summary>
        /// <param name="strPath">Đường dẫn</param>
        public static void CreateFolder(string strPath)
        {

            try
            {

                if (Directory.Exists(strPath) == false)
                {

                    Directory.CreateDirectory(strPath);

                }

            }

            catch { }

        }
        /// <summary>
        /// RenameFolder(Server.MapPath("Album/Folder1″), Server.MapPath("Album/Folder2″)); 
        /// Sẻ đổi tên thư mục có tên Folder1 thành Folder2 trong thư mục Album của webroot
        /// </summary>
        /// <param name="strOldFolderName"></param>
        /// <param name="strNewFolderName"></param>
        public static void RenameFolder(string strOldFolderName, string strNewFolderName)
        {
            try
            {
                Directory.Move(strOldFolderName, strNewFolderName);
            }
            catch { }
        }
        /// <summary>
        /// Hàm xóa hết các thư mục và file bên trong một thư mục: 
        /// </summary>
        /// <param name="directoryInfo"></param>
        public static void EmptyFolder(DirectoryInfo directoryInfo)
        {

            try
            {
                foreach (FileInfo file in directoryInfo.GetFiles())
                {
                    file.Delete();
                }

                foreach (DirectoryInfo subfolder in directoryInfo.GetDirectories())
                {
                    //EmptyFolder(subfolder);
                    subfolder.Delete(true);
                }
            }
            catch { }

        }
        /// <summary>
        /// Hàm Copy thư mục này đến thư mục khác
        /// </summary>
        /// <param name="ThuMucNguon"></param>
        /// <param name="ThucMucDich"></param>
        public static void CopyDirectory(DirectoryInfo ThuMucNguon, DirectoryInfo ThucMucDich)
        {
            try
            {
                if (!ThucMucDich.Exists)
                {
                    ThucMucDich.Create();
                }

                FileInfo[] files = ThuMucNguon.GetFiles(); foreach (FileInfo file in files)
                {
                    if ((File.Exists(System.IO.Path.Combine(ThucMucDich.FullName, file.Name))) == false)
                    {
                        file.CopyTo(Path.Combine(ThucMucDich.FullName, file.Name));
                    }
                }

                //Xử lý thư mục con
                DirectoryInfo[] dirs = ThuMucNguon.GetDirectories();
                foreach (DirectoryInfo dir in dirs)
                {
                    string ThucMucDichDir = Path.Combine(ThucMucDich.FullName, dir.Name); CopyDirectory(dir, new DirectoryInfo(ThucMucDichDir));
                }
            }

            catch { }

        }
        /// <summary>
        /// Hàm này sẽ xóa thư mục mục và nội dung bên trong của thư mục được chọn
        /// </summary>
        /// <param name="strFolderName"></param>
        public static void DeleteFolder(string strFolderName)
        {
            DirectoryInfo ThuMucNguonDir = new DirectoryInfo(strFolderName);

            if (Directory.Exists(strFolderName))
            {
                try
                {
                    //EmptyFolder(ThuMucNguonDir);
                    EmptyFolder(ThuMucNguonDir);
                    Directory.Delete(strFolderName);
                }

                catch { }
            }
        }


        #endregion Xứ lý với File
        public static void WriteLog(ConsoleLogLevel level, string message)
        {
            DateTime now = DateTime.Now;
            string basePath = LogBasePath;
            // Lấy đường dẫn thư mục Debug (nơi chứa file exe)
            string folderPath = "";
            if (level == ConsoleLogLevel.Error)
            {
                folderPath = Path.Combine(basePath, "LogsError", now.Year.ToString(), $"{now.Month.ToString("D2")}_{now.Day.ToString("D2")}");

            }
            else
            {
                folderPath = Path.Combine(basePath, "LogsInfor", now.Year.ToString(), $"{now.Month.ToString("D2")}_{now.Day.ToString("D2")}");
            }
            // Tự động tạo thư mục nếu chưa tồn tại
            Directory.CreateDirectory(folderPath);

            // Tạo tên file log theo ngày
            string fileName = $"log_{now:yyyyMMdd}.txt";
            string filePath = Path.Combine(folderPath, fileName);

            // Nội dung log kèm timestamp
            string logEntry = $"{now:HH:mm:ss} - {level.ToString()} - {message}";

            // Ghi log vào file (append)
            File.AppendAllText(filePath, logEntry + Environment.NewLine);
        }

        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        #region Process Excel

        /// <summary>
        /// Lấy danh sách các tên sheet trong file excel
        /// </summary>
        /// <param name="filePath">Đường dẫn file Excel</param>
        /// <returns></returns>
        public static List<string> ListSheetInExcel(string filePath)
        {
            OleDbConnectionStringBuilder sbConnection = new OleDbConnectionStringBuilder();
            String strExtendedProperties = String.Empty;
            sbConnection.DataSource = filePath;
            if (Path.GetExtension(filePath).Equals(".xls"))//for 97-03 Excel file
            {
                sbConnection.Provider = "Microsoft.Jet.OLEDB.4.0";
                strExtendedProperties = "Excel 8.0;HDR=Yes;IMEX=1";//HDR=ColumnHeader,IMEX=InterMixed
            }
            else if (Path.GetExtension(filePath).Equals(".xlsx") || Path.GetExtension(filePath).Equals(".xlsm"))  //for 2007 Excel file
            {
                sbConnection.Provider = "Microsoft.ACE.OLEDB.12.0";
                strExtendedProperties = "Excel 12.0;HDR=Yes;IMEX=1";
            }
            sbConnection.Add("Extended Properties", strExtendedProperties);

            List<string> listSheet = new List<string>();
            OleDbConnection conn = new OleDbConnection(sbConnection.ToString());
            try
            {
                conn.Open();
                DataTable dtSheet = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, null);
                foreach (DataRow drSheet in dtSheet.Rows)
                {
                    if (drSheet["TABLE_NAME"].ToString().EndsWith("$") || drSheet["TABLE_NAME"].ToString().EndsWith("$'"))
                    {
                        listSheet.Add(drSheet["TABLE_NAME"].ToString().Replace("$", "").Replace("#", ".").Replace("'", ""));
                    }
                }
            }
            catch (Exception)
            {
              
            }
            finally
            {
                conn.Close();
            }

            return listSheet;
        }

        /// <summary>
        /// Lấy dữ liệu file excel dưới dạng Datatable
        /// </summary>
        /// <param name="filename">Đường dẫn file Excel</param>
        /// <param name="sheetName">Tên sheet cần lấy dữ liệu</param>
        /// <returns></returns>
        public static DataTable ExcelToDatatable(string filename)
        {
            OleDbConnectionStringBuilder sbConnection = new OleDbConnectionStringBuilder();
            String strExtendedProperties = String.Empty;
            sbConnection.DataSource = filename;
            if (Path.GetExtension(filename).Equals(".xls"))//for 97-03 Excel file
            {
                sbConnection.Provider = "Microsoft.Jet.OLEDB.4.0";
                strExtendedProperties = "Excel 8.0;HDR=Yes;IMEX=1";//HDR=ColumnHeader,IMEX=InterMixed
            }
            else if (Path.GetExtension(filename).Equals(".xlsx") || Path.GetExtension(filename).Equals(".xlsm"))  //for 2007 Excel file
            {
                sbConnection.Provider = "Microsoft.ACE.OLEDB.12.0";
                strExtendedProperties = "Excel 12.0;HDR=Yes;IMEX=1";
            }
            sbConnection.Add("Extended Properties", strExtendedProperties);
            OleDbConnection conn = new OleDbConnection(sbConnection.ToString());
            DataTable dt = new DataTable();
            try
            {
                conn.Open();
                OleDbDataAdapter da = new OleDbDataAdapter("SELECT * FROM [" + ListSheetInExcel(filename)[0] + "$]", conn);
                DataSet ds = new DataSet();
                da.Fill(ds);
                dt = ds.Tables[0];
            }
            catch (Exception)
            {

            }
            finally
            {
                conn.Close();
            }

            return dt;
        }

        public static DataTable ExcelToDatatable(string filename, string sheetName)
        {
            OleDbConnectionStringBuilder sbConnection = new OleDbConnectionStringBuilder();
            String strExtendedProperties = String.Empty;
            sbConnection.DataSource = filename;
            sbConnection.Provider = "Microsoft.ACE.OLEDB.12.0";
            strExtendedProperties = "Excel 12.0;HDR=Yes;IMEX=1";
            sbConnection.Add("Extended Properties", strExtendedProperties);
            OleDbConnection conn = new OleDbConnection(sbConnection.ToString());
            DataTable dt = new DataTable();
            try
            {
                conn.Open();
                OleDbDataAdapter da = new OleDbDataAdapter("SELECT * FROM [" + sheetName.Replace("'", "") + "$]", conn);
                DataSet ds = new DataSet();
                da.Fill(ds);
                dt = ds.Tables[0];
            }
            catch (Exception)
            {

            }
            finally
            {
                conn.Close();
            }

            return dt;
        }

        public static DataTable ExcelToDatatableNoHeader(string filename, string sheetName)
        {
            OleDbConnectionStringBuilder sbConnection = new OleDbConnectionStringBuilder();
            String strExtendedProperties = String.Empty;
            sbConnection.DataSource = filename;
            sbConnection.Provider = "Microsoft.ACE.OLEDB.12.0";
            strExtendedProperties = "Excel 12.0;HDR=No;IMEX=1";
            sbConnection.Add("Extended Properties", strExtendedProperties);
            OleDbConnection conn = new OleDbConnection(sbConnection.ToString());
            DataTable dt = new DataTable();
            try
            {
                conn.Open();
                OleDbDataAdapter da = new OleDbDataAdapter("SELECT * FROM [" + sheetName.Replace("'", "") + "$]", conn);
                DataSet ds = new DataSet();
                da.Fill(ds);
                dt = ds.Tables[0];
            }
            catch (Exception)
            {
            }
            finally
            {
                conn.Close();
            }

            return dt;
        }

      
        public static void DatatableToCSV(DataTable dataTable, string filePathCSV)
        {
            string stOutput = "";
            string sHeaders = "";
            for (int j = 0; j < dataTable.Columns.Count; j++)
                sHeaders = sHeaders.ToString() + Convert.ToString(dataTable.Columns[j].Caption.Replace("\n", "")) + "\t";
            stOutput += sHeaders + "\r\n";
            // Export data.
            for (int i = 0; i < dataTable.Rows.Count; i++)
            {
                string stLine = "";
                for (int j = 0; j < dataTable.Rows[i].ItemArray.Count(); j++)
                    stLine = stLine.ToString() + dataTable.Rows[i].ItemArray[j].ToString().Replace("\n", "") + "\t";
                stOutput += stLine + "\r\n";
            }
            FileStream fs = new FileStream(filePathCSV, FileMode.Create);
            StreamWriter bw = new StreamWriter(fs, Encoding.Unicode);
            bw.Write(stOutput); //write the encoded file
            bw.Flush();
            bw.Close();
            fs.Close();
        }

        private static string GetExcelColName(int index)
        {
            string col = "";
            while (index >= 0)
            {
                col = (char)('A' + (index % 26)) + col;
                index = (index / 26) - 1;
            }
            return col;
        }

        private static int GetExcelColIndex(string cellRef)
        {
            int col = 0;
            foreach (char c in cellRef)
            {
                if (char.IsLetter(c))
                    col = col * 26 + (char.ToUpperInvariant(c) - 'A' + 1);
                else
                    break;
            }
            return col - 1;
        }

        private static string SanitizeExcelSheetName(string rawName, int index)
        {
            string name = string.IsNullOrWhiteSpace(rawName) ? ("Sheet" + index.ToString()) : rawName.Trim();
            char[] invalidChars = new char[] { ':', '\\', '/', '?', '*', '[', ']' };
            for (int i = 0; i < invalidChars.Length; i++)
            {
                name = name.Replace(invalidChars[i], '_');
            }
            if (name.Length > 31)
            {
                name = name.Substring(0, 31);
            }
            return name;
        }

        public static void ExportDataTableToXlsx(DataTable dt, string filePath)
        {
            if (dt == null)
            {
                return;
            }

            DataSet ds = new DataSet();
            DataTable copy = dt.Copy();
            if (string.IsNullOrWhiteSpace(copy.TableName))
            {
                copy.TableName = "Sheet1";
            }
            ds.Tables.Add(copy);
            ExportDataSetToXlsx(ds, filePath);
        }

        public static void ExportDataSetToXlsx(DataSet ds, string filePath)
        {
            if (ds == null || ds.Tables.Count == 0)
            {
                return;
            }

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace rNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

            using (Package pkg = Package.Open(filePath, FileMode.Create, FileAccess.ReadWrite))
            {
                Uri wbUri = new Uri("/xl/workbook.xml", UriKind.Relative);
                PackagePart wbPart = pkg.CreatePart(
                    wbUri,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml",
                    CompressionOption.Normal);

                pkg.CreateRelationship(
                    wbUri,
                    TargetMode.Internal,
                    "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument",
                    "rId1");

                XElement sheetsElement = new XElement(ns + "sheets");
                HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int t = 0; t < ds.Tables.Count; t++)
                {
                    DataTable dt = ds.Tables[t];
                    int sheetIndex = t + 1;
                    string sheetName = SanitizeExcelSheetName(dt.TableName, sheetIndex);
                    if (usedNames.Contains(sheetName))
                    {
                        sheetName = SanitizeExcelSheetName(sheetName + "_" + sheetIndex.ToString(), sheetIndex);
                    }
                    usedNames.Add(sheetName);

                    Uri wsUri = new Uri($"/xl/worksheets/sheet{sheetIndex}.xml", UriKind.Relative);
                    PackagePart wsPart = pkg.CreatePart(
                        wsUri,
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml",
                        CompressionOption.Normal);

                    PackageRelationship rel = wbPart.CreateRelationship(
                        new Uri($"worksheets/sheet{sheetIndex}.xml", UriKind.Relative),
                        TargetMode.Internal,
                        "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet",
                        $"rId{sheetIndex}");

                    sheetsElement.Add(new XElement(
                        ns + "sheet",
                        new XAttribute("name", sheetName),
                        new XAttribute("sheetId", sheetIndex.ToString()),
                        new XAttribute(rNs + "id", rel.Id)));

                    XElement sheetData = new XElement(ns + "sheetData");

                    // Header row
                    XElement headerRow = new XElement(ns + "row", new XAttribute("r", 1));
                    for (int c = 0; c < dt.Columns.Count; c++)
                    {
                        XElement tEl = new XElement(ns + "t", dt.Columns[c].ColumnName);
                        tEl.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                        headerRow.Add(new XElement(
                            ns + "c",
                            new XAttribute("r", $"{GetExcelColName(c)}1"),
                            new XAttribute("t", "inlineStr"),
                            new XElement(ns + "is", tEl)));
                    }
                    sheetData.Add(headerRow);

                    // Data rows
                    for (int r = 0; r < dt.Rows.Count; r++)
                    {
                        int rowNum = r + 2;
                        XElement rowEl = new XElement(ns + "row", new XAttribute("r", rowNum));
                        for (int c = 0; c < dt.Columns.Count; c++)
                        {
                            string val = dt.Rows[r][c] != null ? dt.Rows[r][c].ToString() : "";
                            XElement tEl = new XElement(ns + "t", val);
                            tEl.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                            rowEl.Add(new XElement(
                                ns + "c",
                                new XAttribute("r", $"{GetExcelColName(c)}{rowNum}"),
                                new XAttribute("t", "inlineStr"),
                                new XElement(ns + "is", tEl)));
                        }
                        sheetData.Add(rowEl);
                    }

                    XDocument wsDoc = new XDocument(new XElement(ns + "worksheet", sheetData));
                    using (Stream s = wsPart.GetStream(FileMode.Create, FileAccess.Write))
                    {
                        wsDoc.Save(s);
                    }
                }

                XDocument wbDoc = new XDocument(
                    new XElement(
                        ns + "workbook",
                        new XAttribute(XNamespace.Xmlns + "r", rNs),
                        sheetsElement));

                using (Stream s = wbPart.GetStream(FileMode.Create, FileAccess.Write))
                {
                    wbDoc.Save(s);
                }
            }
        }

        private static string ReadExcelCellText(XElement cell, XNamespace ns, List<string> sharedStrings)
        {
            string cellType = cell.Attribute("t") != null ? cell.Attribute("t").Value : "";
            if (cellType == "inlineStr")
            {
                StringBuilder sb = new StringBuilder();
                foreach (XElement tEl in cell.Descendants(ns + "t"))
                {
                    sb.Append(tEl.Value);
                }
                return sb.ToString();
            }

            XElement vEl = cell.Element(ns + "v");
            string rawVal = vEl != null ? vEl.Value : "";
            int sharedIdx;
            if (cellType == "s" && int.TryParse(rawVal, out sharedIdx))
            {
                if (sharedIdx >= 0 && sharedIdx < sharedStrings.Count)
                {
                    return sharedStrings[sharedIdx];
                }
            }
            return rawVal;
        }

        private static DataTable ParseWorksheetXml(Stream sheetStream, string sheetName, XNamespace ns, List<string> sharedStrings)
        {
            DataTable dt = new DataTable(sheetName);
            XDocument wsDoc = XDocument.Load(sheetStream);
            List<XElement> rows = new List<XElement>();
            foreach (XElement rowEl in wsDoc.Descendants(ns + "row"))
            {
                rows.Add(rowEl);
            }

            if (rows.Count == 0)
            {
                return dt;
            }

            int fallbackColIdx = 0;
            foreach (XElement cell in rows[0].Elements(ns + "c"))
            {
                string cellRef = cell.Attribute("r") != null ? cell.Attribute("r").Value : "";
                int colIdx = !string.IsNullOrWhiteSpace(cellRef) ? GetExcelColIndex(cellRef) : fallbackColIdx;
                if (colIdx < 0)
                {
                    colIdx = fallbackColIdx;
                }
                fallbackColIdx = colIdx + 1;

                while (dt.Columns.Count <= colIdx)
                {
                    dt.Columns.Add($"Col{dt.Columns.Count}");
                }

                string colName = ReadExcelCellText(cell, ns, sharedStrings).Trim();
                if (!string.IsNullOrEmpty(colName) && !dt.Columns.Contains(colName))
                {
                    dt.Columns[colIdx].ColumnName = colName;
                }
            }

            for (int i = 1; i < rows.Count; i++)
            {
                DataRow dr = dt.NewRow();
                bool hasVal = false;
                int dataColFallback = 0;

                foreach (XElement cell in rows[i].Elements(ns + "c"))
                {
                    string cellRef = cell.Attribute("r") != null ? cell.Attribute("r").Value : "";
                    int colIdx = !string.IsNullOrWhiteSpace(cellRef) ? GetExcelColIndex(cellRef) : dataColFallback;
                    if (colIdx < 0)
                    {
                        colIdx = dataColFallback;
                    }
                    dataColFallback = colIdx + 1;

                    if (colIdx >= 0 && colIdx < dt.Columns.Count)
                    {
                        string val = ReadExcelCellText(cell, ns, sharedStrings);
                        dr[colIdx] = val;
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            hasVal = true;
                        }
                    }
                }

                if (hasVal)
                {
                    dt.Rows.Add(dr);
                }
            }

            return dt;
        }

        /// <summary>
        /// Đọc toàn bộ các Sheet trong file .xlsx không cần cài Office (đọc qua MemoryStream nên không bị lỗi kể cả khi Excel đang mở file).
        /// </summary>
        public static Dictionary<string, DataTable> ReadExcelSheets(string filePath)
        {
            Dictionary<string, DataTable> result = new Dictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return result;
            }

            if (!Path.GetExtension(filePath).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                DataTable legacy = ExcelToDatatable(filePath);
                if (legacy != null)
                {
                    string name = string.IsNullOrWhiteSpace(legacy.TableName) ? "Sheet1" : legacy.TableName;
                    result[name] = legacy;
                }
                return result;
            }

            try
            {
                XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                XNamespace rNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

                using (MemoryStream memStream = new MemoryStream())
                {
                    // FileStream hỗ trợ FileShare.ReadWrite -> đọc được ngay cả khi Excel đang mở file;
                    // sau đó mở Package từ MemoryStream tránh lỗi "Only FileShare.Read and FileShare.None are supported".
                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        fs.CopyTo(memStream);
                    }
                    memStream.Position = 0;

                    using (Package pkg = Package.Open(memStream, FileMode.Open, FileAccess.Read))
                    {
                        List<string> sharedStrings = new List<string>();
                        Uri ssUri = new Uri("/xl/sharedStrings.xml", UriKind.Relative);
                        if (pkg.PartExists(ssUri))
                        {
                            using (Stream s = pkg.GetPart(ssUri).GetStream())
                            {
                                XDocument ssDoc = XDocument.Load(s);
                                foreach (XElement si in ssDoc.Descendants(ns + "si"))
                                {
                                    StringBuilder sb = new StringBuilder();
                                    foreach (XElement tEl in si.Descendants(ns + "t"))
                                    {
                                        sb.Append(tEl.Value);
                                    }
                                    sharedStrings.Add(sb.ToString());
                                }
                            }
                        }

                        // Đọc danh sách sheet chuẩn theo workbook.xml + relationships để giữ đúng tên sheet
                        Uri wbUri = new Uri("/xl/workbook.xml", UriKind.Relative);
                        if (pkg.PartExists(wbUri))
                        {
                            PackagePart wbPart = pkg.GetPart(wbUri);
                            using (Stream wbStream = wbPart.GetStream())
                            {
                                XDocument wbDoc = XDocument.Load(wbStream);
                                foreach (XElement sheetEl in wbDoc.Descendants(ns + "sheet"))
                                {
                                    string sheetName = sheetEl.Attribute("name") != null ? sheetEl.Attribute("name").Value : "Sheet1";
                                    XAttribute relAttr = sheetEl.Attribute(rNs + "id");
                                    if (relAttr == null || string.IsNullOrWhiteSpace(relAttr.Value))
                                    {
                                        continue;
                                    }

                                    PackageRelationship rel = wbPart.GetRelationship(relAttr.Value);
                                    Uri targetUri = PackUriHelper.ResolvePartUri(wbUri, rel.TargetUri);
                                    if (pkg.PartExists(targetUri))
                                    {
                                        PackagePart wsPart = pkg.GetPart(targetUri);
                                        using (Stream wsStream = wsPart.GetStream())
                                        {
                                            DataTable dt = ParseWorksheetXml(wsStream, sheetName, ns, sharedStrings);
                                            result[sheetName] = dt;
                                        }
                                    }
                                }
                            }
                        }

                        // Dự phòng: nếu workbook.xml không ánh xạ được thì quét trực tiếp /xl/worksheets/sheet*
                        if (result.Count == 0)
                        {
                            int idx = 1;
                            foreach (PackagePart part in pkg.GetParts())
                            {
                                if (part.Uri.OriginalString.StartsWith("/xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase))
                                {
                                    string fallbackName = "Sheet" + idx.ToString();
                                    idx++;
                                    using (Stream wsStream = part.GetStream())
                                    {
                                        DataTable dt = ParseWorksheetXml(wsStream, fallbackName, ns, sharedStrings);
                                        result[fallbackName] = dt;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                DataTable fallback = ExcelToDatatable(filePath);
                if (fallback != null && fallback.Columns.Count > 0)
                {
                    result["Sheet1"] = fallback;
                }
            }

            return result;
        }

        public static DataTable ReadExcelFile(string filePath)
        {
            Dictionary<string, DataTable> sheets = ReadExcelSheets(filePath);
            foreach (DataTable dt in sheets.Values)
            {
                return dt;
            }
            return new DataTable();
        }
        #endregion Process Excel       

        #region Cac ham xu li khac


        /// <summary>
        /// Hàm trả địa chỉ IP hoặc tên máy hiện tại
        /// </summary>
        /// <param name="IP"></param>
        /// <returns>IP=true: Trả lại địa chỉ IP. IP=false: Trả lại tên máy</returns>
        public static string GetHostName()
        {
            return Dns.GetHostName();
        }

        /// <summary>
        /// Kiểm tra một chuối có phải là định dạng của email không
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        public static bool IsEmail(string str)
        {
            bool State = true;
            if (!Regex.IsMatch(str, @"^([\w-\.]+)@((\[[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,3}\.)|(([\w-]+\.)+))([a-zA-Z]{2,4}|[0-9]{1,3})(\]?)$"))
            {
                State = false;
            }

            return State;
        }

        private static string NumberToString(long Num)
        {
            string[] Number = { "không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín" };
            return Number[Num];
        }

        public static string NumberToStringH(long Num)
        {
            string[] Number = { "không", "Một", "Hai", "Ba", "Bốn", "Năm", "Sáu", "Bảy", "Tám", "Chín" };
            return Number[Num];
        }

        /// <summary>
        /// Chuyển kiểu số sang kiểu chữ tiếna việt
        /// </summary>
        /// <param name="Num"></param>
        /// <param name="Dau"></param>
        /// <returns></returns>
        public static string NumericToString(long Num, bool Dau)
        {
            long Tram = (long)Num / 100;
            long Chuc = (long)(Num % 100) / 10;
            long Dvi = Num % 10;

            string Doc = (((Tram == 0) && (Dau)) ? "" : (" " + NumberToString(Tram) + " trăm")) + ((Chuc == 0) ? (((Tram == 0) && Dau) ? "" : ((Dvi == 0) ? "" : " lẻ")) : ((Chuc == 1) ? " mười" : (" " + NumberToString(Chuc) + " mươi"))) + (((Dvi == 5) && (Chuc > 0)) ? " năm" : ((Dvi == 0) ? "" : " " + NumberToString(Dvi)));
            return Doc;
        }

        /// <summary>
        /// Định dạng số dưới dạng tiền Việt Nam
        /// </summary>
        /// <param name="amount"></param>
        /// <returns></returns>
    
        public static void ReleaseComObject(object obj)
        {
            try
            {
                System.Runtime.InteropServices.Marshal.ReleaseComObject(obj);
                obj = null;
            }
            catch (Exception)
            {
                obj = null;
            }
        }

        public static void EndProcess(string processName)
        {
            Process[] ps = Process.GetProcesses().Where(o => o.ProcessName.ToUpper().Contains(processName.ToUpper())).ToArray();
            foreach (Process p in ps)
            {
                p.Kill();
            }
        }
        #endregion
    }
}
