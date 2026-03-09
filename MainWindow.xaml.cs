using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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

        private readonly int _logicalProcessorCount;
        private readonly List<ToggleButton> _cpuToggleButtons = new();

        public MainWindow()
        {
            InitializeComponent();
            _logicalProcessorCount = Environment.ProcessorCount;
            EnsureFilesExist();
        }

        private void EnsureFilesExist()
        {
            if (!File.Exists(ExePath))
                MessageBox.Show($"Not found: {ExePath}");
            if (!File.Exists(ConfigPath))
                MessageBox.Show($"Not found: {ConfigPath}");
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
                MessageBox.Show("xmrig-windows.exe or config.json not found");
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
                    StartStopButton.Content = "▶  Start Mining";
                    StartStopButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00C805"));
                    StartStopButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#08120A"));
                    AppendLog(">>> Process exited");
                });
            };

            try
            {
                _minerProcess.Start();
                _minerProcess.BeginOutputReadLine();
                _minerProcess.BeginErrorReadLine();
                StartStopButton.Content = "■  Stop Mining";
                StartStopButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF5C5C"));
                StartStopButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                AppendLog(">>> Mining started");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to start: " + ex.Message);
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
                StartStopButton.Content = "▶  Start Mining";
                StartStopButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00C805"));
                StartStopButton.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#08120A"));
                AppendLog(">>> Mining stopped");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to stop: " + ex.Message);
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

            // Parse xmrig speed 10s/60s/15m line
            var speedMatch = Regex.Match(
                line,
                @"speed\s+10s/60s/15m\s+([0-9]+(?:\.[0-9]+)?)\s+([0-9]+(?:\.[0-9]+)?|n/a)\s+([0-9]+(?:\.[0-9]+)?|n/a)\s+(H/s|KH/s|MH/s|GH/s)",
                RegexOptions.IgnoreCase);

            if (speedMatch.Success)
            {
                var unit = speedMatch.Groups[4].Value;
                HashrateText.Text = $"{speedMatch.Groups[1].Value} {unit}";
                Hashrate60sText.Text = speedMatch.Groups[2].Value == "n/a" ? "--" : $"{speedMatch.Groups[2].Value} {unit}";
                Hashrate15mText.Text = speedMatch.Groups[3].Value == "n/a" ? "--" : $"{speedMatch.Groups[3].Value} {unit}";
                return;
            }

            // Fallback for other speed formats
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
            LoadConfig();
            MainPanel.Visibility = Visibility.Collapsed;
            SettingsPanel.Visibility = Visibility.Visible;
        }

        private void BackToMain_Click(object sender, RoutedEventArgs e)
        {
            SaveStatusText.Visibility = Visibility.Collapsed;
            SettingsPanel.Visibility = Visibility.Collapsed;
            MainPanel.Visibility = Visibility.Visible;
        }

        #region 设置相关方法

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    MessageBox.Show("config.json not found");
                    return;
                }

                var json = File.ReadAllText(ConfigPath);
                var root = JsonNode.Parse(json)?.AsObject();
                if (root == null)
                {
                    MessageBox.Show("Failed to parse config.json");
                    return;
                }

                var pools = root["pools"]?.AsArray();
                WalletTextBox.Text = pools?[0]?["user"]?.ToString() ?? "";
                WorkerTextBox.Text = root["user-agent"]?.ToString() ?? root["rig-id"]?.ToString() ?? "";
                PoolTextBox.Text = pools?[0]?["url"]?.ToString() ?? "";

                var enabledThreads = ReadRxArray(root);
                BuildCpuCheckboxes(enabledThreads);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to load config: " + ex.Message);
            }
        }

        private HashSet<int> ReadRxArray(JsonObject root)
        {
            var result = new HashSet<int>();

            try
            {
                var cpuObj = root["cpu"] as JsonObject;
                var rxNode = cpuObj?["rx"] as JsonArray;

                if (rxNode != null)
                {
                    foreach (var item in rxNode)
                    {
                        if (item == null) continue;
                        if (int.TryParse(item.ToString(), out int idx))
                            result.Add(idx);
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        private void BuildCpuCheckboxes(HashSet<int> enabledThreads)
        {
            CpuThreadWrapPanel.Items.Clear();
            _cpuToggleButtons.Clear();

            for (int i = 0; i < _logicalProcessorCount; i++)
            {
                var toggleButton = new ToggleButton
                {
                    Content = $"Thread {i}",
                    Tag = i,
                    IsChecked = enabledThreads.Contains(i),
                    Style = (Style)FindResource("ThreadToggleButton"),
                    Margin = new Thickness(4)
                };

                _cpuToggleButtons.Add(toggleButton);
                CpuThreadWrapPanel.Items.Add(toggleButton);
            }
        }

        private void SelectAllButton_Click(object sender, RoutedEventArgs e)
        {
            bool isSelectAll = SelectAllButton.IsChecked == true;

            foreach (var tb in _cpuToggleButtons)
                tb.IsChecked = isSelectAll;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    MessageBox.Show("config.json not found");
                    return;
                }

                var json = File.ReadAllText(ConfigPath);
                var root = JsonNode.Parse(json)?.AsObject();
                if (root == null)
                {
                    MessageBox.Show("Failed to parse config.json");
                    return;
                }

                var pools = root["pools"]?.AsArray();
                if (pools != null && pools.Count > 0)
                {
                    pools[0]!["user"] = WalletTextBox.Text.Trim();
                    pools[0]!["url"] = PoolTextBox.Text.Trim();
                }

                root["rig-id"] = WorkerTextBox.Text.Trim();
                root["user-agent"] = WorkerTextBox.Text.Trim();

                var selectedThreads = _cpuToggleButtons
                    .Where(tb => tb.IsChecked == true)
                    .Select(tb => (int)tb.Tag)
                    .OrderBy(x => x)
                    .ToList();

                var cpuObj = root["cpu"] as JsonObject;
                if (cpuObj == null)
                {
                    cpuObj = new JsonObject();
                    root["cpu"] = cpuObj;
                }

                cpuObj["rx"] = new JsonArray(selectedThreads.Select(i => (JsonNode)i).ToArray());

                File.WriteAllText(ConfigPath, root.ToJsonString(new JsonSerializerOptions
                {
                    WriteIndented = true
                }));

                SaveStatusText.Text = "Saved successfully. Changes will take effect next time you start mining.";
                SaveStatusText.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save: " + ex.Message);
            }
        }

        #endregion

        protected override void OnClosed(EventArgs e)
        {
            StopMiner();
            base.OnClosed(e);
        }
    }
}