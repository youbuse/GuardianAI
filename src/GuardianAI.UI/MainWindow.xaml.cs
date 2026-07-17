using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using GuardianAI.UI.ViewModels;

namespace GuardianAI.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var app = (App)Application.Current;
        var viewModel = app.Services.GetRequiredService<MainViewModel>();
        DataContext = viewModel;
        _ = viewModel.InitializeAsync();
    }

    private void AnomaliesContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var dataGrid = sender as DataGrid;
        if (dataGrid?.SelectedItem == null)
        {
            e.Handled = true;
        }
    }
}