using System.ComponentModel;
using System.Windows.Controls;
using EgeUltra.App.ViewModels;
using ICSharpCode.AvalonEdit.Highlighting;
namespace EgeUltra.App.Views;
public partial class CodeLabView : UserControl
{
    private bool _updating;
    public CodeLabView()
    {
        InitializeComponent();
        Editor.SyntaxHighlighting = HighlightingManager.Instance.GetDefinitionByExtension(".py");
        Editor.TextChanged += OnEditorTextChanged;
        DataContextChanged += OnDataContextChanged;
    }
    private void OnDataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs args)
    {
        if (args.OldValue is CodeLabViewModel oldVm) oldVm.PropertyChanged -= OnVmPropertyChanged;
        if (args.NewValue is CodeLabViewModel newVm) { newVm.PropertyChanged += OnVmPropertyChanged; SetEditorText(newVm.Code); }
    }
    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs args) { if (args.PropertyName == nameof(CodeLabViewModel.Code) && sender is CodeLabViewModel vm) SetEditorText(vm.Code); }
    private void SetEditorText(string text) { _updating = true; Editor.Text = text; _updating = false; }
    private void OnEditorTextChanged(object? sender, System.EventArgs args) { if (!_updating && DataContext is CodeLabViewModel vm) vm.Code = Editor.Text; }
}
