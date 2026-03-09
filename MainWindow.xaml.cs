using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace CHMiner
{
    public partial class MainWindow : Window
    {
        private Process? _minerProcess;
        private readonly string _baseDir = AppDomain.CurrentDomain.BaseDirectory;
        private string ExePath => Path.Combine(_baseDir, "xmrig-windows.exe");
        private string ConfigPath => Path.Combine(_baseDir, "config.json");

        public MainWindow()
        {
            InitializeComponent();
            EnsureFilesExist();
        }

        private void EnsureFilesExist()
        {
            if (!File.Exists(ExePath))
                MessageBox.Show($"未找到 {ExePath}");
            if (!File.Exists(ConfigPath))
                MessageBox.Show($"未找到 {ConfigPath}");
        }

        private async void StartStopButton_Click(object sender, RoutedEventArgs e)
        {
            if (_minerProcess == null || _minerProcess.HasExited)
                await StartMiner();
            else
                StopMiner();
        }

        private async System.Threading.Tasks.Task StartMiner()
        {
            if (!File.Exists(ExePath) || !File.Exists(ConfigPath))
            {
                MessageBox.Show("xmrig-windows.exe 或 config.json 不存在");
                return;
            }

            _minerProcess = new Process();
            _minerProcess.StartInfo = new ProcessStartInfo
            {
                FileName = ExePath,
                Arguments = $"-c \"{ConfigPath}\"",
                WorkingDirectory = _baseDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            _minerProcess.OutputDataReceived += MinerOutputHandler;
            _minerProcess.ErrorDataReceived += MinerOutputHandler;
            _minerProcess.EnableRaisingEvents = true;
            _minerProcess.Exited += (_, _) =>
            {
                Dispatcher.Invoke(() =>
                {
                    StartStopButton.Content = "开始挖矿";
                    StartStopButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00C805"));
                    StartStopButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#08120A"));
                    AppendLog(">>> 进程已退出");
                });
            };

            try
            {
                _minerProcess.Start();
                _minerProcess.BeginOutputReadLine();
                _minerProcess.BeginErrorReadLine();
                StartStopButton.Content = "停止挖矿";
                StartStopButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF5C5C"));
                StartStopButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                AppendLog(">>> 挖矿已启动");
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动失败: " + ex.Message);
            }

            await System.Threading.Tasks.Task.CompletedTask;
        }

        private void StopMiner()
        {
            try
            {
                if (_minerProcess != null && !_minerProcess.HasExited)
                {
                    _minerProcess.Kill(true);
                    _minerProcess.WaitForExit(3000);
                }
                StartStopButton.Content = "开始挖矿";
                StartStopButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00C805"));
                StartStopButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#08120A"));
                AppendLog(">>> 挖矿已停止");
            }
            catch (Exception ex)
            {
                MessageBox.Show("停止失败: " + ex.Message);
            }
        }

        private void MinerOutputHandler(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;
            Dispatcher.Invoke(() =>
            {
                AppendLog(e.Data);
                ParseMinerLine(e.Data);
            });
        }

        private void AppendLog(string line)
        {
            LogTextBox.AppendText(line + Environment.NewLine);
            LogTextBox.ScrollToEnd();
        }

        private void ParseMinerLine(string line)
        {
            var lower = line.ToLower();

            if (lower.Contains("accepted"))
                LastAcceptText.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            // 优先解析 xmrig 的 speed 10s/60s/15m 行，取 10s 算力
            var speedMatch = Regex.Match(
                line,
                @"speed\s+10s/60s/15m\s+([0-9]+(?:\.[0-9]+)?)\s+([0-9]+(?:\.[0-9]+)?|n/a)\s+([0-9]+(?:\.[0-9]+)?|n/a)\s+(H/s|KH/s|MH/s|GH/s)",
                RegexOptions.IgnoreCase);

            if (speedMatch.Success)
            {
                HashrateText.Text = $"{speedMatch.Groups[1].Value} {speedMatch.Groups[4].Value}";
                return;
            }

            // 兼容某些其他格式的 speed 10s 输出
            var speed10sMatch = Regex.Match(
                line,
                @"10s/60s/15m\s+([0-9]+(?:\.[0-9]+)?)",
                RegexOptions.IgnoreCase);

            if (speed10sMatch.Success)
            {
                HashrateText.Text = $"{speed10sMatch.Groups[1].Value} H/s";
                return;
            }
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            var win = new SettingsWindow(ConfigPath) { Owner = this };
            win.ShowDialog();
        }

        protected override void OnClosed(EventArgs e)
        {
            StopMiner();
            base.OnClosed(e);
        }
    }
}