using SmartFactory.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SmartFactory.Behaviors
{
    public static class ConsoleBehavior
    {
        // ============================================
        // Logs1
        // ============================================

        public static readonly DependencyProperty LogsProperty =
            DependencyProperty.RegisterAttached(
                "Logs",
                typeof(ObservableCollection<ConsoleLogModel>),
                typeof(ConsoleBehavior),
                new PropertyMetadata(null, OnLogsChanged));


        public static void SetLogs(
            DependencyObject element,
            ObservableCollection<ConsoleLogModel> value)
        {
            element.SetValue(LogsProperty, value);
        }


        public static ObservableCollection<ConsoleLogModel> GetLogs(
            DependencyObject element)
        {
            return (ObservableCollection<ConsoleLogModel>)
                element.GetValue(LogsProperty);
        }


        // ============================================
        // MaxLines
        // ============================================

        public static readonly DependencyProperty MaxLinesProperty =
            DependencyProperty.RegisterAttached(
                "MaxLines",
                typeof(int),
                typeof(ConsoleBehavior),
                new PropertyMetadata(10000));


        public static void SetMaxLines(
            DependencyObject element,
            int value)
        {
            element.SetValue(MaxLinesProperty, value);
        }


        public static int GetMaxLines(
            DependencyObject element)
        {
            return (int)element.GetValue(MaxLinesProperty);
        }


        // ============================================
        // Collection changed
        // ============================================
        private static readonly DependencyProperty CollectionChangedHandlerProperty =
    DependencyProperty.RegisterAttached(
        "CollectionChangedHandler",
        typeof(NotifyCollectionChangedEventHandler),
        typeof(ConsoleBehavior),
        new PropertyMetadata(null));
        private static void OnLogsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            RichTextBox console = d as RichTextBox;
            if (console == null) return;

            // ============================================
            // 1. HỦY ĐĂNG KÝ COLLECTION CŨ (FIX LỖI Ở ĐÂY)
            // ============================================
            if (e.OldValue is ObservableCollection<ConsoleLogModel> oldLogs)
            {
                // Lấy lại đúng cái hàm đã đăng ký từ biến ẩn
                var oldHandler = (NotifyCollectionChangedEventHandler)console.GetValue(CollectionChangedHandlerProperty);
                if (oldHandler != null)
                {
                    // Hủy đăng ký thành công vì 2 bên khớp nhau 100%
                    oldLogs.CollectionChanged -= oldHandler;
                }
            }

            // ============================================
            // 2. ĐĂNG KÝ COLLECTION MỚI
            // ============================================
            if (e.NewValue is ObservableCollection<ConsoleLogModel> newLogs)
            {
                // Tạo hàm delegate mới
                NotifyCollectionChangedEventHandler newHandler = (s, args) => Logs_CollectionChanged(console, newLogs, args);

                // Cực kỳ quan trọng: Lưu hàm này lại vào RichTextBox để lần sau còn lấy ra hủy
                console.SetValue(CollectionChangedHandlerProperty, newHandler);

                // Đăng ký lắng nghe sự kiện
                newLogs.CollectionChanged += newHandler;

                // Hiển thị các log đã có trong list mới
                console.Document.Blocks.Clear();
                foreach (ConsoleLogModel log in newLogs)
                {
                    AddLine(console, log);
                }
                console.ScrollToEnd();
            }
        }

        // ============================================
        // Collection changed event
        // ============================================

        private static void Logs_CollectionChanged(
            RichTextBox console,
            ObservableCollection<ConsoleLogModel> logs,
            NotifyCollectionChangedEventArgs e)
        {
            // =========================
            // ADD
            // =========================

            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                if (e.NewItems == null)
                    return;


                foreach (ConsoleLogModel log in e.NewItems)
                {
                    AddLine(console, log);
                }


                // Giới hạn số dòng
                RemoveOldLines(console);


                // Auto scroll
                console.ScrollToEnd();
            }


            // =========================
            // CLEAR
            // =========================

            else if (e.Action ==
                     NotifyCollectionChangedAction.Reset)
            {
                console.Document.Blocks.Clear();
            }
        }


        // ============================================
        // Add ONE line
        // ============================================

        private static void AddLine(
            RichTextBox console,
            ConsoleLogModel log)
        {
            Paragraph paragraph =
                new Paragraph();

            paragraph.Margin =
                new Thickness(0);


            // -------------------------
            // TIME
            // -------------------------

            paragraph.Inlines.Add(
                new Run(
                    "[" +
                    log.Time.ToString("HH:mm:ss.fff") +
                    "] ")
                {
                    Foreground =
                        Brushes.Black
                });


            // -------------------------
            // LEVEL
            // -------------------------

            paragraph.Inlines.Add(
                new Run(
                    "[" +
                    log.LevelText +
                    "] ")
                {
                    Foreground =
                        GetLevelColor(log.Level),

                    FontWeight =
                        FontWeights.Bold
                });


            // -------------------------
            // MESSAGE
            // -------------------------

            paragraph.Inlines.Add(
                new Run(log.Message)
                {
                    Foreground =
                        Brushes.Black
                });


            // Thêm đúng 1 dòng
            console.Document.Blocks.Add(
                paragraph);
        }


        // ============================================
        // Remove old lines
        // ============================================

        private static void RemoveOldLines(
            RichTextBox console)
        {
            int maxLines =
                GetMaxLines(console);


            if (maxLines <= 0)
                return;


            while (console.Document.Blocks.Count >
                maxLines)
            {
                // Xóa dòng đầu tiên
                console.Document.Blocks.Remove(
                    console.Document.Blocks.FirstBlock);
            }
        }


        // ============================================
        // Level color
        // ============================================

        public static Brush GetLevelColor(
            ConsoleLogLevel level)
        {
            switch (level)
            {
                case ConsoleLogLevel.Debug:
                    return Brushes.LightGray;

                case ConsoleLogLevel.Info:
                    return Brushes.Cyan;

                case ConsoleLogLevel.Success:
                    return Brushes.LimeGreen;

                case ConsoleLogLevel.Warning:
                    return Brushes.Yellow;

                case ConsoleLogLevel.Error:
                    return Brushes.Red;

                default:
                    return Brushes.White;
            }
        }
    }
}
