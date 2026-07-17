using System.Windows;

namespace GuardianAI.UI.Views;

/// <summary>
/// 快照重命名对话框。暴露 SnapshotName / SnapshotDescription 供调用方读取。
/// </summary>
public partial class RenameSnapshotDialog : Window
{
    public RenameSnapshotDialog()
    {
        InitializeComponent();
    }

    /// <summary>快照名称（双向：设置时填入输入框，确定后供调用方读取）。</summary>
    public string SnapshotName
    {
        get => NameBox.Text;
        set => NameBox.Text = value ?? string.Empty;
    }

    /// <summary>快照描述（双向）。</summary>
    public string SnapshotDescription
    {
        get => DescBox.Text;
        set => DescBox.Text = value ?? string.Empty;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ErrorText.Text = "快照名称不能为空";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }
}
