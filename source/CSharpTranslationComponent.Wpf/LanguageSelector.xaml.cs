using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using CSharpTranslationComponent.Core;

namespace CSharpTranslationComponent.Wpf;

/// <summary>A designer-editable selector. All layout is defined in its XAML.</summary>
public partial class LanguageSelector : UserControl
{
    public static readonly DependencyProperty ManagerProperty = DependencyProperty.Register(
        nameof(Manager), typeof(TranslationManager), typeof(LanguageSelector));
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(LanguageSelector), new PropertyMetadata("Language"));
    public static readonly DependencyProperty ErrorTextProperty = DependencyProperty.Register(
        nameof(ErrorText), typeof(string), typeof(LanguageSelector), new PropertyMetadata("Language could not be changed."));
    public static readonly DependencyProperty LabelFontSizeProperty = DependencyProperty.Register(
        nameof(LabelFontSize), typeof(double), typeof(LanguageSelector), new PropertyMetadata(13.0));
    private bool updating;

    [Category("Localization")]
    public TranslationManager? Manager
    {
        get => (TranslationManager?)GetValue(ManagerProperty);
        set => SetValue(ManagerProperty, value);
    }

    [Category("Localization")]
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    [Category("Localization")]
    public string ErrorText { get => (string)GetValue(ErrorTextProperty); set => SetValue(ErrorTextProperty, value); }

    [Category("Localization")]
    public double LabelFontSize { get => (double)GetValue(LabelFontSizeProperty); set => SetValue(LabelFontSizeProperty, value); }

    public LanguageSelector() => InitializeComponent();

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating || Manager?.IsInitialized != true || LanguageList.SelectedValue is not string code
            || code.Equals(Manager.ActiveLanguage, StringComparison.OrdinalIgnoreCase)) return;
        Dispatcher.VerifyAccess();
        updating = true;
        try
        {
            FailureMessage.Text = "";
            Manager.SelectLanguage(code);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            FailureMessage.Text = ErrorText;
        }
        finally
        {
            LanguageList.GetBindingExpression(ComboBox.SelectedValueProperty)?.UpdateTarget();
            updating = false;
        }
    }
}
