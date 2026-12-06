using System.Windows.Controls;
using System.Windows.Input;
using Vision.Desktop.ViewModels;

namespace Vision.Desktop.Views;

public partial class VideosView : UserControl
{
    public VideosView() => InitializeComponent();

    // Double-clic sur une carte : ouvrir le lecteur
    protected override void OnMouseDoubleClick(MouseButtonEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (DataContext is VideosViewModel vm && vm.SelectedVideo != null)
            vm.OpenVideoCommand.Execute(vm.SelectedVideo);
    }
}
