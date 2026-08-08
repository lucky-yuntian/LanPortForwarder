using System.Windows;
using LanPortForwarder.Infrastructure;
using LanPortForwarder.Services;
using LanPortForwarder.ViewModels;

namespace LanPortForwarder
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var repository = new JsonRuleRepository();
            var manager = new ForwardingManager();
            var viewModel = new MainViewModel(repository, manager, Dispatcher);
            var window = new MainWindow(viewModel);

            MainWindow = window;
            window.Show();
        }
    }
}
