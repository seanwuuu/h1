using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
     public  class LogViewModel : ReactiveObject, IDisposable
    {
        private string _currentFilePath;
        private string[] _allLines;
        private int _currentPageIndex = 0;
        private const int LinesPerPage = 100;
        private FileSystemWatcher _watcher;
        private bool _disposed;
        private bool _isLoading = false; // 防止重入

        [Reactive] public ObservableCollection<string> DisplayLines { get; set; } = new ObservableCollection<string>();
        [Reactive] public string CurrentFileName { get; set; }
        [Reactive] public int TotalPages { get; set; }
        [Reactive] public int CurrentPage { get; set; }
        [Reactive] public int UnreadLinesCount { get; set; }

        public ICommand OpenFileCommand { get; }
        public ICommand PageUpCommand { get; }
        public ICommand PageDownCommand { get; }


        public LogViewModel()
        {
            OpenFileCommand = ReactiveCommand.Create(OpenFile);
            PageUpCommand = ReactiveCommand.Create(PageUp);
            PageDownCommand = ReactiveCommand.Create(PageDown);

            LoadTodayLog();
        }
     

        private void LoadTodayLog()
        {
            var todayFileName = $"{DateTime.Now:yyyy-MM-dd}.log";
            var logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            var filePath = Path.Combine(logDir, todayFileName);
            if (File.Exists(filePath))
            {
                LoadFile(filePath);
            }
            else
            {
                DisplayLines.Clear();
                DisplayLines.Add("今日日志文件不存在");
                CurrentFileName = todayFileName;
                TotalPages = 0;
                CurrentPage = 0;
                UnreadLinesCount = 0;
            }
        }

        private void OpenFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.InitialDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            dialog.Filter = "日志文件 (*.log)|*.log|所有文件 (*.*)|*.*";
            if (dialog.ShowDialog() == true)
            {
                LoadFile(dialog.FileName);
                StartWatching();
            }
        }

        private string[] ReadAllLinesWithShareRead(string filePath)
        {
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(fs))
            {
                var lines = new List<string>();
                string line;
                while ((line = reader.ReadLine()) != null)
                    lines.Add(line);
                return lines.ToArray();
            }
        }


        private void LoadFile(string filePath)
        {
            if (_isLoading) return;
            _isLoading = true;
            try
            {
                _currentFilePath = filePath;
                _allLines = ReadAllLinesWithShareRead(filePath);
                TotalPages = (int)Math.Ceiling((double)_allLines.Length / LinesPerPage);
                CurrentPage = 1;
                _currentPageIndex = 0;
                UpdateDisplay();
                UpdateUnreadLinesCount();
                CurrentFileName = Path.GetFileName(filePath);
                StartWatching();
            }
            catch (Exception ex)
            {
                DisplayLines.Clear();
                DisplayLines.Add($"加载文件失败: {ex.Message}");
            }
            finally
            {
                _isLoading = false;
            }
        }

        private void StartWatching()
        {
            if (_currentFilePath == null) return;
            var dir = Path.GetDirectoryName(_currentFilePath);
            var fileName = Path.GetFileName(_currentFilePath);
            _watcher?.Dispose();
            _watcher = new FileSystemWatcher(dir, fileName)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += OnFileChanged;
        }

        private async void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            await Task.Delay(200);
            if (_disposed) return;
            RxApp.MainThreadScheduler.Schedule(() => ReloadCurrentPage());
        }

        private void ReloadCurrentPage()
        {
            if (_isLoading) return;
            if (string.IsNullOrEmpty(_currentFilePath) || !File.Exists(_currentFilePath))
                return;

            _isLoading = true;
            try
            {
                var newLines = ReadAllLinesWithShareRead(_currentFilePath);
                _allLines = newLines;
                int newTotalPages = (int)Math.Ceiling((double)_allLines.Length / LinesPerPage);
                TotalPages = newTotalPages;
                // 如果当前页超出新总页数，则调整到最后一页
                if (_currentPageIndex >= newTotalPages)
                {
                    _currentPageIndex = newTotalPages - 1;
                    CurrentPage = newTotalPages;
                    if (CurrentPage < 1) CurrentPage = 1;
                }
                UpdateDisplay();
                UpdateUnreadLinesCount();
            }
            catch (Exception ex)
            {
                // 静默失败，避免循环错误
                Logs.LogError($"重新加载日志失败: {ex.Message}");
            }
            finally
            {
                _isLoading = false;
            }
        }

        private void UpdateDisplay()
        {
            DisplayLines.Clear();
            if (_allLines == null || _allLines.Length == 0)
            {
                DisplayLines.Add("文件为空");
                return;
            }
            int start = _currentPageIndex * LinesPerPage;
            int end = Math.Min(start + LinesPerPage, _allLines.Length);
            for (int i = start; i < end; i++)
            {
                DisplayLines.Add(_allLines[i]);
            }
        }

        private void UpdateUnreadLinesCount()
        {
            if (_allLines == null) { UnreadLinesCount = 0; return; }
            int totalLines = _allLines.Length;
            int displayedLines = Math.Min((_currentPageIndex + 1) * LinesPerPage, totalLines);
            UnreadLinesCount = totalLines - displayedLines;
        }

        private void PageUp()
        {
            if (_currentPageIndex > 0)
            {
                _currentPageIndex--;
                CurrentPage--;
                UpdateDisplay();
                UpdateUnreadLinesCount();
            }
        }

        private void PageDown()
        {
            if ((_currentPageIndex + 1) * LinesPerPage < (_allLines?.Length ?? 0))
            {
                _currentPageIndex++;
                CurrentPage++;
                UpdateDisplay();
                UpdateUnreadLinesCount();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _watcher?.Dispose();
        }
    }


}

