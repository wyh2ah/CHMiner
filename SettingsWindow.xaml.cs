using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

namespace CHMiner
{
    public partial class SettingsWindow : Window
    {
        private readonly string _configPath;
        private readonly int _logicalProcessorCount;
        private readonly List<CheckBox> _cpuCheckBoxes = new();

        public SettingsWindow(string configPath)
        {
            InitializeComponent();
            _configPath = configPath;
            _logicalProcessorCount = Environment.ProcessorCount;
            LoadConfig();
        }

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(_configPath))
                {
                    MessageBox.Show("config.json 不存在");
                    return;
                }

                var json = File.ReadAllText(_configPath);
                var root = JsonNode.Parse(json)?.AsObject();
                if (root == null)
                {
                    MessageBox.Show("config.json 解析失败");
                    return;
                }

                var pools = root["pools"]?.AsArray();
                WalletTextBox.Text = pools?[0]?["user"]?.ToString() ?? "";
                WorkerTextBox.Text = root["user-agent"]?.ToString() ?? root["rig-id"]?.ToString() ?? "";

                var enabledThreads = ReadRxArray(root);
                BuildCpuCheckboxes(enabledThreads);
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取配置失败: " + ex.Message);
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
            CpuThreadWrapPanel.Children.Clear();
            _cpuCheckBoxes.Clear();

            for (int i = 0; i < _logicalProcessorCount; i++)
            {
                var border = new Border
                {
                    Background = new System.Windows.Media.SolidColorBrush(
                        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#101318")),
                    BorderBrush = new System.Windows.Media.SolidColorBrush(
                        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#1800C805")),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(6)
                };

                var checkBox = new CheckBox
                {
                    Content = $"线程 {i}",
                    Tag = i,
                    IsChecked = enabledThreads.Contains(i),
                    Foreground = new System.Windows.Media.SolidColorBrush(
                        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F5F5F7")),
                    FontSize = 14,
                    MinWidth = 72
                };

                checkBox.Checked += CpuCheckBox_Changed;
                checkBox.Unchecked += CpuCheckBox_Changed;

                border.Child = checkBox;

                _cpuCheckBoxes.Add(checkBox);
                CpuThreadWrapPanel.Children.Add(border);
            }

            RefreshSelectAllState();
        }

        private void CpuCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            RefreshSelectAllState();
        }

        private void RefreshSelectAllState()
        {
            if (_cpuCheckBoxes.Count == 0)
            {
                SelectAllCheckBox.IsChecked = false;
                return;
            }

            bool allChecked = _cpuCheckBoxes.All(cb => cb.IsChecked == true);
            SelectAllCheckBox.Checked -= SelectAllCheckBox_Checked;
            SelectAllCheckBox.Unchecked -= SelectAllCheckBox_Unchecked;
            SelectAllCheckBox.IsChecked = allChecked;
            SelectAllCheckBox.Checked += SelectAllCheckBox_Checked;
            SelectAllCheckBox.Unchecked += SelectAllCheckBox_Unchecked;
        }

        private void SelectAllCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            foreach (var cb in _cpuCheckBoxes)
                cb.IsChecked = true;
        }

        private void SelectAllCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            foreach (var cb in _cpuCheckBoxes)
                cb.IsChecked = false;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!File.Exists(_configPath))
                {
                    MessageBox.Show("config.json 不存在");
                    return;
                }

                var json = File.ReadAllText(_configPath);
                var root = JsonNode.Parse(json)?.AsObject();
                if (root == null)
                {
                    MessageBox.Show("config.json 解析失败");
                    return;
                }

                var pools = root["pools"]?.AsArray();
                if (pools != null && pools.Count > 0)
                    pools[0]!["user"] = WalletTextBox.Text.Trim();

                root["rig-id"] = WorkerTextBox.Text.Trim();
                root["user-agent"] = WorkerTextBox.Text.Trim();

                var selectedThreads = _cpuCheckBoxes
                    .Where(cb => cb.IsChecked == true)
                    .Select(cb => (int)cb.Tag)
                    .OrderBy(x => x)
                    .ToList();

                var cpuObj = root["cpu"] as JsonObject;
                if (cpuObj == null)
                {
                    cpuObj = new JsonObject();
                    root["cpu"] = cpuObj;
                }

                cpuObj["rx"] = new JsonArray(selectedThreads.Select(i => (JsonNode)i).ToArray());

                File.WriteAllText(_configPath, root.ToJsonString(new JsonSerializerOptions
                {
                    WriteIndented = true
                }));

                MessageBox.Show("保存成功，下次点击开始挖矿时生效");
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败: " + ex.Message);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}