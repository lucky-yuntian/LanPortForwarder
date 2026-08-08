using System.Windows;
using LanPortForwarder.Models;

namespace LanPortForwarder
{
    public partial class RuleDialog : Window
    {
        public RuleDialog(ForwardRule rule)
        {
            InitializeComponent();
            Rule = rule;
            NameTextBox.Text = rule.Name;
            ProtocolComboBox.SelectedIndex = rule.Protocol == ForwardProtocol.Tcp ? 0 : 1;
            LocalPortTextBox.Text = rule.LocalPort.ToString();
            TargetHostTextBox.Text = rule.TargetHost;
            TargetPortTextBox.Text = rule.TargetPort.ToString();
            EnabledCheckBox.IsChecked = rule.IsEnabled;
        }

        public ForwardRule Rule { get; private set; }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            int localPort;
            int targetPort;
            if (!int.TryParse(LocalPortTextBox.Text, out localPort) || localPort < 1 || localPort > 65535 ||
                !int.TryParse(TargetPortTextBox.Text, out targetPort) || targetPort < 1 || targetPort > 65535)
            {
                MessageBox.Show("端口必须是 1 到 65535 之间的整数。", "检查输入", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (string.IsNullOrWhiteSpace(NameTextBox.Text) || string.IsNullOrWhiteSpace(TargetHostTextBox.Text))
            {
                MessageBox.Show("规则名称和目标地址不能为空。", "检查输入", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Rule.Name = NameTextBox.Text.Trim();
            Rule.Protocol = ProtocolComboBox.SelectedIndex == 0 ? ForwardProtocol.Tcp : ForwardProtocol.Udp;
            Rule.LocalPort = localPort;
            Rule.TargetHost = TargetHostTextBox.Text.Trim();
            Rule.TargetPort = targetPort;
            Rule.IsEnabled = EnabledCheckBox.IsChecked == true;
            DialogResult = true;
        }
    }
}
