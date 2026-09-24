using System.Windows;
using BookLibrary.ViewModels;

namespace BookLibrary.Views
{
    public partial class StatsDialog : Window
    {
        public StatsDialog(StatsViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            Loaded += async (_, _) => await vm.LoadAsync();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
