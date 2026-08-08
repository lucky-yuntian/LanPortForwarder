using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using LanPortForwarder.Models;
using LanPortForwarder.ViewModels;
using Forms = System.Windows.Forms;

namespace LanPortForwarder
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly Forms.NotifyIcon _notifyIcon;
        private bool _initialized;
        private bool _allowClose;
        private bool _isExiting;
        private bool _trayTipShown;
        private RuleItemViewModel _selectedRule;

        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;

            _notifyIcon = new Forms.NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "局域网端口转发",
                Visible = true,
                ContextMenuStrip = CreateTrayMenu()
            };
            _notifyIcon.DoubleClick += (sender, args) => Dispatcher.BeginInvoke(new Action(ShowFromTray));

            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            await RunUiActionAsync(() => _viewModel.InitializeAsync());
        }

        private async void AddButton_Click(object sender, RoutedEventArgs e)
        {
            var rule = new ForwardRule
            {
                Id = Guid.NewGuid(),
                Name = "新规则",
                Protocol = ForwardProtocol.Tcp,
                LocalPort = 8080,
                TargetHost = string.Empty,
                TargetPort = 80,
                IsEnabled = true
            };
            var dialog = new RuleDialog(rule) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                await RunUiActionAsync(() => _viewModel.AddRuleAsync(dialog.Rule));
            }
        }

        private async void EditButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = RulesGrid.SelectedItem as RuleItemViewModel;
            if (selected == null)
            {
                return;
            }

            var dialog = new RuleDialog(selected.Rule.Clone()) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                await RunUiActionAsync(() => _viewModel.UpdateRuleAsync(selected, dialog.Rule));
            }
        }

        private async void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = RulesGrid.SelectedItem as RuleItemViewModel;
            if (selected == null)
            {
                return;
            }

            var result = MessageBox.Show(
                "确定删除规则“" + selected.Name + "”吗？正在运行的转发会立即停止。",
                "删除规则",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                await RunUiActionAsync(() => _viewModel.DeleteRuleAsync(selected));
            }
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = RulesGrid.SelectedItem as RuleItemViewModel;
            if (selected != null)
            {
                await RunUiActionAsync(() => _viewModel.StartRuleAsync(selected));
            }
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = RulesGrid.SelectedItem as RuleItemViewModel;
            if (selected != null)
            {
                await RunUiActionAsync(() => _viewModel.StopRuleAsync(selected));
            }
        }

        private void RulesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = RulesGrid.SelectedItem as RuleItemViewModel;
            if (_selectedRule != null)
            {
                _selectedRule.PropertyChanged -= SelectedRuleOnPropertyChanged;
            }

            _selectedRule = selected;
            if (_selectedRule != null)
            {
                _selectedRule.PropertyChanged += SelectedRuleOnPropertyChanged;
            }

            UpdateActionButtons();
        }

        private void SelectedRuleOnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(RuleItemViewModel.IsRunning))
            {
                UpdateActionButtons();
            }
        }

        private void UpdateActionButtons()
        {
            var hasSelection = _selectedRule != null;
            EditButton.IsEnabled = hasSelection;
            DeleteButton.IsEnabled = hasSelection;
            StartButton.IsEnabled = hasSelection && !_selectedRule.IsRunning;
            StopButton.IsEnabled = hasSelection && _selectedRule.IsRunning;
        }

        private void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (_allowClose)
            {
                return;
            }

            e.Cancel = true;
            Hide();
            if (!_trayTipShown)
            {
                _trayTipShown = true;
                _notifyIcon.ShowBalloonTip(2500, "局域网端口转发", "程序仍在后台运行，可从系统托盘重新打开或退出。", Forms.ToolTipIcon.Info);
            }
        }

        private Forms.ContextMenuStrip CreateTrayMenu()
        {
            var menu = new Forms.ContextMenuStrip();
            var openItem = new Forms.ToolStripMenuItem("打开");
            var exitItem = new Forms.ToolStripMenuItem("退出");
            openItem.Click += (sender, args) => Dispatcher.BeginInvoke(new Action(ShowFromTray));
            exitItem.Click += (sender, args) => Dispatcher.BeginInvoke(new Action(async () => await ExitAsync()));
            menu.Items.Add(openItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);
            return menu;
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            Activate();
        }

        private async Task ExitAsync()
        {
            if (_isExiting)
            {
                return;
            }

            _isExiting = true;
            try
            {
                await _viewModel.ShutdownAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("停止转发时发生错误：" + ex.Message, "退出", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                _viewModel.Dispose();
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _allowClose = true;
                Application.Current.Shutdown();
            }
        }

        private static async Task RunUiActionAsync(Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
